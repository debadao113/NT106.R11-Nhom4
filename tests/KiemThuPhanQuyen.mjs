// Chạy bằng Node.js với PGlite đã cài riêng trong thư mục tạm.
// Không đọc cấu hình/key và không kết nối database thật.
import {createRequire} from 'node:module';
import {tmpdir} from 'node:os';
import path from 'node:path';
import fs from 'node:fs/promises';
import {fileURLToPath} from 'node:url';

const napThuVien=createRequire(path.join(tmpdir(),'nt106-kiem-thu-phan-quyen','package.json'));
const {PGlite}=napThuVien('@electric-sql/pglite');
const thuMucGoc=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
const csdl=new PGlite();
try {
    // Mô phỏng phần Auth tối thiểu; RLS, GRANT và SECURITY DEFINER do
    // PostgreSQL của PGlite thực thi, không mô phỏng kết quả phân quyền.
    await csdl.exec(`
        create role anon nologin;
        create role authenticated nologin;
        create role service_role nologin bypassrls;
        create schema auth;
        create table auth.users(id uuid primary key, email text,
            email_confirmed_at timestamptz, raw_user_meta_data jsonb default '{}');
        create function auth.uid() returns uuid language sql stable as $$
            select nullif(current_setting('request.jwt.claim.sub', true), '')::uuid;
        $$;
        grant usage on schema public, auth to anon, authenticated, service_role;
        grant execute on function auth.uid() to anon, authenticated, service_role;
    `);
    for (const ten of ['001_hotel.sql','003_admin_accounts.sql','004_phan_quyen_khach_hang.sql','004_phan_quyen_khach_hang.sql',
        '005_xac_thuc_va_tai_khoan.sql','005_xac_thuc_va_tai_khoan.sql']) {
        await csdl.exec(await fs.readFile(path.join(thuMucGoc,'supabase/migrations',ten),'utf8'));
        console.log('PASS migration: '+ten);
    }
    for (const ten of ['permissions_and_stays.sql','admin_accounts.sql','phan_quyen_ba_vai_tro.sql','xac_thuc_va_tai_khoan.sql']) {
        const ketQua=await csdl.exec(await fs.readFile(path.join(thuMucGoc,'supabase/tests',ten),'utf8'));
        console.log(ten+': '+JSON.stringify(ketQua.at(-1).rows));
    }
    const dem=await csdl.query('select (select count(*) from auth.users)::int as tai_khoan, (select count(*) from public.rooms)::int as phong');
    if (dem.rows[0].tai_khoan!==0||dem.rows[0].phong!==0) throw new Error('Dữ liệu kiểm thử chưa được rollback.');
    console.log('PASS: rollback dữ liệu thử. Chưa kiểm tra Auth/REST của Supabase cloud.');
} finally {
    await csdl.close();
}
