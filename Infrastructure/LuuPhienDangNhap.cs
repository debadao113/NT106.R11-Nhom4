using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace HotelData
{
    // Chỉ người dùng Windows hiện tại giải mã được file. Không lưu mật khẩu
    // hoặc access token; phiên được xác minh lại với Supabase khi khôi phục.
    internal sealed class LuuPhienDangNhap
    {
        private readonly string duongDan;
        private readonly object khoa = new object();
        private static readonly byte[] nguCanh = Encoding.UTF8.GetBytes("HotelDesk.PhienDangNhap.v1");

        public LuuPhienDangNhap(string duongDan = null)
        {
            this.duongDan = Path.GetFullPath(duongDan ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HotelDesk", "phien-dang-nhap.dat"));
        }

        public void Ghi(string diaChiDuAn, string maLamMoi)
        {
            if (string.IsNullOrWhiteSpace(maLamMoi)) throw new ArgumentException("Thiếu mã làm mới phiên.");
            var duLieu = new DuLieuPhien { PhienBan = 1, DuAn = ChuanHoaDuAn(diaChiDuAn), MaLamMoi = maLamMoi };
            byte[] banRo = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(duLieu));
            string tam = duongDan + "." + Guid.NewGuid().ToString("N") + ".tmp";
            lock (khoa)
            {
                try
                {
                    byte[] daMaHoa = ProtectedData.Protect(banRo, nguCanh, DataProtectionScope.CurrentUser);
                    Directory.CreateDirectory(Path.GetDirectoryName(duongDan));
                    using (var file = new FileStream(tam, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        file.Write(daMaHoa, 0, daMaHoa.Length);
                        file.Flush(true);
                    }
                    if (File.Exists(duongDan)) File.Replace(tam, duongDan, null);
                    else File.Move(tam, duongDan);
                }
                catch (UnauthorizedAccessException ex) { throw new IOException("Không có quyền lưu phiên trên máy này.", ex); }
                catch (CryptographicException ex) { throw new IOException("Windows không mã hóa được phiên đăng nhập.", ex); }
                finally
                {
                    Array.Clear(banRo, 0, banRo.Length);
                    if (File.Exists(tam)) File.Delete(tam);
                }
            }
        }

        public string Doc(string diaChiDuAn)
        {
            string duAn = ChuanHoaDuAn(diaChiDuAn);
            lock (khoa)
            {
                if (!File.Exists(duongDan)) return null;
                byte[] banRo = null;
                try
                {
                    if (new FileInfo(duongDan).Length > 65536) { Xoa(); return null; }
                    banRo = ProtectedData.Unprotect(File.ReadAllBytes(duongDan), nguCanh, DataProtectionScope.CurrentUser);
                    var duLieu = new JavaScriptSerializer().Deserialize<DuLieuPhien>(Encoding.UTF8.GetString(banRo));
                    if (duLieu == null || duLieu.PhienBan != 1 || string.IsNullOrWhiteSpace(duLieu.MaLamMoi))
                    { Xoa(); return null; }
                    // Không lấy phiên của project khác, cũng không xóa nó khi đổi project.
                    return string.Equals(duLieu.DuAn, duAn, StringComparison.Ordinal) ? duLieu.MaLamMoi : null;
                }
                catch (CryptographicException) { Xoa(); return null; }
                catch (ArgumentException) { Xoa(); return null; }
                catch (InvalidOperationException) { Xoa(); return null; }
                catch (UnauthorizedAccessException ex) { throw new IOException("Không có quyền đọc phiên đã lưu.", ex); }
                finally { if (banRo != null) Array.Clear(banRo, 0, banRo.Length); }
            }
        }

        public void Xoa()
        {
            lock (khoa)
            {
                try { if (File.Exists(duongDan)) File.Delete(duongDan); }
                catch (UnauthorizedAccessException ex) { throw new IOException("Không có quyền xóa phiên đã lưu.", ex); }
            }
        }

        private static string ChuanHoaDuAn(string diaChi)
        {
            Uri uri;
            if (!Uri.TryCreate(diaChi, UriKind.Absolute, out uri) || uri.Scheme != "https"
                || uri.AbsolutePath != "/" || uri.Query.Length > 0 || uri.Fragment.Length > 0 || uri.UserInfo.Length > 0)
                throw new ArgumentException("Địa chỉ project Supabase không hợp lệ.");
            return uri.AbsoluteUri.TrimEnd('/');
        }

        private sealed class DuLieuPhien
        {
            public int PhienBan { get; set; }
            public string DuAn { get; set; }
            public string MaLamMoi { get; set; }
        }
    }
}
