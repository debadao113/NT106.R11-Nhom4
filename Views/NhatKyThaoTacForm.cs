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
    public sealed class NhatKyThaoTacForm : Form
    {
        private readonly Guna2TextBox txtNguoiThucHien = new Guna2TextBox();
        private readonly Guna2ComboBox cboHanhDong = new Guna2ComboBox();
        private readonly CheckBox chkLocNgay = new CheckBox();
        private readonly DateTimePicker dtpTuNgay = new DateTimePicker();
        private readonly DateTimePicker dtpDenNgay = new DateTimePicker();
        private readonly Guna2Button btnLoc = new Guna2Button();
        private readonly Guna2DataGridView grid = new Guna2DataGridView();
        private readonly TextBox txtChiTiet = new TextBox();
        private readonly Label lblTrangThai = new Label();
        private bool dangTai;

        public NhatKyThaoTacForm()
        {
            KhoiTaoGiaoDien();
            Shown += async delegate { await TaiNhatKyAsync(); };
        }

        private void KhoiTaoGiaoDien()
        {
            Text = "HotelDesk | Nhật ký thao tác & Tra cứu";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(245, 249, 253);
            Font = new Font("Segoe UI", 9.5F);
            ClientSize = new Size(980, 620);
            MinimumSize = new Size(860, 540);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(14) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 110F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));

            // Bộ lọc theo người / hành động / thời gian
            var filterCard = new Guna2Panel
            {
                Dock = DockStyle.Fill, FillColor = Color.White, BorderRadius = 10,
                BorderColor = Color.FromArgb(221, 231, 239), BorderThickness = 1, Padding = new Padding(12, 10, 12, 10),
                Margin = new Padding(0, 0, 0, 8)
            };
            var filterLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1 };
            filterLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            filterLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140F));
            filterLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));
            filterLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
            filterLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
            filterLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F));

            txtNguoiThucHien.Dock = DockStyle.Fill;
            txtNguoiThucHien.BorderRadius = 7;
            txtNguoiThucHien.PlaceholderText = "Lọc theo email người thực hiện...";
            txtNguoiThucHien.Margin = new Padding(0, 4, 8, 4);

            cboHanhDong.Dock = DockStyle.Fill;
            cboHanhDong.DropDownStyle = ComboBoxStyle.DropDownList;
            cboHanhDong.BorderRadius = 7;
            cboHanhDong.Items.AddRange(new object[] { "ALL", "INSERT", "UPDATE", "DELETE", "SYSTEM" });
            cboHanhDong.SelectedIndex = 0;
            cboHanhDong.Margin = new Padding(0, 4, 8, 4);

            chkLocNgay.Text = "Lọc ngày";
            chkLocNgay.Dock = DockStyle.Fill;
            chkLocNgay.Checked = true;
            chkLocNgay.CheckedChanged += delegate
            {
                dtpTuNgay.Enabled = dtpDenNgay.Enabled = chkLocNgay.Checked;
            };

            dtpTuNgay.Format = DateTimePickerFormat.Short;
            dtpTuNgay.Dock = DockStyle.Fill;
            dtpTuNgay.Value = DateTime.Today.AddDays(-7);
            dtpTuNgay.Margin = new Padding(0, 10, 8, 4);

            dtpDenNgay.Format = DateTimePickerFormat.Short;
            dtpDenNgay.Dock = DockStyle.Fill;
            dtpDenNgay.Value = DateTime.Today;
            dtpDenNgay.Margin = new Padding(0, 10, 8, 4);

            btnLoc.Text = "Tra cứu";
            btnLoc.Dock = DockStyle.Fill;
            btnLoc.BorderRadius = 7;
            btnLoc.FillColor = Color.FromArgb(0, 120, 212);
            btnLoc.ForeColor = Color.White;
            btnLoc.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btnLoc.Margin = new Padding(0, 4, 0, 4);
            btnLoc.Click += async delegate { await TaiNhatKyAsync(); };

            filterLayout.Controls.Add(txtNguoiThucHien, 0, 0);
            filterLayout.Controls.Add(cboHanhDong, 1, 0);
            filterLayout.Controls.Add(chkLocNgay, 2, 0);
            filterLayout.Controls.Add(dtpTuNgay, 3, 0);
            filterLayout.Controls.Add(dtpDenNgay, 4, 0);
            filterLayout.Controls.Add(btnLoc, 5, 0);
            filterCard.Controls.Add(filterLayout);
            root.Controls.Add(filterCard, 0, 0);

            UiTheme.StyleGrid(grid);
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.Dock = DockStyle.Fill;
            grid.SelectionChanged += Grid_SelectionChanged;
            root.Controls.Add(grid, 0, 1);

            txtChiTiet.Multiline = true;
            txtChiTiet.ReadOnly = true;
            txtChiTiet.Dock = DockStyle.Fill;
            txtChiTiet.ScrollBars = ScrollBars.Vertical;
            txtChiTiet.BackColor = Color.White;
            txtChiTiet.Margin = new Padding(0, 8, 0, 4);
            root.Controls.Add(txtChiTiet, 0, 2);

            lblTrangThai.Dock = DockStyle.Fill;
            lblTrangThai.ForeColor = Color.FromArgb(100, 105, 110);
            lblTrangThai.Text = "Chỉ Admin được xem nhật ký thao tác (không thể sửa/xóa log từ client).";
            root.Controls.Add(lblTrangThai, 0, 3);

            Controls.Add(root);
        }

        private async Task TaiNhatKyAsync()
        {
            if (dangTai) return;
            if (HotelSession.CurrentAccount?.IsAdmin != true)
            {
                lblTrangThai.ForeColor = Color.FromArgb(175, 45, 45);
                lblTrangThai.Text = "Chỉ Admin đang hoạt động mới được tra cứu nhật ký thao tác.";
                return;
            }

            if (chkLocNgay.Checked && dtpTuNgay.Value.Date > dtpDenNgay.Value.Date)
            {
                lblTrangThai.ForeColor = Color.FromArgb(175, 45, 45);
                lblTrangThai.Text = "Từ ngày không được lớn hơn đến ngày.";
                return;
            }

            dangTai = true;
            btnLoc.Enabled = false;
            UseWaitCursor = true;
            try
            {
                string hanhDong = cboHanhDong.SelectedItem != null ? cboHanhDong.SelectedItem.ToString() : "ALL";
                DateTime? tuNgay = chkLocNgay.Checked ? (DateTime?)dtpTuNgay.Value.Date : null;
                DateTime? denNgay = chkLocNgay.Checked ? (DateTime?)dtpDenNgay.Value.Date : null;

                List<NhatKyItem> ds = await NhatKyService.TraCuuNhatKyAsync(
                    txtNguoiThucHien.Text.Trim(),
                    hanhDong,
                    tuNgay,
                    denNgay);

                if (IsDisposed) return;
                grid.DataSource = ds;
                if (grid.Columns["DuLieu"] != null) grid.Columns["DuLieu"].Visible = false;
                if (grid.Columns["Id"] != null) { grid.Columns["Id"].HeaderText = "Mã"; grid.Columns["Id"].FillWeight = 45; }
                if (grid.Columns["ThoiGian"] != null) { grid.Columns["ThoiGian"].HeaderText = "Thời gian"; grid.Columns["ThoiGian"].FillWeight = 115; }
                if (grid.Columns["NguoiThucHien"] != null) { grid.Columns["NguoiThucHien"].HeaderText = "Người thực hiện"; grid.Columns["NguoiThucHien"].FillWeight = 140; }
                if (grid.Columns["VaiTro"] != null) { grid.Columns["VaiTro"].HeaderText = "Vai trò"; grid.Columns["VaiTro"].FillWeight = 65; }
                if (grid.Columns["HanhDong"] != null) { grid.Columns["HanhDong"].HeaderText = "Hành động"; grid.Columns["HanhDong"].FillWeight = 70; }
                if (grid.Columns["DoiTuong"] != null) { grid.Columns["DoiTuong"].HeaderText = "Đối tượng"; grid.Columns["DoiTuong"].FillWeight = 90; }
                if (grid.Columns["MaDoiTuong"] != null) { grid.Columns["MaDoiTuong"].HeaderText = "Mã ĐT"; grid.Columns["MaDoiTuong"].FillWeight = 55; }
                if (grid.Columns["MoTa"] != null) { grid.Columns["MoTa"].HeaderText = "Mô tả"; grid.Columns["MoTa"].FillWeight = 180; }

                lblTrangThai.ForeColor = Color.FromArgb(0, 103, 184);
                lblTrangThai.Text = $"Đã tải {ds.Count} sự kiện nhật ký (tối đa 200 sự kiện gần nhất).";
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    lblTrangThai.ForeColor = Color.FromArgb(175, 45, 45);
                    lblTrangThai.Text = ex.Message;
                }
            }
            finally
            {
                dangTai = false;
                if (!IsDisposed)
                {
                    UseWaitCursor = false;
                    btnLoc.Enabled = true;
                }
            }
        }

        private void Grid_SelectionChanged(object sender, EventArgs e)
        {
            var item = grid.CurrentRow?.DataBoundItem as NhatKyItem;
            if (item == null)
            {
                txtChiTiet.Clear();
                return;
            }
            txtChiTiet.Text = $"[{item.ThoiGian}] {item.NguoiThucHien} ({item.VaiTro}) - {item.HanhDong} {item.DoiTuong}#{item.MaDoiTuong}\r\n"
                + $"Mô tả: {item.MoTa}\r\n"
                + $"Dữ liệu: {item.DuLieu}";
        }
    }
}
