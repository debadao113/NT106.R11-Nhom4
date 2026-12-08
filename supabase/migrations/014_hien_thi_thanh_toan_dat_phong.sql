-- Chạy sau 013. Chỉ trả số tiền và thời điểm của giao dịch thật đã xác nhận.
begin;

create or replace function public.khach_hang_doc_don_dat_phong() returns jsonb
language plpgsql stable security definer set search_path = '' as $$
begin
    if not private.la_khach_hang() then
        raise exception 'Chức năng dành cho tài khoản khách hàng hoạt động.' using errcode = '42501';
    end if;
    return (
        select coalesce(jsonb_agg(jsonb_build_object(
            'Id', don.id, 'MaDon', don.code, 'NgayNhan', don.arrival_date, 'NgayTra', don.departure_date,
            'SoTien', don.so_tien_can_tra, 'SoTienDaTra', giao_dich.so_tien,
            'ThanhToanLuc', giao_dich.thoi_gian_giao_dich,
            'TrangThai', case when don.status = 'pending_payment' and don.giu_cho_den <= statement_timestamp()
                then 'expired' else don.status end,
            'QrDaBat', coalesce(cau_hinh.dang_bat and cau_hinh.bat_qr_dat_phong, false)
        ) order by don.id desc), '[]'::jsonb)
        from public.room_bookings as don
        left join public.cau_hinh_thanh_toan as cau_hinh on cau_hinh.id = 1
        left join public.giao_dich_thanh_toan as giao_dich
            on giao_dich.ma_dat_phong = don.id and giao_dich.che_do = 'thuc_te'
            and giao_dich.ket_qua = 'da_xac_nhan'
            and giao_dich.chieu_giao_dich = 'in' and giao_dich.giao_dich_goc_id is null
        where don.customer_user_id = (select auth.uid())
    );
end;
$$;

revoke all on function public.khach_hang_doc_don_dat_phong() from public, anon;
grant execute on function public.khach_hang_doc_don_dat_phong() to authenticated;

notify pgrst, 'reload schema';
commit;
