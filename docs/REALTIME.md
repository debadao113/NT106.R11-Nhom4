# Đồng bộ dữ liệu tức thời

Khi một máy sửa dữ liệu, database gửi thông báo qua Supabase Realtime Broadcast. Các máy đang mở màn hình liên quan tải lại dữ liệu bằng REST/RPC hiện có. Không cần chạy HotelServer hay cho phép IP từng máy.

## Luồng hoạt động

1. Đăng nhập bằng Supabase Auth và đọc hồ sơ có quyền admin, lễ tân hoặc khách hàng.
2. App mở WebSocket bảo mật, dùng access token để đăng ký các kênh riêng theo quyền.
3. Sau thao tác thêm/sửa/xóa, trigger gửi sự kiện `du_lieu_thay_doi` trong cùng giao dịch. Giao dịch bị hủy không phát thông báo.
4. Payload chỉ có tên chủ đề, ví dụ `{"chu_de":"ROOMS_CHANGED"}`. App không nhận tên khách, điện thoại, CCCD hoặc thông tin thanh toán trong Broadcast.
5. Màn hình tải lại qua API; RLS và RPC tiếp tục kiểm tra quyền trên database. Realtime không thay thế các kiểm tra chống nhận trùng phòng.

| Kênh riêng | Người được nhận | Chủ đề |
| --- | --- | --- |
| `hotel:staff` | Admin/lễ tân đang hoạt động | `ROOMS_CHANGED`, `CUSTOMERS_CHANGED`, `BOOKINGS_CHANGED` |
| `hotel:admin` | Admin đang hoạt động | `EMPLOYEES_CHANGED`, `ACCOUNTS_CHANGED` |
| `hotel:catalog` | Tài khoản đang hoạt động | `ROOMS_CHANGED` khi danh mục/giá thay đổi |
| `hotel:user:<UUID>` | Chính người dùng có UUID đó | `PROFILE_CHANGED` để đọc lại hồ sơ hoặc kết thúc phiên |

Khách hàng không nhận thông báo về nhận/trả phòng hoặc trạng thái dọn phòng. Kênh hồ sơ riêng vẫn cho phép chính người dùng nhận tín hiệu khi hồ sơ vừa bị khóa/xóa; thông báo không chứa dữ liệu hồ sơ.

## Thiết lập

Chạy [008_dong_bo_realtime.sql](../supabase/migrations/008_dong_bo_realtime.sql) sau migration 007. Có thể chạy lại 008; script giữ nguyên dữ liệu, tạo lại đúng policy và trigger của chức năng này. Không thêm các bảng nghiệp vụ vào publication `supabase_realtime`.

Trong Realtime Settings, có thể tắt **Allow public access** nếu project chỉ sử dụng các kênh riêng này. App luôn tham gia với `private: true`; database cũng phát với `private = true`. Không thêm policy `INSERT` cho client vào `realtime.messages`. Không đặt service role/secret key trong ứng dụng desktop.

Supabase quản lý và đã bật RLS trên `realtime.messages`. Không thêm lệnh `ALTER TABLE ... ENABLE ROW LEVEL SECURITY` cho bảng này vì tài khoản SQL của project không sở hữu bảng.

## Mất kết nối và đổi quyền

Thông báo là tín hiệu tải lại, không phải lịch sử thay đổi đảm bảo lưu đủ cho từng máy. Khi mất mạng, app thử kết nối lại và tiếp tục tải theo chu kỳ; khi kết nối lại phải tải lại dữ liệu để bù thông báo đã lỡ. Các sự kiện liên tiếp được gom để tránh gọi API quá nhiều.

Quyền vào kênh được Supabase lưu trong thời gian kết nối và tính lại khi join/gửi JWT mới. Vì vậy app đọc lại hồ sơ khi nhận `PROFILE_CHANGED`, cập nhật kênh khi đổi quyền, và dừng kết nối khi đăng xuất. API/RPC vẫn kiểm tra trạng thái và quyền mỗi yêu cầu, kể cả khi một WebSocket cũ chưa đóng.

## Kiểm tra bằng hai máy hoặc hai cửa sổ

1. Đăng nhập hai client. Mở danh sách phòng ở cả hai; sửa giá hoặc đánh dấu cần dọn ở client thứ nhất. Client thứ hai phải cập nhật mà không chuyển trang.
2. Nhận/trả phòng trên một client; kiểm tra danh sách phòng, khách hàng và tổng quan ở client còn lại.
3. Với hai admin, thêm/khóa một tài khoản và kiểm tra danh sách tài khoản cập nhật. Tài khoản bị khóa phải kết thúc phiên sau khi app đọc lại hồ sơ.
4. Ngắt mạng rồi nối lại; kiểm tra tự kết nối lại và dữ liệu hiện tại được tải đầy đủ.
5. Đăng xuất rồi đăng nhập tài khoản khác; kiểm tra không còn thông báo hoặc dữ liệu của phiên cũ. Khách hàng không được tham gia kênh staff/admin.

Nếu database báo `WarnSendingBroadcastMessage` khi chưa có client nào kết nối trong ngày, mở một client để Realtime khởi tạo partition; cơ chế tải lại theo chu kỳ vẫn hoạt động.

Tài liệu tham khảo: [Database Broadcast](https://supabase.com/docs/guides/realtime/broadcast#broadcast-from-the-database), [Realtime Authorization](https://supabase.com/docs/guides/realtime/authorization), [Realtime Protocol](https://supabase.com/docs/guides/realtime/protocol).
