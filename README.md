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
[Chat AI và FAQ](docs/SUPABASE_SETUP.md#chat-ai-và-faq) dùng nội dung FAQ của HotelDesk. Email xác nhận thanh toán được
triển khai qua hàng đợi và Edge Function; cần cấu hình Gmail riêng để gửi thư.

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

**Tạo/quét QR chưa phải xác nhận thanh toán.** Chỉ webhook hợp lệ ở phần dưới mới
có thể xác nhận; việc thanh toán không tự trả phòng. Hết hạn chỉ dừng hiển thị yêu cầu trong app;
QR chuyển khoản đã lưu vẫn có thể được ngân hàng chấp nhận. Tài khoản khách chưa
được tạo yêu cầu cho booking online; phần đó cần liên kết chủ sở hữu booking trước.
Không có RPC cho client tự đặt trạng thái thành công.

Tham khảo định dạng: [VietQR](https://www.vietqr.io/generate).

### Màn hình QR dành cho khách tại quầy

Trong cửa sổ **Thanh toán bằng VietQR**, bấm **Màn hình khách**:

- Máy có nhiều màn hình: mở toàn màn hình trên một màn hình khác với cửa sổ lễ tân.
  Đặt Windows ở chế độ **Extend/Mở rộng** để hai màn hình có nội dung riêng.
- Máy có một màn hình: mở cửa sổ khách có thể thay đổi kích thước ngay trên máy.
- Hiển thị số tiền, ngân hàng, người nhận, nội dung chuyển khoản và đếm ngược.
  Kết quả thanh toán dùng chung dữ liệu với cửa sổ lễ tân; không tạo thêm giao dịch.
- Khi hết hạn, hủy hoặc không kiểm tra được yêu cầu, mã QR được ẩn. Chỉ hiện
  **ĐÃ THANH TOÁN** khi máy chủ trả về trạng thái đã thanh toán.
- Bấm **Ẩn màn hình khách** hoặc nhấn **Esc** trên cửa sổ khách để đóng.
  Đóng cửa sổ lễ tân hoặc mất phiên đăng nhập cũng đóng cửa sổ khách.
- Khi tháo màn hình phụ, cửa sổ chuyển về chế độ xem thử trên màn hình còn lại.

Tính năng dùng lại yêu cầu VietQR và Realtime hiện có; không cần migration hay
Edge Function mới. Form `Views/ManHinhKhachQrForm.cs` có file Designer riêng.

## Xác nhận thanh toán bằng webhook SePay

Migration `010_xac_nhan_thanh_toan.sql` và Edge Function `sepay-webhook` tiếp nhận
thông báo ngân hàng. Function xác thực API Key trước khi gọi RPC đặc quyền;
app desktop không giữ khóa webhook hoặc service role key. Chưa cấu hình secrets
thì endpoint từ chối xử lý, không tự xác nhận bất kỳ khoản tiền nào.

Giao dịch thật phải là tiền vào, đúng mã VietQR, BIN/tài khoản nhận, đúng toàn bộ
số tiền và thời điểm chuyển nằm trong hạn yêu cầu. Không cộng dồn khoản thiếu tiền.
Webhook đến chậm vẫn được xét theo giờ giao dịch ngân hàng; chuyển sau hạn, yêu cầu
đã hủy, số tiền không khớp hoặc lưu trú đã được thanh toán thì ghi lại để kiểm tra.
ID SePay và mã tham chiếu ngân hàng được dùng chống ghi nhận lặp trong giao dịch SQL.
Không có nút hoặc RPC để client tự đánh dấu đã thanh toán.

Kết quả hợp lệ cập nhật yêu cầu thành **Đã thanh toán**, lưu thời điểm/mã giao dịch
và gửi Realtime. Các trường hợp cần kiểm tra hiển thị ghi chú trên cửa sổ QR;
giữ nguyên số tiền cần trả. Không tự hoàn tất thủ tục trả phòng.

### Email xác nhận thanh toán

Lễ tân/admin nhập **Email nhận xác nhận** trong cửa sổ VietQR và bấm **Lưu email**.
Sau khi xác nhận tiền thật, máy chủ xếp thư vào hàng đợi và tự xử lý mỗi phút,
kể cả khi app đã đóng. Có thể bấm **Gửi/Gửi lại** theo trạng thái; thư đã gửi
không được gửi lại tự động. Email không bắt buộc và không tự lấy địa chỉ của lễ tân.

Chạy migration **011_email_xac_nhan_thanh_toan.sql**, triển khai function
**gui-email-thanh-toan** và cấu hình Gmail qua script **Configure-EmailThanhToan.ps1**.
SMTP trong Supabase Auth phục vụ OTP; email thanh toán dùng cấu hình riêng.
Xem [thiết lập, trạng thái và cách tránh gửi trùng](docs/EMAIL_THANH_TOAN.md).

### Thiết lập webhook

1. Chạy migration 010 sau 009, triển khai function `sepay-webhook` với
   `verify_jwt = false` theo `supabase/config.toml`. Function dùng API Key của SePay
   thay cho JWT người dùng Supabase.
2. Trong SePay chọn **POST JSON**, sự kiện **Có tiền vào**, xác thực **API Key**.
   URL nhóm: `https://gdsoaqpiwbuwwnceksjt.supabase.co/functions/v1/sepay-webhook`.
   Chọn đúng tài khoản/ngân hàng áp dụng. Bật gửi lại khi server trả lỗi HTTP để
   có thể thử lại khi database tạm mất kết nối hoặc cấu hình ngân hàng chưa khớp.
3. Đặt khóa ngẫu nhiên 32–128 ký tự cho webhook và nhập cùng khóa vào script sau.
   Script hỏi bằng ô nhập ẩn, lưu trên Supabase Secrets và xóa file tạm;
   không truyền khóa qua tham số lệnh hoặc gửi vào chat.

```powershell
# BIN và Gateway phải đúng ngân hàng nhận; Gateway lấy đúng tên trong payload SePay.
.\scripts\Configure-SePayWebhook.ps1 -CheDo thu_nghiem -MaNganHang "BIN_6_SO" -Gateway "TEN_GATEWAY"
```

Script cần Supabase CLI đã đăng nhập; có thể dùng Node.js/npx nếu chưa có CLI riêng.
Hỗ trợ Windows PowerShell 5.1 và PowerShell 7; kết quả được xác định bằng mã
thoát của CLI, không dựa vào việc CLI có ghi thông báo vào stderr hay không.
Bạn cũng có thể cấu hình trực tiếp tại **Supabase Dashboard → Edge Functions →
Secrets** với các tên bên dưới. Dùng cùng khóa API đã đặt cho webhook SePay;
không cần tạo khóa mới chỉ vì chuyển từ script sang giao diện web.
Khóa và bộ lọc ngân hàng của từng chế độ được lưu riêng:

| Chế độ webhook | Secret xác thực | Tác động |
| --- | --- | --- |
| Test mode | `SEPAY_WEBHOOK_KEY_THU_NGHIEM` | Ghi nhận thử/ghi chú, **không** đánh dấu nhận tiền thật |
| Live | `SEPAY_WEBHOOK_KEY_THUC_TE` | Chỉ xác nhận nếu đối chiếu đầy đủ |

Hai bộ lọc gồm `SEPAY_BANK_BIN_THU_NGHIEM` / `SEPAY_GATEWAY_THU_NGHIEM`
và `SEPAY_BANK_BIN_THUC_TE` / `SEPAY_GATEWAY_THUC_TE`. Chỉnh ngân hàng thử
không thay bộ lọc giao dịch thật. Ngân hàng không khớp bộ lọc trả lỗi 422,
không xác nhận và không ghi nhận nhầm BIN.

Hai khóa bắt buộc khác nhau. Chế độ lấy từ khóa đã xác thực, không lấy từ trường
`mode`/`test` trong payload. Khi chuyển Live, cấu hình một khóa mới với `-CheDo thuc_te`
và đặt khóa đó cho webhook Live; không dùng khóa thử cho giao dịch thật.
Giữ BIN/Gateway của mỗi chế độ đúng ngân hàng nhận của các yêu cầu cần kiểm tra.

Nhóm đã liên kết MBBank qua API của SePay và lưu bộ cấu hình Live trên Supabase
(BIN `970422`, Gateway `MBBank`). Đây là bước cấu hình; cần kiểm tra giao dịch
đầu cuối trước khi kết luận xác nhận thanh toán thực tế đã hoạt động. Có thể dùng
[Test mode của SePay](https://developer.sepay.vn/vi/sepay-webhooks/test-mode/bat-dau-nhanh)
để kiểm tra mô phỏng trước. Payload Test và Live có cùng cấu trúc nên ứng dụng
tách chúng bằng hai khóa riêng. Tham khảo [cấu trúc webhook và phản hồi](https://developer.sepay.vn/vi/sepay-webhooks/tich-hop-webhook),
[cách xác thực API Key và gửi lại](https://docs.sepay.vn/tich-hop-webhooks.html).

Đã kiểm tra logic SQL trong giao dịch rollback và thử endpoint cloud với khóa thử
tạm: xác thực, gọi RPC, gửi lặp và giả trường `mode` trong body đều được kiểm đúng.
Khóa/fixture tạm đã dọn; endpoint nhóm hiện trả 503 khi chưa cấu hình SePay.
Chưa thử giao dịch ngân hàng thật hoặc webhook trực tiếp từ tài khoản SePay của nhóm.
