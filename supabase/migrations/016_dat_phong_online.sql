begin;

-- Bản này từng mang số 015 trước khi migration email được gộp vào develop.
alter table public.room_bookings add column if not exists ma_yeu_cau_dat uuid unique;

create or replace function private.phong_co_the_dat(p_phong integer, p_ngay_nhan date, p_ngay_tra date, p_luc timestamptz)
returns boolean language sql stable set search_path = '' as $$
    select not exists (
        select 1 from public.room_bookings d where d.room_id = p_phong
          and d.arrival_date < p_ngay_tra and d.departure_date > p_ngay_nhan
          and (d.status in ('confirmed', 'checked_in')
            or (d.status = 'pending_payment' and d.giu_cho_den > p_luc))
    ) and not exists (
        select 1 from public.stays s where s.room_id = p_phong and s.check_out is null
    );
$$;

create or replace function private.kiem_tra_ngay_dat_phong(p_ngay_nhan date, p_ngay_tra date)
returns void language plpgsql stable set search_path = '' as $$
begin
    if p_ngay_nhan is null or p_ngay_tra is null or not isfinite(p_ngay_nhan) or not isfinite(p_ngay_tra)
        or p_ngay_nhan < (statement_timestamp() at time zone 'Asia/Ho_Chi_Minh')::date
        or p_ngay_tra <= p_ngay_nhan then
        raise exception 'Ngày đến phải từ hôm nay và ngày đi phải sau ngày đến.' using errcode = '22023';
    end if;
end;
$$;

create or replace function public.khach_hang_tim_phong_trong(p_ngay_nhan date, p_ngay_tra date)
returns jsonb language plpgsql stable security definer set search_path = '' as $$
declare luc_tim timestamptz := statement_timestamp();
begin
    if not private.la_khach_hang() then raise exception 'Chỉ dành cho khách hàng.' using errcode = '42501'; end if;
    perform private.kiem_tra_ngay_dat_phong(p_ngay_nhan, p_ngay_tra);
    return (
        select coalesce(jsonb_agg(jsonb_build_object('Id', r.id, 'Type', r.room_type, 'Bed', r.bed,
            'Price', r.price) order by r.room_type, r.price, r.id), '[]'::jsonb)
        from public.rooms r
        where r.price::numeric * (p_ngay_tra - p_ngay_nhan) between 1 and 9999999999999
          and (not r.needs_cleaning or p_ngay_nhan > (luc_tim at time zone 'Asia/Ho_Chi_Minh')::date)
          and private.phong_co_the_dat(r.id, p_ngay_nhan, p_ngay_tra, luc_tim)
    );
end;
$$;

create or replace function public.khach_hang_tao_don_dat_phong(
    p_phong integer, p_ngay_nhan date, p_ngay_tra date, p_ten text, p_dien_thoai text,
    p_gia_dem bigint, p_ma_yeu_cau uuid)
returns jsonb language plpgsql security definer set search_path = '' as $$
declare
    phong public.rooms;
    don public.room_bookings;
    chu_don uuid := auth.uid();
    luc_dat timestamptz;
    tong_tien numeric;
begin
    if not private.la_khach_hang() then raise exception 'Chỉ dành cho khách hàng.' using errcode = '42501'; end if;
    if p_ma_yeu_cau is null or coalesce(length(btrim(p_ten)), 0) not between 1 and 150
        or not coalesce(btrim(p_dien_thoai) ~ '^\+?[0-9]{6,20}$', false) then
        raise exception 'Nhập họ tên và số điện thoại hợp lệ.' using errcode = '22023';
    end if;

    -- Dùng cùng khóa phòng với nhận phòng và webhook VietQR.
    select * into phong from public.rooms where id = p_phong for update;
    if not found then raise exception 'Phòng không còn tồn tại.' using errcode = 'PT409'; end if;
    select * into don from public.room_bookings where ma_yeu_cau_dat = p_ma_yeu_cau;
    if found then
        if don.customer_user_id is distinct from chu_don or don.room_id <> p_phong
            or don.arrival_date is distinct from p_ngay_nhan or don.departure_date is distinct from p_ngay_tra then
            raise exception 'Mã yêu cầu đã được sử dụng.' using errcode = 'PT409';
        end if;
    else
        perform private.kiem_tra_ngay_dat_phong(p_ngay_nhan, p_ngay_tra);
        luc_dat := clock_timestamp();
        if (phong.needs_cleaning and p_ngay_nhan = (luc_dat at time zone 'Asia/Ho_Chi_Minh')::date)
            or not private.phong_co_the_dat(phong.id, p_ngay_nhan, p_ngay_tra, luc_dat) then
            raise exception 'Phòng vừa thay đổi trạng thái. Hãy tìm phòng lại.' using errcode = 'PT409';
        end if;
        if p_gia_dem is distinct from phong.price then
            raise exception 'Giá phòng đã thay đổi. Hãy tìm phòng lại để xem giá mới.' using errcode = 'PT409';
        end if;
        tong_tien := phong.price::numeric * (p_ngay_tra - p_ngay_nhan);
        if tong_tien not between 1 and 9999999999999 then
            raise exception 'Tổng tiền của đơn nằm ngoài phạm vi thanh toán.' using errcode = '22023';
        end if;
        insert into public.room_bookings(code, room_id, guest_name, phone, arrival_date, departure_date,
            status, customer_user_id, so_tien_can_tra, giu_cho_den, ma_yeu_cau_dat)
        values ('BK' || upper(left(replace(gen_random_uuid()::text, '-', ''), 12)),
            phong.id, btrim(p_ten), btrim(p_dien_thoai), p_ngay_nhan, p_ngay_tra,
            'pending_payment', chu_don, tong_tien::bigint, luc_dat + interval '15 minutes', p_ma_yeu_cau)
        returning * into don;
    end if;
    return jsonb_build_object('Id', don.id, 'MaDon', don.code, 'GiuChoDen', don.giu_cho_den);
end;
$$;

create or replace function public.khach_hang_huy_don_dat_phong(p_ma_dat_phong integer)
returns boolean language plpgsql security definer set search_path = '' as $$
declare don public.room_bookings;
begin
    if not private.la_khach_hang() then raise exception 'Chỉ dành cho khách hàng.' using errcode = '42501'; end if;
    select * into don from public.room_bookings
        where id = p_ma_dat_phong and customer_user_id = auth.uid();
    if not found then raise exception 'Không tìm thấy đơn đặt phòng.' using errcode = 'PT404'; end if;
    perform 1 from public.rooms where id = don.room_id for update;
    select * into don from public.room_bookings
        where id = p_ma_dat_phong and customer_user_id = auth.uid() for update;
    if not found then raise exception 'Không tìm thấy đơn đặt phòng.' using errcode = 'PT404'; end if;
    if don.status = 'cancelled' then return true; end if;
    if don.status <> 'pending_payment' or don.giu_cho_den <= clock_timestamp() then
        raise exception 'Chỉ hủy được đơn còn giữ chỗ và chưa thanh toán.' using errcode = 'PT409';
    end if;
    update public.room_bookings set status = 'cancelled' where id = don.id;
    return true;
end;
$$;

-- Giữ chỗ đến hạn cũng phải được tôn trọng khi lễ tân nhận khách tại quầy.
create or replace function private.kiem_tra_giu_cho_khi_nhan_phong() returns trigger
language plpgsql set search_path = '' as $$
declare hom_nay date;
    luc_nhan timestamptz;
begin
    perform 1 from public.rooms where id = new.room_id for update;
    luc_nhan := clock_timestamp();
    hom_nay := (luc_nhan at time zone 'Asia/Ho_Chi_Minh')::date;
    if exists(select 1 from public.room_bookings d where d.room_id = new.room_id
        and d.status = 'pending_payment' and d.giu_cho_den > luc_nhan
        and d.arrival_date <= hom_nay and d.departure_date > hom_nay) then
        raise exception 'Phòng đang giữ chỗ cho đơn online. Vui lòng chọn phòng khác.' using errcode = 'PT409';
    end if;
    return new;
end;
$$;

drop trigger if exists kiem_tra_giu_cho_khi_nhan_phong on public.stays;
create trigger kiem_tra_giu_cho_khi_nhan_phong before insert on public.stays
    for each row when (new.check_out is null) execute function private.kiem_tra_giu_cho_khi_nhan_phong();

-- Hóa đơn chưa khấu trừ tiền đặt trước. Chặn tạo thêm QR toàn bộ tiền phòng.
create or replace function private.chan_thu_trung_tien_dat_phong() returns trigger
language plpgsql set search_path = '' as $$
begin
    if exists(select 1 from public.room_bookings d
        join public.giao_dich_thanh_toan gd on gd.ma_dat_phong = d.id
        where d.stay_id = new.ma_luu_tru and gd.che_do = 'thuc_te' and gd.ket_qua = 'da_xac_nhan') then
        raise exception 'Đơn đã thanh toán online. Cần đối soát khoản đã trả trước khi thu thêm.' using errcode = 'PT409';
    end if;
    return new;
end;
$$;

drop trigger if exists chan_thu_trung_tien_dat_phong on public.yeu_cau_thanh_toan;
create trigger chan_thu_trung_tien_dat_phong before insert on public.yeu_cau_thanh_toan
    for each row execute function private.chan_thu_trung_tien_dat_phong();

create or replace function public.khach_hang_doc_don_dat_phong() returns jsonb
language plpgsql stable security definer set search_path = '' as $$
begin
    if not private.la_khach_hang() then
        raise exception 'Chức năng dành cho tài khoản khách hàng hoạt động.' using errcode = '42501';
    end if;
    return (
        select coalesce(jsonb_agg(jsonb_build_object(
            'Id', don.id, 'MaDon', don.code, 'NgayNhan', don.arrival_date, 'NgayTra', don.departure_date,
            'GiuChoDen', don.giu_cho_den, 'SoTien', don.so_tien_can_tra, 'SoTienDaTra', giao_dich.so_tien,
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

revoke all on function private.phong_co_the_dat(integer,date,date,timestamptz),
    private.kiem_tra_ngay_dat_phong(date,date), private.kiem_tra_giu_cho_khi_nhan_phong(),
    private.chan_thu_trung_tien_dat_phong() from public, anon, authenticated;
revoke all on function public.khach_hang_tim_phong_trong(date,date),
    public.khach_hang_tao_don_dat_phong(integer,date,date,text,text,bigint,uuid),
    public.khach_hang_huy_don_dat_phong(integer) from public, anon;
grant execute on function public.khach_hang_tim_phong_trong(date,date),
    public.khach_hang_tao_don_dat_phong(integer,date,date,text,text,bigint,uuid),
    public.khach_hang_huy_don_dat_phong(integer) to authenticated;

notify pgrst, 'reload schema';
commit;
