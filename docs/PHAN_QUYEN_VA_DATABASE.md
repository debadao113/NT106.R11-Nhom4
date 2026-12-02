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

Các API sửa/xóa phòng, cập nhật nhân viên và quản lý trạng thái tài khoản
sẽ được bổ sung ở bước tiếp theo; bảng này không có nghĩa chúng đã tồn tại.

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

`HotelSession.LoginAsync` nhận được phiên khách. Form đăng nhập hiện tại
chưa có Dashboard khách, nên thông báo đang phát triển và xóa phiên cục bộ
thay vì mở Dashboard nội bộ. Long thay nhánh này bằng giao diện khách khi có.

## Triển khai và kiểm tra

1. Trên project nhóm đã có 001 và 003, chạy **chỉ migration 004** trong SQL Editor.
2. Chạy `supabase/tests/phan_quyen_ba_vai_tro.sql`. Kết quả cuối phải có `PASS`.
3. Chạy lại `permissions_and_stays.sql` và `admin_accounts.sql` để kiểm tra hồi quy.
4. Build app mới. Thử admin thêm phòng; lễ tân chỉ xem và nhận/trả phòng.
5. Thử hai tài khoản khách qua API: không thấy hồ sơ nhau, không gọi được API nội bộ.

Không chạy lại 003 sau 004: constraint cũ chỉ cho admin/lễ tân và không chứa customer.
Project mới chạy theo thứ tự 001 → 003 → 004.
Migration 004 có thể chạy lại; dữ liệu thử của ba script SQL được rollback.
Rollback transaction không hoàn tác số thứ tự identity đã cấp, nên ID có thể có khoảng trống.

Chưa tạo trigger tự cấp profile khi đăng ký ở bước này. Để kiểm tra cloud,
chủ project có thể tạo Auth user thử rồi thêm profile với `role='customer'`;
không cấp quyền admin dựa trên metadata do người dùng tự gửi.

## Kiểm thử tại máy phát triển

```powershell
.\scripts\Test-Supabase.ps1
```

Kiểm thử HTTP mô phỏng và nhận diện vai trò, không gọi cloud.

Muốn chạy SQL bằng PostgreSQL tạm trong bộ nhớ:

```powershell
npm install --prefix "$env:TEMP\nt106-kiem-thu-phan-quyen" --no-audit --no-fund @electric-sql/pglite
node tests\KiemThuPhanQuyen.mjs
```

Script tạo schema Auth tối thiểu và chạy RLS/GRANT/SQL trên PostgreSQL của PGlite,
gồm kiểm tra migration chạy lại và toàn bộ ba script SQL. Không sử dụng key,
không kết nối Supabase thật. Kiểm thử này không thay thế kiểm tra Auth, REST,
Edge Function và project cloud thực tế. Không cần cài PGlite để chạy WinForms.

Tài liệu tham khảo:
- [Supabase RLS](https://supabase.com/docs/guides/database/postgres/row-level-security)
- [Database functions](https://supabase.com/docs/guides/database/functions)
