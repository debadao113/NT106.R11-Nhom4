using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ChuuongTrinhQuanLyKhachSan.UI;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    public partial class QuanLyTaiKhoanForm : Form
    {
        private List<StaffAccount> danhSach = new List<StaffAccount>();
        private AdminRegistration yeuCauDangTao;
        private bool dangThucHien;

        public QuanLyTaiKhoanForm()
        {
            InitializeComponent();
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
            UiTheme.StyleGrid(bangTaiKhoan);
            bangTaiKhoan.AutoGenerateColumns = false;
            cboQuyen.SelectedIndex = 0;
            btnTao.Click += async delegate { await TaoTaiKhoanAsync(); };
            btnTaiLai.Click += async delegate { await TaiLaiAsync(); };
            btnKhoa.Click += async delegate { await DatTrangThaiAsync(false); };
            btnMoKhoa.Click += async delegate { await DatTrangThaiAsync(true); };
            txtTimKiem.TextChanged += delegate { LocDanhSach(); };
            bangTaiKhoan.SelectionChanged += delegate { CapNhatNut(); };
            bangTaiKhoan.CellFormatting += DinhDangTaiKhoan;
            foreach (var oNhap in new[] { txtTaiKhoan, txtTenHienThi, txtMatKhau, txtXacNhan })
                oNhap.TextChanged += delegate { XoaYeuCauDangTao(); };
            cboQuyen.SelectedIndexChanged += delegate { XoaYeuCauDangTao(); };
            Shown += async delegate { await TaiLaiAsync(); };
            FormClosing += delegate (object sender, FormClosingEventArgs e)
            {
                // Tránh gửi lặp khi đóng rồi mở lại cửa sổ giữa một lần ghi.
                if (dangThucHien) e.Cancel = true;
            };
            CapNhatNut();
        }

        private bool CoQuyenQuanTri => HotelSession.CurrentAccount?.IsAdmin == true;
        private StaffAccount TaiKhoanDangChon => bangTaiKhoan.CurrentRow?.DataBoundItem as StaffAccount;

        private void XoaYeuCauDangTao()
        {
            if (yeuCauDangTao != null) yeuCauDangTao.Password = null;
            yeuCauDangTao = null;
        }

        private void CapNhatNut()
        {
            bool duocThaoTac = !dangThucHien && CoQuyenQuanTri;
            btnTao.Enabled = btnTaiLai.Enabled = duocThaoTac;
            txtTaiKhoan.Enabled = txtTenHienThi.Enabled = txtMatKhau.Enabled = txtXacNhan.Enabled = duocThaoTac;
            cboQuyen.Enabled = duocThaoTac;
            txtTimKiem.Enabled = bangTaiKhoan.Enabled = !dangThucHien;
            var chon = TaiKhoanDangChon;
            btnKhoa.Enabled = duocThaoTac && chon != null && chon.IsActive
                && chon.UserId != HotelSession.CurrentAccount?.UserId;
            btnMoKhoa.Enabled = duocThaoTac && chon != null && !chon.IsActive;
        }

        private async Task TaiDanhSachAsync()
        {
            var ketQua = await AccountService.GetAccountsAsync();
            if (IsDisposed) return;
            danhSach = ketQua ?? new List<StaffAccount>();
            LocDanhSach();
        }

        private void LocDanhSach()
        {
            string tuKhoa = txtTimKiem.Text.Trim();
            bangTaiKhoan.DataSource = danhSach.Where(taiKhoan => string.IsNullOrEmpty(tuKhoa)
                || ((taiKhoan.Email ?? "") + " " + (taiKhoan.DisplayName ?? "") + " "
                    + LoginIdentity.DisplayName(taiKhoan.Email ?? "")).IndexOf(tuKhoa, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            CapNhatNut();
        }

        private async Task TaiLaiAsync()
        {
            if (dangThucHien) return;
            if (!CoQuyenQuanTri) { lblTrangThai.Text = "Chỉ admin được quản lý tài khoản."; CapNhatNut(); return; }
            dangThucHien = true;
            CapNhatNut();
            lblTrangThai.Text = "Đang tải tài khoản...";
            try
            {
                await TaiDanhSachAsync();
                if (!IsDisposed) lblTrangThai.Text = "Đã tải " + danhSach.Count + " tài khoản. Chọn một dòng để khóa hoặc mở khóa.";
            }
            catch (Exception ex) { if (!IsDisposed) lblTrangThai.Text = ex.Message; }
            finally { dangThucHien = false; if (!IsDisposed) CapNhatNut(); }
        }

        private async Task TaoTaiKhoanAsync()
        {
            if (dangThucHien || !CoQuyenQuanTri) return;
            if (string.IsNullOrWhiteSpace(txtTaiKhoan.Text) || string.IsNullOrWhiteSpace(txtTenHienThi.Text)
                || txtMatKhau.Text.Length < 6 || txtMatKhau.Text != txtXacNhan.Text || cboQuyen.SelectedIndex < 0)
            {
                lblTrangThai.Text = "Nhập tài khoản, tên hiển thị, mật khẩu ít nhất 6 ký tự và xác nhận trùng khớp.";
                return;
            }
            if (yeuCauDangTao == null)
                yeuCauDangTao = new AdminRegistration
                {
                    UsernameOrEmail = txtTaiKhoan.Text.Trim(), DisplayName = txtTenHienThi.Text.Trim(),
                    Password = txtMatKhau.Text, Quyen = cboQuyen.SelectedIndex == 0 ? "admin" : "receptionist",
                    RequestId = Guid.NewGuid().ToString()
                };
            // Giữ nguyên RequestId khi kết quả ghi chưa rõ và đầu vào chưa đổi.
            dangThucHien = true;
            CapNhatNut();
            lblTrangThai.Text = "Đang tạo tài khoản...";
            try
            {
                await AccountService.TaoTaiKhoanAsync(yeuCauDangTao);
                if (IsDisposed) return;
                XoaYeuCauDangTao();
                txtMatKhau.Clear();
                txtXacNhan.Clear();
                lblTrangThai.Text = "Đã tạo tài khoản. Có thể đăng nhập tại màn hình đăng nhập.";
                try { await TaiDanhSachAsync(); }
                catch { if (!IsDisposed) lblTrangThai.Text += " Chưa tải được danh sách; bấm Tải lại để kiểm tra."; }
            }
            catch (Exception ex) { if (!IsDisposed) lblTrangThai.Text = ex.Message + " Nếu lỗi mạng, tải lại danh sách trước khi tạo lại."; }
            finally { dangThucHien = false; if (!IsDisposed) CapNhatNut(); }
        }

        private async Task DatTrangThaiAsync(bool hoatDong)
        {
            if (dangThucHien || !CoQuyenQuanTri) return;
            var chon = TaiKhoanDangChon;
            if (chon == null) { lblTrangThai.Text = "Chọn một tài khoản trong danh sách."; return; }
            if (!hoatDong && chon.UserId == HotelSession.CurrentAccount.UserId)
            {
                lblTrangThai.Text = "Không thể tự khóa tài khoản đang sử dụng.";
                return;
            }
            string hanhDong = hoatDong ? "Mở khóa" : "Khóa";
            if (MessageBox.Show(this, hanhDong + " tài khoản \"" + chon.DisplayName + "\"?",
                "Xác nhận " + hanhDong.ToLowerInvariant(), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            dangThucHien = true;
            CapNhatNut();
            lblTrangThai.Text = "Đang cập nhật trạng thái...";
            try
            {
                await AccountService.DatTrangThaiTaiKhoanAsync(chon.UserId, hoatDong);
                if (IsDisposed) return;
                lblTrangThai.Text = "Đã " + hanhDong.ToLowerInvariant() + " tài khoản.";
                try { await TaiDanhSachAsync(); }
                catch { if (!IsDisposed) lblTrangThai.Text += " Bấm Tải lại để xem danh sách mới."; }
            }
            catch (Exception ex) { if (!IsDisposed) lblTrangThai.Text = ex.Message; }
            finally { dangThucHien = false; if (!IsDisposed) CapNhatNut(); }
        }

        private void DinhDangTaiKhoan(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string cot = bangTaiKhoan.Columns[e.ColumnIndex].DataPropertyName;
            if (cot == "Email")
            {
                e.Value = LoginIdentity.DisplayName(Convert.ToString(e.Value));
                e.FormattingApplied = true;
            }
            else if (cot == "Role")
            {
                string quyen = Convert.ToString(e.Value);
                e.Value = quyen == "admin" ? "Admin" : quyen == "receptionist" ? "Lễ tân" : quyen == "customer" ? "Khách hàng" : "Không xác định";
                e.FormattingApplied = true;
            }
            else if (cot == "IsActive")
            {
                e.Value = Convert.ToBoolean(e.Value) ? "Hoạt động" : "Đã khóa";
                e.FormattingApplied = true;
            }
        }
    }
}
