begin;

create table private.gioi_han_chat_ai (
    user_id uuid primary key references public.profiles(user_id) on delete cascade,
    bat_dau_luc timestamptz not null,
    so_luot integer not null check (so_luot between 1 and 6)
);
alter table private.gioi_han_chat_ai enable row level security;
revoke all on private.gioi_han_chat_ai from public, anon, authenticated;

create function public.hotel_kiem_tra_chat_ai(p_gui_ai boolean)
returns boolean language plpgsql security definer set search_path = '' as $$
declare bay_gio timestamptz := clock_timestamp();
begin
    if not (private.is_staff() or private.la_khach_hang()) then
        raise exception 'Tài khoản chưa có quyền sử dụng HotelDesk.' using errcode = '42501';
    end if;
    if p_gui_ai is not true then return true; end if;

    insert into private.gioi_han_chat_ai as gioi_han(user_id, bat_dau_luc, so_luot)
    values (auth.uid(), bay_gio, 1)
    on conflict (user_id) do update
    set bat_dau_luc = case when gioi_han.bat_dau_luc <= bay_gio - interval '1 minute' then bay_gio else gioi_han.bat_dau_luc end,
        so_luot = case when gioi_han.bat_dau_luc <= bay_gio - interval '1 minute' then 1 else gioi_han.so_luot + 1 end
    where gioi_han.so_luot < 6 or gioi_han.bat_dau_luc <= bay_gio - interval '1 minute';
    return found;
end;
$$;

revoke all on function public.hotel_kiem_tra_chat_ai(boolean) from public, anon;
grant execute on function public.hotel_kiem_tra_chat_ai(boolean) to authenticated;

notify pgrst, 'reload schema';
commit;
