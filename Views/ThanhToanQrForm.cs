using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;
using ChuuongTrinhQuanLyKhachSan.UI;

namespace ChuuongTrinhQuanLyKhachSan
{
    public partial class ThanhToanQrForm : Form
    {
        private readonly Timer dongHo = new Timer { Interval = 1000 };
        private readonly Timer taiDinhKy = new Timer { Interval = 15000 };
        private readonly Timer gomThongBao = new Timer { Interval = 300 };
        private readonly Stopwatch thoiGianDaQua = new Stopwatch();
        private Guid maYeuCau = Guid.NewGuid();
        private int maLuuTru;
        private DateTime ngayTra;
        private long phienMo;
        private YeuCauThanhToan yeuCau;
        private DateTimeOffset gioMayChu, hetHanLuc;
        private bool dangTai, canTaiLai, coDuLieuThoiGian, daHenDocHetHan;

        public ThanhToanQrForm()
        {
            InitializeComponent();
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
            phienMo = HotelSession.PhienHienTai;
            KhoiTaoEmail();
            Shown += async delegate
            {
                if (maLuuTru <= 0) { lblTrangThai.Text = "Chọn một lượt lưu trú để tạo yêu cầu thanh toán."; return; }
                await TaiLaiAsync();
            };
            btnTaiLai.Click += async delegate { await TaiLaiAsync(); };
            btnTaoMoi.Click += async delegate
            {
                if (yeuCau == null || (yeuCau.TrangThai != "het_han" && yeuCau.TrangThai != "da_huy")) return;
                yeuCau = null;
                maYeuCau = Guid.NewGuid();
                XoaAnhQr();
                DongBoEmailTheoYeuCau();
                await TaiLaiAsync();
            };
            btnHuy.Click += async delegate { await HuyAsync(); };
            btnDong.Click += delegate { Close(); };
            btnManHinhKhach.Click += delegate { BatTatManHinhKhach(); };
            FormClosed += delegate { DongManHinhKhach(); };
            dongHo.Tick += delegate { CapNhatDemNguoc(); };
            taiDinhKy.Tick += delegate { HenTaiLai(); };
            gomThongBao.Tick += async delegate { gomThongBao.Stop(); await TaiLaiAsync(); };
            HotelSession.DataChanged += DuLieuThayDoi;
            HotelSession.RealtimeChanged += RealtimeThayDoi;
            HotelSession.AuthenticationLost += KiemTraPhien;
            HotelSession.Authenticated += KiemTraPhien;
            Disposed += delegate
            {
                HotelSession.DataChanged -= DuLieuThayDoi;
                HotelSession.RealtimeChanged -= RealtimeThayDoi;
                HotelSession.AuthenticationLost -= KiemTraPhien;
                HotelSession.Authenticated -= KiemTraPhien;
                dongHo.Dispose();
                taiDinhKy.Dispose();
                gomThongBao.Dispose();
                HuyEmail();
                DongManHinhKhach();
                XoaAnhQr();
            };
            dongHo.Start();
            taiDinhKy.Start();
            HienGhiChu(null);
            CapNhatNut();
        }

        public ThanhToanQrForm(int maLuuTru, DateTime ngayTra) : this()
        {
            this.maLuuTru = maLuuTru;
            this.ngayTra = ngayTra.Date;
        }

        private bool PhienHopLe => phienMo == HotelSession.PhienHienTai && HotelSession.CurrentAccount?.LaNhanVien == true;
        private bool DaThanhToan => yeuCau?.TrangThai == "da_thanh_toan";

        private void DangLenGiaoDien(Action thaoTac)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { if (!IsDisposed) thaoTac(); })); }
            catch (InvalidOperationException) { }
        }

        private void KiemTraPhien()
        {
            DangLenGiaoDien(() => { if (!PhienHopLe) { XoaAnhQr(); Close(); } });
        }

        private void DuLieuThayDoi(string chuDe)
        {
            if (chuDe != "PAYMENTS_CHANGED") return;
            HenTaiLai();
            DangLenGiaoDien(DongBoEmailTheoYeuCau);
        }
        private void RealtimeThayDoi() { DangLenGiaoDien(HienKetNoi); }

        private void HenTaiLai()
        {
            DangLenGiaoDien(() =>
            {
                if (!Visible || !PhienHopLe || maLuuTru <= 0) return;
                // Sau lỗi tạo không tự gửi lại: người dùng chủ động thử lại cùng mã yêu cầu.
                if (yeuCau == null) return;
                if (dangTai) canTaiLai = true;
                else if (!gomThongBao.Enabled) gomThongBao.Start();
            });
        }

        private async Task TaiLaiAsync()
        {
            if (IsDisposed || !PhienHopLe || maLuuTru <= 0) return;
            if (dangTai) { canTaiLai = true; return; }
            dangTai = true;
            gomThongBao.Stop();
            CapNhatNut();
            try
            {
                do
                {
                    canTaiLai = false;
                    if (DaThanhToan) lblKetNoi.Text = "Đang kiểm tra lại thông tin xác nhận...";
                    else lblTrangThai.Text = yeuCau == null ? "Đang tạo yêu cầu thanh toán..." : "Đang kiểm tra yêu cầu...";
                    var ketQua = yeuCau == null
                        ? await DichVuThanhToan.TaoYeuCauAsync(maLuuTru, ngayTra, maYeuCau)
                        : await DichVuThanhToan.DocYeuCauAsync(yeuCau.Id);
                    if (IsDisposed || !PhienHopLe) return;
                    if (ketQua == null) throw new InvalidOperationException("Chưa nhận được thông tin yêu cầu thanh toán.");
                    if (DaThanhToan && ketQua.TrangThai != "da_thanh_toan")
                        throw new InvalidOperationException("Trạng thái máy chủ chưa nhất quán. Liên hệ quản trị viên để đối soát.");
                    yeuCau = ketQua;
                    HienYeuCau();
                } while (canTaiLai && !IsDisposed && PhienHopLe);
            }
            catch (Exception ex)
            {
                if (IsDisposed || !PhienHopLe) return;
                XoaAnhQr();
                if (DaThanhToan)
                {
                    // Lỗi tải lại không xóa bằng chứng thanh toán đã được server trả về.
                    HienKetNoi();
                    HienGhiChu("Chưa kiểm tra lại được. Thông tin xác nhận trước đó được giữ nguyên. " + ex.Message);
                }
                else lblTrangThai.Text = ex.Message + " Bấm Tải lại để kiểm tra; thao tác thử lại giữ nguyên mã yêu cầu.";
            }
            finally
            {
                dangTai = false;
                if (!IsDisposed) CapNhatNut();
            }
        }

        private void HienYeuCau()
        {
            lblSoTien.Text = UiTheme.Money(yeuCau.SoTien);
            lblTomTat.Text = "Phòng " + yeuCau.SoPhong + "  ·  " + yeuCau.SoDem + " đêm × " + UiTheme.Money(yeuCau.DonGia);
            lblNgay.Text = DinhDangNgay(yeuCau.NgayNhan) + " → " + DinhDangNgay(yeuCau.NgayTra);
            txtNganHang.Text = yeuCau.TenNganHang + " (" + yeuCau.MaNganHang + ")";
            txtTaiKhoan.Text = yeuCau.SoTaiKhoan;
            txtNguoiNhan.Text = yeuCau.TenNguoiNhan;
            txtNoiDung.Text = yeuCau.MaThanhToan;
            coDuLieuThoiGian = DateTimeOffset.TryParse(yeuCau.GioMayChu, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out gioMayChu)
                && DateTimeOffset.TryParse(yeuCau.HetHanLuc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out hetHanLuc);
            thoiGianDaQua.Restart();
            daHenDocHetHan = false;
            XoaAnhQr();
            anhQr.Visible = !DaThanhToan;
            txtXacNhan.Visible = DaThanhToan;
            lblQr.Text = DaThanhToan ? "Thanh toán đã được xác nhận" : "Quét bằng ứng dụng ngân hàng";
            if (DaThanhToan)
            {
                txtXacNhan.Text = "ĐÃ NHẬN TIỀN\r\n\r\n"
                    + "Số tiền: " + UiTheme.Money(yeuCau.SoTien) + "\r\n\r\n"
                    + "Ngân hàng ghi nhận lúc:\r\n" + DinhDangThoiGian(yeuCau.ThanhToanLuc) + "\r\n\r\n"
                    + "Mã giao dịch:\r\n" + (string.IsNullOrWhiteSpace(yeuCau.MaGiaoDich) ? "Chưa có thông tin" : yeuCau.MaGiaoDich);
                txtXacNhan.BringToFront();
                dongHo.Stop();
                taiDinhKy.Stop();
                gomThongBao.Stop();
                canTaiLai = false;
            }
            else if (yeuCau.TrangThai == "cho_thanh_toan" && coDuLieuThoiGian && hetHanLuc > gioMayChu)
            {
                anhQr.BringToFront();
                anhQr.Image = TaoAnhQr.Tao(yeuCau.NoiDungQr);
            }
            lblTrangThai.Text = yeuCau.TrangThai == "cho_thanh_toan"
                ? "Đang chờ nhận tiền. Ứng dụng sẽ cập nhật khi có xác nhận hợp lệ."
                : TenTrangThai(yeuCau.TrangThai);
            lblLuuY.Text = DaThanhToan
                ? "Đã ghi nhận tiền phòng. Hoàn tất trả phòng và các khoản dịch vụ tại quầy."
                : "Kiểm tra ngân hàng, số tài khoản, người nhận và số tiền trước khi xác nhận trên ứng dụng ngân hàng.";
            HienGhiChu(yeuCau.GhiChuThanhToan);
            CapNhatDemNguoc();
            HienKetNoi();
            DongBoEmailTheoYeuCau();
        }

        private void CapNhatDemNguoc()
        {
            CapNhatThoiHan();
            DongBoManHinhKhach();
        }

        private void CapNhatThoiHan()
        {
            if (yeuCau == null) return;
            if (DaThanhToan) { lblHetHan.Text = "Thông tin do máy chủ xác nhận."; return; }
            if (yeuCau.TrangThai != "cho_thanh_toan") { lblHetHan.Text = TenTrangThai(yeuCau.TrangThai); return; }
            if (!coDuLieuThoiGian) { XoaAnhQr(); lblHetHan.Text = "Chưa xác định được thời hạn. Hãy tải lại."; return; }
            var conLai = hetHanLuc - gioMayChu - thoiGianDaQua.Elapsed;
            if (conLai <= TimeSpan.Zero)
            {
                XoaAnhQr();
                lblHetHan.Text = "Yêu cầu hết hạn trong app. Không sử dụng QR cũ.";
                btnHuy.Enabled = false;
                // Đọc lại để server chuyển trạng thái hết hạn trước khi cho tạo mã mới.
                if (!daHenDocHetHan && !dangTai && !gomThongBao.Enabled)
                {
                    daHenDocHetHan = true;
                    gomThongBao.Start();
                }
                return;
            }
            int soGiay = (int)Math.Ceiling(conLai.TotalSeconds);
            lblHetHan.Text = "Thời gian còn lại: " + (soGiay / 60).ToString("00") + ":" + (soGiay % 60).ToString("00");
        }

        private async Task HuyAsync()
        {
            if (dangTai || !PhienHopLe || yeuCau?.TrangThai != "cho_thanh_toan") return;
            if (MessageBox.Show(this, "Hủy yêu cầu và ngừng sử dụng mã QR này?", "Hủy yêu cầu",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            dangTai = true;
            XoaAnhQr();
            CapNhatNut();
            try
            {
                var ketQua = await DichVuThanhToan.HuyYeuCauAsync(yeuCau.Id);
                if (IsDisposed || !PhienHopLe) return;
                yeuCau = ketQua ?? throw new InvalidOperationException("Chưa đọc được trạng thái sau khi hủy.");
                HienYeuCau();
            }
            catch (Exception ex) { if (!IsDisposed && PhienHopLe) lblTrangThai.Text = ex.Message + " Hãy tải lại để kiểm tra."; }
            finally
            {
                dangTai = false;
                if (!IsDisposed) { CapNhatNut(); if (canTaiLai) HenTaiLai(); }
            }
        }

        private void CapNhatNut()
        {
            btnTaiLai.Enabled = !dangTai && maLuuTru > 0 && PhienHopLe;
            btnHuy.Enabled = !dangTai && PhienHopLe && yeuCau?.TrangThai == "cho_thanh_toan";
            btnTaoMoi.Enabled = !dangTai && PhienHopLe && (yeuCau?.TrangThai == "het_han" || yeuCau?.TrangThai == "da_huy");
            CapNhatNutManHinhKhach();
        }

        private void HienGhiChu(string ghiChu)
        {
            // Ghi chú thử nghiệm/sai số tiền không được đổi trạng thái thành đã thanh toán.
            bool coGhiChu = !string.IsNullOrWhiteSpace(ghiChu);
            lblGhiChu.Text = coGhiChu ? "Đối soát: " + ghiChu.Trim() : "";
            lblGhiChu.Visible = coGhiChu;
            boCuc.RowStyles[5].Height = coGhiChu ? 50F : 0F;
        }

        private void HienKetNoi()
        {
            lblKetNoi.Text = DaThanhToan ? "Đã lưu xác nhận trên máy chủ · Có thể đóng cửa sổ"
                : HotelSession.RealtimeDaKetNoi ? "Đồng bộ trực tiếp · Kiểm tra lại mỗi 15 giây" : "Tự kiểm tra trạng thái mỗi 15 giây";
        }
        private void XoaAnhQr()
        {
            var anhCu = anhQr.Image;
            anhQr.Image = null;
            anhCu?.Dispose();
            DongBoManHinhKhach();
        }
        private static string DinhDangNgay(string ngay) { DateTime giaTri; return DateTime.TryParse(ngay, out giaTri) ? giaTri.ToString("dd/MM/yyyy") : ngay; }
        private static string DinhDangThoiGian(string thoiGian)
        {
            DateTimeOffset giaTri;
            return DateTimeOffset.TryParse(thoiGian, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out giaTri)
                ? giaTri.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.GetCultureInfo("vi-VN")) + " (GMT+7)"
                : "Chưa có thông tin";
        }
        private static string TenTrangThai(string ma)
        {
            switch (ma)
            {
                case "da_thanh_toan": return "Đã thanh toán.";
                case "het_han": return "Yêu cầu đã hết hạn. Không sử dụng QR cũ.";
                case "da_huy": return "Yêu cầu đã hủy. Không sử dụng QR cũ.";
                default: return "Chưa xác định được trạng thái. Hãy tải lại.";
            }
        }
    }
}
