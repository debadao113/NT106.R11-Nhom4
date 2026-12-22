-- Migration 020: Hoàn thiện quản lý khách hàng và nhân viên
-- Bổ sung quyền RLS UPDATE cho employees, RPC cập nhật thông tin khách hàng,
-- và mở rộng tra cứu khách theo tên / SĐT / giấy tờ tùy thân.
begin;

-- 1. Cho phép admin cập nhật hồ sơ nhân sự (tách biệt với tài khoản đăng nhập ở bảng profiles).
grant update on public.employees to authenticated;

drop policy if exists admin_update_employees on public.employees;
create policy admin_update_employees on public.employees
for update to authenticated
using ((select private.is_admin()))
with check ((select private.is_admin()));

-- 2. Mở rộng tra cứu khách hàng: tìm theo tên, số điện thoại hoặc CCCD/hộ chiếu.
create or replace function public.hotel_get_customers(p_status text default 'all', p_name text default '')
returns jsonb
language plpgsql
stable
security definer
set search_path = ''
as $$
declare
    tu_khoa text := lower(btrim(coalesce(p_name, '')));
begin
    if not private.is_staff() then
        raise exception 'Tài khoản chưa được cấp quyền lễ tân.' using errcode = '42501';
    end if;
    if p_status not in ('all', 'active', 'checkedout') then
        raise exception 'Bộ lọc không hợp lệ.' using errcode = '22023';
    end if;

    return (
        select coalesce(jsonb_agg(jsonb_build_object(
            'Id', s.id,
            'RoomId', s.room_id,
            'Name', s.name,
            'Phone', s.phone,
            'Nationality', s.nationality,
            'Gender', s.gender,
            'BirthDate', s.birth_date,
            'IdentityDocument', s.identity_document,
            'Address', s.address,
            'CheckIn', s.check_in,
            'CheckOut', s.check_out,
            'RoomNumber', r.number,
            'RoomType', r.room_type,
            'Bed', r.bed,
            'Price', s.nightly_price
        ) order by s.id desc), '[]'::jsonb)
        from public.stays s
        join public.rooms r on r.id = s.room_id
        where (
            p_status = 'all'
            or (p_status = 'active' and s.check_out is null)
            or (p_status = 'checkedout' and s.check_out is not null)
        )
        and (
            tu_khoa = ''
            or strpos(lower(s.name), tu_khoa) > 0
            or strpos(lower(s.phone), tu_khoa) > 0
            or strpos(lower(s.identity_document), tu_khoa) > 0
        )
    );
end;
$$;

-- 3. RPC chỉnh sửa thông tin khách hàng trong lượt lưu trú.
create or replace function public.hotel_update_customer(p_stay_id integer, p_customer jsonb)
returns boolean
language plpgsql
security definer
set search_path = ''
as $$
declare
    luu_tru public.stays;
    ten text;
    dien_thoai text;
    quoc_tich text;
    gioi_tinh text;
    ngay_sinh date;
    giay_to text;
    dia_chi text;
begin
    if not private.is_staff() then
        raise exception 'Tài khoản chưa được cấp quyền lễ tân.' using errcode = '42501';
    end if;
    if p_stay_id is null or p_stay_id <= 0 or p_customer is null then
        raise exception 'Thiếu thông tin khách hàng cần cập nhật.' using errcode = '22023';
    end if;

    select * into luu_tru from public.stays where id = p_stay_id for update;
    if not found then
        raise exception 'Không tìm thấy hồ sơ lưu trú của khách hàng.' using errcode = 'PT404';
    end if;

    ten := btrim(coalesce(p_customer->>'Name', ''));
    dien_thoai := btrim(coalesce(p_customer->>'Phone', ''));
    quoc_tich := btrim(coalesce(p_customer->>'Nationality', ''));
    gioi_tinh := btrim(coalesce(p_customer->>'Gender', ''));
    giay_to := btrim(coalesce(p_customer->>'IdentityDocument', ''));
    dia_chi := btrim(coalesce(p_customer->>'Address', ''));

    if length(ten) < 1 or length(ten) > 150 then
        raise exception 'Họ tên khách hàng phải từ 1 đến 150 ký tự.' using errcode = '22023';
    end if;
    if not (dien_thoai ~ '^\+?[0-9]{6,20}$') then
        raise exception 'Số điện thoại phải gồm 6-20 chữ số (có thể bắt đầu bằng dấu +).' using errcode = '22023';
    end if;
    if length(giay_to) < 1 or length(giay_to) > 100 then
        raise exception 'CCCD/Hộ chiếu phải từ 1 đến 100 ký tự.' using errcode = '22023';
    end if;

    if nullif(btrim(coalesce(p_customer->>'BirthDate', '')), '') is not null then
        ngay_sinh := (p_customer->>'BirthDate')::date;
        if ngay_sinh > luu_tru.check_in then
            raise exception 'Ngày sinh không được lớn hơn ngày nhận phòng.' using errcode = '22023';
        end if;
    else
        ngay_sinh := null;
    end if;

    update public.stays
    set name = ten,
        phone = dien_thoai,
        nationality = quoc_tich,
        gender = gioi_tinh,
        birth_date = ngay_sinh,
        identity_document = giay_to,
        address = dia_chi
    where id = p_stay_id;

    return true;
end;
$$;

revoke all on function public.hotel_update_customer(integer, jsonb) from public, anon;
grant execute on function public.hotel_update_customer(integer, jsonb) to authenticated;

notify pgrst, 'reload schema';
commit;
