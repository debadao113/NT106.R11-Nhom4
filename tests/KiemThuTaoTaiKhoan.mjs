// Chạy bằng Node.js 24+. Chỉ dùng fetch giả lập, không gọi mạng hoặc Auth thật.
import assert from 'node:assert/strict';
import { createHandler } from '../supabase/functions/create-admin/handler.ts';

const maYeuCau = 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb';
const maAdmin = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa';
const maMoi = 'cccccccc-cccc-4ccc-8ccc-cccccccccccc';
const khoaBiMat = 'chi-dung-trong-kiem-thu';
const matKhau = 'mat-khau-gia-lap';
const duLieu = { UsernameOrEmail: 'Long', DisplayName: 'Lễ tân Long', Password: matKhau, RequestId: maYeuCau };
const phanHoi = (duLieu, trangThai = 200) => new Response(JSON.stringify(duLieu), {
  status: trangThai, headers: { 'Content-Type': 'application/json' },
});

function moiTruong(tuyChon = {}) {
  const yeuCau = [];
  let hoSoDaGhi;
  const fetchGiaLap = async (url, options) => {
    const duongDan = new URL(url).pathname + new URL(url).search;
    const noiDung = options.body ? JSON.parse(options.body) : null;
    yeuCau.push({ duongDan, phuongThuc: options.method, noiDung });
    assert.equal(options.headers.apikey, khoaBiMat);
    if (duongDan === '/auth/v1/user') {
      assert.equal(options.headers.Authorization, 'Bearer token-admin-gia');
      return tuyChon.hetHan ? phanHoi({ message: 'Token expired' }, 401) : phanHoi({ id: maAdmin });
    }
    assert.equal(options.headers.Authorization, 'Bearer ' + khoaBiMat);
    if (duongDan.startsWith('/rest/v1/profiles?user_id=eq.' + maAdmin)) {
      return phanHoi([{ user_id: maAdmin, role: tuyChon.quyenNguoiGoi ?? 'admin', is_active: tuyChon.hoatDong ?? true }]);
    }
    if (duongDan.startsWith('/rest/v1/profiles?creation_request_id=eq.')) {
      return phanHoi(tuyChon.hoSoTruoc ? [tuyChon.hoSoTruoc] : []);
    }
    if (duongDan === '/auth/v1/admin/users' && options.method === 'POST') {
      assert.equal(noiDung.password, matKhau);
      assert.equal(noiDung.email_confirm, true);
      assert.deepEqual(noiDung.user_metadata, { display_name: duLieu.DisplayName });
      return phanHoi({ id: maMoi }, 201);
    }
    if (duongDan === '/rest/v1/profiles' && options.method === 'POST') {
      hoSoDaGhi = noiDung;
      return tuyChon.loiGhi ? phanHoi({ message: 'Profile write failed' }, 500) : phanHoi([noiDung], 201);
    }
    if (duongDan.startsWith('/rest/v1/profiles?user_id=eq.' + maMoi)) {
      return phanHoi(tuyChon.daGhiNhungMatPhanHoi ? [hoSoDaGhi] : []);
    }
    if (duongDan === '/auth/v1/admin/users/' + maMoi && options.method === 'DELETE') {
      return phanHoi({}, tuyChon.loiHoanTac ? 500 : 200);
    }
    throw new Error('Yêu cầu ngoài dự kiến: ' + options.method + ' ' + duongDan);
  };
  const xuLy = createHandler({ projectUrl: 'https://kiem-thu.supabase.co', serviceKey: khoaBiMat, fetchImpl: fetchGiaLap });
  return {
    yeuCau,
    async goi(body = duLieu, headers = { Authorization: 'Bearer token-admin-gia' }) {
      const result = await xuLy(new Request('https://kiem-thu.supabase.co/functions/v1/tao-tai-khoan', {
        method: 'POST', headers: { 'Content-Type': 'application/json', ...headers }, body: JSON.stringify(body),
      }));
      const json = await result.json();
      assert(!JSON.stringify(json).includes(khoaBiMat), 'Không trả secret key về client.');
      assert(!JSON.stringify(json).includes(matKhau), 'Không trả mật khẩu về client.');
      return { status: result.status, json };
    },
  };
}

const hoSo = (role, extra = {}) => ({ user_id: maMoi, email: 'long@staff.hoteldesk.invalid',
  display_name: duLieu.DisplayName, role, is_active: true, creation_request_id: maYeuCau, ...extra });

{
  const mt = moiTruong({ quyenNguoiGoi: 'receptionist' });
  assert.equal((await mt.goi({ ...duLieu, Quyen: 'admin' })).status, 403);
  assert.equal(mt.yeuCau.length, 2, 'Lễ tân phải bị chặn trước khi tạo Auth user.');
}
{
  const mt = moiTruong({ hetHan: true });
  assert.equal((await mt.goi()).status, 401);
  assert.equal(mt.yeuCau.length, 1, 'Token hết hạn không được đọc profile bằng service key.');
}
{
  const mt = moiTruong({ hoatDong: false });
  assert.equal((await mt.goi()).status, 403);
}
for (const Quyen of ['customer', 'super_admin', '', null]) {
  const mt = moiTruong();
  assert.equal((await mt.goi({ ...duLieu, Quyen })).status, 400);
  assert.equal(mt.yeuCau.length, 2, 'Quyền không hợp lệ không được tạo tài khoản.');
}
{
  const mt = moiTruong();
  const result = await mt.goi({ ...duLieu, Quyen: 'receptionist' });
  assert.equal(result.status, 201);
  assert.equal(result.json.Role, 'receptionist');
  assert.equal(result.json.IsActive, true);
  assert.equal(mt.yeuCau.find(x => x.duongDan === '/rest/v1/profiles').noiDung.role, 'receptionist');
}
{
  const mt = moiTruong();
  const result = await mt.goi();
  assert.equal(result.status, 201);
  assert.equal(result.json.Role, 'admin', 'Body cũ không có Quyen phải giữ tương thích.');
}
{
  const mt = moiTruong({ hoSoTruoc: hoSo('admin') });
  assert.equal((await mt.goi({ ...duLieu, Quyen: 'receptionist' })).status, 409);
  assert(!mt.yeuCau.some(x => x.duongDan === '/auth/v1/admin/users'));
}
{
  const mt = moiTruong({ hoSoTruoc: hoSo('receptionist') });
  const result = await mt.goi({ ...duLieu, Quyen: 'receptionist' });
  assert.equal(result.status, 200);
  assert.equal(result.json.Role, 'receptionist');
  assert.equal(mt.yeuCau.length, 3, 'Gửi lại yêu cầu cùng mã không tạo Auth user thứ hai.');
}
{
  const mt = moiTruong({ loiGhi: true, daGhiNhungMatPhanHoi: true });
  const result = await mt.goi({ ...duLieu, Quyen: 'receptionist' });
  assert.equal(result.status, 200);
  assert.equal(result.json.Role, 'receptionist');
  assert(!mt.yeuCau.some(x => x.phuongThuc === 'DELETE'), 'Hồ sơ đã ghi đúng không được hoàn tác.');
}
{
  const mt = moiTruong({ loiGhi: true });
  const result = await mt.goi({ ...duLieu, Quyen: 'receptionist' });
  assert.equal(result.status, 503);
  assert.match(result.json.message, /đã hoàn tác/);
  assert.equal(mt.yeuCau.filter(x => x.phuongThuc === 'DELETE').length, 1);
  assert.equal(mt.yeuCau.find(x => x.phuongThuc === 'DELETE').duongDan, '/auth/v1/admin/users/' + maMoi);
}
{
  const mt = moiTruong({ loiGhi: true, loiHoanTac: true });
  const result = await mt.goi();
  assert.equal(result.status, 503);
  assert.match(result.json.message, /kiểm tra Supabase Auth/i);
}
console.log('PASS: tạo admin/lễ tân, xác minh quyền, chống trùng yêu cầu và hoàn tác lỗi ghi profile.');
