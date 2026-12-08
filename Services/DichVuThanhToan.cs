using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Mail;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace HotelData
{
    internal static class DichVuThanhToan
    {
        public static async Task<List<DonDatPhongCuaKhach>> DocDonDatPhongCuaKhachAsync()
        {
            try
            {
                return await HotelSession.SendAsync<List<DonDatPhongCuaKhach>>(HttpMethod.Post,
                    "rest/v1/rpc/khach_hang_doc_don_dat_phong", new { }).ConfigureAwait(false);
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                throw new InvalidOperationException("Danh sách đơn của khách chưa được triển khai trên Supabase.", ex);
            }
        }

        public static Task<VietQrDatPhong> TaoVietQrDatPhongAsync(int maDatPhong)
        {
            return HotelSession.SendAsync<VietQrDatPhong>(HttpMethod.Post,
                "rest/v1/rpc/khach_hang_tao_vietqr_dat_phong", new { p_ma_dat_phong = maDatPhong });
        }

        public static Task<VietQrDatPhong> DocVietQrDatPhongAsync(int maDatPhong)
        {
            return HotelSession.SendAsync<VietQrDatPhong>(HttpMethod.Post,
                "rest/v1/rpc/khach_hang_doc_vietqr_dat_phong", new { p_ma_dat_phong = maDatPhong });
        }

        public static Task<CauHinhThanhToan> DocCauHinhAsync()
        {
            return GoiAsync<CauHinhThanhToan>("doc_cau_hinh_thanh_toan", new { });
        }

        public static Task<CauHinhThanhToan> LuuCauHinhAsync(CauHinhThanhToan cauHinh)
        {
            if (cauHinh == null) throw new ArgumentNullException(nameof(cauHinh));
            return GoiAsync<CauHinhThanhToan>("luu_cau_hinh_thanh_toan", new { p_cau_hinh = cauHinh });
        }

        public static Task<YeuCauThanhToan> TaoYeuCauAsync(int maLuuTru, DateTime ngayTra, Guid maYeuCau)
        {
            if (maLuuTru <= 0) throw new ArgumentException("Vui lòng chọn kỳ lưu trú cần thanh toán.");
            if (maYeuCau == Guid.Empty) throw new ArgumentException("Mã yêu cầu không hợp lệ.");
            // Không gửi số tiền từ client. Database tính bằng giá đã lưu lúc nhận phòng.
            return GoiAsync<YeuCauThanhToan>("tao_yeu_cau_thanh_toan", new
            {
                p_ma_luu_tru = maLuuTru,
                p_ngay_tra = ngayTra.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                p_ma_yeu_cau = maYeuCau
            });
        }

        public static Task<YeuCauThanhToan> DocYeuCauAsync(string id)
        {
            return GoiAsync<YeuCauThanhToan>("doc_yeu_cau_thanh_toan", new { p_id = MaHopLe(id) });
        }

        public static Task<YeuCauThanhToan> HuyYeuCauAsync(string id)
        {
            return GoiAsync<YeuCauThanhToan>("huy_yeu_cau_thanh_toan", new { p_id = MaHopLe(id) });
        }

        public static Task<EmailThanhToan> DocEmailAsync(string id)
        {
            return GoiEmailAsync("doc_email_thanh_toan", new { p_yeu_cau_id = MaHopLe(id) });
        }

        public static Task<EmailThanhToan> LuuEmailAsync(string id, string email)
        {
            return GoiEmailAsync("luu_email_thanh_toan", new
            {
                p_yeu_cau_id = MaHopLe(id), p_email = KiemTraEmail(email)
            });
        }

        public static Task<EmailThanhToan> YeuCauGuiLaiEmailAsync(string id, bool xacNhanGuiLai)
        {
            return GoiEmailAsync("yeu_cau_gui_lai_email_thanh_toan", new
            {
                p_yeu_cau_id = MaHopLe(id), p_xac_nhan_gui_lai = xacNhanGuiLai
            });
        }

        public static async Task ThuGuiEmailAsync(string id)
        {
            try
            {
                await HotelSession.SendAsync<object>(HttpMethod.Post, "functions/v1/gui-email-thanh-toan",
                    new { YeuCauId = MaHopLe(id) }).ConfigureAwait(false);
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.ServiceUnavailable
                || ex.StatusCode == HttpStatusCode.NotFound)
            {
                throw new InvalidOperationException("Dịch vụ gửi email chưa sẵn sàng. Quản trị viên cần kiểm tra cấu hình Gmail và Edge Function gửi thư.", ex);
            }
        }

        public static string KiemTraEmail(string email)
        {
            foreach (char kyTu in email ?? "")
                if (kyTu < 32 || kyTu > 126)
                    throw new ArgumentException("Email chỉ được chứa ký tự không dấu, không chứa ký tự xuống dòng.");
            string diaChi = (email ?? "").Trim().ToLowerInvariant();
            if (diaChi == "") return "";
            const string mauEmail = @"^[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+([.][A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*@[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?([.][A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?)+$";
            if (diaChi.Length > 254 || diaChi.IndexOf('@') > 64 || !Regex.IsMatch(diaChi, mauEmail))
                throw new ArgumentException("Email chưa hợp lệ. Nhập một địa chỉ email không dấu, tối đa 254 ký tự.");
            try
            {
                var kiemTra = new MailAddress(diaChi);
                if (kiemTra.Address != diaChi || kiemTra.DisplayName != "") throw new FormatException();
            }
            catch (FormatException) { throw new ArgumentException("Email chưa hợp lệ. Chỉ nhập địa chỉ, không kèm tên người nhận."); }
            return diaChi;
        }

        private static async Task<EmailThanhToan> GoiEmailAsync(string ham, object duLieu)
        {
            try
            {
                return await HotelSession.SendAsync<EmailThanhToan>(HttpMethod.Post,
                    "rest/v1/rpc/" + ham, duLieu).ConfigureAwait(false);
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.NotFound
                && ex.Message.IndexOf("function", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                throw new InvalidOperationException("Chưa có chức năng email thanh toán trên Supabase. Cần triển khai migration 011.", ex);
            }
        }

        private static Guid MaHopLe(string id)
        {
            Guid ma;
            if (!Guid.TryParse(id, out ma) || ma == Guid.Empty)
                throw new ArgumentException("Mã yêu cầu thanh toán không hợp lệ.");
            return ma;
        }

        private static async Task<T> GoiAsync<T>(string ham, object duLieu)
        {
            try
            {
                return await HotelSession.SendAsync<T>(HttpMethod.Post, "rest/v1/rpc/" + ham, duLieu).ConfigureAwait(false);
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.NotFound
                && ex.Message.IndexOf("function", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                throw new InvalidOperationException("Supabase chưa có chức năng thanh toán QR. Cần chạy migration 009 trước khi sử dụng.", ex);
            }
        }
    }
}
