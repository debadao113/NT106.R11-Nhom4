using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ChuuongTrinhQuanLyKhachSan.UI;
using Guna.UI2.WinForms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan.Views
{
    public sealed class DanhMucDichVuForm : Form
    {
        private readonly Guna2DataGridView grid = new Guna2DataGridView();
        private readonly Guna2TextBox txtTen = new Guna2TextBox();
        private readonly Guna2TextBox txtDonVi = new Guna2TextBox();
        private readonly Guna2TextBox txtDonGia = new Guna2TextBox();
        private readonly CheckBox chkDangBan = new CheckBox();
        private readonly Guna2Button btnLuu = new Guna2Button();
        private readonly Guna2Button btnLamMoi = new Guna2Button();
        private readonly Label lblThongBao = new Label();
        private int dangChonId;
        private bool dangXuLy;

        public DanhMucDichVuForm()
        {
            KhoiTaoGiaoDien();
            Shown += async delegate { await TaiDanhMucAsync(); };
        }

        private void KhoiTaoGiaoDien()
        {
            Text = "HotelDesk | Danh mục dịch vụ";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(245, 249, 253);
            Font = new Font("Segoe UI", 9.5F);
            ClientSize = new Size(760, 480);
            MinimumSize = new Size(680, 440);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(14) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));

            UiTheme.StyleGrid(grid);
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.Dock = DockStyle.Fill;
            grid.CellClick += Grid_CellClick;
            root.Controls.Add(grid, 0, 0);

            var card = new Guna2Panel
            {
                Dock = DockStyle.Fill,
                FillColor = Color.White,
                BorderRadius = 10,
                BorderColor = Color.FromArgb(221, 231, 239),
                BorderThickness = 1,
                Padding = new Padding(16),
                Margin = new Padding(10, 0, 0, 0)
            };

            var form = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 10 };
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
            form.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var title = new Label { Text = "Thông tin dịch vụ", Font = new Font("Segoe UI", 12F, FontStyle.Bold), Dock = DockStyle.Fill };
            form.Controls.Add(title, 0, 0);

            form.Controls.Add(new Label { Text = "Tên dịch vụ *", Dock = DockStyle.Fill }, 0, 1);
            txtTen.Dock = DockStyle.Fill; txtTen.BorderRadius = 7; txtTen.PlaceholderText = "Ví dụ: Nước suối";
            form.Controls.Add(txtTen, 0, 2);

            form.Controls.Add(new Label { Text = "Đơn vị tính *", Dock = DockStyle.Fill }, 0, 3);
            txtDonVi.Dock = DockStyle.Fill; txtDonVi.BorderRadius = 7; txtDonVi.Text = "Lần";
            form.Controls.Add(txtDonVi, 0, 4);

            form.Controls.Add(new Label { Text = "Đơn giá (VNĐ) *", Dock = DockStyle.Fill }, 0, 5);
            txtDonGia.Dock = DockStyle.Fill; txtDonGia.BorderRadius = 7; txtDonGia.PlaceholderText = "Ví dụ: 15000";
            form.Controls.Add(txtDonGia, 0, 6);

            chkDangBan.Text = "Đang cung cấp";
            chkDangBan.Checked = true;
            chkDangBan.Dock = DockStyle.Fill;
            form.Controls.Add(chkDangBan, 0, 7);

            var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            btnLuu.Text = "Thêm / Lưu"; btnLuu.Dock = DockStyle.Fill; btnLuu.BorderRadius = 7;
            btnLuu.FillColor = Color.FromArgb(0, 120, 212); btnLuu.ForeColor = Color.White;
            btnLuu.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btnLuu.Margin = new Padding(0, 0, 6, 0);
            btnLuu.Click += async delegate { await LuuAsync(); };

            btnLamMoi.Text = "Tạo mới"; btnLamMoi.Dock = DockStyle.Fill; btnLamMoi.BorderRadius = 7;
            btnLamMoi.FillColor = Color.FromArgb(232, 244, 255); btnLamMoi.ForeColor = Color.FromArgb(0, 103, 184);
            btnLamMoi.Click += delegate { XoaForm(); };
            actions.Controls.Add(btnLuu, 0, 0);
            actions.Controls.Add(btnLamMoi, 1, 0);
            form.Controls.Add(actions, 0, 8);

            lblThongBao.Dock = DockStyle.Fill;
            lblThongBao.ForeColor = Color.FromArgb(100, 105, 110);
            form.Controls.Add(lblThongBao, 0, 9);

            bool laAdmin = HotelSession.CurrentAccount?.IsAdmin == true;
            btnLuu.Enabled = laAdmin;
            if (!laAdmin)
                lblThongBao.Text = "Chỉ Admin mới được thêm hoặc sửa danh mục dịch vụ.";

            card.Controls.Add(form);
            root.Controls.Add(card, 1, 0);
            Controls.Add(root);
        }

        private async Task TaiDanhMucAsync()
        {
            try
            {
                List<DichVuItem> ds = await DichVuHoaDonService.LayDanhMucDichVuAsync(chiDangBan: false);
                if (IsDisposed) return;
                grid.DataSource = ds;
            }
            catch (Exception ex)
            {
                if (!IsDisposed) lblThongBao.Text = ex.Message;
            }
        }

        private void Grid_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var item = grid.Rows[e.RowIndex].DataBoundItem as DichVuItem;
            if (item == null) return;
            dangChonId = item.Id;
            txtTen.Text = item.TenDichVu;
            txtDonVi.Text = item.DonViTinh;
            txtDonGia.Text = item.DonGia.ToString();
            chkDangBan.Checked = item.DangBan;
            btnLuu.Text = "Cập nhật";
        }

        private void XoaForm()
        {
            dangChonId = 0;
            txtTen.Clear();
            txtDonVi.Text = "Lần";
            txtDonGia.Clear();
            chkDangBan.Checked = true;
            btnLuu.Text = "Thêm / Lưu";
            lblThongBao.Text = "";
        }

        private async Task LuuAsync()
        {
            if (dangXuLy) return;
            long donGia;
            if (string.IsNullOrWhiteSpace(txtTen.Text) || string.IsNullOrWhiteSpace(txtDonVi.Text)
                || !long.TryParse(txtDonGia.Text.Trim(), out donGia) || donGia < 0)
            {
                lblThongBao.ForeColor = Color.FromArgb(175, 45, 45);
                lblThongBao.Text = "Nhập tên dịch vụ, đơn vị tính và đơn giá >= 0.";
                return;
            }

            dangXuLy = true;
            btnLuu.Enabled = false;
            try
            {
                await DichVuHoaDonService.LuuDichVuAsync(
                    dangChonId > 0 ? (int?)dangChonId : null,
                    txtTen.Text.Trim(),
                    txtDonVi.Text.Trim(),
                    donGia,
                    chkDangBan.Checked);
                if (IsDisposed) return;
                XoaForm();
                lblThongBao.ForeColor = Color.FromArgb(0, 103, 184);
                lblThongBao.Text = "Đã lưu danh mục dịch vụ.";
                await TaiDanhMucAsync();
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
                if (!IsDisposed) btnLuu.Enabled = HotelSession.CurrentAccount?.IsAdmin == true;
            }
        }
    }
}
