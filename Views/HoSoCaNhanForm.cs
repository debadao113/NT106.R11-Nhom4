using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    public partial class HoSoCaNhanForm : Form
    {
        private bool dangXuLy;
        public bool CanDangNhapLai { get; private set; }

        public HoSoCaNhanForm()
        {
            InitializeComponent();
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
            NapHoSo();
            luu.Click += async delegate { await LuuHoSoAsync(); };
            doiMatKhau.Click += DoiMatKhau_Click;
            xoaTaiKhoan.Click += XoaTaiKhoan_Click;
            dong.Click += delegate { Close(); };
            FormClosing += delegate (object sender, FormClosingEventArgs e)
            {
                if (dangXuLy) e.Cancel = true;
            };
        }

        private void NapHoSo()
        {
            var hoSo = HotelSession.CurrentAccount;
            if (hoSo == null)
            {
                email.Text = tenHienThi.Text = "";
                vaiTro.Text = "Vai trò: Chưa đăng nhập";
                trangThai.Text = "Trạng thái: Chưa có phiên làm việc";
                luu.Enabled = doiMatKhau.Enabled = xoaTaiKhoan.Enabled = tenHienThi.Enabled = false;
                BaoKetQua("Vui lòng đăng nhập để xem và cập nhật hồ sơ.", true);
                return;
            }
            email.Text = hoSo.Email;
            tenHienThi.Text = hoSo.DisplayName;
            vaiTro.Text = "Vai trò: " + (hoSo.IsAdmin ? "Admin" : hoSo.LaKhachHang ? "Khách hàng" : "Lễ tân");
            trangThai.Text = "Trạng thái: " + (hoSo.IsActive ? "Hoạt động" : "Đã khóa");
            luu.Enabled = doiMatKhau.Enabled = xoaTaiKhoan.Enabled = tenHienThi.Enabled = hoSo.IsActive;
        }

        private async Task LuuHoSoAsync()
        {
            if (dangXuLy) return;
            if (HotelSession.CurrentAccount == null)
            {
                NapHoSo();
                return;
            }
            string ten = tenHienThi.Text.Trim();
            if (ten.Length < 1 || ten.Length > 100)
            {
                BaoKetQua("Tên hiển thị cần từ 1 đến 100 ký tự.", true);
                tenHienThi.Focus();
                return;
            }
            dangXuLy = true;
            luu.Enabled = doiMatKhau.Enabled = xoaTaiKhoan.Enabled = dong.Enabled = tenHienThi.Enabled = false;
            UseWaitCursor = true;
            BaoKetQua("Đang lưu hồ sơ...", false);
            try
            {
                var hoSo = await AccountService.CapNhatHoSoCaNhanAsync(ten);
                if (IsDisposed) return;
                if (hoSo == null) throw new InvalidOperationException("Chưa nhận được hồ sơ sau cập nhật. Vui lòng thử lại.");
                NapHoSo();
                tenHienThi.Text = hoSo.DisplayName;
                BaoKetQua("Đã cập nhật tên hiển thị. Email và quyền tài khoản được giữ nguyên.", false);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) BaoKetQua(ex.Message, true);
            }
            finally
            {
                dangXuLy = false;
                if (!IsDisposed)
                {
                    UseWaitCursor = false;
                    dong.Enabled = true;
                    bool choPhep = HotelSession.CurrentAccount?.IsActive == true;
                    luu.Enabled = doiMatKhau.Enabled = xoaTaiKhoan.Enabled = tenHienThi.Enabled = choPhep;
                }
            }
        }

        private void DoiMatKhau_Click(object sender, EventArgs e)
        {
            if (dangXuLy || HotelSession.CurrentAccount == null) return;
            using (var cuaSo = new XacThucForm("doi_mat_khau"))
            {
                cuaSo.ShowDialog(this);
                if (!cuaSo.DaDoiMatKhau) return;
            }
            CanDangNhapLai = true;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void XoaTaiKhoan_Click(object sender, EventArgs e)
        {
            if (dangXuLy || HotelSession.CurrentAccount == null) return;
            using (var cuaSo = new XoaTaiKhoanForm())
            {
                cuaSo.ShowDialog(this);
                if (!cuaSo.DaXoaTaiKhoan) return;
            }
            CanDangNhapLai = true;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void BaoKetQua(string noiDung, bool loi)
        {
            thongBao.Text = noiDung;
            thongBao.ForeColor = loi ? Color.FromArgb(175, 45, 45) : Color.FromArgb(0, 103, 184);
            if (loi) thongBao.Focus();
        }
    }
}
