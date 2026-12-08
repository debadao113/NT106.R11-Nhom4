using System;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    public partial class CauHinhThanhToanForm : Form
    {
        private readonly long phienMo;
        private bool dangTai;

        public CauHinhThanhToanForm()
        {
            InitializeComponent();
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
            phienMo = HotelSession.PhienHienTai;
            Shown += async delegate { await DocCauHinhAsync(); };
            btnTaiLai.Click += async delegate { await DocCauHinhAsync(); };
            btnLuu.Click += async delegate { await LuuCauHinhAsync(); };
            btnDong.Click += delegate { Close(); };
            HotelSession.AuthenticationLost += KiemTraQuyen;
            HotelSession.Authenticated += KiemTraQuyen;
            Disposed += delegate
            {
                HotelSession.AuthenticationLost -= KiemTraQuyen;
                HotelSession.Authenticated -= KiemTraQuyen;
            };
            CapNhatNut();
        }

        private bool CoQuyen => phienMo == HotelSession.PhienHienTai && HotelSession.CurrentAccount?.IsAdmin == true;

        private void KiemTraQuyen()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { if (!IsDisposed && !CoQuyen) Close(); })); }
            catch (InvalidOperationException) { }
        }

        private void CapNhatNut()
        {
            bool choPhep = !dangTai && CoQuyen;
            btnLuu.Enabled = btnTaiLai.Enabled = choPhep;
            txtMaNganHang.Enabled = txtTenNganHang.Enabled = txtSoTaiKhoan.Enabled = txtTenNguoiNhan.Enabled = choPhep;
            chkDangBat.Enabled = choPhep;
        }

        private async Task DocCauHinhAsync()
        {
            if (dangTai || IsDisposed || !CoQuyen) return;
            dangTai = true;
            CapNhatNut();
            lblTrangThai.Text = "Đang tải cấu hình nhận tiền...";
            try
            {
                var cauHinh = await DichVuThanhToan.DocCauHinhAsync();
                if (IsDisposed || !CoQuyen) return;
                if (cauHinh == null) throw new InvalidOperationException("Chưa đọc được cấu hình thanh toán.");
                chkDangBat.Checked = cauHinh.DangBat;
                txtMaNganHang.Text = cauHinh.MaNganHang ?? "";
                txtTenNganHang.Text = cauHinh.TenNganHang ?? "";
                txtSoTaiKhoan.Text = cauHinh.SoTaiKhoan ?? "";
                txtTenNguoiNhan.Text = cauHinh.TenNguoiNhan ?? "";
                lblTrangThai.Text = cauHinh.DangBat ? "Đã bật tạo yêu cầu VietQR." : "Chưa bật tạo yêu cầu VietQR. Điền tài khoản nhận tiền trước khi bật.";
            }
            catch (Exception ex) { if (!IsDisposed && CoQuyen) lblTrangThai.Text = ex.Message; }
            finally { dangTai = false; if (!IsDisposed) CapNhatNut(); }
        }

        private async Task LuuCauHinhAsync()
        {
            if (dangTai || IsDisposed || !CoQuyen) return;
            var cauHinh = new CauHinhThanhToan
            {
                DangBat = chkDangBat.Checked,
                MaNganHang = txtMaNganHang.Text.Trim(),
                TenNganHang = txtTenNganHang.Text.Trim(),
                SoTaiKhoan = txtSoTaiKhoan.Text.Trim(),
                TenNguoiNhan = txtTenNguoiNhan.Text.Trim().ToUpperInvariant()
            };
            if (cauHinh.DangBat)
            {
                if (!Regex.IsMatch(cauHinh.MaNganHang, "^[0-9]{6}$")) { BaoLoi("Mã BIN ngân hàng cần đúng 6 chữ số.", txtMaNganHang); return; }
                if (cauHinh.TenNganHang.Length < 2 || cauHinh.TenNganHang.Length > 100) { BaoLoi("Tên ngân hàng cần từ 2 đến 100 ký tự.", txtTenNganHang); return; }
                if (!Regex.IsMatch(cauHinh.SoTaiKhoan, "^[0-9]{6,19}$")) { BaoLoi("Số tài khoản cần từ 6 đến 19 chữ số.", txtSoTaiKhoan); return; }
                if (!Regex.IsMatch(cauHinh.TenNguoiNhan, "^[A-Z0-9 ]{5,50}$")) { BaoLoi("Tên người nhận cần 5–50 ký tự, in hoa không dấu; chỉ gồm chữ, số và khoảng trắng.", txtTenNguoiNhan); return; }
            }
            if (MessageBox.Show(this, "Lưu thay đổi cấu hình sẽ hủy các yêu cầu QR đang chờ dùng cấu hình cũ. Tiếp tục?",
                "Cấu hình tài khoản nhận tiền", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            dangTai = true;
            CapNhatNut();
            lblTrangThai.Text = "Đang lưu cấu hình...";
            try
            {
                await DichVuThanhToan.LuuCauHinhAsync(cauHinh);
                if (IsDisposed || !CoQuyen) return;
                txtTenNguoiNhan.Text = cauHinh.TenNguoiNhan;
                lblTrangThai.Text = "Đã lưu cấu hình nhận tiền. Hãy kiểm tra thông tin trước khi dùng QR.";
            }
            catch (Exception ex) { if (!IsDisposed && CoQuyen) lblTrangThai.Text = ex.Message + " Tải lại để kiểm tra kết quả trước khi lưu lại."; }
            finally { dangTai = false; if (!IsDisposed) CapNhatNut(); }
        }

        private void BaoLoi(string noiDung, Control oNhap) { lblTrangThai.Text = noiDung; oNhap.Focus(); }
    }
}
