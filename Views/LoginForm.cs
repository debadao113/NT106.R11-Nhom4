using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    public partial class LoginForm : Form
    {
        private CancellationTokenSource googleOAuthCts;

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
            FormClosing += delegate
            {
                googleOAuthCts?.Cancel();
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

        private async void btnGoogleLogin_Click(object sender, EventArgs e)
        {
            if (googleOAuthCts != null)
            {
                googleOAuthCts.Cancel();
                return;
            }

            googleOAuthCts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            DatTrangThaiChoGoogle(true);
            labelError.ForeColor = Color.FromArgb(0, 120, 212);
            labelError.Text = "Đang mở trình duyệt để đăng nhập Google... (bấm nút trên để hủy)";
            labelError.Visible = true;
            try
            {
                if (!ghiNhoDangNhap.Checked) HotelSession.DatGhiNhoDangNhap(false);
                await HotelSession.LoginWithGoogleAsync(googleOAuthCts.Token);
                HotelSession.DatGhiNhoDangNhap(ghiNhoDangNhap.Checked);
                await MoManHinhSauDangNhapAsync();
            }
            catch (OperationCanceledException ex)
            {
                if (!IsDisposed)
                    BaoLoi(string.IsNullOrWhiteSpace(ex.Message) ? "Đã hủy đăng nhập Google." : ex.Message);
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                    BaoLoi(ex.Message);
            }
            finally
            {
                googleOAuthCts?.Dispose();
                googleOAuthCts = null;
                if (!IsDisposed)
                    DatTrangThaiChoGoogle(false);
            }
        }

        private async Task MoManHinhSauDangNhapAsync()
        {
            var taiKhoan = HotelSession.CurrentAccount;
            if (IsDisposed || taiKhoan == null || (!taiKhoan.LaNhanVien && !taiKhoan.LaKhachHang))
            {
                await HotelSession.LogoutAsync(false);
                if (!IsDisposed)
                    throw new InvalidOperationException("Phiên đăng nhập không hợp lệ. Vui lòng đăng nhập lại.");
                return;
            }
            labelError.Visible = false;
            txtPassword.Clear();
            Form manHinh = taiKhoan.LaKhachHang ? (Form)new KhachHangForm() : new DashboardForm();
            manHinh.FormClosed += delegate
            {
                if (HotelSession.CurrentAccount == null) { Show(); txtPassword.Focus(); }
                else Close();
            };
            Hide();
            manHinh.Show();
            if (!string.IsNullOrEmpty(HotelSession.CanhBaoLuuPhien))
                MessageBox.Show(manHinh, HotelSession.CanhBaoLuuPhien, "Ghi nhớ đăng nhập", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        internal static async Task DangXuatAsync(Form manHinh)
        {
            manHinh.Enabled = false;
            try
            {
                await HotelSession.LogoutAsync();
            }
            catch (Exception)
            {
                if (!manHinh.IsDisposed)
                    MessageBox.Show(manHinh, "Đã đăng xuất trên máy. Không thể kết nối để kết thúc phiên trên Supabase.",
                        "Đăng xuất", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            finally
            {
                if (!manHinh.IsDisposed) manHinh.Close();
            }
        }

        private void DatTrangThaiCho(bool cho)
        {
            btnLogin.Enabled = btnGoogleLogin.Enabled = lienKetTaiKhoan.Enabled = txtUsername.Enabled = txtPassword.Enabled = ghiNhoDangNhap.Enabled = !cho;
            btnLogin.Text = cho ? "Đang đăng nhập..." : "Đăng nhập";
        }

        private void DatTrangThaiChoGoogle(bool cho)
        {
            btnLogin.Enabled = lienKetTaiKhoan.Enabled = txtUsername.Enabled = txtPassword.Enabled = ghiNhoDangNhap.Enabled = !cho;
            btnGoogleLogin.Enabled = true;
            btnGoogleLogin.Text = cho ? "Hủy đăng nhập Google" : "Đăng nhập bằng Google";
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
