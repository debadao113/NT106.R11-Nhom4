begin;

alter table public.rooms
    add column needs_cleaning boolean not null default false;

grant update (number, room_type, bed, price), delete on public.rooms to authenticated;

create policy admin_update_rooms on public.rooms for update to authenticated
    using ((select private.is_admin())) with check ((select private.is_admin()));
create policy admin_delete_rooms on public.rooms for delete to authenticated
    using ((select private.is_admin()));

create or replace function public.hotel_get_rooms() returns jsonb
language plpgsql stable security definer set search_path = '' as $$
begin
    if not private.is_staff() then
        raise exception 'Tài khoản chưa được cấp quyền lễ tân.' using errcode = '42501';
    end if;
    return (select coalesce(jsonb_agg(jsonb_build_object(
        'Id', r.id, 'Number', r.number, 'Type', r.room_type, 'Bed', r.bed, 'Price', r.price,
        'NeedsCleaning', r.needs_cleaning,
        'IsOccupied', exists(select 1 from public.stays s where s.room_id = r.id and s.check_out is null)
    ) order by r.number), '[]'::jsonb) from public.rooms r);
end;
$$;

create function public.hotel_set_room_cleaning(p_room_id integer, p_needs_cleaning boolean) returns boolean
language plpgsql security definer set search_path = '' as $$
begin
    if not private.is_staff() then
        raise exception 'Tài khoản chưa được cấp quyền lễ tân.' using errcode = '42501';
    end if;
    if p_needs_cleaning is null then
        raise exception 'Trạng thái dọn phòng không hợp lệ.';
    end if;
    perform 1 from public.rooms where id = p_room_id for update;
    if not found then
        raise exception 'Phòng không còn tồn tại. Hãy tải lại danh sách.';
    end if;
    if exists(select 1 from public.stays where room_id = p_room_id and check_out is null) then
        raise exception 'Chỉ cập nhật trạng thái dọn khi phòng không có khách.';
    end if;
    update public.rooms set needs_cleaning = p_needs_cleaning where id = p_room_id;
    return true;
end;
$$;

-- Dùng cùng khóa phòng với các RPC nhận và trả phòng.
create function private.update_room_cleaning_from_stay() returns trigger
language plpgsql set search_path = '' as $$
declare room_needs_cleaning boolean;
begin
    if tg_op = 'INSERT' then
        if new.check_out is not null then return new; end if;
        select needs_cleaning into room_needs_cleaning
        from public.rooms where id = new.room_id for update;
        if room_needs_cleaning then
            raise exception 'Phòng cần dọn trước khi nhận khách.';
        end if;
    elsif old.check_out is null and new.check_out is not null then
        update public.rooms set needs_cleaning = true where id = new.room_id;
    end if;
    return new;
end;
$$;

create trigger sync_room_cleaning
    before insert or update of check_out on public.stays
    for each row execute function private.update_room_cleaning_from_stay();

revoke all on function private.update_room_cleaning_from_stay() from public, anon, authenticated;
revoke all on function public.hotel_set_room_cleaning(integer,boolean) from public, anon;
grant execute on function public.hotel_set_room_cleaning(integer,boolean) to authenticated;

notify pgrst, 'reload schema';
commit;
