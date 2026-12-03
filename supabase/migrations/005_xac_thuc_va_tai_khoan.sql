-- Chạy sau migration 004. Không tạo trigger hoặc tự cấp quyền cho tài khoản cũ.
begin;

-- Chỉ khởi tạo hồ sơ sau khi chính chủ đã xác nhận email và có phiên Auth.
-- Không lấy role/is_active từ metadata; không sửa quyền của hồ sơ đã có.
create or replace function public.khoi_tao_ho_so_khach_hang(p_ten_hien_thi text default null) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
    nguoi_dung auth.users;
    ho_so public.profiles;
    ten_hien_thi text;
begin
    select * into nguoi_dung from auth.users where id = (select auth.uid());
    if not found or nguoi_dung.email_confirmed_at is null
        or nullif(btrim(nguoi_dung.email), '') is null then
        raise exception 'Vui lòng xác nhận email và đăng nhập lại.' using errcode = '42501';
    end if;

    ten_hien_thi := coalesce(nullif(btrim(p_ten_hien_thi), ''),
        nguoi_dung.raw_user_meta_data->>'display_name', 'Khách hàng');
    ten_hien_thi := left(btrim(regexp_replace(ten_hien_thi, '[[:cntrl:]]', '', 'g')), 100);
    if ten_hien_thi = '' then ten_hien_thi := 'Khách hàng'; end if;

    insert into public.profiles(user_id, email, display_name, role, is_active)
    values (nguoi_dung.id, nguoi_dung.email, ten_hien_thi, 'customer', true)
    on conflict (user_id) do nothing;

    select * into ho_so from public.profiles where user_id = nguoi_dung.id for update;
    if not found or not ho_so.is_active then
        raise exception 'Tài khoản đã bị khóa. Vui lòng liên hệ quản trị viên.' using errcode = '42501';
    end if;
    return jsonb_build_object('UserId', ho_so.user_id, 'Email', ho_so.email,
        'DisplayName', ho_so.display_name, 'Role', ho_so.role, 'IsActive', ho_so.is_active);
end;
$$;

-- Mọi RPC đổi quyền/trạng thái sau này cần dùng cùng khóa (106, 5).
-- Khóa giao dịch ngăn hai yêu cầu đồng thời vô hiệu hóa hết admin đang hoạt động.
create or replace function public.quan_tri_dat_trang_thai_tai_khoan(p_user_id uuid, p_hoat_dong boolean) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare ho_so public.profiles;
begin
    perform pg_catalog.pg_advisory_xact_lock(106, 5);
    if not private.is_admin() then
        raise exception 'Chỉ admin đang hoạt động được quản lý trạng thái tài khoản.' using errcode = '42501';
    end if;
    if p_user_id is null or p_hoat_dong is null then
        raise exception 'Cần chọn tài khoản và trạng thái hợp lệ.' using errcode = '22023';
    end if;
    if not p_hoat_dong and p_user_id = (select auth.uid()) then
        raise exception 'Không được tự khóa tài khoản đang sử dụng.' using errcode = '22023';
    end if;

    select * into ho_so from public.profiles where user_id = p_user_id for update;
    if not found then
        raise exception 'Không tìm thấy hồ sơ tài khoản.' using errcode = '22023';
    end if;
    if not p_hoat_dong and ho_so.role = 'admin' and ho_so.is_active
        and not exists(select 1 from public.profiles
            where role = 'admin' and is_active and user_id <> p_user_id) then
        raise exception 'Không được khóa admin hoạt động cuối cùng.' using errcode = '22023';
    end if;

    update public.profiles set is_active = p_hoat_dong
    where user_id = p_user_id returning * into ho_so;
    return jsonb_build_object('UserId', ho_so.user_id, 'Email', ho_so.email,
        'DisplayName', ho_so.display_name, 'Role', ho_so.role, 'IsActive', ho_so.is_active);
end;
$$;

revoke all on function public.khoi_tao_ho_so_khach_hang(text),
    public.quan_tri_dat_trang_thai_tai_khoan(uuid, boolean) from public, anon;
grant execute on function public.khoi_tao_ho_so_khach_hang(text),
    public.quan_tri_dat_trang_thai_tai_khoan(uuid, boolean) to authenticated;
notify pgrst, 'reload schema';
commit;
