using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Guna.UI2.WinForms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan.Views
{
    public sealed class SuaKhachHangForm : Form
    {
        private readonly CustomerRecord khachHang;
        private readonly Guna2TextBox txtTen = new Guna2TextBox();
        private readonly Guna2TextBox txtSdt = new Guna2TextBox();
        private readonly Guna2TextBox txtQuocTich = new Guna2TextBox();
        private readonly Guna2ComboBox cboGioiTinh = new Guna2ComboBox();
        private readonly DateTimePicker dtpNgaySinh = new DateTimePicker();
        private readonly CheckBox chkCoNgaySinh = new CheckBox();
        private readonly Guna2TextBox txtGiayTo = new Guna2TextBox();
        private readonly Guna2TextBox txtDiaChi = new Guna2TextBox();
        private readonly Label lblThongBao = new Label();
        private readonly Guna2Button btnLuu = new Guna2Button();
        private readonly Guna2Button btnHuy = new Guna2Button();
        private bool dangXuLy;

        public bool DaCapNhat { get; private set; }

        public SuaKhachHangForm(CustomerRecord khachHang)
        {
            this.khachHang = khachHang ?? throw new ArgumentNullException(nameof(khachHang));
            KhoiTaoGiaoDien();
            NapDuLieu();
        }

        private void KhoiTaoGiaoDien()
        {
            Text = "HotelDesk | Chỉnh sửa thông tin khách hàng";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5F);
            ClientSize = new Size(540, 520);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 9,
                Padding = new Padding(24, 20, 24, 20)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F));
            for (int i = 0; i < 7; i++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

            ThemDong(layout, 0, "Họ và tên *", txtTen);
            ThemDong(layout, 1, "Số điện thoại *", txtSdt);
            ThemDong(layout, 2, "CCCD / Hộ chiếu *", txtGiayTo);
            ThemDong(layout, 3, "Quốc tịch", txtQuocTich);

            cboGioiTinh.Items.AddRange(new object[] { "Nam", "Nữ", "Khác" });
            cboGioiTinh.DropDownStyle = ComboBoxStyle.DropDownList;
            cboGioiTinh.BorderRadius = 8;
            cboGioiTinh.Dock = DockStyle.Fill;
            cboGioiTinh.Margin = new Padding(0, 4, 0, 8);
            layout.Controls.Add(TaoNhan("Giới tính"), 0, 4);
            layout.Controls.Add(cboGioiTinh, 1, 4);

            var panelNgaySinh = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 4, 0, 8) };
            panelNgaySinh.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));
            panelNgaySinh.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            chkCoNgaySinh.Text = "Có ngày sinh";
            chkCoNgaySinh.Dock = DockStyle.Fill;
            chkCoNgaySinh.CheckedChanged += delegate { dtpNgaySinh.Enabled = chkCoNgaySinh.Checked; };
            dtpNgaySinh.Format = DateTimePickerFormat.Short;
            dtpNgaySinh.Dock = DockStyle.Fill;
            panelNgaySinh.Controls.Add(chkCoNgaySinh, 0, 0);
            panelNgaySinh.Controls.Add(dtpNgaySinh, 1, 0);
            layout.Controls.Add(TaoNhan("Ngày sinh"), 0, 5);
            layout.Controls.Add(panelNgaySinh, 1, 5);

            ThemDong(layout, 6, "Địa chỉ", txtDiaChi);

            lblThongBao.Dock = DockStyle.Fill;
            lblThongBao.ForeColor = Color.FromArgb(175, 45, 45);
            lblThongBao.TextAlign = ContentAlignment.MiddleLeft;
            layout.SetColumnSpan(lblThongBao, 2);
            layout.Controls.Add(lblThongBao, 0, 7);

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
            layout.Controls.Add(actions, 0, 8);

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
            txtTen.Text = khachHang.Name ?? "";
            txtSdt.Text = khachHang.Phone ?? "";
            txtGiayTo.Text = khachHang.IdentityDocument ?? "";
            txtQuocTich.Text = khachHang.Nationality ?? "";
            txtDiaChi.Text = khachHang.Address ?? "";
            if (!string.IsNullOrWhiteSpace(khachHang.Gender) && cboGioiTinh.Items.Contains(khachHang.Gender))
                cboGioiTinh.SelectedItem = khachHang.Gender;

            DateTime dob;
            if (DateTime.TryParse(khachHang.BirthDate, out dob))
            {
                chkCoNgaySinh.Checked = true;
                dtpNgaySinh.Value = dob;
                dtpNgaySinh.Enabled = true;
            }
            else
            {
                chkCoNgaySinh.Checked = false;
                dtpNgaySinh.Enabled = false;
            }
        }

        private async Task LuuAsync()
        {
            if (dangXuLy) return;
            string ten = txtTen.Text.Trim();
            string sdt = txtSdt.Text.Trim();
            string giayTo = txtGiayTo.Text.Trim();

            if (ten.Length < 1 || ten.Length > 150)
            {
                lblThongBao.Text = "Họ tên khách hàng phải từ 1 đến 150 ký tự.";
                txtTen.Focus();
                return;
            }
            if (!Regex.IsMatch(sdt, @"^\+?[0-9]{6,20}$"))
            {
                lblThongBao.Text = "Số điện thoại phải gồm 6-20 chữ số (có thể có dấu + ở đầu).";
                txtSdt.Focus();
                return;
            }
            if (giayTo.Length < 1 || giayTo.Length > 100)
            {
                lblThongBao.Text = "CCCD / Hộ chiếu phải từ 1 đến 100 ký tự.";
                txtGiayTo.Focus();
                return;
            }

            DateTime checkIn;
            if (chkCoNgaySinh.Checked && DateTime.TryParse(khachHang.CheckIn, out checkIn) && dtpNgaySinh.Value.Date > checkIn.Date)
            {
                lblThongBao.Text = "Ngày sinh không được lớn hơn ngày nhận phòng.";
                return;
            }

            dangXuLy = true;
            btnLuu.Enabled = btnHuy.Enabled = false;
            UseWaitCursor = true;
            lblThongBao.ForeColor = Color.FromArgb(0, 103, 184);
            lblThongBao.Text = "Đang lưu thông tin khách hàng...";
            try
            {
                await HotelServices.UpdateCustomerAsync(khachHang.Id, new CustomerRegistration
                {
                    Name = ten,
                    Phone = sdt,
                    IdentityDocument = giayTo,
                    Nationality = txtQuocTich.Text.Trim(),
                    Gender = cboGioiTinh.SelectedItem != null ? cboGioiTinh.SelectedItem.ToString() : "",
                    BirthDate = chkCoNgaySinh.Checked ? dtpNgaySinh.Value.ToString("yyyy-MM-dd") : null,
                    Address = txtDiaChi.Text.Trim()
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
