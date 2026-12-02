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

## Kiểm thử

- `scripts/Test-Supabase.ps1`: HTTP mô phỏng, không gửi thư hoặc gọi cloud.
- `node tests/KiemThuPhanQuyen.mjs`: PostgreSQL trong bộ nhớ, gồm migration
  chạy lại và bốn bộ kiểm thử SQL. Cần PGlite theo hướng dẫn phân quyền.
- Kết quả tại máy không thay thế kiểm tra SMTP, template email và Auth trên cloud.
