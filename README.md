# HotelDesk — NT106, nhóm 4

Ứng dụng WinForms quản lý phòng, nhận/trả phòng, khách hàng và hồ sơ nhân viên.

## Công nghệ và luồng dữ liệu

- C# / .NET Framework 4.7.2, Windows Forms, Guna UI2.
- Supabase Auth: đăng nhập bằng email hoặc tên tài khoản nhân viên, tự làm mới phiên. Ghi nhớ đăng nhập mã hóa refresh token bằng Windows DPAPI, không lưu mật khẩu.
- Supabase PostgreSQL: database chung cho cả nhóm.
- HTTPS REST API bằng HttpClient; phân quyền bằng RLS và các hàm PostgreSQL.
- Supabase Realtime Broadcast qua WebSocket bảo mật để các client cập nhật dữ liệu theo quyền.

```text
WinForms → HTTPS → Supabase Auth / Data API → PostgreSQL
WinForms ← WSS ← Realtime Broadcast ← Trigger PostgreSQL
```

Chỉ còn **một project WinForms**. Không cần cài SQL Server, chạy server TCP hay máy ảo.

## Chạy dự án

1. Cài Visual Studio 2022+ với workload .NET desktop development và .NET Framework 4.7.2 targeting pack.
2. Làm theo [thiết lập Supabase](docs/SUPABASE_SETUP.md) để tạo database, tài khoản và cấu hình URL/public key.
3. Mở PowerShell trong thư mục dự án, chạy:

```powershell
.\scripts\Setup-Supabase.ps1 -ProjectUrl "https://PROJECT.supabase.co" -PublishableKey "sb_publishable_KEY_THAT"
.\scripts\Build-Team.ps1 -Configuration Debug
```

Mở `ChuuongTrinhQuanLyKhachSan.sln`, chạy project cùng tên, đăng nhập bằng email đã được cấp quyền. Không có mật khẩu mặc định. Cách tạo tài khoản tên `nhom4` và `Long` có trong hướng dẫn Supabase. Nếu mở exe đã build, gửi đủ các file trong thư mục output, gồm DLL và `.exe.config`.

`App.config` chứa URL và publishable key công khai của project nhóm; `App.local.config` là cấu hình dùng khi build trên máy và được Git bỏ qua. Không đưa secret key, service_role key hay mật khẩu database vào app.

## Cấu trúc mã nguồn

| Thư mục | Nội dung |
| --- | --- |
| `Views/` | Cửa sổ đăng nhập, dashboard, phiên đăng nhập |
| `Views/Controls/` | Các màn hình nghiệp vụ; Designer giữ phần bố cục |
| `UI/` | Màu sắc, thành phần dùng chung, tổng quan, lịch tải lại dữ liệu |
| `Models/` | Kiểu dữ liệu phòng, khách, nhân viên và người đăng nhập |
| `Services/` | Đăng nhập/phiên và thao tác nghiệp vụ |
| `Infrastructure/` | Đọc cấu hình, HTTP, WebSocket Realtime, xử lý lỗi Supabase |
| `supabase/migrations/` | Schema, quyền truy cập, giao dịch nhận/trả phòng |
| `scripts/` | Cấu hình, build và chuyển dữ liệu cũ |

Khi thêm tính năng: thêm model nếu cần → service gọi API → View hiển thị; luật cần bảo đảm cho nhiều máy đặt ở database. Không viết truy vấn database hoặc HTTP trực tiếp trong Designer/click handler.

## Chức năng và quyền

- `admin`: quản lý phòng, khách, hồ sơ nhân viên và tạo thêm admin từ app. Mọi admin có quyền ngang nhau.
- `receptionist`: xem phòng, cập nhật trạng thái dọn, nhận/trả phòng và xem khách hàng. Thêm, sửa, xóa phòng thuộc quyền admin.
- `customer`: mở màn hình khách hàng riêng để xem danh mục giá phòng sau migration 004 và quản lý hồ sơ cá nhân.
- Sau migration 005, người có email đã xác nhận được khởi tạo hồ sơ khách của chính mình; tài khoản `is_active = false` vẫn bị chặn.
- Hồ sơ nhân sự tách khỏi tài khoản Auth; không có cột mật khẩu trong bảng nhân viên.
- Nhận phòng khóa bản ghi phòng và có chỉ mục chống hai lượt lưu trú đang hoạt động trên một phòng. Trả phòng kiểm tra ngày trong cùng giao dịch.
- Giá lưu trú được chụp tại lúc nhận phòng. Trả phòng chuyển phòng sang **Cần dọn**. Sau khi đánh dấu **Đã dọn**, phòng có thể nhận khách tiếp. Phòng có lịch sử lưu trú được giữ lại trong danh mục.
- Số điện thoại là chuỗi để giữ số 0 đầu.
- Màn hình đang mở nhận thông báo Realtime và tự tải lại qua API. Khi mất WebSocket, tự tải mỗi 15 giây; khi kết nối tốt, đối soát mỗi 60 giây. Khi kết nối lại, tải bù dữ liệu đã bỏ lỡ.
- Thao tác ghi không được tự retry khi lỗi mạng. Tải lại và kiểm tra kết quả trước khi gửi lại.

Xem [tạo admin từ app](docs/ADMIN_ACCOUNTS.md).

Xem [database, phân quyền ba vai trò và API mới](docs/PHAN_QUYEN_VA_DATABASE.md).
Project nhóm đã triển khai migration 004. Áp dụng các migration còn thiếu theo thứ tự,
gồm `005_xac_thuc_va_tai_khoan.sql`, `006_quan_ly_phong.sql`, `007_nhan_phong.sql`
và `008_dong_bo_realtime.sql`. Build app không tự áp dụng migration.

Xem [luồng Realtime, phân quyền kênh và cách kiểm tra bằng hai client](docs/REALTIME.md).

## Xác thực và quản lý tài khoản

Mã nguồn có Form đăng ký email/OTP, gửi lại mã, khôi phục/đổi mật khẩu,
hồ sơ cá nhân, ghi nhớ phiên và màn hình admin tạo admin/lễ tân, khóa/mở tài khoản.
Xem [cách triển khai và sử dụng](docs/XAC_THUC_VA_TAI_KHOAN.md).

Trước khi dùng trên cloud, cần chạy migration 005, triển khai Edge Function
`tao-tai-khoan` và cấu hình email/OTP. Các bước này không tự chạy khi build.
Các file kiểm thử đã được gỡ theo yêu cầu; kiểm tra thủ công theo hướng dẫn thiết lập.

## Trạng thái chuyển đổi

Project Supabase đã hoạt động, schema và hàm tạo admin đã triển khai. Tài khoản `debadao113@gmail.com` là admin như các admin khác; không có cấp cao hơn. Dữ liệu cũ chưa được nhập sang database mới. Hướng dẫn chuyển dữ liệu và kiểm tra nằm trong [SUPABASE_SETUP.md](docs/SUPABASE_SETUP.md).

Đăng nhập Google và xóa tài khoản vĩnh viễn chưa có trong bản này.
Xác nhận thanh toán tự động, AI và email xác nhận thanh toán thuộc các bước phát triển tiếp theo.

## Yêu cầu thanh toán VietQR

Migration `009_yeu_cau_thanh_toan_qr.sql` bổ sung cấu hình nhận tiền và yêu cầu
thanh toán tiền phòng. Chạy sau migration 008. Admin mở **Trả phòng → Cấu hình tài khoản nhận tiền**,
nhập BIN ngân hàng (6 số), tên ngân hàng, số tài khoản và tên người nhận không dấu,
rồi bật nhận thanh toán. Cấu hình ban đầu tắt; dự án không có tài khoản ngân hàng mặc định.

Lễ tân/admin chọn khách và ngày trả phòng tại **Trả phòng**, sau đó bấm **Tạo yêu cầu VietQR**.
Database tính số tiền bằng giá đã lưu lúc nhận phòng nhân số đêm, tối thiểu một đêm.
Khoản này chỉ gồm tiền phòng; dịch vụ và hóa đơn tổng hợp sẽ được tích hợp ở bước sau.
App không gửi số tiền tùy ý từ client. QR được tạo ngay trong app bằng QRCoder,
không gửi số tài khoản/số tiền đến dịch vụ tạo ảnh bên ngoài.

Yêu cầu có mã chuyển khoản riêng, thời hạn 15 phút, chức năng tải lại/hủy và tự cập nhật
qua Realtime. Retry dùng cùng mã yêu cầu; hai client cùng tạo cho một kỳ lưu trú sẽ
dùng chung yêu cầu còn hiệu lực nếu thông tin khớp. Muốn thay ngày/số tiền phải hủy
yêu cầu trước. Thay cấu hình nhận tiền sẽ hủy các yêu cầu đang chờ.

**Tạo/quét QR chưa phải xác nhận thanh toán.** Bước này không đánh dấu đã thanh toán,
không tự trả phòng và chưa có webhook. Hết hạn chỉ dừng hiển thị yêu cầu trong app;
QR chuyển khoản đã lưu vẫn có thể được ngân hàng chấp nhận. Tài khoản khách chưa
được tạo yêu cầu cho booking online; phần đó cần liên kết chủ sở hữu booking trước.
Không có RPC cho client tự đặt trạng thái thành công.

Tham khảo định dạng: [VietQR](https://www.vietqr.io/generate).
