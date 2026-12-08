-- Chạy sau 012, rồi triển khai lại Edge Function sepay-webhook trên cùng endpoint.
-- Giữ bat_qr_dat_phong tắt cho đến khi tích hợp giữ chỗ và khấu trừ tiền ở quầy.
begin;

alter table public.giao_dich_thanh_toan
    add column ma_dat_phong integer references public.room_bookings(id),
    drop constraint giao_dich_thanh_toan_ma_thanh_toan_check,
    add constraint giao_dich_thanh_toan_ma_thanh_toan_check
        check (ma_thanh_toan ~ '^(HD|DP)[A-F0-9]{16}$'),
    add constraint giao_dich_chi_mot_loai_thanh_toan check (
        (ma_dat_phong is null or (yeu_cau_id is null and coalesce(ma_thanh_toan, '') like 'DP%'))
        and (yeu_cau_id is null or coalesce(ma_thanh_toan, '') like 'HD%')
    ),
    drop constraint giao_dich_thanh_toan_ket_qua_check,
    add constraint giao_dich_thanh_toan_ket_qua_check
        check (ket_qua in ('dang_xu_ly', 'da_xac_nhan', 'trung_tham_chieu', 'thu_nghiem',
            'khong_tim_thay', 'tien_ra', 'sai_tai_khoan', 'sai_ngan_hang', 'sai_so_tien',
            'qua_han', 'da_huy', 'thoi_gian_khong_hop_le', 'da_co_thanh_toan',
            'qr_khong_con_hieu_luc', 'phong_khong_con_trong'));

create index giao_dich_theo_dat_phong
    on public.giao_dich_thanh_toan(ma_dat_phong, nhan_luc desc) where ma_dat_phong is not null;
create unique index mot_giao_dich_dat_phong_da_xac_nhan
    on public.giao_dich_thanh_toan(ma_dat_phong)
    where ma_dat_phong is not null and ket_qua = 'da_xac_nhan' and che_do = 'thuc_te';

-- Chỉ gọi sau khi RPC chính đã xác thực và kiểm tra ID/mã tham chiếu của giao dịch.
create function private.doi_soat_sepay_dat_phong(p_bien_nhan public.giao_dich_thanh_toan)
returns text language plpgsql set search_path = '' as $$
declare
    qr private.vietqr_dat_phong;
    don public.room_bookings;
    cau_hinh public.cau_hinh_thanh_toan;
    bay_gio timestamptz;
    hom_nay date;
begin
    select * into qr from private.vietqr_dat_phong where ma_thanh_toan = p_bien_nhan.ma_thanh_toan;
    if not found then return 'khong_tim_thay'; end if;

    -- Dùng cùng thứ tự khóa với luồng tạo QR và nhận phòng. Luồng giữ chỗ
    -- cần khóa rooms trước khi cấp/chuyển giữ chỗ, kể cả khi đơn giữ chỗ cũ hết hạn.
    select * into cau_hinh from public.cau_hinh_thanh_toan where id = 1 for share;
    perform 1 from public.rooms where id = qr.ma_phong for update;
    select * into don from public.room_bookings where id = qr.ma_dat_phong for update;
    update public.giao_dich_thanh_toan set ma_dat_phong = don.id where id = p_bien_nhan.id;

    if p_bien_nhan.chieu_giao_dich <> 'in' then return 'tien_ra'; end if;
    if p_bien_nhan.ma_ngan_hang <> qr.ma_ngan_hang then return 'sai_ngan_hang'; end if;
    if p_bien_nhan.so_tai_khoan <> qr.so_tai_khoan then return 'sai_tai_khoan'; end if;
    if p_bien_nhan.so_tien <> qr.so_tien then return 'sai_so_tien'; end if;

    if exists(select 1 from public.giao_dich_thanh_toan
        where ma_dat_phong = don.id and ket_qua = 'da_xac_nhan' and che_do = 'thuc_te') then
        return 'da_co_thanh_toan';
    end if;
    if don.status = 'cancelled' then return 'da_huy'; end if;

    bay_gio := clock_timestamp();
    hom_nay := (bay_gio at time zone 'Asia/Ho_Chi_Minh')::date;
    if p_bien_nhan.thoi_gian_giao_dich < date_trunc('second', qr.tao_luc)
        or p_bien_nhan.thoi_gian_giao_dich > bay_gio + interval '5 minutes' then
        return 'thoi_gian_khong_hop_le';
    end if;
    -- Nếu webhook đến sau hạn giữ chỗ, phòng có thể đã cấp lại dù khách chuyển sớm.
    if p_bien_nhan.thoi_gian_giao_dich >= qr.het_han_luc or bay_gio >= qr.het_han_luc
        or don.arrival_date < hom_nay then
        return 'qua_han';
    end if;
    if don.status <> 'pending_payment'
        or row(don.customer_user_id, don.room_id, don.arrival_date, don.departure_date,
            don.so_tien_can_tra, don.giu_cho_den) is distinct from
            row(qr.tao_boi, qr.ma_phong, qr.ngay_nhan, qr.ngay_tra, qr.so_tien, qr.het_han_luc)
        or not coalesce(cau_hinh.dang_bat and cau_hinh.bat_qr_dat_phong, false)
        or row(cau_hinh.cap_nhat_luc, cau_hinh.ma_ngan_hang, cau_hinh.so_tai_khoan)
            is distinct from row(qr.cau_hinh_luc, qr.ma_ngan_hang, qr.so_tai_khoan) then
        return 'qr_khong_con_hieu_luc';
    end if;

    if exists(select 1 from public.room_bookings as don_khac
        where don_khac.room_id = don.room_id and don_khac.id <> don.id
            and don_khac.arrival_date < don.departure_date and don_khac.departure_date > don.arrival_date
            and (don_khac.status in ('confirmed', 'checked_in')
                or (don_khac.status = 'pending_payment' and don_khac.giu_cho_den > bay_gio)))
        or (don.arrival_date = hom_nay and exists(select 1 from public.stays
            where room_id = don.room_id and check_out is null)) then
        return 'phong_khong_con_trong';
    end if;

    if p_bien_nhan.che_do = 'thu_nghiem' then return 'thu_nghiem'; end if;
    update public.room_bookings set status = 'confirmed' where id = don.id;
    return 'da_xac_nhan';
end;
$$;

revoke all on function private.doi_soat_sepay_dat_phong(public.giao_dich_thanh_toan)
    from public, anon, authenticated, service_role;

-- Cùng bảng giao dịch và khóa chống trùng cho cả HD và DP.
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
            and (p_giao_dich->>'MaThanhToan') !~ '^(HD|DP)[A-F0-9]{16}$') then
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

    if ma_don like 'DP%' then
        ket_qua_xu_ly := private.doi_soat_sepay_dat_phong(bien_nhan);
        update public.giao_dich_thanh_toan set ket_qua = ket_qua_xu_ly where id = bien_nhan.id;
        return jsonb_build_object('KetQua', ket_qua_xu_ly);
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
notify pgrst, 'reload schema';
commit;
