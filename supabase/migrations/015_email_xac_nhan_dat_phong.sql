-- Chạy sau 014. Dùng chung hàng đợi, RPC nhận việc và lịch gửi của migration 011.
begin;

alter table public.email_xac_nhan_thanh_toan
    alter column yeu_cau_id drop not null,
    add column ma_dat_phong integer unique references public.room_bookings(id),
    add constraint email_chi_mot_nguon_thanh_toan
        check ((yeu_cau_id is null) <> (ma_dat_phong is null)),
    drop constraint email_xac_nhan_thanh_toan_trang_thai_check,
    add constraint email_xac_nhan_thanh_toan_trang_thai_check
        check (trang_thai in ('cho_gui', 'dang_gui', 'da_gui', 'loi', 'can_kiem_tra')
            or (trang_thai = 'da_huy' and ma_dat_phong is not null));

create function private.xep_email_xac_nhan_dat_phong() returns trigger
language plpgsql security definer set search_path = '' as $$
begin
    if new.ma_dat_phong is null or new.yeu_cau_id is not null
        or new.che_do <> 'thuc_te' or new.ket_qua <> 'da_xac_nhan'
        or new.giao_dich_goc_id is not null or new.chieu_giao_dich <> 'in' then
        return null;
    end if;

    -- Thư dựa trên giao dịch đã ghi nhận, đơn được chốt và email tài khoản
    -- trên máy chủ. Client/webhook không được chọn địa chỉ nhận.
    insert into public.email_xac_nhan_thanh_toan(ma_dat_phong, email_nhan, du_lieu)
    select don.id, lower(btrim(nguoi_dung.email)), jsonb_build_object(
        'Loai', 'dat_phong', 'MaDatPhong', don.code, 'MaThanhToan', new.ma_thanh_toan,
        'NgayNhan', don.arrival_date, 'NgayTra', don.departure_date,
        'SoTien', new.so_tien, 'ThanhToanLuc', new.thoi_gian_giao_dich,
        'MaGiaoDich', new.ma_giao_dich)
    from public.room_bookings as don
    join private.vietqr_dat_phong as qr on qr.ma_dat_phong = don.id
    join public.profiles as ho_so on ho_so.user_id = don.customer_user_id
    join auth.users as nguoi_dung on nguoi_dung.id = ho_so.user_id
    where don.id = new.ma_dat_phong and don.status = 'confirmed'
        and qr.ma_thanh_toan = new.ma_thanh_toan and qr.so_tien = new.so_tien
        and qr.tao_boi = don.customer_user_id
        and ho_so.role = 'customer' and ho_so.is_active and nguoi_dung.email_confirmed_at is not null
        and lower(btrim(ho_so.email)) = lower(btrim(nguoi_dung.email))
        and lower(btrim(nguoi_dung.email)) not like '%.invalid'
        and private.email_thanh_toan_hop_le(lower(btrim(nguoi_dung.email)))
        and don.code !~ '[[:cntrl:]]' and isfinite(don.arrival_date) and isfinite(don.departure_date)
    on conflict (ma_dat_phong) do nothing;
    return null;
end;
$$;

create trigger xep_email_sau_xac_nhan_dat_phong
    after insert or update of ket_qua, ma_dat_phong on public.giao_dich_thanh_toan
    for each row execute function private.xep_email_xac_nhan_dat_phong();

-- Nếu đơn bị hủy hoặc đổi chủ, dừng thư chưa gửi. Thư đang qua SMTP
-- có thể đã tới máy chủ nhận nên đánh dấu cần kiểm tra, không tự gửi lại.
create function private.dung_email_dat_phong_khi_don_thay_doi() returns trigger
language plpgsql security definer set search_path = '' as $$
begin
    if (old.status <> 'cancelled' and new.status = 'cancelled')
        or new.customer_user_id is distinct from old.customer_user_id then
        update public.email_xac_nhan_thanh_toan
        set trang_thai = case when trang_thai = 'dang_gui' then 'can_kiem_tra' else 'da_huy' end,
            ma_lan_gui = null, cap_nhat_luc = clock_timestamp()
        where ma_dat_phong = new.id and trang_thai in ('cho_gui', 'loi', 'dang_gui');
    end if;
    return null;
end;
$$;

create trigger dung_email_dat_phong_khi_don_thay_doi
    after update of status, customer_user_id on public.room_bookings
    for each row execute function private.dung_email_dat_phong_khi_don_thay_doi();

revoke all on function private.xep_email_xac_nhan_dat_phong(),
    private.dung_email_dat_phong_khi_don_thay_doi() from public, anon, authenticated;

notify pgrst, 'reload schema';
commit;
