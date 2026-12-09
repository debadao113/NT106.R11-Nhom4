begin;

-- Chỉ đơn do luồng đặt phòng mới tạo mới bảo đảm tổng tiền là toàn bộ tiền phòng.
-- Đơn cũ có thể chưa có giá chốt hoặc chỉ ghi tiền cọc.
create function private.gia_dem_da_chot(don public.room_bookings)
returns bigint language sql immutable strict set search_path = '' as $$
    select case when don.ma_yeu_cau_dat is not null
        then don.so_tien_can_tra / (don.departure_date - don.arrival_date) end;
$$;

revoke all on function private.gia_dem_da_chot(public.room_bookings) from public, anon, authenticated;

create or replace function public.hotel_get_check_in_booking(p_code text) returns jsonb
language plpgsql stable security definer set search_path = '' as $$
declare booking public.room_bookings;
begin
    if not private.is_staff() then
        raise exception 'Tài khoản chưa được cấp quyền lễ tân.' using errcode = '42501';
    end if;
    select * into booking from public.room_bookings where code = upper(btrim(p_code));
    if not found then raise exception 'Không tìm thấy mã đặt phòng.'; end if;
    if booking.status <> 'confirmed' then raise exception 'Đơn đã hủy hoặc đã nhận phòng.'; end if;
    return jsonb_build_object(
        'Code', booking.code, 'RoomId', booking.room_id, 'Name', booking.guest_name,
        'Phone', booking.phone, 'ArrivalDate', booking.arrival_date, 'DepartureDate', booking.departure_date,
        'NightlyPrice', private.gia_dem_da_chot(booking)
    );
end;
$$;

create or replace function public.hotel_check_in(p_customer jsonb) returns integer
language plpgsql security definer set search_path = '' as $$
declare
    selected_room public.rooms;
    booking public.room_bookings;
    booking_code text;
    check_in_date date;
    birth_date date;
    hotel_today date := (now() at time zone 'Asia/Ho_Chi_Minh')::date;
    nightly_price bigint;
    new_id integer;
begin
    if not private.is_staff() then
        raise exception 'Tài khoản chưa được cấp quyền lễ tân.' using errcode = '42501';
    end if;
    booking_code := nullif(upper(btrim(p_customer->>'BookingCode')), '');
    check_in_date := nullif(p_customer->>'CheckIn', '')::date;
    birth_date := nullif(p_customer->>'BirthDate', '')::date;
    if check_in_date is null or check_in_date > hotel_today then
        raise exception 'Ngày nhận phòng phải là hôm nay hoặc trước đó.';
    end if;
    if birth_date > check_in_date then
        raise exception 'Ngày sinh không được sau ngày nhận phòng.';
    end if;

    select * into selected_room from public.rooms where id = (p_customer->>'RoomId')::integer for update;
    if not found then raise exception 'Phòng không còn tồn tại.' using errcode = 'PT409'; end if;
    if selected_room.needs_cleaning then
        raise exception 'Phòng cần dọn trước khi nhận khách.' using errcode = 'PT409';
    end if;
    if exists(select 1 from public.stays where room_id = selected_room.id and check_out is null) then
        raise exception 'Phòng vừa được người khác nhận. Vui lòng chọn phòng khác.' using errcode = 'PT409';
    end if;
    if booking_code is not null then
        select * into booking from public.room_bookings where code = booking_code for update;
        if not found or booking.status <> 'confirmed' or booking.room_id <> selected_room.id then
            raise exception 'Đơn đã thay đổi hoặc đã được sử dụng. Vui lòng kiểm tra lại mã đặt phòng.' using errcode = 'PT409';
        end if;
        if check_in_date <> hotel_today or check_in_date < booking.arrival_date or check_in_date >= booking.departure_date then
            raise exception 'Chỉ nhận phòng từ đơn trong thời gian đặt và theo ngày hiện tại.';
        end if;
    end if;

    nightly_price := coalesce(private.gia_dem_da_chot(booking), selected_room.price);
    if (p_customer->>'ExpectedPrice')::bigint <> nightly_price then
        raise exception 'Giá nhận phòng không khớp. Hãy tải lại thông tin phòng hoặc tra lại mã đơn.' using errcode = 'PT409';
    end if;

    if exists (select 1 from public.room_bookings
        where room_id = selected_room.id and status = 'confirmed'
          and arrival_date <= hotel_today and departure_date > hotel_today
          and code is distinct from booking_code) then
        raise exception 'Phòng đang có đơn đặt. Vui lòng nhập đúng mã đơn hoặc chọn phòng khác.' using errcode = 'PT409';
    end if;

    insert into public.stays(room_id, name, phone, nationality, gender, birth_date, identity_document, address, check_in, nightly_price, created_by)
    values (selected_room.id, btrim(p_customer->>'Name'), p_customer->>'Phone',
        coalesce(p_customer->>'Nationality', ''), coalesce(p_customer->>'Gender', ''), birth_date,
        btrim(p_customer->>'IdentityDocument'), coalesce(p_customer->>'Address', ''),
        check_in_date, nightly_price, auth.uid()) returning id into new_id;
    if booking_code is not null then
        update public.room_bookings set status = 'checked_in', stay_id = new_id where id = booking.id;
    end if;
    return new_id;
end;
$$;

notify pgrst, 'reload schema';
commit;
