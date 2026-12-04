# Database và phân quyền Admin – Lễ tân – Khách hàng

## Phạm vi bước 1

Migration mới: `supabase/migrations/004_phan_quyen_khach_hang.sql`.
Chạy sau `001_hotel.sql` và `003_admin_accounts.sql`. Không sửa lại migration cũ.
Không xóa phòng, lưu trú, nhân viên hay thay đổi mật khẩu/tài khoản đã có.

Bước này bổ sung `customer`, thu hẹp quyền thêm phòng về admin, kiểm tra
tài khoản hoạt động và cung cấp hai RPC làm nền cho giao diện khách.
Chưa triển khai đăng ký/OTP, booking, thanh toán, dịch vụ hay Realtime.

## Trạng thái triển khai ngày 02/12/2026

Migration 004 đã được chủ project chạy trên Supabase chung. Kết quả SQL Editor
do chủ project cung cấp xác nhận cả ba bộ kiểm thử đều PASS:
`phan_quyen_ba_vai_tro.sql`, `permissions_and_stays.sql` và `admin_accounts.sql`.
Thành viên dùng project nhóm chỉ cần lấy code mới; không chạy lại 001/003.
Project Supabase mới vẫn phải chạy đủ migration theo đúng thứ tự bên dưới.

## Quyền thực tế sau migration 004

| Thao tác đã có API | Admin | Lễ tân | Khách hàng |
| --- | --- | --- | --- |
| Xem danh sách phòng và tình trạng nội bộ | Có | Có | Không |
| Thêm phòng | Có | Không | Không |
| Xem khách lưu trú, nhận/trả phòng | Có | Có | Không |
| Đọc/thêm/xóa hồ sơ nhân viên | Có | Không | Không |
| Liệt kê tài khoản, tạo admin qua Edge Function hiện có | Có | Không | Không |
| Xem danh mục giá phòng qua RPC riêng | Có | Có | Có |
| Đọc hồ sơ của chính mình | Có | Có | Có |
| Sửa tên hiển thị của chính mình qua RPC | Có | Có | Có |
| Tự sửa role, email, user_id, is_active trực tiếp | Không | Không | Không |

Không có profile hoặc `is_active=false`: không được dùng các API nêu trên.
Người chưa đăng nhập không được gọi hai RPC mới.
Admin của ứng dụng không phải quyền quản trị Supabase Dashboard.

Migration 006 bổ sung quyền sửa và xóa phòng cho admin. Admin và lễ tân có thể
cập nhật trạng thái dọn khi phòng không có khách qua `hotel_set_room_cleaning`.
Trả phòng đặt trạng thái **Cần dọn**, còn phòng có lịch sử lưu trú được bảo vệ
khỏi thao tác xóa bởi khóa ngoại.

## Tổ chức dữ liệu

- `auth.users`: danh tính, mật khẩu và phiên do Supabase Auth quản lý.
- `profiles`: hồ sơ ứng dụng, `role` và `is_active`; `user_id` liên kết Auth.
- `rooms`: danh mục phòng và giá hiện tại.
- `stays`: kỳ lưu trú, thông tin khách và giá chụp lúc nhận phòng.
- `employees`: hồ sơ nhân sự, tách khỏi tài khoản đăng nhập.

Giữ nguyên tên bảng/cột và API cũ để app hiện tại tiếp tục hoạt động.
Tên hàm mới ưu tiên tiếng Việt không dấu, chú thích viết bằng tiếng Việt.
Giá trị quyền giữ thống nhất: `admin`, `receptionist`, `customer`.

## API bàn giao cho Long và Đạt

Mọi yêu cầu dưới đây dùng publishable key trong `apikey` và access token
của người đăng nhập trong `Authorization: Bearer ...`. Không đưa secret key
hoặc service_role vào WinForms.

### Danh mục giá phòng

`POST /rest/v1/rpc/khach_hang_xem_danh_muc_phong`, body `{}`.

```json
[{"Id": 1, "Type": "Đôi", "Bed": "Hai giường", "Price": 500000}]
```

Không trả tên khách, lịch lưu trú, số phòng hoặc `IsOccupied`.
Đây là danh mục giá, chưa phải kiểm tra phòng trống theo ngày đến/ngày đi.
Long chưa được dùng kết quả này làm bằng chứng có thể đặt phòng.

### Sửa tên hiển thị của chính mình

`POST /rest/v1/rpc/cap_nhat_ho_so_ca_nhan`:

```json
{"p_ten_hien_thi": "Nguyễn Văn A"}
```

Trả về `UserId`, `Email`, `DisplayName`, `Role`, `IsActive` theo cấu trúc
`StaffAccount` đang có. Tên được bỏ khoảng trắng hai đầu, dài 1–100 ký tự.
Không nhận mã tài khoản đích: người dùng chỉ sửa được chính mình.
`42501`: thiếu quyền/tài khoản bị khóa; `22023`: tên không hợp lệ.
Mã SQLSTATE có thể được đọc từ trường `code` trong phản hồi lỗi REST.

### Nhận diện quyền trong C#

- `StaffAccount.IsAdmin`: admin.
- `StaffAccount.LaNhanVien`: admin hoặc lễ tân.
- `StaffAccount.LaKhachHang`: khách hàng.

Sau khi đăng nhập hoặc khôi phục phiên, admin và lễ tân mở Dashboard nội bộ.
Khách hàng mở màn hình riêng để xem danh mục giá phòng và hồ sơ cá nhân.

## Triển khai và kiểm tra

Project mới chạy 001 → 003 → 004 → 005 → 006. Project nhóm chỉ chạy các migration
còn thiếu theo thứ tự. Migration 006 dùng cho tính năng quản lý phòng.

Kiểm tra thủ công bằng ba vai trò: admin thêm phòng; lễ tân xem/nhận/trả phòng;
khách chỉ đọc danh mục và hồ sơ mình. Tài khoản khóa phải bị chặn; mọi client
không được tự sửa role/is_active. Xem checklist xác thực trong
[XAC_THUC_VA_TAI_KHOAN.md](XAC_THUC_VA_TAI_KHOAN.md).

Các bộ kiểm thử SQL/HTTP đã được chạy trước khi gỡ file kiểm thử theo yêu cầu.
Tên file ở phần lịch sử triển khai mô tả kết quả tại thời điểm đó, không phải
lệnh chạy trong bản hiện tại.

Tài liệu tham khảo:
- [Supabase RLS](https://supabase.com/docs/guides/database/postgres/row-level-security)
- [Database functions](https://supabase.com/docs/guides/database/functions)
