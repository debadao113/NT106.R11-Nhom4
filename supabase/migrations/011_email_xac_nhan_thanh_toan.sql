-- Chạy sau 010. Email là công việc riêng, không thay đổi kết quả thanh toán.
begin;

create or replace function private.email_thanh_toan_hop_le(p_email text) returns boolean
language sql immutable strict set search_path = '' as $ham$
    select length(p_email) between 3 and 254
        and octet_length(p_email) = length(p_email)
        and length(split_part(p_email, '@', 1)) <= 64
        and length(split_part(p_email, '@', 2)) <= 253
        and not exists(select 1 from unnest(string_to_array(split_part(p_email, '@', 2), '.')) as nhan
            where length(nhan) > 63)
        and p_email = lower(btrim(p_email))
        and p_email ~ $mau$^[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+([.][A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*@[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?([.][A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?)+$$mau$;
$ham$;

alter table public.yeu_cau_thanh_toan
    add column if not exists email_nhan_xac_nhan text not null default '';
alter table public.yeu_cau_thanh_toan drop constraint if exists email_nhan_thanh_toan_hop_le;
alter table public.yeu_cau_thanh_toan add constraint email_nhan_thanh_toan_hop_le
    check (email_nhan_xac_nhan = '' or private.email_thanh_toan_hop_le(email_nhan_xac_nhan));

create table if not exists public.email_xac_nhan_thanh_toan (
    id uuid primary key default gen_random_uuid(),
    yeu_cau_id uuid not null unique references public.yeu_cau_thanh_toan(id),
    email_nhan text not null check (private.email_thanh_toan_hop_le(email_nhan)),
    du_lieu jsonb not null check (jsonb_typeof(du_lieu) = 'object'),
    trang_thai text not null default 'cho_gui'
        check (trang_thai in ('cho_gui', 'dang_gui', 'da_gui', 'loi', 'can_kiem_tra')),
    so_lan_thu integer not null default 0 check (so_lan_thu between 0 and 5),
    lan_thu_tiep_luc timestamptz not null default clock_timestamp(),
    ma_lan_gui uuid,
    bat_dau_luc timestamptz,
    gui_luc timestamptz,
    ma_thu text not null default '' check (length(ma_thu) <= 255 and ma_thu !~ '[[:cntrl:]]'),
    tao_luc timestamptz not null default clock_timestamp(),
    cap_nhat_luc timestamptz not null default clock_timestamp(),
    check ((trang_thai = 'dang_gui') = (ma_lan_gui is not null)),
    check ((trang_thai = 'da_gui') = (gui_luc is not null))
);
create index if not exists email_thanh_toan_den_luot on public.email_xac_nhan_thanh_toan(lan_thu_tiep_luc, tao_luc)
    where trang_thai in ('cho_gui', 'loi');

-- Địa chỉ nhận và nội dung thư không được công khai qua bảng hoặc Broadcast.
alter table public.email_xac_nhan_thanh_toan enable row level security;
revoke all on public.email_xac_nhan_thanh_toan from public, anon, authenticated;

create or replace function private.email_thanh_toan_json(p_yeu_cau public.yeu_cau_thanh_toan) returns jsonb
language plpgsql stable set search_path = '' as $$
declare
    thu public.email_xac_nhan_thanh_toan;
    trang_thai text;
    thong_bao text;
begin
    select * into thu from public.email_xac_nhan_thanh_toan where yeu_cau_id = p_yeu_cau.id;
    trang_thai := coalesce(thu.trang_thai, case
        when p_yeu_cau.email_nhan_xac_nhan = '' then 'chua_co_email'
        when p_yeu_cau.trang_thai = 'cho_thanh_toan' then 'cho_thanh_toan'
        else 'chua_du_dieu_kien' end);
    thong_bao := case trang_thai
        when 'chua_co_email' then 'Chưa lưu email nhận xác nhận.'
        when 'cho_thanh_toan' then 'Email đã lưu. Thư chỉ được xếp hàng sau khi xác nhận tiền thật.'
        when 'chua_du_dieu_kien' then 'Chưa có giao dịch tiền thật hợp lệ để gửi email.'
        when 'cho_gui' then 'Email đang chờ gửi.'
        when 'dang_gui' then 'Đang gửi email xác nhận.'
        when 'da_gui' then 'Máy chủ email đã tiếp nhận thư. Khách có thể kiểm tra cả thư rác.'
        when 'loi' then case when thu.so_lan_thu < 5
            then 'Chưa gửi được email. Hệ thống sẽ thử lại; có thể chọn Gửi lại.'
            else 'Đã hết 5 lần thử. Liên hệ quản trị viên kiểm tra cấu hình gửi thư.' end
        when 'can_kiem_tra' then 'Kết quả gửi chưa rõ. Kiểm tra hộp thư của khách trước khi gửi lại.' end;
    return jsonb_build_object('YeuCauId', p_yeu_cau.id, 'EmailNhan', p_yeu_cau.email_nhan_xac_nhan,
        'TrangThai', trang_thai, 'SoLanThu', coalesce(thu.so_lan_thu, 0), 'GuiLuc', thu.gui_luc,
        'ThongBao', thong_bao, 'CoTheGuiLai',
        trang_thai in ('cho_gui', 'loi', 'can_kiem_tra') and coalesce(thu.so_lan_thu, 0) < 5);
end;
$$;

create or replace function private.xep_email_xac_nhan_thanh_toan(p_yeu_cau_id uuid) returns void
language plpgsql security definer set search_path = '' as $$
declare
    yeu_cau public.yeu_cau_thanh_toan;
    ma_dat_phong text;
begin
    -- Cùng thứ tự khóa với thao tác lưu email: yêu cầu trước, hàng đợi sau.
    select * into yeu_cau from public.yeu_cau_thanh_toan where id = p_yeu_cau_id for update;
    if not found or yeu_cau.email_nhan_xac_nhan = '' or yeu_cau.trang_thai <> 'da_thanh_toan' then return; end if;
    if not exists(select 1 from public.giao_dich_thanh_toan
        where yeu_cau_id = yeu_cau.id and che_do = 'thuc_te' and ket_qua = 'da_xac_nhan'
            and chieu_giao_dich = 'in' and giao_dich_goc_id is null
            and ma_giao_dich = yeu_cau.ma_giao_dich and so_tien = yeu_cau.so_tien
            and thoi_gian_giao_dich = yeu_cau.thanh_toan_luc) then return; end if;
    select code into ma_dat_phong from public.room_bookings where stay_id = yeu_cau.ma_luu_tru;
    -- Chụp dữ liệu đã chốt; không gửi lại QR, tài khoản ngân hàng hoặc thông tin giấy tờ của khách.
    insert into public.email_xac_nhan_thanh_toan(yeu_cau_id, email_nhan, du_lieu)
    values (yeu_cau.id, yeu_cau.email_nhan_xac_nhan, jsonb_build_object(
        'MaThanhToan', yeu_cau.ma_thanh_toan, 'MaDatPhong', ma_dat_phong,
        'SoPhong', yeu_cau.so_phong, 'NgayNhan', yeu_cau.ngay_nhan, 'NgayTra', yeu_cau.ngay_tra,
        'SoDem', yeu_cau.so_dem, 'DonGia', yeu_cau.don_gia, 'SoTien', yeu_cau.so_tien,
        'ThanhToanLuc', yeu_cau.thanh_toan_luc, 'MaGiaoDich', yeu_cau.ma_giao_dich))
    on conflict (yeu_cau_id) do nothing;
end;
$$;

create or replace function private.xep_email_khi_nhan_tien() returns trigger
language plpgsql security definer set search_path = '' as $$
begin
    if new.che_do = 'thuc_te' and new.ket_qua = 'da_xac_nhan' and new.yeu_cau_id is not null then
        perform private.xep_email_xac_nhan_thanh_toan(new.yeu_cau_id);
    end if;
    return null;
end;
$$;
drop trigger if exists xep_email_sau_xac_nhan_tien on public.giao_dich_thanh_toan;
create trigger xep_email_sau_xac_nhan_tien after insert or update of ket_qua, yeu_cau_id
on public.giao_dich_thanh_toan for each row execute function private.xep_email_khi_nhan_tien();

create or replace function public.doc_email_thanh_toan(p_yeu_cau_id uuid) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare yeu_cau public.yeu_cau_thanh_toan;
begin
    if not private.is_staff() then raise exception 'Chỉ admin hoặc lễ tân được xem email thanh toán.' using errcode = '42501'; end if;
    select * into yeu_cau from public.yeu_cau_thanh_toan where id = p_yeu_cau_id;
    if not found then raise exception 'Không tìm thấy yêu cầu thanh toán.' using errcode = 'PT404'; end if;
    return private.email_thanh_toan_json(yeu_cau);
end;
$$;

create or replace function public.luu_email_thanh_toan(p_yeu_cau_id uuid, p_email text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
    yeu_cau public.yeu_cau_thanh_toan;
    email text := lower(btrim(coalesce(p_email, '')));
    email_da_chot text;
begin
    if not private.is_staff() then raise exception 'Chỉ admin hoặc lễ tân được lưu email thanh toán.' using errcode = '42501'; end if;
    if email <> '' and not private.email_thanh_toan_hop_le(email) then
        raise exception 'Email nhận xác nhận không hợp lệ; chỉ hỗ trợ địa chỉ ASCII, tối đa 254 ký tự.' using errcode = '22023';
    end if;
    select * into yeu_cau from public.yeu_cau_thanh_toan where id = p_yeu_cau_id for update;
    if not found then raise exception 'Không tìm thấy yêu cầu thanh toán.' using errcode = 'PT404'; end if;
    select email_nhan into email_da_chot from public.email_xac_nhan_thanh_toan where yeu_cau_id = yeu_cau.id for update;
    if found and email_da_chot <> email then
        raise exception 'Email đã được chốt cho thư xác nhận, không thể đổi người nhận.' using errcode = '22023';
    end if;
    if yeu_cau.trang_thai in ('het_han', 'da_huy') and yeu_cau.email_nhan_xac_nhan <> email then
        raise exception 'Không đổi email của yêu cầu đã hết hạn hoặc đã hủy.' using errcode = '22023';
    end if;
    update public.yeu_cau_thanh_toan set email_nhan_xac_nhan = email where id = yeu_cau.id
        returning * into yeu_cau;
    -- Hỗ trợ nhập email sau khi đã nhận tiền; không tự gửi cho email tài khoản lễ tân.
    perform private.xep_email_xac_nhan_thanh_toan(yeu_cau.id);
    return private.email_thanh_toan_json(yeu_cau);
end;
$$;

create or replace function public.yeu_cau_gui_lai_email_thanh_toan(
    p_yeu_cau_id uuid, p_xac_nhan_gui_lai boolean default false) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
    yeu_cau public.yeu_cau_thanh_toan;
    thu public.email_xac_nhan_thanh_toan;
begin
    if not private.is_staff() then raise exception 'Chỉ admin hoặc lễ tân được gửi lại email thanh toán.' using errcode = '42501'; end if;
    select * into yeu_cau from public.yeu_cau_thanh_toan where id = p_yeu_cau_id for update;
    if not found then raise exception 'Không tìm thấy yêu cầu thanh toán.' using errcode = 'PT404'; end if;
    select * into thu from public.email_xac_nhan_thanh_toan where yeu_cau_id = yeu_cau.id for update;
    if not found then raise exception 'Chưa có email đủ điều kiện gửi.' using errcode = '22023'; end if;
    if thu.trang_thai = 'da_gui' then return private.email_thanh_toan_json(yeu_cau); end if;
    if thu.trang_thai = 'dang_gui' then raise exception 'Email đang được gửi. Vui lòng chờ kết quả.' using errcode = '22023'; end if;
    if thu.so_lan_thu >= 5 then raise exception 'Đã hết 5 lần thử gửi email. Liên hệ quản trị viên kiểm tra.' using errcode = '22023'; end if;
    if thu.trang_thai = 'can_kiem_tra' and not coalesce(p_xac_nhan_gui_lai, false) then
        raise exception 'Kiểm tra hộp thư trước; gửi lại khi kết quả chưa rõ có thể tạo thư trùng.' using errcode = '22023';
    end if;
    update public.email_xac_nhan_thanh_toan set trang_thai = 'cho_gui',
        lan_thu_tiep_luc = clock_timestamp(), cap_nhat_luc = clock_timestamp() where id = thu.id;
    return private.email_thanh_toan_json(yeu_cau);
end;
$$;

create or replace function public.nhan_email_can_gui(p_yeu_cau_id uuid default null) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare thu public.email_xac_nhan_thanh_toan;
begin
    if coalesce(auth.role(), '') <> 'service_role' then
        raise exception 'Chỉ dịch vụ gửi email được nhận công việc.' using errcode = '42501';
    end if;
    -- Tiến trình bị ngắt sau SMTP có thể đã gửi thư: không tự gửi lại công việc mất kết quả.
    update public.email_xac_nhan_thanh_toan set trang_thai = 'can_kiem_tra', ma_lan_gui = null,
        cap_nhat_luc = clock_timestamp()
    where id in (select id from public.email_xac_nhan_thanh_toan
        where trang_thai = 'dang_gui' and bat_dau_luc < clock_timestamp() - interval '5 minutes'
            and (p_yeu_cau_id is null or yeu_cau_id = p_yeu_cau_id)
        for update skip locked);
    select * into thu from public.email_xac_nhan_thanh_toan
        where trang_thai in ('cho_gui', 'loi') and so_lan_thu < 5
            and lan_thu_tiep_luc <= clock_timestamp()
            and (p_yeu_cau_id is null or yeu_cau_id = p_yeu_cau_id)
        order by lan_thu_tiep_luc, tao_luc, id limit 1 for update skip locked;
    if not found then return null; end if;
    update public.email_xac_nhan_thanh_toan set trang_thai = 'dang_gui',
        so_lan_thu = so_lan_thu + 1, ma_lan_gui = gen_random_uuid(),
        bat_dau_luc = clock_timestamp(), cap_nhat_luc = clock_timestamp()
        where id = thu.id returning * into thu;
    return jsonb_build_object('Id', thu.id, 'YeuCauId', thu.yeu_cau_id, 'MaLanGui', thu.ma_lan_gui,
        'EmailNhan', thu.email_nhan, 'DuLieu', thu.du_lieu, 'SoLanThu', thu.so_lan_thu);
end;
$$;

create or replace function public.ghi_ket_qua_email_thanh_toan(
    p_id uuid, p_ma_lan_gui uuid, p_ket_qua text, p_ma_thu text default '') returns boolean
language plpgsql security definer set search_path = '' as $$
begin
    if coalesce(auth.role(), '') <> 'service_role' then
        raise exception 'Chỉ dịch vụ gửi email được lưu kết quả.' using errcode = '42501';
    end if;
    if p_ket_qua is null or p_ket_qua not in ('da_gui', 'loi', 'can_kiem_tra')
        or p_ma_thu is null or length(p_ma_thu) > 255 or p_ma_thu ~ '[[:cntrl:]]'
        or (p_ket_qua = 'da_gui' and btrim(p_ma_thu) = '') then
        raise exception 'Kết quả gửi email không hợp lệ.' using errcode = '22023';
    end if;
    update public.email_xac_nhan_thanh_toan set trang_thai = p_ket_qua,
        ma_lan_gui = null, ma_thu = case when p_ket_qua = 'da_gui' then p_ma_thu else '' end,
        gui_luc = case when p_ket_qua = 'da_gui' then clock_timestamp() else null end,
        lan_thu_tiep_luc = case when p_ket_qua = 'loi'
            then clock_timestamp() + make_interval(mins => least(30, power(2, so_lan_thu)::integer))
            else lan_thu_tiep_luc end, cap_nhat_luc = clock_timestamp()
        where id = p_id and trang_thai = 'dang_gui' and ma_lan_gui = p_ma_lan_gui;
    return found;
end;
$$;

drop trigger if exists thong_bao_email_thanh_toan on public.email_xac_nhan_thanh_toan;
create trigger thong_bao_email_thanh_toan after insert or update on public.email_xac_nhan_thanh_toan
for each row execute function private.thong_bao_thanh_toan_thay_doi();

revoke all on function private.email_thanh_toan_hop_le(text),
    private.email_thanh_toan_json(public.yeu_cau_thanh_toan), private.xep_email_xac_nhan_thanh_toan(uuid),
    private.xep_email_khi_nhan_tien() from public, anon, authenticated;
revoke all on function public.doc_email_thanh_toan(uuid), public.luu_email_thanh_toan(uuid, text),
    public.yeu_cau_gui_lai_email_thanh_toan(uuid, boolean) from public, anon, authenticated;
grant execute on function public.doc_email_thanh_toan(uuid), public.luu_email_thanh_toan(uuid, text),
    public.yeu_cau_gui_lai_email_thanh_toan(uuid, boolean) to authenticated;
revoke all on function public.nhan_email_can_gui(uuid),
    public.ghi_ket_qua_email_thanh_toan(uuid, uuid, text, text) from public, anon, authenticated;
grant execute on function public.nhan_email_can_gui(uuid),
    public.ghi_ket_qua_email_thanh_toan(uuid, uuid, text, text) to service_role;

-- Chạy trên cloud khi app đã đóng. Bí mật chỉ nằm trong Vault và Edge Secrets.
create extension if not exists pg_cron with schema pg_catalog;
create extension if not exists pg_net with schema extensions;
create extension if not exists supabase_vault with schema vault;

create or replace function private.goi_worker_email_thanh_toan() returns void
language plpgsql security definer set search_path = '' as $$
declare
    project_url text;
    khoa_worker text;
begin
    if not exists(select 1 from public.email_xac_nhan_thanh_toan
        where (trang_thai in ('cho_gui', 'loi') and so_lan_thu < 5 and lan_thu_tiep_luc <= clock_timestamp())
            or (trang_thai = 'dang_gui' and bat_dau_luc < clock_timestamp() - interval '5 minutes')) then return; end if;
    select decrypted_secret into project_url from vault.decrypted_secrets where name = 'hotel_project_url';
    select decrypted_secret into khoa_worker from vault.decrypted_secrets where name = 'hotel_email_worker_key';
    if project_url is null or project_url !~ '^https://[a-z0-9]{20}[.]supabase[.]co/?$'
        or khoa_worker is null or khoa_worker !~ '^[A-Za-z0-9_-]{32,128}$' then return; end if;
    perform net.http_post(url := rtrim(project_url, '/') || '/functions/v1/gui-email-thanh-toan',
        headers := jsonb_build_object('Content-Type', 'application/json', 'Authorization', 'Apikey ' || khoa_worker),
        body := '{}'::jsonb, timeout_milliseconds := 90000);
end;
$$;
revoke all on function private.goi_worker_email_thanh_toan() from public, anon, authenticated;
select cron.schedule('hotel-email-thanh-toan', '* * * * *', 'select private.goi_worker_email_thanh_toan();');

notify pgrst, 'reload schema';
commit;
