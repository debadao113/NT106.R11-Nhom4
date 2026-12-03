-- Chạy sau 001_hotel.sql và 003_admin_accounts.sql. Giữ nguyên dữ liệu hiện có.
begin;

alter table public.profiles drop constraint if exists profiles_role_check;
alter table public.profiles add constraint profiles_role_check
    check (role in ('admin', 'receptionist', 'customer'));

create or replace function private.la_khach_hang() returns boolean
language sql stable security definer set search_path = '' as $$
    select exists(select 1 from public.profiles
        where user_id = (select auth.uid()) and is_active and role = 'customer');
$$;
revoke all on function private.la_khach_hang() from public, anon;
grant execute on function private.la_khach_hang() to authenticated;

-- Kiểm tra trạng thái hoạt động mỗi lần truy cập, không chỉ lúc đăng nhập.
drop policy if exists own_profile on public.profiles;
create policy own_profile on public.profiles for select to authenticated
    using (user_id = (select auth.uid()) and is_active);

-- Lễ tân xử lý lưu trú; chỉ admin quản lý danh mục và giá phòng.
drop policy if exists staff_add_rooms on public.rooms;
drop policy if exists admin_add_rooms on public.rooms;
create policy admin_add_rooms on public.rooms for insert to authenticated
    with check ((select private.is_admin()));

revoke insert, update, delete on public.profiles from anon, authenticated;
revoke all on public.stays from anon, authenticated;

-- Danh mục giá phòng; chưa phải kết quả tìm phòng trống theo khoảng ngày.
create or replace function public.khach_hang_xem_danh_muc_phong() returns jsonb
language plpgsql stable security definer set search_path = '' as $$
begin
    if not (private.la_khach_hang() or private.is_staff()) then
        raise exception 'Tài khoản chưa được cấp quyền xem danh mục phòng.' using errcode = '42501';
    end if;
    return (select coalesce(jsonb_agg(jsonb_build_object(
        'Id', r.id, 'Type', r.room_type, 'Bed', r.bed, 'Price', r.price
    ) order by r.room_type, r.price, r.id), '[]'::jsonb) from public.rooms r);
end;
$$;

-- Chỉ sửa tên hiển thị của chính mình. Không nhận quyền, mã người dùng,
-- email hoặc trạng thái hoạt động từ client trong hàm này.
create or replace function public.cap_nhat_ho_so_ca_nhan(p_ten_hien_thi text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare ho_so public.profiles;
begin
    if not (private.la_khach_hang() or private.is_staff()) then
        raise exception 'Tài khoản không hoạt động hoặc chưa được cấp quyền.' using errcode = '42501';
    end if;
    if p_ten_hien_thi is null or length(btrim(p_ten_hien_thi)) not between 1 and 100 then
        raise exception 'Tên hiển thị cần từ 1 đến 100 ký tự.' using errcode = '22023';
    end if;
    update public.profiles set display_name = btrim(p_ten_hien_thi)
        where user_id = (select auth.uid()) and is_active
        returning * into ho_so;
    if not found then
        raise exception 'Tài khoản không còn hoạt động.' using errcode = '42501';
    end if;
    return jsonb_build_object('UserId', ho_so.user_id, 'Email', ho_so.email,
        'DisplayName', ho_so.display_name, 'Role', ho_so.role, 'IsActive', ho_so.is_active);
end;
$$;
revoke all on function public.khach_hang_xem_danh_muc_phong(), public.cap_nhat_ho_so_ca_nhan(text)
    from public, anon;
grant execute on function public.khach_hang_xem_danh_muc_phong(), public.cap_nhat_ho_so_ca_nhan(text)
    to authenticated;

notify pgrst, 'reload schema';
commit;
