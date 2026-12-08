using System;
using System.Drawing;
using QRCoder;

namespace HotelData
{
    internal static class TaoAnhQr
    {
        // Chỉ vẽ chuỗi VietQR do server trả về, không tính lại số tiền ở client.
        // Bên gọi sở hữu Bitmap trả về và cần Dispose khi thay ảnh hoặc đóng Form.
        public static Bitmap Tao(string noiDung)
        {
            if (string.IsNullOrWhiteSpace(noiDung) || noiDung.Length > 1024
                || !noiDung.StartsWith("000201", StringComparison.Ordinal))
                throw new ArgumentException("Nội dung VietQR chưa hợp lệ. Vui lòng tải lại yêu cầu thanh toán.", nameof(noiDung));

            using (var boTao = new QRCodeGenerator())
            using (var duLieu = boTao.CreateQrCode(noiDung, QRCodeGenerator.ECCLevel.Q))
            using (var anhQr = new QRCode(duLieu))
            {
                // Giữ vùng trắng quanh mã để ứng dụng ngân hàng nhận dạng dễ hơn.
                return anhQr.GetGraphic(8, Color.Black, Color.White, drawQuietZones: true);
            }
        }
    }
}
