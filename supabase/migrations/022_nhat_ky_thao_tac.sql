-- Migration 022: Nhật ký thao tác phía server, RLS cho Admin, ngăn sửa/xóa log từ client
begin;

create table if not exists public.nhat_ky_thao_tac (
    id bigint generated always as identity primary key,
    thoi_gian timestamptz not null default now(),
    nguoi_thuc_hien_id uuid,
    email_nguoi_thuc_hien text not null default 'system',
    vai_tro text not null default 'system',
    hanh_dong text not null check (hanh_dong in ('INSERT', 'UPDATE', 'DELETE', 'SYSTEM')),
    doi_tuong text not null,
    ma_doi_tuong text not null default '',
    mo_ta text not null default '',
    du_lieu jsonb
);

create index if not exists nhat_ky_thoi_gian_idx
    on public.nhat_ky_thao_tac (thoi_gian desc, id desc);
create index if not exists nhat_ky_hanh_dong_idx
    on public.nhat_ky_thao_tac (hanh_dong, thoi_gian desc);

-- Bật RLS và thu hồi toàn bộ quyền ghi từ client (chỉ Admin được SELECT).
alter table public.nhat_ky_thao_tac enable row level security;
revoke all on public.nhat_ky_thao_tac from public, anon, authenticated;
grant select on public.nhat_ky_thao_tac to authenticated;

drop policy if exists admin_doc_nhat_ky on public.nhat_ky_thao_tac;
create policy admin_doc_nhat_ky on public.nhat_ky_thao_tac
    for select to authenticated
    using ((select private.is_admin()));

-- Chặn tuyệt đối mọi thao tác UPDATE hoặc DELETE trên bảng nhật ký.
create or replace function private.chan_sua_xoa_nhat_ky()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
    raise exception 'Không được phép sửa hoặc xóa nhật ký thao tác.' using errcode = '42501';
end;
$$;

revoke all on function private.chan_sua_xoa_nhat_ky() from public, anon, authenticated;

drop trigger if exists bao_ve_nhat_ky on public.nhat_ky_thao_tac;
create trigger bao_ve_nhat_ky
    before update or delete on public.nhat_ky_thao_tac
    for each row execute function private.chan_sua_xoa_nhat_ky();

-- Trigger ghi sự kiện phía server cho các bảng nghiệp vụ chính.
create or replace function private.ghi_nhat_ky_tu_dong()
returns trigger
language plpgsql
security definer
set search_path = ''
as $$
declare
    uid uuid;
    ho_so public.profiles;
    email_hien_tai text := 'system';
    vai_tro_hien_tai text := 'system';
    ban_ghi jsonb;
    ma_dt text := '';
    mo_ta_su_kien text := '';
begin
    if tg_op = 'UPDATE' then
        if new is not distinct from old then
            return null;
        end if;
    end if;

    uid := auth.uid();
    if uid is not null then
        select * into ho_so from public.profiles where user_id = uid;
        if found then
            email_hien_tai := ho_so.email;
            vai_tro_hien_tai := ho_so.role;
        else
            email_hien_tai := uid::text;
            vai_tro_hien_tai := 'authenticated';
        end if;
    end if;

    if tg_op = 'DELETE' then
        ban_ghi := to_jsonb(old);
    else
        ban_ghi := to_jsonb(new);
    end if;

    ma_dt := coalesce(ban_ghi->>'id', ban_ghi->>'user_id', '');

    if tg_table_name = 'rooms' then
        mo_ta_su_kien := format('%s phòng %s', tg_op, coalesce(ban_ghi->>'number', ma_dt));
    elsif tg_table_name = 'stays' then
        mo_ta_su_kien := format('%s lượt lưu trú #%s (%s)', tg_op, ma_dt, coalesce(ban_ghi->>'name', ''));
    elsif tg_table_name = 'employees' then
        mo_ta_su_kien := format('%s nhân viên %s', tg_op, coalesce(ban_ghi->>'name', ma_dt));
    elsif tg_table_name = 'profiles' then
        mo_ta_su_kien := format('%s tài khoản %s (%s)', tg_op, coalesce(ban_ghi->>'email', ma_dt), coalesce(ban_ghi->>'role', ''));
    elsif tg_table_name = 'room_bookings' then
        mo_ta_su_kien := format('%s đơn đặt phòng %s (%s)', tg_op, coalesce(ban_ghi->>'code', ma_dt), coalesce(ban_ghi->>'status', ''));
    elsif tg_table_name = 'yeu_cau_thanh_toan' then
        mo_ta_su_kien := format('%s thanh toán %s (%s)', tg_op, coalesce(ban_ghi->>'ma_thanh_toan', ma_dt), coalesce(ban_ghi->>'trang_thai', ''));
    else
        mo_ta_su_kien := format('%s trên bảng %s', tg_op, tg_table_name);
    end if;

    insert into public.nhat_ky_thao_tac (
        nguoi_thuc_hien_id,
        email_nguoi_thuc_hien,
        vai_tro,
        hanh_dong,
        doi_tuong,
        ma_doi_tuong,
        mo_ta,
        du_lieu
    )
    values (
        uid,
        email_hien_tai,
        vai_tro_hien_tai,
        tg_op,
        tg_table_name,
        ma_dt,
        mo_ta_su_kien,
        ban_ghi
    );

    return null;
end;
$$;

revoke all on function private.ghi_nhat_ky_tu_dong() from public, anon, authenticated;

drop trigger if exists nhat_ky_rooms on public.rooms;
create trigger nhat_ky_rooms after insert or update or delete on public.rooms
    for each row execute function private.ghi_nhat_ky_tu_dong();

drop trigger if exists nhat_ky_stays on public.stays;
create trigger nhat_ky_stays after insert or update or delete on public.stays
    for each row execute function private.ghi_nhat_ky_tu_dong();

drop trigger if exists nhat_ky_employees on public.employees;
create trigger nhat_ky_employees after insert or update or delete on public.employees
    for each row execute function private.ghi_nhat_ky_tu_dong();

drop trigger if exists nhat_ky_profiles on public.profiles;
create trigger nhat_ky_profiles after insert or update or delete on public.profiles
    for each row execute function private.ghi_nhat_ky_tu_dong();

drop trigger if exists nhat_ky_room_bookings on public.room_bookings;
create trigger nhat_ky_room_bookings after insert or update or delete on public.room_bookings
    for each row execute function private.ghi_nhat_ky_tu_dong();

drop trigger if exists nhat_ky_yeu_cau_thanh_toan on public.yeu_cau_thanh_toan;
create trigger nhat_ky_yeu_cau_thanh_toan after insert or update or delete on public.yeu_cau_thanh_toan
    for each row execute function private.ghi_nhat_ky_tu_dong();

-- Sự kiện mẫu ban đầu để Admin demo tra cứu ngay khi triển khai.
insert into public.nhat_ky_thao_tac (email_nguoi_thuc_hien, vai_tro, hanh_dong, doi_tuong, ma_doi_tuong, mo_ta, du_lieu)
select 'system@hoteldesk.local', 'system', 'SYSTEM', 'nhat_ky_thao_tac', 'init',
       'Khởi tạo hệ thống nhật ký thao tác phía server (migration 022)',
       jsonb_build_object('su_kien', 'khoi_tao_nhat_ky')
where not exists (select 1 from public.nhat_ky_thao_tac);

-- RPC tra cứu nhật ký cho Admin (lọc theo người thực hiện, hành động, khoảng thời gian).
create or replace function public.hotel_tra_cuu_nhat_ky(
    p_nguoi_thuc_hien text default '',
    p_hanh_dong text default '',
    p_tu_ngay date default null,
    p_den_ngay date default null,
    p_gioi_han integer default 200
)
returns jsonb
language plpgsql
stable
security definer
set search_path = ''
as $$
declare
    tu_khoa text := lower(btrim(coalesce(p_nguoi_thuc_hien, '')));
    hanh_dong_loc text := upper(btrim(coalesce(p_hanh_dong, '')));
    gioi_han integer := least(greatest(coalesce(p_gioi_han, 200), 1), 500);
begin
    if not private.is_admin() then
        raise exception 'Chỉ admin đang hoạt động mới được tra cứu nhật ký thao tác.' using errcode = '42501';
    end if;

    return (
        select coalesce(jsonb_agg(jsonb_build_object(
            'Id', n.id,
            'ThoiGian', to_char(n.thoi_gian at time zone 'Asia/Ho_Chi_Minh', 'YYYY-MM-DD HH24:MI:SS'),
            'NguoiThucHien', n.email_nguoi_thuc_hien,
            'VaiTro', n.vai_tro,
            'HanhDong', n.hanh_dong,
            'DoiTuong', n.doi_tuong,
            'MaDoiTuong', n.ma_doi_tuong,
            'MoTa', n.mo_ta,
            'DuLieu', coalesce(n.du_lieu::text, '')
        ) order by n.thoi_gian desc, n.id desc), '[]'::jsonb)
        from (
            select *
            from public.nhat_ky_thao_tac k
            where (tu_khoa = '' or strpos(lower(k.email_nguoi_thuc_hien), tu_khoa) > 0)
              and (hanh_dong_loc = '' or hanh_dong_loc = 'ALL' or k.hanh_dong = hanh_dong_loc)
              and (p_tu_ngay is null or (k.thoi_gian at time zone 'Asia/Ho_Chi_Minh')::date >= p_tu_ngay)
              and (p_den_ngay is null or (k.thoi_gian at time zone 'Asia/Ho_Chi_Minh')::date <= p_den_ngay)
            order by k.thoi_gian desc, k.id desc
            limit gioi_han
        ) n
    );
end;
$$;

revoke all on function public.hotel_tra_cuu_nhat_ky(text, text, date, date, integer) from public, anon;
grant execute on function public.hotel_tra_cuu_nhat_ky(text, text, date, date, integer) to authenticated;

notify pgrst, 'reload schema';
commit;
