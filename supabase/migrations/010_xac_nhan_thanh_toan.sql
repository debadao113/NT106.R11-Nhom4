-- Chạy sau 009. Chỉ webhook đã xác thực ở Edge Function được chốt thanh toán.
begin;

alter table public.yeu_cau_thanh_toan
    add column if not exists thanh_toan_luc timestamptz,
    add column if not exists ma_giao_dich text,
    add column if not exists ghi_chu_thanh_toan text not null default '';
create unique index if not exists mot_thanh_toan_thanh_cong_moi_luu_tru
    on public.yeu_cau_thanh_toan(ma_luu_tru) where trang_thai = 'da_thanh_toan';

-- Không lưu body webhook, tên người chuyển hoặc số dư ngân hàng.
create table if not exists public.giao_dich_thanh_toan (
    id uuid primary key default gen_random_uuid(),
    nha_cung_cap text not null default 'sepay' check (nha_cung_cap = 'sepay'),
    che_do text not null check (che_do in ('thu_nghiem', 'thuc_te')),
    ma_giao_dich text not null check (ma_giao_dich ~ '^[1-9][0-9]{0,19}$'),
    ma_tham_chieu text not null default '' check (length(ma_tham_chieu) <= 100),
    ma_ngan_hang text not null check (ma_ngan_hang ~ '^[0-9]{6}$'),
    so_tai_khoan text not null check (so_tai_khoan ~ '^[0-9]{6,19}$'),
    chieu_giao_dich text not null check (chieu_giao_dich in ('in', 'out')),
    so_tien bigint not null check (so_tien between 1 and 9999999999999),
    thoi_gian_giao_dich timestamptz not null,
    ma_thanh_toan text check (ma_thanh_toan ~ '^HD[A-F0-9]{16}$'),
    yeu_cau_id uuid references public.yeu_cau_thanh_toan(id),
    giao_dich_goc_id uuid references public.giao_dich_thanh_toan(id),
    ket_qua text not null check (ket_qua in ('dang_xu_ly', 'da_xac_nhan', 'trung_tham_chieu',
        'thu_nghiem', 'khong_tim_thay', 'tien_ra', 'sai_tai_khoan', 'sai_ngan_hang',
        'sai_so_tien', 'qua_han', 'da_huy', 'thoi_gian_khong_hop_le', 'da_co_thanh_toan')),
    so_lan_nhan integer not null default 1 check (so_lan_nhan > 0),
    co_xung_dot boolean not null default false,
    nhan_luc timestamptz not null default clock_timestamp(),
    nhan_cuoi_luc timestamptz not null default clock_timestamp(),
    unique(nha_cung_cap, che_do, ma_giao_dich)
);
-- Một credit tiền vào chỉ có một bản ghi gốc trong mỗi chế độ.
-- Event ID khác nhưng cùng credit vẫn được ghi lại và trỏ về bản gốc.
drop index if exists public.mot_credit_ngan_hang;
create unique index mot_credit_ngan_hang
    on public.giao_dich_thanh_toan(che_do, ma_ngan_hang, so_tai_khoan, ma_tham_chieu)
    where chieu_giao_dich = 'in' and ma_tham_chieu <> '' and giao_dich_goc_id is null;
create index if not exists giao_dich_theo_yeu_cau
    on public.giao_dich_thanh_toan(yeu_cau_id, nhan_luc desc);

alter table public.giao_dich_thanh_toan enable row level security;
revoke all on public.giao_dich_thanh_toan from public, anon, authenticated;
grant select on public.giao_dich_thanh_toan to authenticated;
drop policy if exists nhan_vien_doc_giao_dich on public.giao_dich_thanh_toan;
create policy nhan_vien_doc_giao_dich on public.giao_dich_thanh_toan
    for select to authenticated using ((select private.is_staff()));

create or replace function private.thanh_toan_thanh_json(p_yeu_cau public.yeu_cau_thanh_toan)
returns jsonb language sql volatile set search_path = '' as $$
    select jsonb_build_object(
        'Id', p_yeu_cau.id, 'MaThanhToan', p_yeu_cau.ma_thanh_toan,
        'MaLuuTru', p_yeu_cau.ma_luu_tru, 'SoPhong', p_yeu_cau.so_phong,
        'NgayNhan', p_yeu_cau.ngay_nhan, 'NgayTra', p_yeu_cau.ngay_tra,
        'SoDem', p_yeu_cau.so_dem, 'DonGia', p_yeu_cau.don_gia, 'SoTien', p_yeu_cau.so_tien,
        'MaNganHang', p_yeu_cau.ma_ngan_hang, 'TenNganHang', p_yeu_cau.ten_ngan_hang,
        'SoTaiKhoan', p_yeu_cau.so_tai_khoan, 'TenNguoiNhan', p_yeu_cau.ten_nguoi_nhan,
        'TrangThai', p_yeu_cau.trang_thai, 'HetHanLuc', p_yeu_cau.het_han_luc,
        'GioMayChu', clock_timestamp(), 'ThanhToanLuc', p_yeu_cau.thanh_toan_luc,
        'MaGiaoDich', p_yeu_cau.ma_giao_dich, 'GhiChuThanhToan', p_yeu_cau.ghi_chu_thanh_toan,
        'NoiDungQr', case when p_yeu_cau.trang_thai = 'cho_thanh_toan'
            and p_yeu_cau.het_han_luc > clock_timestamp() then p_yeu_cau.noi_dung_qr else null end);
$$;

create or replace function public.xu_ly_webhook_sepay(p_giao_dich jsonb, p_che_do text)
returns jsonb language plpgsql security definer set search_path = '' as $$
declare
    ma_su_kien text;
    tham_chieu text;
    bin_nhan text;
    tai_khoan_nhan text;
    chieu text;
    tien bigint;
    luc_chuyen timestamptz;
    ma_don text;
    bien_nhan public.giao_dich_thanh_toan;
    bien_nhan_cu public.giao_dich_thanh_toan;
    bien_nhan_goc uuid;
    yeu_cau public.yeu_cau_thanh_toan;
    ket_qua_xu_ly text;
    ghi_chu text;
begin
    -- Role lấy từ JWT đã được Supabase xác minh, không nhận role trong JSON.
    if coalesce(auth.role(), '') <> 'service_role' then
        raise exception 'Chỉ dịch vụ webhook được xác nhận thanh toán.' using errcode = '42501';
    end if;
    if p_che_do is null or p_che_do not in ('thu_nghiem', 'thuc_te')
        or jsonb_typeof(p_giao_dich) is distinct from 'object'
        or jsonb_typeof(p_giao_dich->'MaGiaoDich') is distinct from 'string'
        or coalesce(p_giao_dich->>'MaGiaoDich', '') !~ '^[1-9][0-9]{0,19}$'
        or jsonb_typeof(p_giao_dich->'MaThamChieu') is distinct from 'string'
        or length(p_giao_dich->>'MaThamChieu') > 100
        or (p_giao_dich->>'MaThamChieu') ~ '[[:cntrl:]]'
        or jsonb_typeof(p_giao_dich->'MaNganHang') is distinct from 'string'
        or coalesce(p_giao_dich->>'MaNganHang', '') !~ '^[0-9]{6}$'
        or jsonb_typeof(p_giao_dich->'SoTaiKhoan') is distinct from 'string'
        or coalesce(p_giao_dich->>'SoTaiKhoan', '') !~ '^[0-9]{6,19}$'
        or jsonb_typeof(p_giao_dich->'ChieuGiaoDich') is distinct from 'string'
        or coalesce(p_giao_dich->>'ChieuGiaoDich', '') not in ('in', 'out')
        or jsonb_typeof(p_giao_dich->'SoTien') is distinct from 'number'
        or coalesce(p_giao_dich->>'SoTien', '') !~ '^[0-9]{1,13}$'
        or jsonb_typeof(p_giao_dich->'ThoiGianGiaoDich') is distinct from 'string'
        or coalesce(p_giao_dich->>'ThoiGianGiaoDich', '') !~
            '^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}([.][0-9]{1,6})?(Z|[+-][0-9]{2}:[0-9]{2})$'
        or (p_giao_dich->>'MaThanhToan' is not null
            and (p_giao_dich->>'MaThanhToan') !~ '^HD[A-F0-9]{16}$') then
        raise exception 'Dữ liệu giao dịch webhook không hợp lệ.' using errcode = '22023';
    end if;
    if (p_giao_dich->>'SoTien')::numeric not between 1 and 9999999999999 then
        raise exception 'Số tiền webhook ngoài giới hạn.' using errcode = '22023';
    end if;
    ma_su_kien := p_giao_dich->>'MaGiaoDich';
    tham_chieu := btrim(p_giao_dich->>'MaThamChieu');
    bin_nhan := p_giao_dich->>'MaNganHang';
    tai_khoan_nhan := p_giao_dich->>'SoTaiKhoan';
    chieu := p_giao_dich->>'ChieuGiaoDich';
    tien := (p_giao_dich->>'SoTien')::bigint;
    ma_don := p_giao_dich->>'MaThanhToan';
    begin
        luc_chuyen := (p_giao_dich->>'ThoiGianGiaoDich')::timestamptz;
    exception when invalid_datetime_format or datetime_field_overflow then
        raise exception 'Thời gian giao dịch không hợp lệ.' using errcode = '22023';
    end;

    -- Hai webhook đồng thời cùng ID hoặc cùng mã tham chiếu phải tuần tự.
    perform pg_advisory_xact_lock(hashtextextended('sepay:' || p_che_do || ':' || ma_su_kien, 1070));
    select * into bien_nhan_cu from public.giao_dich_thanh_toan
        where nha_cung_cap = 'sepay' and che_do = p_che_do and ma_giao_dich = ma_su_kien for update;
    if found then
        if row(bien_nhan_cu.ma_tham_chieu, bien_nhan_cu.ma_ngan_hang, bien_nhan_cu.so_tai_khoan,
            bien_nhan_cu.chieu_giao_dich, bien_nhan_cu.so_tien, bien_nhan_cu.thoi_gian_giao_dich, bien_nhan_cu.ma_thanh_toan)
            is distinct from row(tham_chieu, bin_nhan, tai_khoan_nhan, chieu, tien, luc_chuyen, ma_don) then
            update public.giao_dich_thanh_toan set co_xung_dot = true,
                so_lan_nhan = so_lan_nhan + 1, nhan_cuoi_luc = clock_timestamp() where id = bien_nhan_cu.id;
            return jsonb_build_object('KetQua', 'xung_dot');
        end if;
        update public.giao_dich_thanh_toan set so_lan_nhan = so_lan_nhan + 1,
            nhan_cuoi_luc = clock_timestamp() where id = bien_nhan_cu.id;
        return jsonb_build_object('KetQua', 'trung_lap', 'KetQuaGoc', bien_nhan_cu.ket_qua);
    end if;
    if chieu = 'in' and tham_chieu <> '' then
        perform pg_advisory_xact_lock(hashtextextended(
            'sepay-ref:' || p_che_do || ':' || bin_nhan || ':' || tai_khoan_nhan || ':' || tham_chieu, 1071));
        select id into bien_nhan_goc from public.giao_dich_thanh_toan
            where che_do = p_che_do and ma_ngan_hang = bin_nhan and so_tai_khoan = tai_khoan_nhan
                and chieu_giao_dich = 'in' and ma_tham_chieu = tham_chieu and giao_dich_goc_id is null;
    end if;
    insert into public.giao_dich_thanh_toan(che_do, ma_giao_dich, ma_tham_chieu,
        ma_ngan_hang, so_tai_khoan, chieu_giao_dich, so_tien, thoi_gian_giao_dich,
        ma_thanh_toan, giao_dich_goc_id, ket_qua)
    values (p_che_do, ma_su_kien, tham_chieu, bin_nhan, tai_khoan_nhan, chieu,
        tien, luc_chuyen, ma_don, bien_nhan_goc, 'dang_xu_ly') returning * into bien_nhan;
    if bien_nhan_goc is not null then
        select * into bien_nhan_cu from public.giao_dich_thanh_toan where id = bien_nhan_goc for update;
        if row(bien_nhan_cu.chieu_giao_dich, bien_nhan_cu.so_tien, bien_nhan_cu.thoi_gian_giao_dich, bien_nhan_cu.ma_thanh_toan)
            is distinct from row(chieu, tien, luc_chuyen, ma_don) then
            -- Cùng tham chiếu nhưng khác dữ liệu phải được kiểm tra, không sửa bản gốc.
            update public.giao_dich_thanh_toan set co_xung_dot = true
                where id in (bien_nhan_goc, bien_nhan.id);
        end if;
        update public.giao_dich_thanh_toan set ket_qua = 'trung_tham_chieu' where id = bien_nhan.id;
        return jsonb_build_object('KetQua', 'trung_tham_chieu');
    end if;

    select * into yeu_cau from public.yeu_cau_thanh_toan where ma_thanh_toan = ma_don;
    if not found then
        update public.giao_dich_thanh_toan set ket_qua = 'khong_tim_thay' where id = bien_nhan.id;
        return jsonb_build_object('KetQua', 'khong_tim_thay');
    end if;
    -- Cùng thứ tự với hàm tạo yêu cầu ở 009: khóa lưu trú trước khi khóa QR.
    perform 1 from public.stays where id = yeu_cau.ma_luu_tru for update;
    select * into yeu_cau from public.yeu_cau_thanh_toan where id = yeu_cau.id for update;
    update public.giao_dich_thanh_toan set yeu_cau_id = yeu_cau.id where id = bien_nhan.id;

    if chieu <> 'in' then
        ket_qua_xu_ly := 'tien_ra'; ghi_chu := 'Webhook báo tiền ra; chưa xác nhận nhận tiền.';
    elsif bin_nhan <> yeu_cau.ma_ngan_hang then
        ket_qua_xu_ly := 'sai_ngan_hang'; ghi_chu := 'Ngân hàng nhận không khớp yêu cầu; cần kiểm tra giao dịch.';
    elsif tai_khoan_nhan <> yeu_cau.so_tai_khoan then
        ket_qua_xu_ly := 'sai_tai_khoan'; ghi_chu := 'Tài khoản nhận không khớp; cần kiểm tra giao dịch.';
    elsif tien <> yeu_cau.so_tien then
        ket_qua_xu_ly := 'sai_so_tien'; ghi_chu := 'Số tiền chuyển không khớp. Chưa xác nhận; cần kiểm tra thiếu/thừa tiền.';
    elsif luc_chuyen < date_trunc('second', yeu_cau.tao_luc)
        or luc_chuyen > clock_timestamp() + interval '5 minutes' then
        ket_qua_xu_ly := 'thoi_gian_khong_hop_le'; ghi_chu := 'Thời gian chuyển không hợp lệ; cần kiểm tra giao dịch.';
    elsif luc_chuyen >= yeu_cau.het_han_luc then
        ket_qua_xu_ly := 'qua_han'; ghi_chu := 'Tiền được chuyển sau thời hạn. Chưa tự xác nhận; cần kiểm tra giao dịch.';
    elsif yeu_cau.trang_thai = 'da_huy' then
        ket_qua_xu_ly := 'da_huy'; ghi_chu := 'Yêu cầu đã bị hủy. Chưa tự xác nhận; cần kiểm tra giao dịch.';
    elsif exists(select 1 from public.yeu_cau_thanh_toan
        where ma_luu_tru = yeu_cau.ma_luu_tru and trang_thai = 'da_thanh_toan') then
        ket_qua_xu_ly := 'da_co_thanh_toan'; ghi_chu := 'Kỳ lưu trú đã có thanh toán; cần kiểm tra khoản chuyển thêm.';
    elsif p_che_do = 'thu_nghiem' then
        ket_qua_xu_ly := 'thu_nghiem'; ghi_chu := 'Webhook thử nghiệm khớp yêu cầu. Chưa xác nhận nhận tiền thực tế.';
    else
        ket_qua_xu_ly := 'da_xac_nhan';
        update public.yeu_cau_thanh_toan set trang_thai = 'da_huy',
            ghi_chu_thanh_toan = 'Đã xác nhận thanh toán ở yêu cầu khác của cùng kỳ lưu trú.'
            where ma_luu_tru = yeu_cau.ma_luu_tru and id <> yeu_cau.id and trang_thai = 'cho_thanh_toan';
        update public.yeu_cau_thanh_toan set trang_thai = 'da_thanh_toan',
            thanh_toan_luc = luc_chuyen, ma_giao_dich = ma_su_kien, ghi_chu_thanh_toan = ''
            where id = yeu_cau.id;
    end if;
    if ket_qua_xu_ly <> 'da_xac_nhan' and yeu_cau.trang_thai <> 'da_thanh_toan' then
        if p_che_do = 'thu_nghiem' and ket_qua_xu_ly <> 'thu_nghiem' then
            ghi_chu := 'Thử nghiệm: ' || ghi_chu;
        end if;
        update public.yeu_cau_thanh_toan set ghi_chu_thanh_toan = ghi_chu where id = yeu_cau.id;
    end if;
    update public.giao_dich_thanh_toan set ket_qua = ket_qua_xu_ly where id = bien_nhan.id;
    return jsonb_build_object('KetQua', ket_qua_xu_ly);
end;
$$;

revoke all on function public.xu_ly_webhook_sepay(jsonb, text) from public, anon, authenticated;
grant execute on function public.xu_ly_webhook_sepay(jsonb, text) to service_role;
revoke all on function private.thanh_toan_thanh_json(public.yeu_cau_thanh_toan) from public, anon, authenticated;

-- Chỉ tín hiệu tải lại, không phát số tiền hoặc tài khoản ngân hàng lên Broadcast.
drop trigger if exists thong_bao_giao_dich on public.giao_dich_thanh_toan;
create trigger thong_bao_giao_dich after insert or update on public.giao_dich_thanh_toan
    for each row execute function private.thong_bao_thanh_toan_thay_doi();

notify pgrst, 'reload schema';
commit;
