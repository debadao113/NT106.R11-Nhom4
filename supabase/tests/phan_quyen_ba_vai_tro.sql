-- Chạy sau migration 004. Dữ liệu thử luôn được rollback.
begin;
select set_config('kiem_thu.admin', gen_random_uuid()::text, true);
select set_config('kiem_thu.le_tan', gen_random_uuid()::text, true);
select set_config('kiem_thu.khach', gen_random_uuid()::text, true);
select set_config('kiem_thu.khach_khac', gen_random_uuid()::text, true);
select set_config('kiem_thu.chua_cap_quyen', gen_random_uuid()::text, true);

insert into auth.users(id, email)
select current_setting('kiem_thu.' || ten)::uuid, ten || '-' || gen_random_uuid() || '@example.com'
from unnest(array['admin','le_tan','khach','khach_khac','chua_cap_quyen']) as ten;
insert into public.profiles(user_id, email, display_name, role)
select id, email, 'Kiểm thử ' || quyen, quyen
from (values
    (current_setting('kiem_thu.admin')::uuid, 'admin'),
    (current_setting('kiem_thu.le_tan')::uuid, 'receptionist'),
    (current_setting('kiem_thu.khach')::uuid, 'customer'),
    (current_setting('kiem_thu.khach_khac')::uuid, 'customer')
) as tai_khoan(ma, quyen) join auth.users on id = ma;

do $$
begin
    if has_function_privilege('anon', 'public.khach_hang_xem_danh_muc_phong()', 'execute')
        or has_function_privilege('anon', 'public.cap_nhat_ho_so_ca_nhan(text)', 'execute') then
        raise exception 'FAIL: khách chưa đăng nhập được gọi API riêng';
    end if;
end;
$$;

set local role authenticated;
select set_config('request.jwt.claim.sub', current_setting('kiem_thu.admin'), true);
insert into public.rooms(number, room_type, bed, price)
values ('QUYEN-' || gen_random_uuid(), 'Đôi', 'Hai giường', 500000);
insert into public.employees(name, phone, email)
values ('Kiểm thử quyền', '0900000000', 'quyen@example.com');
do $$
begin
    if not private.is_admin() or not private.is_staff() then raise exception 'FAIL: admin mất quyền'; end if;
    if not exists(select 1 from public.profiles where user_id = current_setting('kiem_thu.khach')::uuid) then
        raise exception 'FAIL: admin không xem được tài khoản khách';
    end if;
end;
$$;

select set_config('request.jwt.claim.sub', current_setting('kiem_thu.le_tan'), true);
do $$
begin
    if not private.is_staff() or private.is_admin() or private.la_khach_hang() then
        raise exception 'FAIL: sai quyền lễ tân';
    end if;
    perform public.hotel_get_rooms();
    perform public.hotel_get_customers();
    begin
        insert into public.rooms(number,room_type,bed,price) values ('CAM-'||gen_random_uuid(),'Đơn','Đơn',1);
        raise exception 'FAIL: lễ tân thêm được phòng';
    exception when insufficient_privilege then null;
    end;
    if exists(select 1 from public.employees) then raise exception 'FAIL: lễ tân đọc được nhân sự'; end if;
    if exists(select 1 from public.profiles where user_id <> auth.uid()) then
        raise exception 'FAIL: lễ tân đọc được tài khoản người khác';
    end if;
end;
$$;

select set_config('request.jwt.claim.sub', current_setting('kiem_thu.khach'), true);
do $$
declare danh_muc jsonb; ho_so jsonb;
begin
    if not private.la_khach_hang() or private.is_staff() or private.is_admin() then
        raise exception 'FAIL: khách có quyền nhân viên';
    end if;
    if (select count(*) from public.profiles) <> 1 then raise exception 'FAIL: khách không chỉ thấy hồ sơ mình'; end if;
    if exists(select 1 from public.rooms) or exists(select 1 from public.employees) then
        raise exception 'FAIL: khách đọc trực tiếp dữ liệu nội bộ';
    end if;
    danh_muc := public.khach_hang_xem_danh_muc_phong();
    if jsonb_array_length(danh_muc) = 0 then raise exception 'FAIL: thiếu danh mục phòng'; end if;
    if exists(select 1 from jsonb_array_elements(danh_muc) as phong
        where phong ? 'IsOccupied' or phong ? 'Number' or phong ? 'Name') then
        raise exception 'FAIL: danh mục lộ dữ liệu nội bộ';
    end if;
    ho_so := public.cap_nhat_ho_so_ca_nhan('  Khách đã sửa  ');
    if ho_so->>'DisplayName' <> 'Khách đã sửa' or ho_so->>'Role' <> 'customer'
        or ho_so->>'UserId' <> current_setting('kiem_thu.khach') then
        raise exception 'FAIL: cập nhật sai hồ sơ/quyền';
    end if;
    begin
        perform public.cap_nhat_ho_so_ca_nhan('  ');
        raise exception 'FAIL: chấp nhận tên rỗng';
    exception when invalid_parameter_value then null;
    end;
    begin
        update public.profiles set role='admin' where user_id=auth.uid();
        raise exception 'FAIL: khách tự nâng quyền';
    exception when insufficient_privilege then null;
    end;
    begin
        insert into public.profiles(user_id,email,display_name,role)
        values (auth.uid(),'fake@example.com','Giả mạo','admin');
        raise exception 'FAIL: khách tự tạo hồ sơ admin';
    exception when insufficient_privilege then null;
    end;
    begin
        perform public.hotel_get_rooms();
        raise exception 'FAIL: khách đọc tình trạng phòng nội bộ';
    exception when insufficient_privilege then null;
    end;
    begin
        perform public.hotel_get_customers();
        raise exception 'FAIL: khách đọc danh sách lưu trú';
    exception when insufficient_privilege then null;
    end;
    begin
        perform public.hotel_check_in('{}'::jsonb);
        raise exception 'FAIL: khách tự nhận phòng';
    exception when insufficient_privilege then null;
    end;
    begin
        perform public.hotel_check_out(1, current_date);
        raise exception 'FAIL: khách tự trả phòng';
    exception when insufficient_privilege then null;
    end;
    begin
        perform 1 from public.stays;
        raise exception 'FAIL: khách đọc trực tiếp lưu trú';
    exception when insufficient_privilege then null;
    end;
end;
$$;

select set_config('request.jwt.claim.sub', current_setting('kiem_thu.chua_cap_quyen'), true);
do $$
begin
    begin
        perform public.khach_hang_xem_danh_muc_phong();
        raise exception 'FAIL: tài khoản chưa có profile được xem danh mục';
    exception when insufficient_privilege then null;
    end;
end;
$$;

reset role;
do $$
begin
    if (select display_name from public.profiles where user_id=current_setting('kiem_thu.khach_khac')::uuid)
        <> 'Kiểm thử customer' then raise exception 'FAIL: sửa nhầm hồ sơ người khác'; end if;
end;
$$;
update public.profiles set is_active=false where user_id=current_setting('kiem_thu.khach')::uuid;
set local role authenticated;
select set_config('request.jwt.claim.sub', current_setting('kiem_thu.khach'), true);
do $$
begin
    if private.la_khach_hang() or exists(select 1 from public.profiles) then
        raise exception 'FAIL: khách bị khóa vẫn truy cập hồ sơ';
    end if;
    begin
        perform public.khach_hang_xem_danh_muc_phong();
        raise exception 'FAIL: khách bị khóa vẫn đọc được danh mục';
    exception when insufficient_privilege then null;
    end;
    begin
        perform public.cap_nhat_ho_so_ca_nhan('Không được sửa');
        raise exception 'FAIL: khách bị khóa vẫn sửa hồ sơ';
    exception when insufficient_privilege then null;
    end;
end;
$$;
reset role;
rollback;
select 'PASS: admin, lễ tân, khách hàng, tự nâng quyền và tài khoản bị khóa' as ket_qua;
