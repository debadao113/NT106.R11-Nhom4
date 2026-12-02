# Xác thực và quản lý tài khoản

## Nền tảng database — migration 005

Chạy `005_xac_thuc_va_tai_khoan.sql` sau 004, rồi chạy
`supabase/tests/xac_thuc_va_tai_khoan.sql`. Migration chưa tự triển khai khi build app.

- `khoi_tao_ho_so_khach_hang`: chỉ người có email đã xác nhận tạo được hồ sơ
  của chính mình, luôn là `customer`. Không tin `role` trong metadata, không đổi
  quyền/trạng thái/tên của hồ sơ đã tồn tại. Không tự cấp quyền cho toàn bộ Auth user cũ.
- `quan_tri_dat_trang_thai_tai_khoan`: admin khóa/mở tài khoản, không tự khóa,
  không khóa admin hoạt động cuối cùng. Các yêu cầu quản trị dùng cùng khóa giao dịch.
- Khóa `profiles.is_active` chặn API database; đây không phải xóa Auth user
  hoặc thu hồi ngay mọi token của Supabase Auth.

`HotelSession.LoginAsync` gọi RPC khởi tạo khi chưa tìm thấy hồ sơ hoạt động.
Đăng nhập bằng email kỹ thuật `@staff.hoteldesk.invalid` vẫn hỗ trợ tài khoản
nhân viên cũ, nhưng địa chỉ đó không nhận được thư OTP hoặc khôi phục.

## Dịch vụ đăng ký và mật khẩu

`Services/DichVuXacThuc.cs` gọi trực tiếp Auth API qua HTTPS:

| Phương thức | API Supabase |
| --- | --- |
| `DangKyAsync` | POST `/auth/v1/signup` |
| `GuiLaiMaDangKyAsync` | POST `/auth/v1/resend`, type `signup` |
| `XacNhanDangKyAsync` | POST `/auth/v1/verify`, type `signup`, sau đó khởi tạo profile qua RPC |
| `GuiMaKhoiPhucAsync` | POST `/auth/v1/recover` |
| `DatLaiMatKhauAsync` | Xác minh OTP `recovery`, PUT `/auth/v1/user` bằng token vừa xác minh |
| `DoiMatKhauAsync` | Xác thực lại bằng mật khẩu hiện tại, PUT `/auth/v1/user` |

Phiên xác minh/khôi phục không thay thế phiên làm việc của `HotelSession`.
Token tạm được thu hồi trong `finally` theo khả năng; lỗi dọn phiên không được
báo thành đổi mật khẩu thất bại. Không tự retry thao tác gửi thư/đổi mật khẩu.
Mật khẩu không được trim hoặc lưu ra file; OTP cho phép dán, dài 6–10 chữ số.

### Cấu hình email bắt buộc trước thử nghiệm thật

1. Bật Email provider và Confirm email trong Supabase Auth.
2. Cấu hình SMTP và hạn mức gửi theo nhà cung cấp email của nhóm.
3. Trong template **Confirm signup** và **Reset password**, hiển thị mã
   `{{ .Token }}` để người dùng nhập trên desktop; không chỉ gửi link.
4. Thử bằng email thật. Email kỹ thuật `.invalid` không nhận thư.
5. Nếu bật Secure password change yêu cầu xác thực bổ sung, kiểm tra lại
   luồng đổi mật khẩu trên project thật trước khi phát hành.

Không tự thay đổi cấu hình cloud khi chạy kiểm thử offline.

## Quản trị tài khoản và hồ sơ

- `AccountService.TaoTaiKhoanAsync`: endpoint `functions/v1/tao-tai-khoan`,
  chỉ admin hoạt động tạo admin/lễ tân. Body thêm `Quyen` là `admin` hoặc
  `receptionist`. Endpoint mới tránh trường hợp hàm cũ bỏ qua quyền và tạo nhầm admin.
- Hàm `create-admin` cũ vẫn tương thích với client cũ, mặc định tạo admin.
- `DatTrangThaiTaiKhoanAsync`: gọi RPC migration 005. Không xóa Auth user.
- `CapNhatHoSoCaNhanAsync`: sửa tên của chính mình và cập nhật tên trong phiên.
- Triển khai lại `create-admin` và triển khai `tao-tai-khoan` từ source hiện tại
  khi đưa tính năng lên cloud. Không đặt service_role key vào cấu hình WinForms.
- Kiểm thử Edge Function offline: `node tests/KiemThuTaoTaiKhoan.mjs` (Node 24+).

## Kiểm thử thực hiện

- `scripts/Test-Supabase.ps1`: HTTP mô phỏng, không gửi thư hoặc gọi cloud.
- `node tests/KiemThuPhanQuyen.mjs`: PostgreSQL trong bộ nhớ, gồm migration
  chạy lại và bốn bộ kiểm thử SQL. Cần PGlite theo hướng dẫn phân quyền.
- Kết quả tại máy không thay thế kiểm tra SMTP, template email và Auth trên cloud.
