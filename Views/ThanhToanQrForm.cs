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
                await TaiLaiAsync();
            };
            btnHuy.Click += async delegate { await HuyAsync(); };
            btnDong.Click += delegate { Close(); };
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
                XoaAnhQr();
            };
            dongHo.Start();
            taiDinhKy.Start();
            CapNhatNut();
        }

        public ThanhToanQrForm(int maLuuTru, DateTime ngayTra) : this()
        {
            this.maLuuTru = maLuuTru;
            this.ngayTra = ngayTra.Date;
        }

        private bool PhienHopLe => phienMo == HotelSession.PhienHienTai && HotelSession.CurrentAccount?.LaNhanVien == true;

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

        private void DuLieuThayDoi(string chuDe) { if (chuDe == "PAYMENTS_CHANGED") HenTaiLai(); }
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
                    lblTrangThai.Text = yeuCau == null ? "Đang tạo yêu cầu thanh toán..." : "Đang kiểm tra yêu cầu...";
                    var ketQua = yeuCau == null
                        ? await DichVuThanhToan.TaoYeuCauAsync(maLuuTru, ngayTra, maYeuCau)
                        : await DichVuThanhToan.DocYeuCauAsync(yeuCau.Id);
                    if (IsDisposed || !PhienHopLe) return;
                    if (ketQua == null) throw new InvalidOperationException("Chưa nhận được thông tin yêu cầu thanh toán.");
                    yeuCau = ketQua;
                    HienYeuCau();
                } while (canTaiLai && !IsDisposed && PhienHopLe);
            }
            catch (Exception ex)
            {
                if (IsDisposed || !PhienHopLe) return;
                XoaAnhQr();
                lblTrangThai.Text = ex.Message + " Bấm Tải lại để kiểm tra; thao tác thử lại giữ nguyên mã yêu cầu.";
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
            if (yeuCau.TrangThai == "cho_thanh_toan" && coDuLieuThoiGian && hetHanLuc > gioMayChu)
                anhQr.Image = TaoAnhQr.Tao(yeuCau.NoiDungQr);
            lblTrangThai.Text = yeuCau.TrangThai == "cho_thanh_toan"
                ? "Đang chờ thanh toán. Quét QR chưa xác nhận đã trả tiền."
                : TenTrangThai(yeuCau.TrangThai);
            CapNhatDemNguoc();
            HienKetNoi();
        }

        private void CapNhatDemNguoc()
        {
            if (yeuCau == null) return;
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
        }

        private void HienKetNoi() { lblKetNoi.Text = HotelSession.RealtimeDaKetNoi ? "Đồng bộ trực tiếp · Kiểm tra lại mỗi 15 giây" : "Tự kiểm tra trạng thái mỗi 15 giây"; }
        private void XoaAnhQr() { var anhCu = anhQr.Image; anhQr.Image = null; anhCu?.Dispose(); }
        private static string DinhDangNgay(string ngay) { DateTime giaTri; return DateTime.TryParse(ngay, out giaTri) ? giaTri.ToString("dd/MM/yyyy") : ngay; }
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
