# Thiết lập Supabase cho HotelDesk

## Project của nhóm

- Tổ chức: `Nhom4` (Free).
- Project: `NT106-Nhom4-HotelDesk`, ref `gdsoaqpiwbuwwnceksjt`.
- URL: `https://gdsoaqpiwbuwwnceksjt.supabase.co`.
- Khu vực thực tế: Tokyo (`ap-northeast-1`).
- `App.config` đã có URL và publishable key dùng chung. Thành viên dùng đúng project này chỉ cần build, không phải chạy lại script cấu hình.
- Schema và hàm tạo admin đã triển khai; đăng nhập bằng admin đã cấp để tạo thêm tài khoản ngay trong app. Xem `docs/ADMIN_ACCOUNTS.md`.

## 1. Tạo project dùng chung

1. Mở https://supabase.com/dashboard và tạo project trong tài khoản của nhóm.
2. Chọn gói Free nếu phù hợp; tự đặt và giữ mật khẩu database. Không đưa mật khẩu vào mã nguồn.
3. Project mới chạy các migration trong `supabase/migrations` theo thứ tự số, đến `018_gioi_han_chat_ai.sql`. Với project đang dùng, chỉ chạy các migration còn thiếu. Xem [phân quyền](PHAN_QUYEN_VA_DATABASE.md) và [xác thực/tài khoản](XAC_THUC_VA_TAI_KHOAN.md).
4. Lấy Project URL và publishable key tại phần API của project. Có thể dùng anon key cũ; không dùng `service_role` hoặc secret key.

Project URL và public key xác định project, không cấp quyền quản trị. Quyền đọc/ghi được kiểm soát bởi JWT của người đăng nhập, RLS và các hàm nghiệp vụ.

### Chat AI và FAQ

1. Áp dụng `018_gioi_han_chat_ai.sql` nếu Supabase nhóm chưa có migration này. Triển khai Edge Function theo cấu hình repo bằng `supabase functions deploy chat-khach-san --project-ref gdsoaqpiwbuwwnceksjt`.
2. Tạo API key trong [Google AI Studio](https://aistudio.google.com/app/apikey). Trong **Supabase Dashboard → Edge Functions → Secrets**, thêm secret tên `GEMINI_API_KEY` và điền khóa làm giá trị. Edge Function đọc khóa trên Supabase. Khi đổi khóa, chỉ cập nhật giá trị secret. FAQ có sẵn sau bước 1, kể cả khi chưa điền khóa.
3. Mở **Chat AI và FAQ** bằng tài khoản đang hoạt động. Chọn FAQ **Đặt phòng và giữ chỗ**, sau đó thử hỏi “Phòng được giữ bao nhiêu phút?” và “Viết giúp tôi một bài toán Python”. Câu đầu tự tìm mục phù hợp, câu sau báo ngoài phạm vi.

Gemini 3.5 Flash-Lite nhận diện các chủ đề trong câu hỏi. Edge Function lấy giá niêm yết từ danh mục và đếm phòng khách có thể đặt theo ngày. Khi hỏi số phòng trống hiện tại, tài khoản khách thấy kết quả cho đêm nay và tài khoản lễ tân thấy số phòng sẵn sàng theo trạng thái phòng. Khi khách hỏi sức chứa hoặc ưu đãi, chatbot hướng dẫn xác nhận với lễ tân vì HotelDesk chưa lưu hai thông tin đó. Các câu hỏi về quy trình dùng nội dung trong `supabase/functions/chat-khach-san/faq.ts`. Máy chủ giới hạn 6 lượt gọi AI cho mỗi tài khoản trong 60 giây. Sau khi cập nhật chatbot, triển khai lại Edge Function. [Tài liệu Gemini API](https://aistudio.google.com/api-reference/generate-content)

Edge Function kiểm tra các mẫu thông tin nhạy cảm trước khi gọi Gemini. Nếu phát hiện thông tin như email, số điện thoại, giấy tờ hoặc mã giao dịch, chatbot yêu cầu khách bỏ thông tin đó và gửi lại câu hỏi.

### Chạy thử đặt phòng online

Migration `015_email_xac_nhan_dat_phong.sql` là phần email. Nếu project từng chạy bản đặt phòng mang số 015 cũ, kiểm tra xem bảng `public.email_xac_nhan_thanh_toan` đã có cột `ma_dat_phong` hay chưa. Nếu chưa có, áp dụng file 015 **email** trước. Bản `016_dat_phong_online.sql` hiện tại chạy lại được trên schema đã có bản đặt phòng cũ và giữ nguyên các đơn hiện có. Sau đó áp dụng `017_gia_nhan_phong_theo_don.sql`.

1. Trên project thử nghiệm đã áp dụng migration 016, tạo một phòng sạch, còn trống, có giá lớn hơn 0. Đăng nhập app bằng tài khoản khách rồi chọn **Tìm và đặt phòng**.
2. Chọn ngày đến và ngày đi, tìm phòng, nhập họ tên và điện thoại mẫu. Bấm **Giữ chỗ** rồi xác nhận. Đơn xuất hiện trong **Đơn đặt phòng của tôi**, cùng tổng tiền và hạn giữ chỗ 15 phút.
3. Dùng tài khoản khách thứ hai để tìm lại cùng khoảng ngày. Phòng vừa giữ không còn trong kết quả. Hủy đơn bằng tài khoản thứ nhất để phòng xuất hiện lại, hoặc chờ hết hạn. Đơn đã thanh toán cần liên hệ khách sạn để xử lý hủy.

Giá đặt phòng bằng giá mỗi đêm nhân số đêm, do máy chủ chốt. Kết quả tìm phòng loại các phòng còn khách vì lượt lưu trú tại quầy có thể chưa có ngày đi dự kiến. Phòng cần dọn được loại khi tìm phòng đến trong ngày.

Migration 016 giữ nguyên công tắc VietQR đặt phòng hiện có. Khi chưa bật VietQR, vẫn thử được tìm phòng, giữ chỗ và hủy đơn. Với đơn đã thanh toán online, app chặn tạo thêm QR thu toàn bộ tiền phòng tại quầy cho tới khi có luồng khấu trừ tiền đã trả.

Sau migration 017, nhận phòng theo đơn do tính năng đặt phòng online tạo sẽ dùng giá mỗi đêm đã chốt. Để thử, tạo đơn và xác nhận thanh toán bằng dữ liệu mẫu trên project thử nghiệm, đổi giá danh mục, rồi tra mã và nhận phòng. Giá hiển thị và giá lưu của lượt lưu trú phải khớp giá ban đầu. Nhận tại quầy và đơn cũ chưa có tổng tiền phòng đã chốt vẫn dùng giá hiện tại.

### Chạy thử Nhận phòng

Trên project thử nghiệm đã áp dụng migration 007, chạy đoạn SQL sau bằng SQL Editor để tạo một phòng và đơn mẫu. Nếu đã dùng mã mẫu, chọn mã đơn và số phòng khác.

```sql
with demo_room as (
    insert into public.rooms(number, room_type, bed, price)
    values ('DEMO-701', 'Deluxe', 'Double', 450000)
    returning id
), hotel_day as (
    select (now() at time zone 'Asia/Ho_Chi_Minh')::date as today
)
insert into public.room_bookings(code, room_id, guest_name, phone, arrival_date, departure_date)
select 'DEMO-701', id, 'Khách mẫu', '0900000001', today, today + 1
from demo_room cross join hotel_day;
```

Đăng nhập bằng admin hoặc lễ tân, mở **Nhận phòng**, nhập `DEMO-701` và bấm **Tìm đơn**. Nhập giấy tờ mẫu, kiểm tra giá, xác nhận và ghi lại mã lưu trú. Tra lại mã đơn phải báo đơn đã nhận phòng. Để thử nhận tại quầy, chọn phòng sẵn sàng khác và nhập thông tin khách trực tiếp.

## 2. Tạo tài khoản đầu tiên

Trong Authentication → Users, dùng chức năng thêm người dùng để tạo tài khoản bằng **email thật và mật khẩu mới**. Không dùng lại tài khoản mẫu `nhom4 / 123`.

Sau đó chạy đoạn dưới trong SQL Editor, thay email và tên cho đúng. Nó chỉ cấp quyền cho user đã tồn tại trong Supabase Auth:

```sql
insert into public.profiles(user_id, email, display_name, role)
select id, email, 'Quản trị nhóm 4', 'admin'
from auth.users where lower(email) = lower('EMAIL_CUA_BAN')
on conflict (user_id) do update
set display_name = excluded.display_name, role = excluded.role, is_active = true;
```

Kiểm tra query thêm được **1 dòng**. Nếu 0 dòng, email không khớp hoặc chưa tạo Auth user.

Lặp lại với thành viên khác, đổi `role` thành `receptionist` nếu chỉ cần quản lý phòng/khách. Tạo Auth user không tự cấp quyền vào dữ liệu khách sạn. Không có trigger nào tin vào `user_metadata` để cấp quyền.

Hồ sơ ở bảng `employees` chỉ phục vụ quản lý nhân sự. Thêm/xóa hồ sơ nhân viên **không tạo/xóa tài khoản đăng nhập**. Muốn khóa đăng nhập vào dữ liệu, đặt `profiles.is_active = false`; muốn thu hồi phiên đăng nhập, thực hiện trong Supabase Auth. Tài khoản quản trị mới quản lý được hồ sơ nhân viên.

## Đăng nhập bằng tên nhom4 và Long

App hỗ trợ cả tên đăng nhập và email. Tên nhân viên được chuẩn hóa về chữ thường và ánh xạ tới email kỹ thuật riêng, không cần mở API tra cứu email cho người chưa đăng nhập.

| Nhập trên app | Tạo trong Supabase Auth | Quyền sau khi chạy SQL |
| --- | --- | --- |
| `nhom4` | `nhom4@staff.hoteldesk.invalid` | admin |
| `Long` hoặc `long` | `long@staff.hoteldesk.invalid` | admin |

1. Đăng nhập app bằng một admin đang hoạt động, mở **Tài khoản admin**.
2. Nhập tên `nhom4` hoặc `Long`, tên hiển thị và mật khẩu tự đặt, rồi bấm **Tạo admin**. Không cần tạo trước trong Dashboard hoặc chạy SQL riêng.
3. Đăng nhập bằng `nhom4` hoặc `Long` và mật khẩu tương ứng đã đặt. Không có mật khẩu `123` gán trong mã nguồn; app không sửa, nối thêm ký tự hoặc thay đổi mật khẩu người dùng nhập.

Địa chỉ `.invalid` là email kỹ thuật không nhận thư: không dùng để gửi OTP, xác nhận hay khôi phục mật khẩu qua email. Quản trị viên phải quản lý mật khẩu hai tài khoản này trong Supabase Dashboard. Tài khoản khách hàng và người cần khôi phục qua email nên dùng email thật; cách đăng nhập email hiện tại vẫn hoạt động.

## 3. Cấu hình máy thành viên

Trong PowerShell tại thư mục dự án:

```powershell
.\scripts\Setup-Supabase.ps1 -ProjectUrl "https://PROJECT.supabase.co" -PublishableKey "sb_publishable_THAY_BANG_KEY_THAT"
.\scripts\Build-Team.ps1 -Configuration Debug
```

Script ghi `App.local.config`, được Git bỏ qua. Visual Studio dùng file này khi build. Nếu chỉ sửa config, cần build lại trước khi chạy. Dùng cùng URL/key cho cả nhóm để dùng cùng database; không có danh sách IP cần thêm thủ công.

Mở solution và đặt `ChuuongTrinhQuanLyKhachSan` làm Startup Project. Chỉ còn một project WinForms; đăng nhập bằng email/mật khẩu vừa tạo. Máy thành viên không cần SQL Server, máy ảo hay server TCP riêng.

Muốn phát hành bản exe cho thành viên: gửi cả nội dung `bin/Release`, gồm exe, Guna.UI2.dll và file `.exe.config` sinh ra từ cấu hình đúng. Không gửi riêng exe.

## 4. Kiểm tra trước khi dùng chung

1. Admin đăng nhập: thêm phòng, tải lại và thấy phòng mới.
2. Mở hai app, đăng nhập bằng hai tài khoản. Một máy nhận phòng; máy kia sẽ cập nhật trong khoảng 15 giây khi đang mở màn hình đó. Chuyển trang hoặc bấm tải lại để lấy dữ liệu ngay. Đây là **polling**, chưa dùng Supabase Realtime.
3. Hai máy cùng nhận một phòng: chỉ một thao tác được thành công; thao tác còn lại báo phòng đã được nhận.
4. Trả phòng: ngày không được trước ngày nhận; phòng trở về trạng thái trống.
5. Lễ tân không truy cập được quản lý nhân viên; API cũng chặn thao tác nhân sự dù gọi trực tiếp.
6. Tài khoản bị khóa không truy cập được dữ liệu. Sau migration 005, email đã xác nhận có thể khởi tạo hồ sơ customer của chính mình; khách chưa mở Dashboard nhân viên.
7. Kiểm tra đăng ký/OTP, khôi phục, ghi nhớ và khóa/mở tài khoản theo checklist trong `XAC_THUC_VA_TAI_KHOAN.md`. Các file kiểm thử đã được gỡ khỏi bản chia sẻ.

Đổi Wi-Fi không cần cấu hình lại IP. Nếu project đang tạm dừng hoặc mất mạng, app báo lỗi và cho tải lại; không tự động gửi lại thao tác ghi, vì thao tác trước có thể đã được xử lý.

## 5. Chuyển dữ liệu đang có

Mã nguồn mới đã bỏ phụ thuộc Azure, nhưng **chưa chuyển dữ liệu thật và chưa xóa tài nguyên Azure**. Project Supabase phải tồn tại trước khi làm bước này.

Trước khi ngừng hệ thống cũ:

1. Tạm dừng các thao tác ghi trên app cũ; xuất một bản sao lưu cuối cùng của dữ liệu hiện có, giữ bên ngoài Git.
2. Dùng `scripts/Convert-LegacyData.ps1` với ba file JSON xuất từ các bảng cũ `rooms`, `customer`, `employee` để tạo SQL nhập dữ liệu. Xem hướng dẫn trong phần đầu script. Script không kết nối Azure hay lưu mật khẩu.
3. Chạy SQL được tạo trên Supabase sau migration. Nó giữ mã phòng/lưu trú/nhân viên, chuyển ngày tháng, giữ giá tại thời điểm chuyển và đặt lại bộ đếm ID.
4. Đối chiếu số dòng, phòng đang có khách và thử nhận/trả trên dữ liệu thử. Nếu trạng thái `booked` cũ không khớp lượt lưu trú, script dừng để nhóm xử lý trước khi nhập.
5. Tạo tài khoản mới qua Auth; không nhập hash/mật khẩu SQL Server cũ vào Supabase Auth.
6. Chuyển cả nhóm sang bản app mới, kiểm tra lại, sau đó mới ngừng/xóa dịch vụ cloud cũ theo lựa chọn của chủ tài khoản. Không chạy hai hệ thống để ghi cùng lúc vì chúng dùng hai database độc lập.

Tên cũ → tên mới: `rooms` → `rooms`; `customer` → `stays`; `employee` → `employees`; `staff_accounts` → Supabase Auth + `profiles`.

## Tài liệu chính thức

- [Supabase Auth](https://supabase.com/docs/guides/auth)
- [REST API](https://supabase.com/docs/guides/api)
- [Row Level Security](https://supabase.com/docs/guides/database/postgres/row-level-security)
- [API keys](https://supabase.com/docs/guides/getting-started/api-keys)
- [Database functions](https://supabase.com/docs/guides/database/functions)
