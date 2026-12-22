using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    public partial class XoaTaiKhoanForm : Form
    {
        private const string TuKhoaXacNhan = "XOA TAI KHOAN";
        private readonly DichVuXacThuc dichVu = new DichVuXacThuc();
        private bool dangXuLy;

        public bool DaXoaTaiKhoan { get; private set; }

        public XoaTaiKhoanForm()
        {
            InitializeComponent();
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;

            var hoSo = HotelSession.CurrentAccount;
            if (hoSo == null || !hoSo.IsActive)
            {
                btnXoa.Enabled = btnGuiOtp.Enabled = false;
                BaoKetQua("Vui lòng đăng nhập tài khoản đang hoạt động trước khi xóa.", true);
            }
            else if (hoSo.Email.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
            {
                radOtp.Enabled = false;
            }

            radMatKhau.CheckedChanged += delegate { CapNhatCheDoXacMinh(); };
            radOtp.CheckedChanged += delegate { CapNhatCheDoXacMinh(); };
            btnGuiOtp.Click += async delegate { await GuiMaOtpAsync(); };
            btnXoa.Click += async delegate { await XoaTaiKhoanAsync(); };
            btnHuy.Click += delegate { Close(); };
            FormClosing += delegate (object sender, FormClosingEventArgs e)
            {
                if (dangXuLy) e.Cancel = true;
            };
            FormClosed += delegate { dichVu.Dispose(); };

            CapNhatCheDoXacMinh();
        }

        private void CapNhatCheDoXacMinh()
        {
            bool dungOtp = radOtp.Checked;
            txtXacMinh.Clear();
            txtXacMinh.UseSystemPasswordChar = !dungOtp;
            nhanXacMinh.Text = dungOtp ? "Mã OTP gửi về email" : "Mật khẩu hiện tại";
            txtXacMinh.PlaceholderText = dungOtp ? "Nhập mã OTP 6-10 chữ số" : "Nhập mật khẩu hiện tại";
            btnGuiOtp.Visible = dungOtp;
            khungOtp.ColumnStyles[1].Width = dungOtp ? 120F : 0F;
            thongBao.Text = "";
        }

        private async Task GuiMaOtpAsync()
        {
            if (dangXuLy) return;
            var hoSo = HotelSession.CurrentAccount;
            if (hoSo == null) return;

            DatTrangThaiCho(true, "Đang gửi mã OTP xác minh về email...");
            try
            {
                await dichVu.GuiMaXoaTaiKhoanAsync(hoSo.Email);
                if (!IsDisposed)
                    BaoKetQua("Đã gửi mã OTP về " + hoSo.Email + ". Kiểm tra hộp thư và nhập mã để xác nhận.", false);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) BaoKetQua(ex.Message, true);
            }
            finally
            {
                if (!IsDisposed) DatTrangThaiCho(false);
            }
        }

        private async Task XoaTaiKhoanAsync()
        {
            if (dangXuLy) return;
            var hoSo = HotelSession.CurrentAccount;
            if (hoSo == null)
            {
                BaoKetQua("Phiên đăng nhập không còn hợp lệ.", true);
                return;
            }

            if (!string.Equals(txtXacNhan.Text.Trim(), TuKhoaXacNhan, StringComparison.Ordinal))
            {
                BaoKetQua("Vui lòng nhập chính xác \"" + TuKhoaXacNhan + "\" để xác nhận xóa.", true);
                txtXacNhan.Focus();
                return;
            }

            DatTrangThaiCho(true, "Đang xác minh chính chủ và xóa tài khoản...");
            try
            {
                if (radOtp.Checked)
                    await dichVu.XoaTaiKhoanBangOtpAsync(hoSo.Email, txtXacMinh.Text);
                else
                    await dichVu.XoaTaiKhoanBangMatKhauAsync(hoSo.Email, txtXacMinh.Text);

                await HotelSession.LogoutAsync(revoke: false);
                DaXoaTaiKhoan = true;
                if (!IsDisposed)
                {
                    MessageBox.Show(this, "Tài khoản của bạn đã được xóa vĩnh viễn.", "Xóa tài khoản",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed) BaoKetQua(ex.Message, true);
            }
            finally
            {
                if (!IsDisposed) DatTrangThaiCho(false);
            }
        }

        private void DatTrangThaiCho(bool cho, string thongDiep = null)
        {
            dangXuLy = cho;
            UseWaitCursor = cho;
            radMatKhau.Enabled = !cho;
            radOtp.Enabled = !cho && !(HotelSession.CurrentAccount?.Email?.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase) ?? true);
            txtXacMinh.Enabled = txtXacNhan.Enabled = btnXoa.Enabled = btnGuiOtp.Enabled = btnHuy.Enabled = !cho;
            if (thongDiep != null) BaoKetQua(thongDiep, false);
        }

        private void BaoKetQua(string noiDung, bool loi)
        {
            thongBao.Text = noiDung;
            thongBao.ForeColor = loi ? Color.FromArgb(175, 45, 45) : Color.FromArgb(0, 103, 184);
        }
    }
}
