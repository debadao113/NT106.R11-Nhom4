# Quản lý tài khoản trên app

Ứng dụng dùng admin, receptionist và customer. Mọi admin có quyền ngang nhau.

## Sử dụng

1. Đăng nhập bằng admin đang hoạt động và mở mục tài khoản trên sidebar.
2. Nhập tên tài khoản/email, tên hiển thị, mật khẩu và xác nhận.
3. Chọn Admin hoặc Lễ tân, bấm tạo. Tài khoản mới dùng cùng màn hình Login.
4. Chọn tài khoản trong danh sách để khóa/mở. Không tự khóa hoặc khóa admin cuối cùng.

Tên Long ánh xạ về long@staff.hoteldesk.invalid; trên app nhập Long.
Email kỹ thuật không nhận OTP/khôi phục, nên dùng email thật khi cần nhận thư.
Hồ sơ employees không tự tạo tài khoản Auth. Khách/lễ tân không có quyền quản trị.

## Triển khai

- Project mới chạy migration 001 → 003 → 004 → 005; project nhóm đã có 004 chỉ chạy 005.
- Triển khai create-admin và tao-tai-khoan từ source hiện tại, giữ kiểm tra JWT
  theo supabase/config.toml. Không đưa service_role/secret key vào WinForms.
- create-admin tương thích client cũ; tao-tai-khoan hỗ trợ chọn admin/lễ tân.
- Hàm xác minh JWT và profile admin hoạt động. Không tin quyền trong metadata khách.
- Chưa có xóa Auth user vĩnh viễn trên giao diện; hiện hỗ trợ khóa/mở.

Nếu kết quả tạo chưa rõ do mất mạng, tải lại danh sách trước khi thử lại.
App giữ mã yêu cầu khi đầu vào chưa đổi để tránh tạo lặp. Auth và profile không
chung một transaction HTTP; hàm kiểm tra kết quả trước khi hoàn tác user vừa tạo.

Xem [hướng dẫn xác thực và checklist](XAC_THUC_VA_TAI_KHOAN.md).
