# Email xác nhận thanh toán

Email dùng dữ liệu thanh toán do máy chủ xác minh: mã thanh toán, mã đặt phòng
(nếu có), phòng, ngày nhận/trả, số đêm, đơn giá, số tiền và thời điểm nhận tiền.
Đây là xác nhận **tiền phòng**, chưa phải hóa đơn gồm các dịch vụ phát sinh.

## Sử dụng trong app

1. Lễ tân/admin mở **Trả phòng → Thanh toán VietQR**.
2. Nhập **Email nhận xác nhận** và bấm **Lưu email**. Email không bắt buộc;
   để trống thì không gửi. Kiểm tra đúng địa chỉ trước khi xác nhận lưu.
3. Khi SePay xác nhận tiền thật hợp lệ, máy chủ xếp thư vào hàng đợi.
   Lịch trên Supabase kiểm tra hàng đợi mỗi phút, kể cả khi app đã đóng.
4. App hiển thị trạng thái gửi. Có thể chọn **Gửi/Gửi lại** khi được phép.
   Địa chỉ được chốt khi thư đã vào hàng đợi; không tự gửi đến email của lễ tân.

Nếu quên nhập email trước khi thanh toán, có thể lưu email lần đầu sau khi
thanh toán đã được xác minh. Một yêu cầu chỉ có một thư xác nhận trong hàng đợi.
Webhook thử nghiệm, chuyển sai tiền, yêu cầu hủy hoặc giao dịch chưa xác nhận
không được tự gửi thư.

## Trạng thái gửi thư

| Trạng thái | Ý nghĩa |
|---|---|
| Chờ thanh toán | Đã lưu email, chưa có xác nhận tiền thật |
| Chờ gửi | Thư đã được xếp hàng |
| Đang gửi | Một worker đang xử lý thư |
| Đã gửi | Máy chủ SMTP đã tiếp nhận thư; chưa bảo đảm thư đã vào Inbox |
| Lỗi | Gửi chưa được chấp nhận; tự thử lại, tối đa 5 lần |
| Cần kiểm tra | Kết quả gửi chưa rõ; không tự gửi lại để tránh thư trùng |

Với kết quả chưa rõ, khách cần kiểm tra Inbox/Spam trước khi lễ tân xác nhận
gửi lại. SMTP không có khóa chống trùng như một số API email: Message-ID cố
định giúp nhận diện thư, không bảo đảm người nhận chỉ nhận đúng một bản trong
mọi tình huống mất kết nối. Hệ thống khóa công việc và không tự gửi lại các
lần gửi có kết quả không chắc chắn.

## Triển khai

Chạy migration **011_email_xac_nhan_thanh_toan.sql** sau 010, rồi triển khai
Edge Function **gui-email-thanh-toan** theo cấu hình trong supabase/config.toml.
Hàm tự xác thực khóa Cron hoặc JWT của lễ tân/admin; không dựa vào role do
client gửi lên.

Migration bổ sung:

- Email tùy chọn trên yêu cầu thanh toán và bảng hàng đợi có RLS.
- Trigger chỉ xếp thư sau giao dịch Live hợp lệ; không gửi lại các thanh toán cũ.
- RPC lưu/đọc email, yêu cầu gửi lại, nhận công việc và ghi kết quả gửi.
- Lịch Cron **hotel-email-thanh-toan** mỗi phút.

SMTP đã lưu cho **Supabase Auth** chỉ phục vụ email đăng nhập/OTP. Edge Function
gửi xác nhận thanh toán cần cấu hình riêng; script dưới đây không sửa Auth SMTP.

### Gmail hiện có

Cần Supabase CLI đã đăng nhập, hoặc Node.js/npx. Dùng Gmail đã bật xác minh hai
bước và có **App Password**:

~~~powershell
.\scripts\Configure-EmailThanhToan.ps1 -EmailGui "email-gmail-cua-ban@gmail.com"
~~~

Script hỏi App Password trong ô nhập ẩn. Không đưa mật khẩu vào tham số lệnh,
App.config hoặc Git. Script lưu:

| Nơi lưu | Tên cấu hình |
|---|---|
| Edge Function Secrets | EMAIL_SMTP_USERNAME, EMAIL_SMTP_PASSWORD, EMAIL_WORKER_KEY, EMAIL_FROM_NAME |
| Supabase Vault | hotel_project_url, hotel_email_worker_key |

Khóa gọi worker được sinh ngẫu nhiên và đồng bộ vào Secrets/Vault. Mật khẩu
SMTP chỉ lưu trong Secrets; Vault không giữ mật khẩu Gmail. File cấu hình tạm
chỉ tài khoản Windows hiện tại đọc được và được xóa khi script kết thúc.
Script không gửi email thử đến người khác.

Gmail dùng smtp.gmail.com, cổng **465**, TLS. Không cần mở cổng trên máy cá nhân.
Gmail có thể từ chối hoặc giới hạn gửi; lỗi này hiển thị riêng với kết quả thanh
toán. [Nodemailer: dùng Gmail](https://nodemailer.com/guides/using-gmail).

## Cách hoạt động

~~~text
SePay → xác minh tiền thật → ghi nhận thanh toán + xếp email trong cùng giao dịch
Cron → Edge Function → nhận một công việc → gửi Gmail SMTP → lưu kết quả
WinForms → đọc trạng thái email; yêu cầu gửi lại khi phù hợp
~~~

Hai worker không nhận cùng một công việc. Mỗi lần nhận có mã riêng; kết quả
của lần nhận cũ không ghi đè lần mới. Lần gửi bị gián đoạn quá 5 phút chuyển sang
**Cần kiểm tra**, không tự gửi lại. Khi gửi thất bại rõ ràng trước khi được SMTP
chấp nhận, lần thử tiếp theo được lùi dần; tối đa 5 lần.

Nội dung thư được dựng từ bản chụp dữ liệu máy chủ và escape HTML. Client không
được tự đặt số tiền, nội dung thư hoặc trạng thái đã gửi. Khách hàng không có
quyền dùng các RPC của lễ tân hoặc gọi worker gửi thư.

Hàng đợi lưu dữ liệu cần thiết để gửi lại; không lưu body webhook, QR, số dư
ngân hàng, mật khẩu hay tên người chuyển tiền. Các thông báo Realtime không
phát địa chỉ email.

Tài liệu kỹ thuật: [Supabase Cron/Edge Functions](https://supabase.com/docs/guides/functions/schedule-functions),
[Supabase Vault](https://supabase.com/docs/guides/database/vault).
