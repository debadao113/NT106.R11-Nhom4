using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using HotelData;
using ChuuongTrinhQuanLyKhachSan.UI;

namespace ChuuongTrinhQuanLyKhachSan
{
    // Chỉ trình bày dữ liệu nhận từ cửa sổ lễ tân, không gọi API hay tự tạo giao dịch.
    public partial class ManHinhKhachQrForm : Form
    {
        private string khoaAnhQr;
        private bool laBanXemThu;
        private bool daHenChinhCoChu;
        private Font fontSoTien;

        public ManHinhKhachQrForm()
        {
            InitializeComponent();
            lblSoTien.SizeChanged += delegate { HenChinhCoChuSoTien(); };
            Shown += delegate { HenChinhCoChuSoTien(); };
        }

        public bool LaBanXemThu
        {
            get { return laBanXemThu; }
            set
            {
                laBanXemThu = value;
                lblXemThu.Visible = value;
                Text = value ? "HotelDesk | Xem thử màn hình khách" : "HotelDesk | Màn hình khách";
            }
        }

        protected override bool ShowWithoutActivation { get { return !LaBanXemThu; } }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public void HienThi(YeuCauThanhToan yeuCau, bool choPhepQuet, string thoiHan)
        {
            if (IsDisposed) return;

            bool daThanhToan = yeuCau?.TrangThai == "da_thanh_toan";
            bool dangCho = yeuCau?.TrangThai == "cho_thanh_toan";
            bool hienQr = dangCho && choPhepQuet && HienAnhQr(yeuCau);
            if (!hienQr) XoaAnhQr();
            anhQr.Visible = hienQr;
            lblMinhHoa.Visible = !hienQr;
            if (hienQr) anhQr.BringToFront();
            else lblMinhHoa.BringToFront();

            string soTien = yeuCau == null ? "— đ" : UiTheme.Money(yeuCau.SoTien);
            if (lblSoTien.Text != soTien) { lblSoTien.Text = soTien; HenChinhCoChuSoTien(); }
            lblPhong.Text = yeuCau == null ? "Thông tin thanh toán sẽ xuất hiện tại đây."
                : "Phòng " + yeuCau.SoPhong + " · " + yeuCau.SoDem + " đêm\r\n"
                    + DinhDangNgay(yeuCau.NgayNhan) + " → " + DinhDangNgay(yeuCau.NgayTra);
            lblNganHang.Text = yeuCau?.TenNganHang ?? "—";
            lblTaiKhoan.Text = yeuCau?.SoTaiKhoan ?? "—";
            lblNguoiNhan.Text = yeuCau?.TenNguoiNhan ?? "—";
            lblNoiDung.Text = hienQr ? yeuCau.MaThanhToan : daThanhToan ? "Đã xác nhận trên máy chủ" : "Vui lòng chờ lễ tân";
            lblThoiHan.Text = hienQr ? thoiHan ?? "" : "";
            lblTrangThai.ForeColor = daThanhToan ? Color.FromArgb(21, 128, 61) : UiTheme.Primary;
            lblMinhHoa.ForeColor = lblTrangThai.ForeColor;

            if (daThanhToan)
            {
                lblQr.Text = "Ngân hàng đã xác nhận";
                lblMinhHoa.Text = "✓\r\nĐÃ THANH TOÁN";
                lblTrangThai.Text = "Cảm ơn quý khách! Đã nhận được thanh toán.";
                lblHuongDan.Text = "Ghi nhận lúc " + DinhDangThoiGian(yeuCau.ThanhToanLuc)
                    + ". Vui lòng liên hệ lễ tân để hoàn tất thủ tục.";
            }
            else if (hienQr)
            {
                lblQr.Text = "QUÉT BẰNG ỨNG DỤNG NGÂN HÀNG";
                lblTrangThai.Text = "Đang chờ thanh toán";
                lblHuongDan.Text = "Kiểm tra đúng người nhận, số tiền và giữ nguyên nội dung chuyển khoản.";
            }
            else if (yeuCau?.TrangThai == "het_han" || yeuCau?.TrangThai == "da_huy")
            {
                bool hetHan = yeuCau.TrangThai == "het_han";
                lblQr.Text = "Không sử dụng mã QR cũ";
                lblMinhHoa.Text = hetHan ? "MÃ QR\r\nĐÃ HẾT HẠN" : "YÊU CẦU\r\nĐÃ HỦY";
                lblMinhHoa.ForeColor = Color.FromArgb(146, 64, 14);
                lblTrangThai.ForeColor = lblMinhHoa.ForeColor;
                lblTrangThai.Text = hetHan ? "Yêu cầu thanh toán đã hết hạn" : "Yêu cầu thanh toán đã hủy";
                lblHuongDan.Text = "Vui lòng chờ lễ tân kiểm tra và tạo yêu cầu mới. Không chuyển theo mã cũ.";
            }
            else
            {
                lblQr.Text = "Mã QR sẽ xuất hiện khi sẵn sàng";
                lblMinhHoa.Text = "VUI LÒNG CHỜ\r\nLỄ TÂN";
                lblTrangThai.Text = "Đang chuẩn bị thông tin thanh toán";
                lblHuongDan.Text = "Vui lòng chờ lễ tân kiểm tra yêu cầu trước khi chuyển khoản.";
            }
        }

        private bool HienAnhQr(YeuCauThanhToan yeuCau)
        {
            string khoaMoi = yeuCau.Id + "|" + yeuCau.NoiDungQr;
            if (khoaAnhQr == khoaMoi && anhQr.Image != null) return true;
            try
            {
                var anhMoi = TaoAnhQr.Tao(yeuCau.NoiDungQr);
                XoaAnhQr();
                anhQr.Image = anhMoi;
                khoaAnhQr = khoaMoi;
                return true;
            }
            catch (ArgumentException) { return false; }
        }

        private void XoaAnhQr()
        {
            var anhCu = anhQr?.Image;
            if (anhQr != null) anhQr.Image = null;
            anhCu?.Dispose();
            khoaAnhQr = null;
        }

        private void HenChinhCoChuSoTien()
        {
            if (daHenChinhCoChu || IsDisposed || !IsHandleCreated) return;
            daHenChinhCoChu = true;
            // Chờ TableLayoutPanel đặt xong kích thước rồi mới đổi Font, tránh lặp Layout.
            try
            {
                BeginInvoke(new Action(() =>
                {
                    daHenChinhCoChu = false;
                    if (!IsDisposed) ChinhCoChuSoTien();
                }));
            }
            catch (InvalidOperationException) { daHenChinhCoChu = false; }
        }

        private void ChinhCoChuSoTien()
        {
            if (lblSoTien.ClientSize.Width <= 0) return;
            float coChu = 36F;
            while (coChu > 18F)
            {
                using (var fontThu = new Font("Segoe UI", coChu, FontStyle.Bold))
                {
                    var kichThuoc = TextRenderer.MeasureText(lblSoTien.Text, fontThu, new Size(int.MaxValue, int.MaxValue),
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    if (kichThuoc.Width <= lblSoTien.ClientSize.Width - 8
                        && kichThuoc.Height <= lblSoTien.ClientSize.Height) break;
                }
                coChu -= 1F;
            }
            if (Math.Abs(lblSoTien.Font.SizeInPoints - coChu) < 0.1F) return;
            var fontCu = fontSoTien;
            fontSoTien = new Font("Segoe UI", coChu, FontStyle.Bold);
            lblSoTien.Font = fontSoTien;
            fontCu?.Dispose();
        }

        private static string DinhDangNgay(string ngay)
        {
            DateTime giaTri;
            return DateTime.TryParse(ngay, CultureInfo.InvariantCulture, DateTimeStyles.None, out giaTri)
                ? giaTri.ToString("dd/MM/yyyy") : ngay;
        }

        private static string DinhDangThoiGian(string thoiGian)
        {
            DateTimeOffset giaTri;
            return DateTimeOffset.TryParse(thoiGian, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out giaTri)
                ? giaTri.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm:ss") + " (GMT+7)"
                : "theo thông báo ngân hàng";
        }
    }
}
