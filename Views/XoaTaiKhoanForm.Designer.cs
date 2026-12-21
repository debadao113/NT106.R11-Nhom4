using System.Drawing;
using System.Windows.Forms;

namespace ChuuongTrinhQuanLyKhachSan
{
    partial class XoaTaiKhoanForm
    {
        private System.ComponentModel.IContainer components;
        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null) components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.noiDung = new System.Windows.Forms.TableLayoutPanel();
            this.tieuDe = new System.Windows.Forms.Label();
            this.canhBao = new System.Windows.Forms.Label();
            this.chonPhuongThuc = new System.Windows.Forms.TableLayoutPanel();
            this.radMatKhau = new System.Windows.Forms.RadioButton();
            this.radOtp = new System.Windows.Forms.RadioButton();
            this.nhanXacMinh = new System.Windows.Forms.Label();
            this.khungOtp = new System.Windows.Forms.TableLayoutPanel();
            this.txtXacMinh = new Guna.UI2.WinForms.Guna2TextBox();
            this.btnGuiOtp = new Guna.UI2.WinForms.Guna2Button();
            this.nhanXacNhan = new System.Windows.Forms.Label();
            this.txtXacNhan = new Guna.UI2.WinForms.Guna2TextBox();
            this.thongBao = new System.Windows.Forms.TextBox();
            this.hanhDong = new System.Windows.Forms.TableLayoutPanel();
            this.btnXoa = new Guna.UI2.WinForms.Guna2Button();
            this.btnHuy = new Guna.UI2.WinForms.Guna2Button();

            this.noiDung.SuspendLayout();
            this.chonPhuongThuc.SuspendLayout();
            this.khungOtp.SuspendLayout();
            this.hanhDong.SuspendLayout();
            this.SuspendLayout();

            this.noiDung.Name = "noiDung";
            this.noiDung.Dock = DockStyle.Fill;
            this.noiDung.ColumnCount = 1;
            this.noiDung.RowCount = 9;
            this.noiDung.Padding = new Padding(24, 20, 24, 20);
            this.noiDung.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            this.noiDung.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            this.noiDung.RowStyles.Add(new RowStyle(SizeType.Absolute, 76F));
            this.noiDung.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            this.noiDung.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
            this.noiDung.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
            this.noiDung.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
            this.noiDung.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
            this.noiDung.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F));
            this.noiDung.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

            this.noiDung.Controls.Add(this.tieuDe, 0, 0);
            this.noiDung.Controls.Add(this.canhBao, 0, 1);
            this.noiDung.Controls.Add(this.chonPhuongThuc, 0, 2);
            this.noiDung.Controls.Add(this.nhanXacMinh, 0, 3);
            this.noiDung.Controls.Add(this.khungOtp, 0, 4);
            this.noiDung.Controls.Add(this.nhanXacNhan, 0, 5);
            this.noiDung.Controls.Add(this.txtXacNhan, 0, 6);
            this.noiDung.Controls.Add(this.thongBao, 0, 7);
            this.noiDung.Controls.Add(this.hanhDong, 0, 8);

            this.tieuDe.Name = "tieuDe";
            this.tieuDe.Dock = DockStyle.Fill;
            this.tieuDe.Text = "Xác nhận xóa tài khoản";
            this.tieuDe.Font = new Font("Segoe UI", 18F, FontStyle.Bold);
            this.tieuDe.ForeColor = Color.FromArgb(175, 45, 45);
            this.tieuDe.TextAlign = ContentAlignment.MiddleLeft;

            this.canhBao.Name = "canhBao";
            this.canhBao.Dock = DockStyle.Fill;
            this.canhBao.BackColor = Color.FromArgb(253, 242, 242);
            this.canhBao.ForeColor = Color.FromArgb(145, 35, 35);
            this.canhBao.Padding = new Padding(10, 8, 10, 8);
            this.canhBao.Font = new Font("Segoe UI", 9F);
            this.canhBao.Text = "Lưu ý: Tài khoản và hồ sơ sẽ bị xóa vĩnh viễn và không thể khôi phục. "
                + "Lịch sử hóa đơn/lưu trú trước đây vẫn được giữ nguyên. Không thể xóa nếu còn đơn đặt phòng đang hiệu lực hoặc bạn là admin hoạt động cuối cùng.";

            this.chonPhuongThuc.Name = "chonPhuongThuc";
            this.chonPhuongThuc.Dock = DockStyle.Fill;
            this.chonPhuongThuc.ColumnCount = 2;
            this.chonPhuongThuc.RowCount = 1;
            this.chonPhuongThuc.Margin = new Padding(0, 4, 0, 0);
            this.chonPhuongThuc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            this.chonPhuongThuc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            this.chonPhuongThuc.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            this.chonPhuongThuc.Controls.Add(this.radMatKhau, 0, 0);
            this.chonPhuongThuc.Controls.Add(this.radOtp, 1, 0);

            this.radMatKhau.Name = "radMatKhau";
            this.radMatKhau.Dock = DockStyle.Fill;
            this.radMatKhau.Text = "Xác minh bằng mật khẩu";
            this.radMatKhau.Checked = true;

            this.radOtp.Name = "radOtp";
            this.radOtp.Dock = DockStyle.Fill;
            this.radOtp.Text = "Xác minh bằng OTP email";

            this.nhanXacMinh.Name = "nhanXacMinh";
            this.nhanXacMinh.Dock = DockStyle.Fill;
            this.nhanXacMinh.Text = "Mật khẩu hiện tại";

            this.khungOtp.Name = "khungOtp";
            this.khungOtp.Dock = DockStyle.Fill;
            this.khungOtp.ColumnCount = 2;
            this.khungOtp.RowCount = 1;
            this.khungOtp.Margin = new Padding(0);
            this.khungOtp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            this.khungOtp.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0F));
            this.khungOtp.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            this.khungOtp.Controls.Add(this.txtXacMinh, 0, 0);
            this.khungOtp.Controls.Add(this.btnGuiOtp, 1, 0);

            this.txtXacMinh.Name = "txtXacMinh";
            this.txtXacMinh.Dock = DockStyle.Fill;
            this.txtXacMinh.BorderRadius = 8;
            this.txtXacMinh.Font = new Font("Segoe UI", 10F);
            this.txtXacMinh.Margin = new Padding(0, 0, 6, 4);
            this.txtXacMinh.UseSystemPasswordChar = true;
            this.txtXacMinh.PlaceholderText = "Nhập mật khẩu hiện tại";

            this.btnGuiOtp.Name = "btnGuiOtp";
            this.btnGuiOtp.Dock = DockStyle.Fill;
            this.btnGuiOtp.Text = "Gửi mã OTP";
            this.btnGuiOtp.BorderRadius = 8;
            this.btnGuiOtp.FillColor = Color.FromArgb(232, 244, 255);
            this.btnGuiOtp.ForeColor = Color.FromArgb(0, 103, 184);
            this.btnGuiOtp.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            this.btnGuiOtp.Margin = new Padding(0, 0, 0, 4);
            this.btnGuiOtp.Visible = false;

            this.nhanXacNhan.Name = "nhanXacNhan";
            this.nhanXacNhan.Dock = DockStyle.Fill;
            this.nhanXacNhan.Text = "Nhập \"XOA TAI KHOAN\" để xác nhận xóa";

            this.txtXacNhan.Name = "txtXacNhan";
            this.txtXacNhan.Dock = DockStyle.Fill;
            this.txtXacNhan.BorderRadius = 8;
            this.txtXacNhan.Font = new Font("Segoe UI", 10F);
            this.txtXacNhan.Margin = new Padding(0, 0, 0, 4);
            this.txtXacNhan.PlaceholderText = "XOA TAI KHOAN";

            this.thongBao.Name = "thongBao";
            this.thongBao.Dock = DockStyle.Fill;
            this.thongBao.Multiline = true;
            this.thongBao.ReadOnly = true;
            this.thongBao.BorderStyle = BorderStyle.None;
            this.thongBao.BackColor = Color.White;
            this.thongBao.ForeColor = Color.FromArgb(175, 45, 45);
            this.thongBao.Font = new Font("Segoe UI", 9F);
            this.thongBao.ScrollBars = ScrollBars.Vertical;
            this.thongBao.Margin = new Padding(2, 6, 2, 6);

            this.hanhDong.Name = "hanhDong";
            this.hanhDong.Dock = DockStyle.Fill;
            this.hanhDong.ColumnCount = 2;
            this.hanhDong.RowCount = 1;
            this.hanhDong.Margin = new Padding(0);
            this.hanhDong.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
            this.hanhDong.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            this.hanhDong.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            this.hanhDong.Controls.Add(this.btnXoa, 0, 0);
            this.hanhDong.Controls.Add(this.btnHuy, 1, 0);

            this.btnXoa.Name = "btnXoa";
            this.btnXoa.Dock = DockStyle.Fill;
            this.btnXoa.Text = "Xác nhận xóa tài khoản";
            this.btnXoa.BorderRadius = 8;
            this.btnXoa.FillColor = Color.FromArgb(196, 43, 43);
            this.btnXoa.HoverState.FillColor = Color.FromArgb(165, 32, 32);
            this.btnXoa.ForeColor = Color.White;
            this.btnXoa.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            this.btnXoa.Margin = new Padding(0, 0, 6, 0);

            this.btnHuy.Name = "btnHuy";
            this.btnHuy.Dock = DockStyle.Fill;
            this.btnHuy.Text = "Hủy";
            this.btnHuy.BorderRadius = 8;
            this.btnHuy.FillColor = Color.FromArgb(245, 249, 253);
            this.btnHuy.ForeColor = Color.FromArgb(24, 24, 24);
            this.btnHuy.Font = new Font("Segoe UI", 10F);
            this.btnHuy.Margin = new Padding(6, 0, 0, 0);

            this.AutoScaleDimensions = new SizeF(7F, 17F);
            this.AutoScaleMode = AutoScaleMode.Font;
            this.ClientSize = new Size(560, 446);
            this.MinimumSize = new Size(520, 430);
            this.Font = new Font("Segoe UI", 9.5F);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.White;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "XoaTaiKhoanForm";
            this.Text = "HotelDesk | Xóa tài khoản";
            this.Controls.Add(this.noiDung);

            this.noiDung.ResumeLayout(false);
            this.chonPhuongThuc.ResumeLayout(false);
            this.khungOtp.ResumeLayout(false);
            this.hanhDong.ResumeLayout(false);
            this.ResumeLayout(false);
        }

        private TableLayoutPanel noiDung;
        private Label tieuDe;
        private Label canhBao;
        private TableLayoutPanel chonPhuongThuc;
        private RadioButton radMatKhau;
        private RadioButton radOtp;
        private Label nhanXacMinh;
        private TableLayoutPanel khungOtp;
        private Guna.UI2.WinForms.Guna2TextBox txtXacMinh;
        private Guna.UI2.WinForms.Guna2Button btnGuiOtp;
        private Label nhanXacNhan;
        private Guna.UI2.WinForms.Guna2TextBox txtXacNhan;
        private TextBox thongBao;
        private TableLayoutPanel hanhDong;
        private Guna.UI2.WinForms.Guna2Button btnXoa;
        private Guna.UI2.WinForms.Guna2Button btnHuy;
    }
}
