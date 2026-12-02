-- Chạy sau migration 005. Mọi dữ liệu thử nằm trong transaction và được rollback.
begin;
select set_config('kiem_thu.admin_1', gen_random_uuid()::text, true);
select set_config('kiem_thu.admin_2', gen_random_uuid()::text, true);
select set_config('kiem_thu.khach_moi', gen_random_uuid()::text, true);
select set_config('kiem_thu.chua_xac_nhan', gen_random_uuid()::text, true);
select set_config('kiem_thu.le_tan', gen_random_uuid()::text, true);
select set_config('kiem_thu.khong_ten', gen_random_uuid()::text, true);
select set_config('kiem_thu.khong_co_auth', gen_random_uuid()::text, true);

insert into auth.users(id, email, email_confirmed_at, raw_user_meta_data)
select current_setting('kiem_thu.' || ten)::uuid, ten || '-' || gen_random_uuid() || '@example.com',
    case when ten = 'chua_xac_nhan' then null else now() end,
    case when ten = 'khach_moi' then '{"role":"admin","is_active":true,"display_name":"  Khách Việt  "}'::jsonb else '{}'::jsonb end
from unnest(array['admin_1','admin_2','khach_moi','chua_xac_nhan','le_tan','khong_ten']) as ten;
insert into public.profiles(user_id,email,display_name,role)
select id,email,'Kiểm thử ' || quyen,quyen
from (values
    (current_setting('kiem_thu.admin_1')::uuid,'admin'),
    (current_setting('kiem_thu.admin_2')::uuid,'admin'),
    (current_setting('kiem_thu.le_tan')::uuid,'receptionist')
) as tai_khoan(ma,quyen) join auth.users on id=ma;

do $$
begin
    if has_function_privilege('anon','public.khoi_tao_ho_so_khach_hang(text)','execute')
        or has_function_privilege('anon','public.quan_tri_dat_trang_thai_tai_khoan(uuid,boolean)','execute') then
        raise exception 'FAIL: anon có quyền gọi API tài khoản';
    end if;
end;
$$;

set local role authenticated;
select set_config('request.jwt.claim.sub',current_setting('kiem_thu.khach_moi'),true);
do $$
declare ho_so jsonb;
begin
    ho_so := public.khoi_tao_ho_so_khach_hang();
    if ho_so->>'Role' <> 'customer' or ho_so->>'DisplayName' <> 'Khách Việt'
        or ho_so->>'UserId' <> current_setting('kiem_thu.khach_moi') then
        raise exception 'FAIL: metadata được cấp quyền hoặc khởi tạo sai hồ sơ';
    end if;
    ho_so := public.khoi_tao_ho_so_khach_hang('Tên khác');
    if ho_so->>'DisplayName' <> 'Khách Việt' or ho_so->>'Role' <> 'customer' then
        raise exception 'FAIL: gọi lại làm thay đổi hồ sơ đã có';
    end if;
    begin
        perform public.quan_tri_dat_trang_thai_tai_khoan(current_setting('kiem_thu.admin_1')::uuid,false);
        raise exception 'FAIL: khách khóa được admin';
    exception when insufficient_privilege then null;
    end;
end;
$$;

select set_config('request.jwt.claim.sub',current_setting('kiem_thu.khong_ten'),true);
do $$
declare ho_so jsonb;
begin
    ho_so := public.khoi_tao_ho_so_khach_hang(E'\n\t');
    if ho_so->>'DisplayName' <> 'Khách hàng' then raise exception 'FAIL: thiếu tên hiển thị mặc định'; end if;
end;
$$;

select set_config('request.jwt.claim.sub',current_setting('kiem_thu.chua_xac_nhan'),true);
do $$
begin
    begin
        perform public.khoi_tao_ho_so_khach_hang('Chưa xác nhận');
        raise exception 'FAIL: email chưa xác nhận vẫn tạo được hồ sơ';
    exception when insufficient_privilege then null;
    end;
end;
$$;
select set_config('request.jwt.claim.sub',current_setting('kiem_thu.khong_co_auth'),true);
do $$
begin
    begin
        perform public.khoi_tao_ho_so_khach_hang();
        raise exception 'FAIL: danh tính Auth không tồn tại vẫn tạo được hồ sơ';
    exception when insufficient_privilege then null;
    end;
end;
$$;

select set_config('request.jwt.claim.sub',current_setting('kiem_thu.le_tan'),true);
do $$
declare ho_so jsonb;
begin
    ho_so := public.khoi_tao_ho_so_khach_hang('Không đổi');
    if ho_so->>'Role' <> 'receptionist' or ho_so->>'DisplayName' <> 'Kiểm thử receptionist' then
        raise exception 'FAIL: khởi tạo lại làm đổi hồ sơ lễ tân';
    end if;
    begin
        perform public.quan_tri_dat_trang_thai_tai_khoan(current_setting('kiem_thu.khach_moi')::uuid,false);
        raise exception 'FAIL: lễ tân khóa được tài khoản';
    exception when insufficient_privilege then null;
    end;
end;
$$;

select set_config('request.jwt.claim.sub',current_setting('kiem_thu.admin_1'),true);
do $$
declare ho_so jsonb;
begin
    ho_so := public.khoi_tao_ho_so_khach_hang();
    if ho_so->>'Role' <> 'admin' then raise exception 'FAIL: làm mất quyền admin đã có'; end if;
    begin
        perform public.quan_tri_dat_trang_thai_tai_khoan(auth.uid(),false);
        raise exception 'FAIL: admin tự khóa được mình';
    exception when invalid_parameter_value then null;
    end;
    begin
        perform public.quan_tri_dat_trang_thai_tai_khoan(current_setting('kiem_thu.khong_co_auth')::uuid,false);
        raise exception 'FAIL: chấp nhận tài khoản không tồn tại';
    exception when invalid_parameter_value then null;
    end;
    begin
        perform public.quan_tri_dat_trang_thai_tai_khoan(null,true);
        raise exception 'FAIL: chấp nhận mã tài khoản null';
    exception when invalid_parameter_value then null;
    end;
    ho_so := public.quan_tri_dat_trang_thai_tai_khoan(current_setting('kiem_thu.khach_moi')::uuid,false);
    if (ho_so->>'IsActive')::boolean or ho_so->>'Role' <> 'customer' then
        raise exception 'FAIL: khóa khách không đúng trạng thái/quyền';
    end if;
    ho_so := public.quan_tri_dat_trang_thai_tai_khoan(current_setting('kiem_thu.admin_2')::uuid,false);
    if (ho_so->>'IsActive')::boolean or ho_so->>'Role' <> 'admin' then
        raise exception 'FAIL: khóa admin thứ hai làm sai quyền';
    end if;
end;
$$;

select set_config('request.jwt.claim.sub',current_setting('kiem_thu.khach_moi'),true);
do $$
begin
    begin
        perform public.khoi_tao_ho_so_khach_hang();
        raise exception 'FAIL: tự khởi tạo lại mở khóa khách';
    exception when insufficient_privilege then null;
    end;
end;
$$;
select set_config('request.jwt.claim.sub',current_setting('kiem_thu.admin_2'),true);
do $$
begin
    begin
        perform public.quan_tri_dat_trang_thai_tai_khoan(current_setting('kiem_thu.admin_1')::uuid,false);
        raise exception 'FAIL: admin bị khóa vẫn khóa được tài khoản khác';
    exception when insufficient_privilege then null;
    end;
end;
$$;
select set_config('request.jwt.claim.sub',current_setting('kiem_thu.admin_1'),true);
do $$
declare ho_so jsonb;
begin
    -- Admin còn hoạt động cuối cùng cũng không được tự khóa.
    begin
        perform public.quan_tri_dat_trang_thai_tai_khoan(auth.uid(),false);
        raise exception 'FAIL: khóa được admin hoạt động cuối cùng';
    exception when invalid_parameter_value then null;
    end;
    ho_so := public.quan_tri_dat_trang_thai_tai_khoan(current_setting('kiem_thu.khach_moi')::uuid,true);
    if not (ho_so->>'IsActive')::boolean then raise exception 'FAIL: không mở khóa được khách'; end if;
    ho_so := public.quan_tri_dat_trang_thai_tai_khoan(current_setting('kiem_thu.admin_2')::uuid,true);
    if not (ho_so->>'IsActive')::boolean then raise exception 'FAIL: không mở khóa được admin'; end if;
end;
$$;
reset role;
do $$
begin
    if exists(select 1 from public.profiles where user_id=current_setting('kiem_thu.chua_xac_nhan')::uuid) then
        raise exception 'FAIL: đã tạo profile cho email chưa xác nhận';
    end if;
end;
$$;
rollback;
select 'PASS: xác nhận email, hồ sơ khách an toàn, giữ nguyên quyền và khóa/mở tài khoản' as ket_qua;
