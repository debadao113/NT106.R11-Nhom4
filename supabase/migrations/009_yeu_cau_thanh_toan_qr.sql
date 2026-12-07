-- Chạy sau 008. Giai đoạn này chỉ tạo QR tiền phòng, chưa xác nhận đã nhận tiền.
begin;

create table if not exists public.cau_hinh_thanh_toan (
    id integer primary key default 1 check (id = 1),
    dang_bat boolean not null default false,
    ma_ngan_hang text not null default '',
    ten_ngan_hang text not null default '',
    so_tai_khoan text not null default '',
    ten_nguoi_nhan text not null default '',
    cap_nhat_luc timestamptz not null default now(),
    check (ma_ngan_hang = '' or ma_ngan_hang ~ '^[0-9]{6}$'),
    check (so_tai_khoan = '' or so_tai_khoan ~ '^[0-9]{6,19}$'),
    check (length(ten_ngan_hang) <= 100),
    check (ten_nguoi_nhan = '' or ten_nguoi_nhan ~ '^[A-Z0-9 ]{5,50}$'),
    check (not dang_bat or (ma_ngan_hang <> '' and so_tai_khoan <> ''
        and length(btrim(ten_ngan_hang)) > 0 and length(btrim(ten_nguoi_nhan)) >= 5))
);
-- Không điền sẵn tài khoản nhận tiền hoặc tự bật thanh toán khi triển khai.
insert into public.cau_hinh_thanh_toan(id) values (1) on conflict (id) do nothing;

create table if not exists public.yeu_cau_thanh_toan (
    id uuid primary key default gen_random_uuid(),
    ma_thanh_toan text not null unique check (ma_thanh_toan ~ '^HD[A-F0-9]{16}$'),
    ma_luu_tru integer not null references public.stays(id),
    ma_phong integer not null references public.rooms(id),
    so_phong text not null,
    ngay_nhan date not null,
    ngay_tra date not null check (ngay_tra >= ngay_nhan),
    so_dem integer not null check (so_dem = greatest(1, ngay_tra - ngay_nhan)),
    don_gia bigint not null check (don_gia > 0),
    so_tien bigint not null check (so_tien between 1 and 9999999999999),
    ma_ngan_hang text not null check (ma_ngan_hang ~ '^[0-9]{6}$'),
    ten_ngan_hang text not null,
    so_tai_khoan text not null check (so_tai_khoan ~ '^[0-9]{6,19}$'),
    ten_nguoi_nhan text not null check (ten_nguoi_nhan ~ '^[A-Z0-9 ]{5,50}$'),
    noi_dung_qr text not null,
    trang_thai text not null default 'cho_thanh_toan'
        check (trang_thai in ('cho_thanh_toan', 'da_thanh_toan', 'het_han', 'da_huy')),
    tao_boi uuid references auth.users(id) on delete set null,
    tao_luc timestamptz not null default now(),
    het_han_luc timestamptz not null,
    check (het_han_luc > tao_luc),
    check (so_tien::numeric = so_dem::numeric * don_gia::numeric)
);
create unique index if not exists mot_yeu_cau_dang_cho_moi_luu_tru
    on public.yeu_cau_thanh_toan(ma_luu_tru) where trang_thai = 'cho_thanh_toan';
create index if not exists yeu_cau_thanh_toan_theo_luu_tru
    on public.yeu_cau_thanh_toan(ma_luu_tru, tao_luc desc);

-- Nhiều client có thể nhận cùng một QR đang chờ. Mỗi GUID gọi vẫn được ghi nhớ
-- để retry sau hết hạn không vô tình sinh ra một yêu cầu thanh toán khác.
create table if not exists private.khoa_tao_thanh_toan (
    ma_yeu_cau uuid primary key,
    ma_luu_tru integer not null,
    ngay_tra date not null,
    tao_boi uuid not null,
    thanh_toan_id uuid not null references public.yeu_cau_thanh_toan(id)
);

alter table public.cau_hinh_thanh_toan enable row level security;
alter table public.yeu_cau_thanh_toan enable row level security;
revoke all on public.cau_hinh_thanh_toan, public.yeu_cau_thanh_toan,
    private.khoa_tao_thanh_toan from public, anon, authenticated;
grant select on public.cau_hinh_thanh_toan, public.yeu_cau_thanh_toan to authenticated;
drop policy if exists admin_doc_cau_hinh_thanh_toan on public.cau_hinh_thanh_toan;
create policy admin_doc_cau_hinh_thanh_toan on public.cau_hinh_thanh_toan
    for select to authenticated using ((select private.is_admin()));
drop policy if exists nhan_vien_doc_yeu_cau_thanh_toan on public.yeu_cau_thanh_toan;
create policy nhan_vien_doc_yeu_cau_thanh_toan on public.yeu_cau_thanh_toan
    for select to authenticated using ((select private.is_staff()));

-- VietQR chuyển khoản tài khoản: EMV TLV, tiền VND và CRC16/CCITT-FALSE.
-- Các giá trị đưa vào payload đều ASCII; tên người nhận hiển thị riêng trên UI.
create or replace function private.vietqr_tlv(p_ma text, p_gia_tri text) returns text
language plpgsql immutable strict set search_path = '' as $$
begin
    if p_ma !~ '^[0-9]{2}$' or octet_length(p_gia_tri) > 99 then
        raise exception 'Trường dữ liệu VietQR không hợp lệ.' using errcode = '22023';
    end if;
    return p_ma || lpad(octet_length(p_gia_tri)::text, 2, '0') || p_gia_tri;
end;
$$;

create or replace function private.vietqr_crc16(p_noi_dung text) returns text
language plpgsql immutable strict set search_path = '' as $$
declare
    du_lieu bytea := convert_to(p_noi_dung, 'UTF8');
    crc integer := 65535;
    i integer;
    bit integer;
begin
    for i in 0 .. length(du_lieu) - 1 loop
        crc := crc # (get_byte(du_lieu, i) << 8);
        for bit in 1 .. 8 loop
            if (crc & 32768) <> 0 then crc := (crc << 1) # 4129;
            else crc := crc << 1; end if;
            crc := crc & 65535;
        end loop;
    end loop;
    return upper(lpad(to_hex(crc), 4, '0'));
end;
$$;

create or replace function private.tao_noi_dung_vietqr(
    p_ngan_hang text, p_tai_khoan text, p_so_tien bigint, p_noi_dung text) returns text
language plpgsql immutable strict set search_path = '' as $$
declare noi_dung text;
begin
    if p_ngan_hang !~ '^[0-9]{6}$' or p_tai_khoan !~ '^[0-9]{6,19}$'
        or p_so_tien not between 1 and 9999999999999
        or p_noi_dung !~ '^[A-Za-z0-9 ]{1,25}$' then
        raise exception 'Thông tin tạo VietQR không hợp lệ.' using errcode = '22023';
    end if;
    noi_dung := '000201010212'
        || private.vietqr_tlv('38', private.vietqr_tlv('00', 'A000000727')
            || private.vietqr_tlv('01', private.vietqr_tlv('00', p_ngan_hang)
                || private.vietqr_tlv('01', p_tai_khoan))
            || private.vietqr_tlv('02', 'QRIBFTTA'))
        || '5303704' || private.vietqr_tlv('54', p_so_tien::text) || '5802VN'
        || private.vietqr_tlv('62', private.vietqr_tlv('08', p_noi_dung)) || '6304';
    return noi_dung || private.vietqr_crc16(noi_dung);
end;
$$;

create or replace function private.thanh_toan_thanh_json(p_yeu_cau public.yeu_cau_thanh_toan)
returns jsonb language sql volatile set search_path = '' as $$
    select jsonb_build_object(
        'Id', p_yeu_cau.id, 'MaThanhToan', p_yeu_cau.ma_thanh_toan,
        'MaLuuTru', p_yeu_cau.ma_luu_tru, 'SoPhong', p_yeu_cau.so_phong,
        'NgayNhan', p_yeu_cau.ngay_nhan, 'NgayTra', p_yeu_cau.ngay_tra,
        'SoDem', p_yeu_cau.so_dem, 'DonGia', p_yeu_cau.don_gia, 'SoTien', p_yeu_cau.so_tien,
        'MaNganHang', p_yeu_cau.ma_ngan_hang, 'TenNganHang', p_yeu_cau.ten_ngan_hang,
        'SoTaiKhoan', p_yeu_cau.so_tai_khoan, 'TenNguoiNhan', p_yeu_cau.ten_nguoi_nhan,
        'TrangThai', p_yeu_cau.trang_thai,
        'HetHanLuc', p_yeu_cau.het_han_luc, 'GioMayChu', clock_timestamp(),
        'NoiDungQr', case when p_yeu_cau.trang_thai = 'cho_thanh_toan'
            and p_yeu_cau.het_han_luc > clock_timestamp() then p_yeu_cau.noi_dung_qr else null end);
$$;

create or replace function public.doc_cau_hinh_thanh_toan() returns jsonb
language plpgsql stable security definer set search_path = '' as $$
begin
    if not private.is_admin() then raise exception 'Chỉ admin được xem cấu hình thanh toán.' using errcode = '42501'; end if;
    return (select jsonb_build_object('DangBat', dang_bat, 'MaNganHang', ma_ngan_hang,
        'TenNganHang', ten_ngan_hang, 'SoTaiKhoan', so_tai_khoan, 'TenNguoiNhan', ten_nguoi_nhan)
        from public.cau_hinh_thanh_toan where id = 1);
end;
$$;

create or replace function public.luu_cau_hinh_thanh_toan(p_cau_hinh jsonb) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
    cau_hinh public.cau_hinh_thanh_toan;
    bat boolean;
    bin_moi text;
    ten_ngan_hang_moi text;
    tai_khoan text;
    ten_nguoi_nhan_moi text;
begin
    if not private.is_admin() then raise exception 'Chỉ admin được cấu hình thanh toán.' using errcode = '42501'; end if;
    if jsonb_typeof(p_cau_hinh) is distinct from 'object'
        or jsonb_typeof(p_cau_hinh->'DangBat') is distinct from 'boolean' then
        raise exception 'Cấu hình thanh toán không hợp lệ.' using errcode = '22023';
    end if;
    bat := (p_cau_hinh->>'DangBat')::boolean;
    bin_moi := btrim(coalesce(p_cau_hinh->>'MaNganHang', ''));
    ten_ngan_hang_moi := btrim(coalesce(p_cau_hinh->>'TenNganHang', ''));
    tai_khoan := btrim(coalesce(p_cau_hinh->>'SoTaiKhoan', ''));
    ten_nguoi_nhan_moi := upper(btrim(coalesce(p_cau_hinh->>'TenNguoiNhan', '')));
    if (bin_moi <> '' and bin_moi !~ '^[0-9]{6}$')
        or (tai_khoan <> '' and tai_khoan !~ '^[0-9]{6,19}$')
        or length(ten_ngan_hang_moi) > 100
        or (ten_nguoi_nhan_moi <> '' and ten_nguoi_nhan_moi !~ '^[A-Z0-9 ]{5,50}$')
        or (bat and (bin_moi = '' or tai_khoan = '' or ten_ngan_hang_moi = ''
            or length(ten_nguoi_nhan_moi) < 5)) then
        raise exception 'Điền ngân hàng, BIN 6 số, tài khoản 6–19 số và tên người nhận viết hoa không dấu (5–50 ký tự).'
            using errcode = '22023';
    end if;
    -- Cùng hàng khóa được đọc SHARE khi tạo yêu cầu, tránh QR dùng cấu hình cũ.
    select * into cau_hinh from public.cau_hinh_thanh_toan where id = 1 for update;
    if row(cau_hinh.dang_bat, cau_hinh.ma_ngan_hang, cau_hinh.ten_ngan_hang,
        cau_hinh.so_tai_khoan, cau_hinh.ten_nguoi_nhan)
        is distinct from row(bat, bin_moi, ten_ngan_hang_moi, tai_khoan, ten_nguoi_nhan_moi) then
        update public.yeu_cau_thanh_toan set trang_thai =
            case when het_han_luc <= clock_timestamp() then 'het_han' else 'da_huy' end
            where trang_thai = 'cho_thanh_toan';
        update public.cau_hinh_thanh_toan set dang_bat = bat, ma_ngan_hang = bin_moi,
            ten_ngan_hang = ten_ngan_hang_moi, so_tai_khoan = tai_khoan,
            ten_nguoi_nhan = ten_nguoi_nhan_moi, cap_nhat_luc = clock_timestamp()
            where id = 1;
    end if;
    return public.doc_cau_hinh_thanh_toan();
end;
$$;

create or replace function public.tao_yeu_cau_thanh_toan(
    p_ma_luu_tru integer, p_ngay_tra date, p_ma_yeu_cau uuid) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
    cau_hinh public.cau_hinh_thanh_toan;
    luu_tru public.stays;
    yeu_cau public.yeu_cau_thanh_toan;
    khoa_cu private.khoa_tao_thanh_toan;
    so_dem integer;
    tong_tien numeric;
    ma_moi uuid;
    noi_dung text;
    so_phong text;
    luc_tao timestamptz;
begin
    if not private.is_staff() then raise exception 'Chỉ admin hoặc lễ tân được tạo thanh toán tại quầy.' using errcode = '42501'; end if;
    if p_ma_luu_tru is null or p_ma_luu_tru <= 0 or p_ngay_tra is null or p_ma_yeu_cau is null then
        raise exception 'Thiếu mã lưu trú, ngày trả hoặc mã yêu cầu thanh toán.' using errcode = '22023';
    end if;
    select * into cau_hinh from public.cau_hinh_thanh_toan where id = 1 for share;
    perform pg_advisory_xact_lock(hashtextextended(p_ma_yeu_cau::text, 1069));
    select * into khoa_cu from private.khoa_tao_thanh_toan where ma_yeu_cau = p_ma_yeu_cau;
    if found then
        if khoa_cu.ma_luu_tru <> p_ma_luu_tru or khoa_cu.ngay_tra <> p_ngay_tra
            or khoa_cu.tao_boi <> auth.uid() then
            raise exception 'Mã yêu cầu đã được dùng cho thao tác khác.' using errcode = 'PT409';
        end if;
        select * into yeu_cau from public.yeu_cau_thanh_toan where id = khoa_cu.thanh_toan_id for update;
        if yeu_cau.trang_thai = 'cho_thanh_toan' and yeu_cau.het_han_luc <= clock_timestamp() then
            update public.yeu_cau_thanh_toan set trang_thai = 'het_han'
                where id = yeu_cau.id returning * into yeu_cau;
        end if;
        return private.thanh_toan_thanh_json(yeu_cau);
    end if;
    if not coalesce(cau_hinh.dang_bat, false) then
        raise exception 'Thanh toán QR chưa được bật. Admin cần cấu hình tài khoản nhận tiền.' using errcode = 'PT409';
    end if;
    select * into luu_tru from public.stays where id = p_ma_luu_tru for update;
    if not found then raise exception 'Không tìm thấy lượt lưu trú.' using errcode = 'PT404'; end if;
    if p_ngay_tra < luu_tru.check_in or p_ngay_tra > (clock_timestamp() at time zone 'Asia/Ho_Chi_Minh')::date
        or (luu_tru.check_out is not null and p_ngay_tra <> luu_tru.check_out) then
        raise exception 'Ngày tính tiền phải từ ngày nhận đến hôm nay và khớp ngày trả nếu đã trả phòng.' using errcode = '22023';
    end if;
    so_dem := greatest(1, p_ngay_tra - luu_tru.check_in);
    tong_tien := so_dem::numeric * luu_tru.nightly_price::numeric;
    if tong_tien not between 1 and 9999999999999 then
        raise exception 'Tiền phòng cần từ 1 đến 9.999.999.999.999 đồng để tạo VietQR.' using errcode = '22023';
    end if;
    if exists(select 1 from public.yeu_cau_thanh_toan where ma_luu_tru = p_ma_luu_tru and trang_thai = 'da_thanh_toan') then
        raise exception 'Lượt lưu trú đã có giao dịch thanh toán thành công.' using errcode = 'PT409';
    end if;
    update public.yeu_cau_thanh_toan set trang_thai = 'het_han'
        where ma_luu_tru = p_ma_luu_tru and trang_thai = 'cho_thanh_toan' and het_han_luc <= clock_timestamp();
    select * into yeu_cau from public.yeu_cau_thanh_toan
        where ma_luu_tru = p_ma_luu_tru and trang_thai = 'cho_thanh_toan' for update;
    -- Có thể đã chờ hàng khóa đến khi QR vừa hết hạn: kiểm tra lại sau FOR UPDATE.
    if yeu_cau.id is not null and yeu_cau.het_han_luc <= clock_timestamp() then
        update public.yeu_cau_thanh_toan set trang_thai = 'het_han' where id = yeu_cau.id;
        yeu_cau.id := null;
    end if;
    if yeu_cau.id is not null then
        if yeu_cau.ngay_nhan <> luu_tru.check_in or yeu_cau.ngay_tra <> p_ngay_tra
            or yeu_cau.don_gia <> luu_tru.nightly_price or yeu_cau.so_tien <> tong_tien then
            raise exception 'Đang có QR chờ thanh toán cho thông tin khác. Hủy yêu cầu cũ trước khi tạo lại.' using errcode = 'PT409';
        end if;
    else
        select number into so_phong from public.rooms where id = luu_tru.room_id;
        ma_moi := gen_random_uuid();
        noi_dung := 'HD' || upper(substr(replace(ma_moi::text, '-', ''), 1, 16));
        luc_tao := clock_timestamp();
        insert into public.yeu_cau_thanh_toan(id, ma_thanh_toan, ma_luu_tru, ma_phong, so_phong,
            ngay_nhan, ngay_tra, so_dem, don_gia, so_tien, ma_ngan_hang, ten_ngan_hang,
            so_tai_khoan, ten_nguoi_nhan, noi_dung_qr, tao_boi, tao_luc, het_han_luc)
        values (ma_moi, noi_dung, luu_tru.id, luu_tru.room_id, so_phong,
            luu_tru.check_in, p_ngay_tra, so_dem, luu_tru.nightly_price, tong_tien::bigint,
            cau_hinh.ma_ngan_hang, cau_hinh.ten_ngan_hang, cau_hinh.so_tai_khoan, cau_hinh.ten_nguoi_nhan,
            private.tao_noi_dung_vietqr(cau_hinh.ma_ngan_hang, cau_hinh.so_tai_khoan, tong_tien::bigint, noi_dung),
            auth.uid(), luc_tao, luc_tao + interval '15 minutes') returning * into yeu_cau;
    end if;
    insert into private.khoa_tao_thanh_toan(ma_yeu_cau, ma_luu_tru, ngay_tra, tao_boi, thanh_toan_id)
        values (p_ma_yeu_cau, p_ma_luu_tru, p_ngay_tra, auth.uid(), yeu_cau.id);
    return private.thanh_toan_thanh_json(yeu_cau);
end;
$$;

create or replace function public.doc_yeu_cau_thanh_toan(p_id uuid) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare yeu_cau public.yeu_cau_thanh_toan;
begin
    if not private.is_staff() then raise exception 'Tài khoản chưa có quyền xem thanh toán tại quầy.' using errcode = '42501'; end if;
    select * into yeu_cau from public.yeu_cau_thanh_toan where id = p_id for update;
    if not found then raise exception 'Không tìm thấy yêu cầu thanh toán.' using errcode = 'PT404'; end if;
    if yeu_cau.trang_thai = 'cho_thanh_toan' and yeu_cau.het_han_luc <= clock_timestamp() then
        update public.yeu_cau_thanh_toan set trang_thai = 'het_han' where id = p_id returning * into yeu_cau;
    end if;
    return private.thanh_toan_thanh_json(yeu_cau);
end;
$$;

create or replace function public.huy_yeu_cau_thanh_toan(p_id uuid) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare yeu_cau public.yeu_cau_thanh_toan;
begin
    if not private.is_staff() then raise exception 'Tài khoản chưa có quyền hủy thanh toán tại quầy.' using errcode = '42501'; end if;
    select * into yeu_cau from public.yeu_cau_thanh_toan where id = p_id for update;
    if not found then raise exception 'Không tìm thấy yêu cầu thanh toán.' using errcode = 'PT404'; end if;
    if yeu_cau.trang_thai = 'da_thanh_toan' then raise exception 'Không thể hủy giao dịch đã thanh toán.' using errcode = 'PT409'; end if;
    if yeu_cau.trang_thai = 'cho_thanh_toan' then
        update public.yeu_cau_thanh_toan set trang_thai =
            case when het_han_luc <= clock_timestamp() then 'het_han' else 'da_huy' end
            where id = p_id returning * into yeu_cau;
    end if;
    return private.thanh_toan_thanh_json(yeu_cau);
end;
$$;

-- Khi thay đổi cơ sở tính tiền, QR cũ không được tiếp tục được trình bày là hợp lệ.
create or replace function private.huy_qr_khi_luu_tru_thay_doi() returns trigger
language plpgsql security definer set search_path = '' as $$
begin
    if row(new.room_id, new.check_in, new.check_out, new.nightly_price)
        is distinct from row(old.room_id, old.check_in, old.check_out, old.nightly_price) then
        update public.yeu_cau_thanh_toan set trang_thai =
            case when het_han_luc <= clock_timestamp() then 'het_han' else 'da_huy' end
            where ma_luu_tru = new.id and trang_thai = 'cho_thanh_toan'
                and (ma_phong <> new.room_id or ngay_nhan <> new.check_in or don_gia <> new.nightly_price
                    or (new.check_out is not null and ngay_tra <> new.check_out));
    end if;
    return null;
end;
$$;
drop trigger if exists huy_qr_khi_luu_tru_thay_doi on public.stays;
create trigger huy_qr_khi_luu_tru_thay_doi after update on public.stays
    for each row execute function private.huy_qr_khi_luu_tru_thay_doi();

create or replace function private.thong_bao_thanh_toan_thay_doi() returns trigger
language plpgsql security definer set search_path = '' as $$
begin
    if tg_op = 'UPDATE' then
        if new is not distinct from old then return null; end if;
    end if;
    perform realtime.send(jsonb_build_object('chu_de', 'PAYMENTS_CHANGED'),
        'du_lieu_thay_doi', 'hotel:staff', true);
    return null;
end;
$$;
drop trigger if exists thong_bao_thanh_toan on public.yeu_cau_thanh_toan;
create trigger thong_bao_thanh_toan after insert or update or delete on public.yeu_cau_thanh_toan
    for each row execute function private.thong_bao_thanh_toan_thay_doi();
drop trigger if exists thong_bao_cau_hinh_thanh_toan on public.cau_hinh_thanh_toan;
create trigger thong_bao_cau_hinh_thanh_toan after update on public.cau_hinh_thanh_toan
    for each row execute function private.thong_bao_thanh_toan_thay_doi();

revoke all on function private.vietqr_tlv(text, text), private.vietqr_crc16(text),
    private.tao_noi_dung_vietqr(text, text, bigint, text),
    private.thanh_toan_thanh_json(public.yeu_cau_thanh_toan),
    private.huy_qr_khi_luu_tru_thay_doi(), private.thong_bao_thanh_toan_thay_doi()
    from public, anon, authenticated;
revoke all on function public.doc_cau_hinh_thanh_toan(), public.luu_cau_hinh_thanh_toan(jsonb),
    public.tao_yeu_cau_thanh_toan(integer, date, uuid), public.doc_yeu_cau_thanh_toan(uuid),
    public.huy_yeu_cau_thanh_toan(uuid) from public, anon;
grant execute on function public.doc_cau_hinh_thanh_toan(), public.luu_cau_hinh_thanh_toan(jsonb),
    public.tao_yeu_cau_thanh_toan(integer, date, uuid), public.doc_yeu_cau_thanh_toan(uuid),
    public.huy_yeu_cau_thanh_toan(uuid) to authenticated;

notify pgrst, 'reload schema';
commit;
