-- Chạy sau 007_nhan_phong.sql. Chỉ phát tín hiệu tải lại, không phát bản ghi.
begin;

-- realtime.messages đã bật RLS và do Supabase quản lý: không ALTER TABLE.
-- App chỉ nhận Broadcast từ database, không được gửi tin lên các kênh này.
drop policy if exists hotel_nhan_thong_bao on realtime.messages;
create policy hotel_nhan_thong_bao on realtime.messages
for select to authenticated
using (
    extension = 'broadcast'
    and (
        ((select realtime.topic()) = 'hotel:staff' and (select private.is_staff()))
        or ((select realtime.topic()) = 'hotel:admin' and (select private.is_admin()))
        or ((select realtime.topic()) = 'hotel:catalog'
            and ((select private.is_staff()) or (select private.la_khach_hang())))
        -- Hồ sơ bị khóa/xóa vẫn cần nhận tín hiệu để app kết thúc phiên.
        or ((select auth.uid()) is not null
            and (select realtime.topic()) = 'hotel:user:' || (select auth.uid())::text)
    )
);

create or replace function private.thong_bao_du_lieu_thay_doi() returns trigger
language plpgsql security definer set search_path = '' as $$
declare
    ma_nguoi_dung uuid;
    doi_danh_muc boolean;
begin
    -- Không phát lại khi UPDATE không thực sự thay đổi dữ liệu.
    if tg_op = 'UPDATE' then
        if new is not distinct from old then return null; end if;
    end if;

    if tg_table_name = 'rooms' then
        perform realtime.send(jsonb_build_object('chu_de', 'ROOMS_CHANGED'),
            'du_lieu_thay_doi', 'hotel:staff', true);

        doi_danh_muc := tg_op <> 'UPDATE';
        if tg_op = 'UPDATE' then
            doi_danh_muc := row(new.number, new.room_type, new.bed, new.price)
                is distinct from row(old.number, old.room_type, old.bed, old.price);
        end if;
        -- Khách chỉ cần giá/loại phòng, không nhận thay đổi lưu trú/dọn phòng.
        if doi_danh_muc then
            perform realtime.send(jsonb_build_object('chu_de', 'ROOMS_CHANGED'),
                'du_lieu_thay_doi', 'hotel:catalog', true);
        end if;
    elsif tg_table_name = 'stays' then
        perform realtime.send(jsonb_build_object('chu_de', 'CUSTOMERS_CHANGED'),
            'du_lieu_thay_doi', 'hotel:staff', true);
        perform realtime.send(jsonb_build_object('chu_de', 'ROOMS_CHANGED'),
            'du_lieu_thay_doi', 'hotel:staff', true);
    elsif tg_table_name = 'room_bookings' then
        perform realtime.send(jsonb_build_object('chu_de', 'BOOKINGS_CHANGED'),
            'du_lieu_thay_doi', 'hotel:staff', true);
        perform realtime.send(jsonb_build_object('chu_de', 'ROOMS_CHANGED'),
            'du_lieu_thay_doi', 'hotel:staff', true);
    elsif tg_table_name = 'employees' then
        perform realtime.send(jsonb_build_object('chu_de', 'EMPLOYEES_CHANGED'),
            'du_lieu_thay_doi', 'hotel:admin', true);
    elsif tg_table_name = 'profiles' then
        if tg_op = 'DELETE' then
            ma_nguoi_dung := old.user_id;
        else
            ma_nguoi_dung := new.user_id;
        end if;
        perform realtime.send(jsonb_build_object('chu_de', 'ACCOUNTS_CHANGED'),
            'du_lieu_thay_doi', 'hotel:admin', true);
        perform realtime.send(jsonb_build_object('chu_de', 'PROFILE_CHANGED'),
            'du_lieu_thay_doi', 'hotel:user:' || ma_nguoi_dung::text, true);
    end if;
    return null; -- AFTER trigger: không sửa dữ liệu của giao dịch.
end;
$$;

-- Chỉ trigger được gọi hàm đặc quyền; client không có RPC phát thông báo.
revoke all on function private.thong_bao_du_lieu_thay_doi() from public, anon, authenticated;

drop trigger if exists thong_bao_realtime on public.rooms;
create trigger thong_bao_realtime after insert or update or delete on public.rooms
for each row execute function private.thong_bao_du_lieu_thay_doi();

drop trigger if exists thong_bao_realtime on public.stays;
create trigger thong_bao_realtime after insert or update or delete on public.stays
for each row execute function private.thong_bao_du_lieu_thay_doi();

drop trigger if exists thong_bao_realtime on public.room_bookings;
create trigger thong_bao_realtime after insert or update or delete on public.room_bookings
for each row execute function private.thong_bao_du_lieu_thay_doi();

drop trigger if exists thong_bao_realtime on public.employees;
create trigger thong_bao_realtime after insert or update or delete on public.employees
for each row execute function private.thong_bao_du_lieu_thay_doi();

drop trigger if exists thong_bao_realtime on public.profiles;
create trigger thong_bao_realtime after insert or update or delete on public.profiles
for each row execute function private.thong_bao_du_lieu_thay_doi();

commit;
