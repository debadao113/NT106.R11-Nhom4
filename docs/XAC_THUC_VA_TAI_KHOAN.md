# Xác thực và quản lý tài khoản

## Nền tảng database — migration 005

Chạy `005_xac_thuc_va_tai_khoan.sql` sau 004. Migration chưa tự triển khai khi build app.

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
   Nội dung sẵn để dán: [xác nhận đăng ký](../supabase/templates/xac-nhan-dang-ky.html)
   và [khôi phục mật khẩu](../supabase/templates/khoi-phuc-mat-khau.html).
   Tiêu đề lần lượt là `HotelDesk - Mã xác nhận tài khoản` và
   `HotelDesk - Mã khôi phục mật khẩu`. File trong Git không tự thay template trên cloud.
4. Thử bằng email thật. Email kỹ thuật `.invalid` không nhận thư.
5. Nếu bật Secure password change yêu cầu xác thực bổ sung, kiểm tra lại
   luồng đổi mật khẩu trên project thật trước khi phát hành.

Không tự thay đổi cấu hình cloud khi chạy kiểm thử offline.

SMTP mặc định của Supabase chỉ gửi tới email thành viên tổ chức, với hạn mức
thấp (tại 03/12/2026: 2 email/giờ). Muốn khách dùng email bất kỳ, cần cấu hình
SMTP riêng trong Authentication. Chủ project tự nhập mật khẩu/API key SMTP
trên dashboard; không lưu vào Git hoặc App.config. Xem
[SMTP của Supabase](https://supabase.com/docs/guides/auth/auth-smtp) và
[biến template OTP](https://supabase.com/docs/guides/auth/auth-email-templates).

## Quản trị tài khoản và hồ sơ

- `AccountService.TaoTaiKhoanAsync`: endpoint `functions/v1/tao-tai-khoan`,
  chỉ admin hoạt động tạo admin/lễ tân. Body thêm `Quyen` là `admin` hoặc
  `receptionist`. Endpoint mới tránh trường hợp hàm cũ bỏ qua quyền và tạo nhầm admin.
- Hàm `create-admin` cũ vẫn tương thích với client cũ, mặc định tạo admin.
- `DatTrangThaiTaiKhoanAsync`: gọi RPC migration 005. Không xóa Auth user.
- `CapNhatHoSoCaNhanAsync`: sửa tên của chính mình và cập nhật tên trong phiên.
- Triển khai lại `create-admin` và triển khai `tao-tai-khoan` từ source hiện tại
  khi đưa tính năng lên cloud. Không đặt service_role key vào cấu hình WinForms.

## Sử dụng trên app

- Màn hình đăng nhập có **Đăng ký tài khoản**, **Xác nhận email**, **Quên mật khẩu**
  và ô **Ghi nhớ đăng nhập**.
- Đăng ký xong chuyển sang OTP. Nếu project xác nhận tự động, app thông báo có thể
  đăng nhập ngay thay vì yêu cầu mã không tồn tại.
- Vào **Hồ sơ cá nhân** để sửa tên hoặc đổi mật khẩu. Đổi xong cần đăng nhập lại.
- Admin mở mục tài khoản để tạo admin/lễ tân, tìm kiếm, khóa và mở khóa.
- Khách được xác thực nhưng chưa mở Dashboard nội bộ; giao diện khách riêng đang phát triển.

## Ghi nhớ phiên trên Windows

Chỉ lưu refresh token và địa chỉ project, mã hóa bằng DPAPI `CurrentUser`, tại
`%LOCALAPPDATA%/HotelDesk/phien-dang-nhap.dat`. Không lưu mật khẩu/access token.
Khi mở app phải xác minh với Supabase và đọc lại hồ sơ hoạt động. File hỏng hoặc
token bị thu hồi không cho mở Dashboard. Đăng xuất xóa phiên đã lưu.
Lỗi mạng khi khôi phục giữ file mã hóa để thử lại; vẫn có thể đăng nhập thủ công.

## Kiểm tra thủ công sau triển khai

1. Email thật: đăng ký, thử OTP sai/hết hạn rồi mã đúng; chỉ tạo profile customer.
2. Quên mật khẩu: email → OTP khôi phục → mật khẩu mới → đăng nhập lại.
3. Đổi mật khẩu: mật khẩu hiện tại sai bị từ chối; thành công quay về đăng nhập.
4. Ghi nhớ: đóng/mở app, thử mất mạng, đăng xuất rồi mở lại.
5. Admin tạo lễ tân, khóa/mở bằng admin khác; không tự khóa hoặc khóa admin cuối cùng.
6. Lễ tân/khách không gọi được API quản trị; tài khoản khóa không đọc được dữ liệu.

Mã kiểm thử đã được gỡ theo yêu cầu sau khi chạy offline. Gửi thư thật và các API
mới vẫn cần kiểm tra trên cloud sau triển khai. Google và xóa tài khoản vĩnh viễn
chưa có trong bản này; khóa tài khoản không phải xóa.
