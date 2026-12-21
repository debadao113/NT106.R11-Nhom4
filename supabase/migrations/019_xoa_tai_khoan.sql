-- Migration 019: Hỗ trợ xóa tài khoản an toàn
-- Kiểm tra đơn/lưu trú đang hiệu lực, bảo vệ admin cuối cùng, giữ toàn vẹn lịch sử.
begin;

create table if not exists public.tai_khoan_da_xoa (
    id bigint generated always as identity primary key,
    user_id uuid not null,
    email_an text not null,
    role text not null,
    deleted_at timestamptz not null default now()
);

alter table public.tai_khoan_da_xoa enable row level security;
revoke all on public.tai_khoan_da_xoa from anon, authenticated;

-- Chỉ service_role (Edge Function) được gọi để kiểm tra và ghi nhận xóa tài khoản.
create or replace function public.kiem_tra_va_chuan_bi_xoa_tai_khoan(p_user_id uuid)
returns jsonb
language plpgsql
security definer
set search_path = ''
as $$
declare
    ho_so public.profiles;
    co_don_hieu_luc boolean;
    email_che text;
    vi_tri_at integer;
begin
    -- Dùng cùng khóa (106, 5) với quản lý trạng thái admin để tránh xóa admin cuối cùng đồng thời.
    perform pg_catalog.pg_advisory_xact_lock(106, 5);

    if p_user_id is null then
        raise exception 'Thiếu mã tài khoản cần xóa.' using errcode = '22023';
    end if;

    select * into ho_so
    from public.profiles
    where user_id = p_user_id
    for update;

    if not found then
        raise exception 'Không tìm thấy hồ sơ tài khoản.' using errcode = 'PT404';
    end if;

    -- Bảo vệ admin hoạt động cuối cùng.
    if ho_so.role = 'admin' and ho_so.is_active
        and not exists (
            select 1 from public.profiles
            where role = 'admin' and is_active and user_id <> p_user_id
        ) then
        raise exception 'Không được xóa admin hoạt động cuối cùng.' using errcode = 'PT409';
    end if;

    -- Kiểm tra đơn đặt phòng hoặc lưu trú đang hiệu lực của khách hàng.
    select exists (
        select 1
        from public.room_bookings b
        where b.customer_user_id = p_user_id
          and (
              b.status in ('confirmed', 'checked_in')
              or (b.status = 'pending_payment' and b.giu_cho_den > clock_timestamp())
          )
    ) into co_don_hieu_luc;

    if co_don_hieu_luc then
        raise exception 'Không thể xóa tài khoản khi vẫn còn đơn đặt phòng hoặc lưu trú đang hiệu lực.' using errcode = 'PT409';
    end if;

    -- Che bớt email trước khi lưu vết lịch sử xóa.
    vi_tri_at := position('@' in ho_so.email);
    if vi_tri_at > 2 then
        email_che := left(ho_so.email, 2) || '***' || substring(ho_so.email from vi_tri_at);
    else
        email_che := '***';
    end if;

    insert into public.tai_khoan_da_xoa (user_id, email_an, role)
    values (ho_so.user_id, email_che, ho_so.role);

    return jsonb_build_object(
        'UserId', ho_so.user_id,
        'Role', ho_so.role,
        'Ready', true
    );
end;
$$;

revoke all on function public.kiem_tra_va_chuan_bi_xoa_tai_khoan(uuid) from public, anon, authenticated;
grant execute on function public.kiem_tra_va_chuan_bi_xoa_tai_khoan(uuid) to service_role;

notify pgrst, 'reload schema';
commit;
