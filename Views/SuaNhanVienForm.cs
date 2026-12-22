using System;
using System.Drawing;
using System.Net.Mail;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Guna.UI2.WinForms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan.Views
{
    public sealed class SuaNhanVienForm : Form
    {
        private readonly EmployeeRecord nhanVien;
        private readonly Guna2TextBox txtTen = new Guna2TextBox();
        private readonly Guna2TextBox txtSdt = new Guna2TextBox();
        private readonly Guna2ComboBox cboGioiTinh = new Guna2ComboBox();
        private readonly Guna2TextBox txtEmail = new Guna2TextBox();
        private readonly Label lblThongBao = new Label();
        private readonly Guna2Button btnLuu = new Guna2Button();
        private readonly Guna2Button btnHuy = new Guna2Button();
        private bool dangXuLy;

        public bool DaCapNhat { get; private set; }

        public SuaNhanVienForm(EmployeeRecord nhanVien)
        {
            this.nhanVien = nhanVien ?? throw new ArgumentNullException(nameof(nhanVien));
            KhoiTaoGiaoDien();
            NapDuLieu();
        }

        private void KhoiTaoGiaoDien()
        {
            Text = "HotelDesk | Sửa hồ sơ nhân viên";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5F);
            ClientSize = new Size(500, 360);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 6,
                Padding = new Padding(24, 20, 24, 20)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66F));
            for (int i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

            ThemDong(layout, 0, "Họ và tên *", txtTen);
            ThemDong(layout, 1, "Số điện thoại *", txtSdt);

            cboGioiTinh.Items.AddRange(new object[] { "Nam", "Nữ", "Khác" });
            cboGioiTinh.DropDownStyle = ComboBoxStyle.DropDownList;
            cboGioiTinh.BorderRadius = 8;
            cboGioiTinh.Dock = DockStyle.Fill;
            cboGioiTinh.Margin = new Padding(0, 4, 0, 8);
            layout.Controls.Add(TaoNhan("Giới tính"), 0, 2);
            layout.Controls.Add(cboGioiTinh, 1, 2);

            ThemDong(layout, 3, "Email *", txtEmail);

            lblThongBao.Dock = DockStyle.Fill;
            lblThongBao.ForeColor = Color.FromArgb(175, 45, 45);
            lblThongBao.TextAlign = ContentAlignment.MiddleLeft;
            layout.SetColumnSpan(lblThongBao, 2);
            layout.Controls.Add(lblThongBao, 0, 4);

            var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            btnLuu.Text = "Lưu thay đổi";
            btnLuu.Dock = DockStyle.Fill;
            btnLuu.BorderRadius = 8;
            btnLuu.FillColor = Color.FromArgb(0, 120, 212);
            btnLuu.ForeColor = Color.White;
            btnLuu.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            btnLuu.Margin = new Padding(0, 0, 6, 0);
            btnLuu.Click += async delegate { await LuuAsync(); };

            btnHuy.Text = "Hủy";
            btnHuy.Dock = DockStyle.Fill;
            btnHuy.BorderRadius = 8;
            btnHuy.FillColor = Color.FromArgb(245, 249, 253);
            btnHuy.ForeColor = Color.FromArgb(24, 24, 24);
            btnHuy.Margin = new Padding(6, 0, 0, 0);
            btnHuy.Click += delegate { Close(); };

            actions.Controls.Add(btnLuu, 0, 0);
            actions.Controls.Add(btnHuy, 1, 0);
            layout.SetColumnSpan(actions, 2);
            layout.Controls.Add(actions, 0, 5);

            Controls.Add(layout);
            FormClosing += delegate (object s, FormClosingEventArgs e) { if (dangXuLy) e.Cancel = true; };
        }

        private static Label TaoNhan(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(40, 44, 52)
            };
        }

        private static void ThemDong(TableLayoutPanel layout, int row, string nhan, Guna2TextBox input)
        {
            input.Dock = DockStyle.Fill;
            input.BorderRadius = 8;
            input.Font = new Font("Segoe UI", 10F);
            input.Margin = new Padding(0, 4, 0, 8);
            layout.Controls.Add(TaoNhan(nhan), 0, row);
            layout.Controls.Add(input, 1, row);
        }

        private void NapDuLieu()
        {
            txtTen.Text = nhanVien.Name ?? "";
            txtSdt.Text = nhanVien.Phone ?? "";
            txtEmail.Text = nhanVien.Email ?? "";
            if (!string.IsNullOrWhiteSpace(nhanVien.Gender) && cboGioiTinh.Items.Contains(nhanVien.Gender))
                cboGioiTinh.SelectedItem = nhanVien.Gender;
        }

        public static string KiemTraThongTin(string ten, string sdt, string email)
        {
            if (string.IsNullOrWhiteSpace(ten) || ten.Trim().Length > 150)
                return "Họ tên nhân viên phải từ 1 đến 150 ký tự.";
            if (!Regex.IsMatch((sdt ?? "").Trim(), @"^\+?[0-9]{6,20}$"))
                return "Số điện thoại phải gồm 6-20 chữ số (có thể bắt đầu bằng dấu +).";
            string mail = (email ?? "").Trim();
            try
            {
                var parsed = new MailAddress(mail);
                if (!string.Equals(parsed.Address, mail, StringComparison.OrdinalIgnoreCase) || !parsed.Host.Contains("."))
                    return "Địa chỉ email không hợp lệ.";
            }
            catch
            {
                return "Địa chỉ email không hợp lệ.";
            }
            return null;
        }

        private async Task LuuAsync()
        {
            if (dangXuLy) return;
            string loi = KiemTraThongTin(txtTen.Text, txtSdt.Text, txtEmail.Text);
            if (loi != null)
            {
                lblThongBao.Text = loi;
                return;
            }

            dangXuLy = true;
            btnLuu.Enabled = btnHuy.Enabled = false;
            UseWaitCursor = true;
            lblThongBao.ForeColor = Color.FromArgb(0, 103, 184);
            lblThongBao.Text = "Đang cập nhật hồ sơ nhân viên...";
            try
            {
                await HotelServices.UpdateEmployeeAsync(nhanVien.Id, new EmployeeRegistration
                {
                    Name = txtTen.Text.Trim(),
                    Phone = txtSdt.Text.Trim(),
                    Gender = cboGioiTinh.SelectedItem != null ? cboGioiTinh.SelectedItem.ToString() : "",
                    Email = txtEmail.Text.Trim()
                });
                DaCapNhat = true;
                if (!IsDisposed)
                {
                    DialogResult = DialogResult.OK;
                    Close();
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    lblThongBao.ForeColor = Color.FromArgb(175, 45, 45);
                    lblThongBao.Text = ex.Message;
                }
            }
            finally
            {
                dangXuLy = false;
                if (!IsDisposed)
                {
                    UseWaitCursor = false;
                    btnLuu.Enabled = btnHuy.Enabled = true;
                }
            }
        }
    }
}
