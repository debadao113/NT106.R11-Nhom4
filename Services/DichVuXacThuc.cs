using System;
using System.IO;
using System.Net.Http;
using System.Net.Mail;
using System.Threading.Tasks;

namespace HotelData
{
    // Các phiên xác minh/khôi phục chỉ dùng trong thao tác này, không thay đổi
    // phiên làm việc của HotelSession và không lưu mật khẩu hoặc token ra đĩa.
    internal sealed class DichVuXacThuc : IDisposable
    {
        private readonly SupabaseClient ketNoi;
        private readonly bool tuQuanLyKetNoi;

        public DichVuXacThuc(SupabaseClient client = null)
        {
            tuQuanLyKetNoi = client == null;
            ketNoi = client ?? new SupabaseClient(SupabaseSettings.Load());
        }

        // True: cần nhập OTP; False: project đã xác nhận tự động.
        public async Task<bool> DangKyAsync(string email, string tenHienThi, string matKhau)
        {
            email = KiemTraEmail(email);
            tenHienThi = (tenHienThi ?? "").Trim();
            if (tenHienThi.Length < 1 || tenHienThi.Length > 100)
                throw new ArgumentException("Tên hiển thị cần từ 1 đến 100 ký tự.");
            KiemTraMatKhauMoi(matKhau);

            var phien = await ketNoi.SendAsync<KetQuaAuth>(HttpMethod.Post, "auth/v1/signup",
                new { email, password = matKhau, data = new { display_name = tenHienThi } }).ConfigureAwait(false);
            // Có project tắt xác nhận email và trả token ngay. Không tự đăng nhập
            // bằng token này; giao diện đăng ký không thay thế phiên đang dùng.
            await ThuHoiPhienTamAsync(phien).ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(phien?.access_token);
        }

        public Task GuiLaiMaDangKyAsync(string email)
        {
            email = KiemTraEmail(email);
            return ketNoi.SendAsync<object>(HttpMethod.Post, "auth/v1/resend", new { email, type = "signup" });
        }

        public async Task XacNhanDangKyAsync(string email, string maOtp)
        {
            email = KiemTraEmail(email);
            maOtp = KiemTraMaOtp(maOtp);
            await DungPhienTamAsync(XacMinhOtpAsync(email, maOtp, "signup"), email, async phien =>
            {
                var hoSo = await ketNoi.SendAsync<StaffAccount>(HttpMethod.Post,
                    "rest/v1/rpc/khoi_tao_ho_so_khach_hang", new { }, phien.access_token).ConfigureAwait(false);
                if (hoSo == null || hoSo.UserId != phien.user.id || !hoSo.IsActive
                    || (!hoSo.LaKhachHang && !hoSo.LaNhanVien))
                    throw new IOException("Chưa xác nhận được hồ sơ tài khoản. Vui lòng thử đăng nhập lại.");
            }).ConfigureAwait(false);
        }

        public Task GuiMaKhoiPhucAsync(string email)
        {
            email = KiemTraEmail(email);
            // Không tra cứu xem email có tồn tại trước khi gửi yêu cầu.
            return ketNoi.SendAsync<object>(HttpMethod.Post, "auth/v1/recover", new { email });
        }

        public async Task DatLaiMatKhauAsync(string email, string maOtp, string matKhauMoi)
        {
            email = KiemTraEmail(email);
            maOtp = KiemTraMaOtp(maOtp);
            KiemTraMatKhauMoi(matKhauMoi);
            await DungPhienTamAsync(XacMinhOtpAsync(email, maOtp, "recovery"), email,
                phien => CapNhatMatKhauAsync(phien.access_token, matKhauMoi)).ConfigureAwait(false);
        }

        public async Task DoiMatKhauAsync(string email, string matKhauHienTai, string matKhauMoi)
        {
            // Tài khoản nhân viên dùng email kỹ thuật vẫn đổi được mật khẩu
            // bằng mật khẩu hiện tại, dù không nhận được thư khôi phục.
            email = KiemTraEmail(email, choPhepEmailKyThuat: true);
            if (string.IsNullOrEmpty(matKhauHienTai) || matKhauHienTai.Length > 128)
                throw new ArgumentException("Vui lòng nhập mật khẩu hiện tại.");
            KiemTraMatKhauMoi(matKhauMoi);
            if (matKhauHienTai == matKhauMoi)
                throw new ArgumentException("Mật khẩu mới phải khác mật khẩu đang dùng.");
            var dangNhap = ketNoi.SendAsync<KetQuaAuth>(HttpMethod.Post, "auth/v1/token?grant_type=password",
                new { email, password = matKhauHienTai });
            await DungPhienTamAsync(dangNhap, email,
                phien => CapNhatMatKhauAsync(phien.access_token, matKhauMoi)).ConfigureAwait(false);
        }

        public Task GuiMaXoaTaiKhoanAsync(string email)
        {
            email = KiemTraEmail(email);
            return ketNoi.SendAsync<object>(HttpMethod.Post, "auth/v1/otp",
                new { email, create_user = false });
        }

        public async Task XoaTaiKhoanBangMatKhauAsync(string email, string matKhauHienTai)
        {
            email = KiemTraEmail(email, choPhepEmailKyThuat: true);
            if (string.IsNullOrEmpty(matKhauHienTai) || matKhauHienTai.Length > 128)
                throw new ArgumentException("Vui lòng nhập mật khẩu hiện tại để xác minh chính chủ.");
            var dangNhap = ketNoi.SendAsync<KetQuaAuth>(HttpMethod.Post, "auth/v1/token?grant_type=password",
                new { email, password = matKhauHienTai });
            await DungPhienTamAsync(dangNhap, email,
                phien => ketNoi.SendAsync<object>(HttpMethod.Post, "functions/v1/xoa-tai-khoan", new { }, phien.access_token))
                .ConfigureAwait(false);
        }

        public async Task XoaTaiKhoanBangOtpAsync(string email, string maOtp)
        {
            email = KiemTraEmail(email);
            maOtp = KiemTraMaOtp(maOtp);
            var xacMinh = XacMinhOtpAsync(email, maOtp, "email");
            await DungPhienTamAsync(xacMinh, email,
                phien => ketNoi.SendAsync<object>(HttpMethod.Post, "functions/v1/xoa-tai-khoan", new { }, phien.access_token))
                .ConfigureAwait(false);
        }

        private Task<KetQuaAuth> XacMinhOtpAsync(string email, string maOtp, string loai)
        {
            return ketNoi.SendAsync<KetQuaAuth>(HttpMethod.Post, "auth/v1/verify",
                new { email, token = maOtp, type = loai });
        }

        private async Task DungPhienTamAsync(Task<KetQuaAuth> yeuCauPhien, string email, Func<KetQuaAuth, Task> thaoTac)
        {
            var phien = await yeuCauPhien.ConfigureAwait(false);
            try
            {
                KiemTraPhien(phien, email);
                await thaoTac(phien).ConfigureAwait(false);
            }
            finally
            {
                await ThuHoiPhienTamAsync(phien).ConfigureAwait(false);
            }
        }

        private Task CapNhatMatKhauAsync(string token, string matKhauMoi)
        {
            return ketNoi.SendAsync<object>(HttpMethod.Put, "auth/v1/user", new { password = matKhauMoi }, token);
        }

        private async Task ThuHoiPhienTamAsync(KetQuaAuth phien)
        {
            if (string.IsNullOrEmpty(phien?.access_token)) return;
            try
            {
                await ketNoi.SendAsync<object>(HttpMethod.Post, "auth/v1/logout?scope=local",
                    token: phien.access_token).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Không báo đổi mật khẩu thất bại chỉ vì thao tác dọn phiên gặp
                // lỗi mạng. Token tạm không được đưa vào HotelSession hay lưu lại.
            }
        }

        private static void KiemTraPhien(KetQuaAuth phien, string email)
        {
            if (string.IsNullOrWhiteSpace(phien?.access_token) || string.IsNullOrWhiteSpace(phien.user?.id)
                || !string.Equals(phien.user.email, email, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Supabase chưa trả về phiên xác minh hợp lệ. Vui lòng thử lại.");
        }

        private static string KiemTraEmail(string email, bool choPhepEmailKyThuat = false)
        {
            email = (email ?? "").Trim();
            MailAddress diaChi;
            try { diaChi = new MailAddress(email); }
            catch (FormatException) { throw new ArgumentException("Địa chỉ email không hợp lệ."); }
            catch (ArgumentException) { throw new ArgumentException("Vui lòng nhập email."); }
            if (email.Length > 254 || !string.Equals(diaChi.Address, email, StringComparison.OrdinalIgnoreCase)
                || !diaChi.Host.Contains(".") || (!choPhepEmailKyThuat && diaChi.Host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Vui lòng dùng email thật để nhận mã xác nhận.");
            return diaChi.Address.ToLowerInvariant();
        }

        private static void KiemTraMatKhauMoi(string matKhau)
        {
            if (matKhau == null || matKhau.Length < 6 || matKhau.Length > 128)
                throw new ArgumentException("Mật khẩu cần từ 6 đến 128 ký tự và đáp ứng chính sách Supabase.");
        }

        private static string KiemTraMaOtp(string maOtp)
        {
            maOtp = (maOtp ?? "").Trim();
            if (maOtp.Length < 6 || maOtp.Length > 10)
                throw new ArgumentException("Mã xác nhận cần từ 6 đến 10 chữ số.");
            foreach (char kyTu in maOtp)
                if (kyTu < '0' || kyTu > '9') throw new ArgumentException("Mã xác nhận chỉ gồm chữ số.");
            return maOtp;
        }

        public void Dispose()
        {
            if (tuQuanLyKetNoi) ketNoi.Dispose();
        }

        private sealed class KetQuaAuth
        {
            public string access_token { get; set; }
            public NguoiDungAuth user { get; set; }
        }

        private sealed class NguoiDungAuth
        {
            public string id { get; set; }
            public string email { get; set; }
        }
    }
}
