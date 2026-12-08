begin;

-- Backend đặt phòng ghi chủ đơn, số tiền đã chốt và hạn giữ chỗ khi tạo đơn pending_payment.
-- Số tiền có thể là tiền cọc hoặc toàn bộ tiền phòng theo chính sách đặt phòng.
-- Khách chỉ gửi ID đơn khi tạo QR. Đơn cũ không cần gán chủ đơn hoặc báo giá.
alter table public.room_bookings
    add column customer_user_id uuid references auth.users(id) on delete set null,
    add column so_tien_can_tra bigint check (so_tien_can_tra between 1 and 9999999999999),
    add column giu_cho_den timestamptz,
    drop constraint room_bookings_status_check,
    add constraint room_bookings_status_check
        check (status in ('pending_payment', 'confirmed', 'cancelled', 'checked_in')),
    add constraint room_bookings_pending_payment_check
        check (status <> 'pending_payment' or
            (so_tien_can_tra is not null and giu_cho_den is not null and isfinite(giu_cho_den)));

create index room_bookings_customer_recent
    on public.room_bookings(customer_user_id, id desc) where customer_user_id is not null;

-- Chỉ bật trên môi trường thật sau khi giữ chỗ và đối soát SePay cho mã DP đã hoàn chỉnh.
-- RPC cấu hình tại quầy không nhận hoặc cập nhật công tắc này.
alter table public.cau_hinh_thanh_toan
    add column bat_qr_dat_phong boolean not null default false;

-- Một đơn có một mã chuyển khoản cố định. Tách bảng để không đi vào luồng thu tiền lưu trú.
create table private.vietqr_dat_phong (
    ma_dat_phong integer primary key references public.room_bookings(id) on delete restrict,
    ma_thanh_toan text not null unique check (ma_thanh_toan ~ '^DP[A-F0-9]{16}$'),
    tao_boi uuid not null,
    ma_phong integer not null,
    ngay_nhan date not null,
    ngay_tra date not null,
    so_tien bigint not null check (so_tien between 1 and 9999999999999),
    ma_ngan_hang text not null check (ma_ngan_hang ~ '^[0-9]{6}$'),
    so_tai_khoan text not null check (so_tai_khoan ~ '^[0-9]{6,19}$'),
    cau_hinh_luc timestamptz not null,
    het_han_luc timestamptz not null,
    tao_luc timestamptz not null,
    check (het_han_luc > tao_luc)
);
alter table private.vietqr_dat_phong enable row level security;
revoke all on private.vietqr_dat_phong from public, anon, authenticated;

create function public.khach_hang_doc_don_dat_phong() returns jsonb
language plpgsql stable security definer set search_path = '' as $$
begin
    if not private.la_khach_hang() then
        raise exception 'Chức năng dành cho tài khoản khách hàng hoạt động.' using errcode = '42501';
    end if;
    return (
        select coalesce(jsonb_agg(jsonb_build_object(
            'Id', don.id, 'MaDon', don.code, 'NgayNhan', don.arrival_date, 'NgayTra', don.departure_date,
            'SoTien', don.so_tien_can_tra,
            'TrangThai', case when don.status = 'pending_payment' and don.giu_cho_den <= statement_timestamp()
                then 'expired' else don.status end,
            'QrDaBat', coalesce(cau_hinh.dang_bat and cau_hinh.bat_qr_dat_phong, false)
        ) order by don.id desc), '[]'::jsonb)
        from public.room_bookings as don
        left join public.cau_hinh_thanh_toan as cau_hinh on cau_hinh.id = 1
        where don.customer_user_id = (select auth.uid())
    );
end;
$$;

create function public.khach_hang_doc_vietqr_dat_phong(p_ma_dat_phong integer) returns jsonb
language plpgsql volatile security definer set search_path = '' as $$
declare gio_may_chu timestamptz := clock_timestamp();
begin
    if not private.la_khach_hang() then
        raise exception 'Chức năng dành cho tài khoản khách hàng hoạt động.' using errcode = '42501';
    end if;
    return (
        select jsonb_build_object(
            'MaDon', don.code, 'MaThanhToan', qr.ma_thanh_toan, 'SoTien', qr.so_tien,
            'TenNganHang', cau_hinh.ten_ngan_hang, 'SoTaiKhoan', qr.so_tai_khoan,
            'TenNguoiNhan', cau_hinh.ten_nguoi_nhan,
            'HetHanLuc', qr.het_han_luc, 'GioMayChu', gio_may_chu,
            'NoiDungQr', private.tao_noi_dung_vietqr(
                qr.ma_ngan_hang, qr.so_tai_khoan, qr.so_tien, qr.ma_thanh_toan)
        )
        from private.vietqr_dat_phong as qr
        join public.room_bookings as don on don.id = qr.ma_dat_phong
        join public.cau_hinh_thanh_toan as cau_hinh on cau_hinh.id = 1
        where don.id = p_ma_dat_phong and don.customer_user_id = (select auth.uid())
            and qr.tao_boi = don.customer_user_id
            and don.status = 'pending_payment' and qr.het_han_luc > gio_may_chu
            and row(don.room_id, don.arrival_date, don.departure_date, don.so_tien_can_tra, don.giu_cho_den)
                = row(qr.ma_phong, qr.ngay_nhan, qr.ngay_tra, qr.so_tien, qr.het_han_luc)
            and cau_hinh.dang_bat and cau_hinh.bat_qr_dat_phong
            and row(cau_hinh.cap_nhat_luc, cau_hinh.ma_ngan_hang, cau_hinh.so_tai_khoan)
                = row(qr.cau_hinh_luc, qr.ma_ngan_hang, qr.so_tai_khoan)
    );
end;
$$;

create function public.khach_hang_tao_vietqr_dat_phong(p_ma_dat_phong integer) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
    don public.room_bookings;
    cau_hinh public.cau_hinh_thanh_toan;
    ket_qua jsonb;
    luc_tao timestamptz;
begin
    if not private.la_khach_hang() then
        raise exception 'Chức năng dành cho tài khoản khách hàng hoạt động.' using errcode = '42501';
    end if;

    select * into cau_hinh from public.cau_hinh_thanh_toan where id = 1 for share;
    select * into don from public.room_bookings
        where id = p_ma_dat_phong and customer_user_id = (select auth.uid()) for update;
    if not found then
        raise exception 'Không tìm thấy đơn đặt phòng.' using errcode = 'PT404';
    end if;
    if not coalesce(cau_hinh.dang_bat and cau_hinh.bat_qr_dat_phong, false) then
        raise exception 'Thanh toán VietQR cho đặt phòng chưa được bật.' using errcode = 'PT409';
    end if;

    luc_tao := clock_timestamp();
    if don.status <> 'pending_payment' or don.giu_cho_den <= luc_tao then
        raise exception 'Đơn không còn chờ thanh toán hoặc đã hết hạn giữ chỗ.' using errcode = 'PT409';
    end if;

    insert into private.vietqr_dat_phong (
        ma_dat_phong, ma_thanh_toan, tao_boi, ma_phong, ngay_nhan, ngay_tra, so_tien,
        ma_ngan_hang, so_tai_khoan, cau_hinh_luc, het_han_luc, tao_luc
    ) values (
        don.id, 'DP' || upper(left(replace(gen_random_uuid()::text, '-', ''), 16)),
        don.customer_user_id, don.room_id, don.arrival_date, don.departure_date, don.so_tien_can_tra,
        cau_hinh.ma_ngan_hang, cau_hinh.so_tai_khoan, cau_hinh.cap_nhat_luc, don.giu_cho_den, luc_tao
    ) on conflict (ma_dat_phong) do nothing;

    ket_qua := public.khach_hang_doc_vietqr_dat_phong(don.id);
    if ket_qua is null then
        raise exception 'Mã QR không còn hiệu lực. Hãy tải lại đơn hoặc liên hệ khách sạn.' using errcode = 'PT409';
    end if;
    return ket_qua;
end;
$$;

revoke all on function public.khach_hang_doc_don_dat_phong(),
    public.khach_hang_doc_vietqr_dat_phong(integer),
    public.khach_hang_tao_vietqr_dat_phong(integer) from public, anon;
grant execute on function public.khach_hang_doc_don_dat_phong(),
    public.khach_hang_doc_vietqr_dat_phong(integer),
    public.khach_hang_tao_vietqr_dat_phong(integer) to authenticated;

notify pgrst, 'reload schema';
commit;
