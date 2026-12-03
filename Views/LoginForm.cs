using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    public partial class LoginForm : Form
    {
        public LoginForm()
        {
            InitializeComponent();
            dangKy.LinkClicked += delegate { MoXacThuc("dang_ky"); };
            xacNhanEmail.LinkClicked += delegate { MoXacThuc("xac_nhan"); };
            quenMatKhau.LinkClicked += delegate { MoXacThuc("khoi_phuc"); };
            txtPassword.UseSystemPasswordChar = true;
            txtUsername.MaxLength = 254;
            Shown += async delegate
            {
                txtUsername.Focus();
                DatTrangThaiCho(true);
                try
                {
                    if (await HotelSession.KhoiPhucDangNhapAsync())
                    {
                        ghiNhoDangNhap.Checked = true;
                        await MoManHinhSauDangNhapAsync();
                    }
                }
                catch (Exception ex) { BaoLoi(ex.Message); }
                finally { if (!IsDisposed) DatTrangThaiCho(false); }
            };
            showPassword.CheckedChanged += delegate
            {
                txtPassword.UseSystemPasswordChar = !showPassword.Checked;
            };
            KeyPreview = true;
            KeyDown += delegate (object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && btnLogin.Enabled)
                {
                    e.SuppressKeyPress = true;
                    btnLogin.PerformClick();
                }
            };
        }

        private void btnExit_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }

        private void MoXacThuc(string cheDo)
        {
            if (!btnLogin.Enabled) return;
            using (var cuaSo = new XacThucForm(cheDo)) cuaSo.ShowDialog(this);
        }

        private async void btnLogin_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtUsername.Text) || string.IsNullOrEmpty(txtPassword.Text))
            {
                labelError.Text = "Vui lòng nhập tên đăng nhập hoặc email và mật khẩu.";
                labelError.ForeColor = Color.FromArgb(190, 75, 75);
                labelError.Visible = true;
                return;
            }

            DatTrangThaiCho(true);
            labelError.ForeColor = Color.FromArgb(0, 120, 212);
            labelError.Text = "Đang xác thực qua Supabase...";
            labelError.Visible = true;
            try
            {
                if (!ghiNhoDangNhap.Checked) HotelSession.DatGhiNhoDangNhap(false);
                await HotelSession.LoginAsync(txtUsername.Text.Trim(), txtPassword.Text);
                if (HotelSession.CurrentAccount.LaNhanVien)
                    HotelSession.DatGhiNhoDangNhap(ghiNhoDangNhap.Checked);
                await MoManHinhSauDangNhapAsync();
            }
            catch (Exception ex)
            {
                if (IsDisposed)
                    return;
                BaoLoi(ex.Message);
                txtPassword.Clear();
            }
            finally
            {
                if (!IsDisposed)
                {
                    DatTrangThaiCho(false);
                }
            }
        }

        private async Task MoManHinhSauDangNhapAsync()
        {
            if (HotelSession.CurrentAccount?.LaNhanVien != true)
            {
                await HotelSession.LogoutAsync(false);
                throw new InvalidOperationException("Tài khoản khách đã xác thực. Giao diện khách hàng đang được phát triển.");
            }
            if (IsDisposed) { await HotelSession.LogoutAsync(false); return; }
            labelError.Visible = false;
            txtPassword.Clear();
            var dashboard = new DashboardForm();
            dashboard.FormClosed += delegate
            {
                if (dashboard.LoggedOut) { Show(); txtPassword.Focus(); }
                else Close();
                dashboard.Dispose();
            };
            Hide();
            dashboard.Show();
            if (!string.IsNullOrEmpty(HotelSession.CanhBaoLuuPhien))
                MessageBox.Show(dashboard, HotelSession.CanhBaoLuuPhien, "Ghi nhớ đăng nhập", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void DatTrangThaiCho(bool cho)
        {
            btnLogin.Enabled = lienKetTaiKhoan.Enabled = txtUsername.Enabled = txtPassword.Enabled = ghiNhoDangNhap.Enabled = !cho;
            btnLogin.Text = cho ? "Đang đăng nhập..." : "Đăng nhập";
        }

        private void BaoLoi(string noiDung)
        {
            if (IsDisposed) return;
            labelError.Text = noiDung;
            labelError.ForeColor = Color.FromArgb(190, 75, 75);
            labelError.Visible = true;
        }
    }
}
