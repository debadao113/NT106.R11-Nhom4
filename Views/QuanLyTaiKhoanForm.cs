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
        private bool canTaiLai;
        private bool daTaiDanhSach;
        private readonly Timer gomThongBao = new Timer { Interval = 300 };
        private readonly Timer doiSoat = new Timer { Interval = 15000 };

        public QuanLyTaiKhoanForm()
        {
            InitializeComponent();
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime)
            {
                Disposed += delegate { gomThongBao.Dispose(); doiSoat.Dispose(); };
                return;
            }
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
            cboQuyen.SelectedIndexChanged += delegate { XoaYeuCauDangTao(); HienHuongDanTaoTaiKhoan(); };
            Shown += async delegate { await TaiLaiAsync(); };
            FormClosing += delegate (object sender, FormClosingEventArgs e)
            {
                // Tránh gửi lặp khi đóng rồi mở lại cửa sổ giữa một lần ghi.
                if (dangThucHien && CoQuyenQuanTri) e.Cancel = true;
            };
            gomThongBao.Tick += async delegate { gomThongBao.Stop(); await TaiLaiAsync(); };
            doiSoat.Tick += delegate { HenTaiLai(); };
            HotelSession.DataChanged += DuLieuThayDoi;
            HotelSession.RealtimeChanged += RealtimeThayDoi;
            HotelSession.AuthenticationLost += KiemTraQuyen;
            HotelSession.Authenticated += KiemTraQuyen;
            Disposed += delegate
            {
                HotelSession.DataChanged -= DuLieuThayDoi;
                HotelSession.RealtimeChanged -= RealtimeThayDoi;
                HotelSession.AuthenticationLost -= KiemTraQuyen;
                HotelSession.Authenticated -= KiemTraQuyen;
                gomThongBao.Dispose();
                doiSoat.Dispose();
                XoaYeuCauDangTao();
            };
            doiSoat.Interval = HotelSession.RealtimeDaKetNoi ? 60000 : 15000;
            doiSoat.Start();
            CapNhatNut();
        }

        private bool CoQuyenQuanTri => HotelSession.CurrentAccount?.IsAdmin == true;
        private bool TaoTaiKhoanKhach => cboQuyen.SelectedIndex == 2;
        private StaffAccount TaiKhoanDangChon => bangTaiKhoan.CurrentRow?.DataBoundItem as StaffAccount;

        private void HienHuongDanTaoTaiKhoan()
        {
            lblTaiKhoan.Text = TaoTaiKhoanKhach ? "Email khách hàng" : "Tên tài khoản hoặc email";
            txtTaiKhoan.AccessibleName = lblTaiKhoan.Text;
            txtTaiKhoan.PlaceholderText = TaoTaiKhoanKhach ? "Nhập email của khách" : "Ví dụ: nhom4 hoặc email";
            lblMatKhau.Text = TaoTaiKhoanKhach ? "Mật khẩu ban đầu" : "Mật khẩu";
            lblGhiChu.Text = TaoTaiKhoanKhach
                ? "Khách có thể đăng nhập ngay bằng email và mật khẩu này."
                : "Mật khẩu cần đáp ứng chính sách Supabase. Dùng email thật nếu cần khôi phục bằng email.";
        }

        private void DangLenGiaoDien(Action thaoTac)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { if (!IsDisposed) thaoTac(); })); }
            catch (InvalidOperationException) { }
        }

        private void DuLieuThayDoi(string chuDe) { if (chuDe == "ACCOUNTS_CHANGED") HenTaiLai(); }
        private void HenTaiLai()
        {
            DangLenGiaoDien(() =>
            {
                if (!Visible || !CoQuyenQuanTri) return;
                canTaiLai = true;
                if (!dangThucHien && !gomThongBao.Enabled) gomThongBao.Start();
            });
        }

        private void RealtimeThayDoi()
        {
            DangLenGiaoDien(() =>
            {
                doiSoat.Interval = HotelSession.RealtimeDaKetNoi ? 60000 : 15000;
                if (!dangThucHien && daTaiDanhSach) HienThongTinDanhSach();
            });
        }

        private void HienThongTinDanhSach()
        {
            lblTrangThai.Text = "Đã tải " + danhSach.Count + " tài khoản · "
                + (HotelSession.RealtimeDaKetNoi ? "Đồng bộ trực tiếp." : "Tự tải lại mỗi 15 giây khi chờ Realtime.");
        }

        private void KiemTraQuyen()
        {
            DangLenGiaoDien(() =>
            {
                if (CoQuyenQuanTri) { HenTaiLai(); return; }
                danhSach.Clear();
                daTaiDanhSach = false;
                bangTaiKhoan.DataSource = null;
                XoaYeuCauDangTao();
                txtMatKhau.Clear();
                txtXacNhan.Clear();
                CapNhatNut();
                Close();
            });
        }

        private void KetThucThaoTac()
        {
            dangThucHien = false;
            if (IsDisposed) return;
            CapNhatNut();
            if (canTaiLai && CoQuyenQuanTri && Visible && !gomThongBao.Enabled) gomThongBao.Start();
        }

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
            long phien = HotelSession.PhienHienTai;
            var ketQua = await AccountService.GetAccountsAsync();
            if (IsDisposed) return;
            if (phien != HotelSession.PhienHienTai || !CoQuyenQuanTri)
            {
                danhSach.Clear();
                daTaiDanhSach = false;
                bangTaiKhoan.DataSource = null;
                canTaiLai = CoQuyenQuanTri;
                return;
            }
            danhSach = ketQua ?? new List<StaffAccount>();
            daTaiDanhSach = true;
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
            if (dangThucHien) { canTaiLai = true; return; }
            if (!CoQuyenQuanTri) { lblTrangThai.Text = "Chỉ admin được quản lý tài khoản."; CapNhatNut(); return; }
            dangThucHien = true;
            canTaiLai = false;
            gomThongBao.Stop();
            CapNhatNut();
            lblTrangThai.Text = "Đang tải tài khoản...";
            try
            {
                await TaiDanhSachAsync();
                if (!IsDisposed && CoQuyenQuanTri && daTaiDanhSach) HienThongTinDanhSach();
            }
            catch (Exception ex) { if (!IsDisposed) lblTrangThai.Text = ex.Message; }
            finally { KetThucThaoTac(); }
        }

        private async Task TaoTaiKhoanAsync()
        {
            if (dangThucHien || !CoQuyenQuanTri) return;
            string dinhDanh = txtTaiKhoan.Text.Trim();
            if (TaoTaiKhoanKhach && !dinhDanh.Contains("@"))
            {
                lblTrangThai.Text = "Vui lòng nhập email của khách hàng.";
                txtTaiKhoan.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(txtTaiKhoan.Text) || string.IsNullOrWhiteSpace(txtTenHienThi.Text)
                || txtMatKhau.Text.Length < 6 || txtMatKhau.Text != txtXacNhan.Text || cboQuyen.SelectedIndex < 0)
            {
                lblTrangThai.Text = "Nhập tài khoản, tên hiển thị, mật khẩu ít nhất 6 ký tự và xác nhận trùng khớp.";
                return;
            }
            if (yeuCauDangTao == null)
                yeuCauDangTao = new AdminRegistration
                {
                    UsernameOrEmail = dinhDanh, DisplayName = txtTenHienThi.Text.Trim(),
                    Password = txtMatKhau.Text,
                    Quyen = TaoTaiKhoanKhach ? "customer" : cboQuyen.SelectedIndex == 0 ? "admin" : "receptionist",
                    RequestId = Guid.NewGuid().ToString()
                };
            // Giữ nguyên RequestId khi kết quả ghi chưa rõ và đầu vào chưa đổi.
            dangThucHien = true;
            CapNhatNut();
            lblTrangThai.Text = "Đang tạo tài khoản...";
            long phien = HotelSession.PhienHienTai;
            try
            {
                await AccountService.TaoTaiKhoanAsync(yeuCauDangTao);
                if (IsDisposed || phien != HotelSession.PhienHienTai || !CoQuyenQuanTri) return;
                XoaYeuCauDangTao();
                txtMatKhau.Clear();
                txtXacNhan.Clear();
                lblTrangThai.Text = TaoTaiKhoanKhach
                    ? "Đã tạo tài khoản khách. Khách có thể đăng nhập ngay bằng email."
                    : "Đã tạo tài khoản. Có thể đăng nhập tại màn hình đăng nhập.";
                try { await TaiDanhSachAsync(); }
                catch { if (!IsDisposed) lblTrangThai.Text += " Chưa tải được danh sách; bấm Tải lại để kiểm tra."; }
            }
            catch (Exception ex) { if (!IsDisposed) lblTrangThai.Text = ex.Message + " Nếu lỗi mạng, tải lại danh sách trước khi tạo lại."; }
            finally { KetThucThaoTac(); }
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
            long phien = HotelSession.PhienHienTai;
            try
            {
                await AccountService.DatTrangThaiTaiKhoanAsync(chon.UserId, hoatDong);
                if (IsDisposed || phien != HotelSession.PhienHienTai || !CoQuyenQuanTri) return;
                lblTrangThai.Text = "Đã " + hanhDong.ToLowerInvariant() + " tài khoản.";
                try { await TaiDanhSachAsync(); }
                catch { if (!IsDisposed) lblTrangThai.Text += " Bấm Tải lại để xem danh sách mới."; }
            }
            catch (Exception ex) { if (!IsDisposed) lblTrangThai.Text = ex.Message; }
            finally { KetThucThaoTac(); }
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
