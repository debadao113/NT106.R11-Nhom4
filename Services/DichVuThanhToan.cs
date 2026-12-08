using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace HotelData
{
    internal static class DichVuThanhToan
    {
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
