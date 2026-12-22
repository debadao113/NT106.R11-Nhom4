using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ChuuongTrinhQuanLyKhachSan.UI;
using Guna.UI2.WinForms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan.Views
{
    public sealed class DichVuVaHoaDonForm : Form
    {
        private readonly int stayId;
        private readonly DateTimePicker dtpNgayTra = new DateTimePicker();
        private readonly Label lblThongTinPhong = new Label();
        private readonly Label lblTongKet = new Label();
        private readonly Label lblThanhToan = new Label();
        private readonly Guna2ComboBox cboDichVu = new Guna2ComboBox();
        private readonly NumericUpDown numSoLuong = new NumericUpDown();
        private readonly Guna2TextBox txtGhiChu = new Guna2TextBox();
        private readonly Guna2Button btnThemDichVu = new Guna2Button();
        private readonly Guna2Button btnSuaSoLuong = UiTheme.Button("Sửa số lượng");
        private readonly Guna2Button btnHuyDichVu = UiTheme.Button("Hủy dịch vụ");
        private readonly Guna2DataGridView gridDichVu = new Guna2DataGridView();
        private readonly ComboBox cboPhuongThuc = new ComboBox();
        private readonly Guna2Button btnLapHoaDonTraPhong = UiTheme.Button("Lập hóa đơn && Trả phòng", true);
        private readonly Guna2Button btnInPdf = UiTheme.Button("Xem && In / Xuất PDF", true);
        private BangTinhTienLuuTru bangTinhTien;
        private bool dangXuLy;

        public bool DaTraPhong { get; private set; }

        public DichVuVaHoaDonForm(int stayId, DateTime ngayTraMacDinh)
        {
            this.stayId = stayId;
            KhoiTaoGiaoDien(ngayTraMacDinh);
            Shown += async delegate { await TaiDuLieuAsync(); };
        }

        private void KhoiTaoGiaoDien(DateTime ngayTraMacDinh)
        {
            Text = "HotelDesk | Dịch vụ, tính tiền & Hóa đơn";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(245, 249, 253);
            Font = new Font("Segoe UI", 9.5F);
            ClientSize = new Size(880, 620);
            MinimumSize = new Size(780, 560);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(16) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58F));

            // Header thông tin + bảng tính tiền từ server
            var cardTop = new Guna2Panel
            {
                Dock = DockStyle.Fill, FillColor = Color.White, BorderRadius = 10,
                BorderColor = Color.FromArgb(221, 231, 239), BorderThickness = 1, Padding = new Padding(14)
            };
            var topLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
            topLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            topLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            topLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 60F));
            topLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));

            lblThongTinPhong.Dock = DockStyle.Fill;
            lblThongTinPhong.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            topLayout.Controls.Add(lblThongTinPhong, 0, 0);

            var ngayPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            dtpNgayTra.Format = DateTimePickerFormat.Short;
            dtpNgayTra.Width = 130;
            dtpNgayTra.Value = ngayTraMacDinh.Date;
            dtpNgayTra.ValueChanged += async delegate { if (!dangXuLy) await TinhLaiTienAsync(); };
            ngayPanel.Controls.Add(dtpNgayTra);
            ngayPanel.Controls.Add(new Label { Text = "Ngày trả dự kiến:", AutoSize = true, Padding = new Padding(0, 5, 6, 0) });
            topLayout.Controls.Add(ngayPanel, 1, 0);

            lblTongKet.Dock = DockStyle.Fill;
            lblTongKet.ForeColor = Color.FromArgb(0, 103, 184);
            lblTongKet.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            topLayout.Controls.Add(lblTongKet, 0, 1);

            lblThanhToan.Dock = DockStyle.Fill;
            lblThanhToan.TextAlign = ContentAlignment.MiddleRight;
            topLayout.Controls.Add(lblThanhToan, 1, 1);
            cardTop.Controls.Add(topLayout);
            root.Controls.Add(cardTop, 0, 0);

            // Thanh ghi dịch vụ sử dụng
            var cardAdd = new Guna2Panel
            {
                Dock = DockStyle.Fill, FillColor = Color.White, BorderRadius = 10,
                BorderColor = Color.FromArgb(221, 231, 239), BorderThickness = 1, Padding = new Padding(12, 10, 12, 10),
                Margin = new Padding(0, 8, 0, 8)
            };
            var addLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1 };
            addLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44F));
            addLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86F));
            addLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            addLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));

            cboDichVu.Dock = DockStyle.Fill; cboDichVu.DropDownStyle = ComboBoxStyle.DropDownList; cboDichVu.BorderRadius = 7;
            cboDichVu.Margin = new Padding(0, 2, 8, 2);
            numSoLuong.Minimum = 1; numSoLuong.Maximum = 999; numSoLuong.Value = 1;
            numSoLuong.Dock = DockStyle.Fill; numSoLuong.Font = new Font("Segoe UI", 12F);
            numSoLuong.TextAlign = HorizontalAlignment.Center;
            numSoLuong.Margin = new Padding(0, 6, 8, 2);
            txtGhiChu.Dock = DockStyle.Fill; txtGhiChu.BorderRadius = 7; txtGhiChu.PlaceholderText = "Ghi chú (nếu có)";
            txtGhiChu.Margin = new Padding(0, 2, 8, 2);
            btnThemDichVu.Dock = DockStyle.Fill; btnThemDichVu.BorderRadius = 7; btnThemDichVu.Text = "Thêm dịch vụ";
            btnThemDichVu.FillColor = Color.FromArgb(0, 120, 212); btnThemDichVu.ForeColor = Color.White;
            btnThemDichVu.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btnThemDichVu.Margin = new Padding(0, 2, 0, 2);
            btnThemDichVu.Click += async delegate { await ThemDichVuAsync(); };

            addLayout.Controls.Add(cboDichVu, 0, 0);
            addLayout.Controls.Add(numSoLuong, 1, 0);
            addLayout.Controls.Add(txtGhiChu, 2, 0);
            addLayout.Controls.Add(btnThemDichVu, 3, 0);
            cardAdd.Controls.Add(addLayout);
            root.Controls.Add(cardAdd, 0, 1);

            // Bảng dịch vụ đã sử dụng
            UiTheme.StyleGrid(gridDichVu);
            gridDichVu.ReadOnly = true;
            gridDichVu.AllowUserToAddRows = false;
            gridDichVu.Dock = DockStyle.Fill;
            root.Controls.Add(gridDichVu, 0, 2);

            // Footer thao tác sửa/hủy dịch vụ, lập hóa đơn & xuất PDF
            var footer = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };

            var leftPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0)
            };
            btnSuaSoLuong.Width = 126;
            btnSuaSoLuong.Height = 40;
            btnSuaSoLuong.FillColor = Color.FromArgb(232, 244, 255);
            btnSuaSoLuong.ForeColor = Color.FromArgb(0, 103, 184);
            btnSuaSoLuong.BorderThickness = 0;
            btnSuaSoLuong.Click += async delegate { await SuaSoLuongAsync(); };

            btnHuyDichVu.Width = 120;
            btnHuyDichVu.Height = 40;
            btnHuyDichVu.FillColor = Color.FromArgb(253, 242, 242);
            btnHuyDichVu.ForeColor = Color.FromArgb(175, 45, 45);
            btnHuyDichVu.BorderThickness = 0;
            btnHuyDichVu.Click += async delegate { await HuyDichVuAsync(); };

            leftPanel.Controls.Add(btnSuaSoLuong);
            leftPanel.Controls.Add(btnHuyDichVu);

            var rightPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0)
            };
            cboPhuongThuc.DropDownStyle = ComboBoxStyle.DropDownList;
            cboPhuongThuc.Items.AddRange(new object[] { "Tiền mặt tại quầy", "VietQR (đã chuyển khoản)" });
            cboPhuongThuc.SelectedIndex = 0;
            cboPhuongThuc.Width = 205;
            cboPhuongThuc.Font = new Font("Segoe UI", 10.5F);
            cboPhuongThuc.Margin = new Padding(0, 6, 10, 0);

            btnLapHoaDonTraPhong.Width = 195;
            btnLapHoaDonTraPhong.Height = 40;
            btnLapHoaDonTraPhong.Click += async delegate { await LapHoaDonTraPhongAsync(); };

            btnInPdf.Width = 175;
            btnInPdf.Height = 40;
            btnInPdf.FillColor = Color.FromArgb(30, 130, 76);
            btnInPdf.HoverState.FillColor = Color.FromArgb(22, 105, 60);
            btnInPdf.Margin = new Padding(0);
            btnInPdf.Click += delegate { XemVaInHoaDon(); };

            rightPanel.Controls.Add(cboPhuongThuc);
            rightPanel.Controls.Add(btnLapHoaDonTraPhong);
            rightPanel.Controls.Add(btnInPdf);

            footer.Controls.Add(rightPanel);
            footer.Controls.Add(leftPanel);
            root.Controls.Add(footer, 0, 3);

            Controls.Add(root);
        }

        private async Task TaiDuLieuAsync()
        {
            try
            {
                List<DichVuItem> dm = await DichVuHoaDonService.LayDanhMucDichVuAsync(chiDangBan: true);
                if (IsDisposed) return;
                cboDichVu.DataSource = dm;
                cboDichVu.DisplayMember = "HienThi";
                cboDichVu.ValueMember = "Id";
                await TinhLaiTienAsync();
            }
            catch (Exception ex)
            {
                if (!IsDisposed) MessageBox.Show(this, ex.Message, "Lỗi tải dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task TinhLaiTienAsync()
        {
            try
            {
                bangTinhTien = await DichVuHoaDonService.TinhTienLuuTruAsync(stayId, dtpNgayTra.Value.Date);
                if (IsDisposed || bangTinhTien == null) return;

                string maDon = string.IsNullOrEmpty(bangTinhTien.MaDatPhong) ? "Tại quầy" : bangTinhTien.MaDatPhong;
                lblThongTinPhong.Text = string.Format("Phòng {0} • Khách: {1} ({2}) • Nhận: {3} • Mã đơn: {4}",
                    bangTinhTien.RoomNumber, bangTinhTien.CustomerName, bangTinhTien.Phone, bangTinhTien.CheckIn, maDon);

                lblTongKet.Text = string.Format("{0} đêm × {1:N0} đ = {2:N0} đ  |  Dịch vụ: {3:N0} đ  |  TỔNG: {4:N0} đ",
                    bangTinhTien.SoDem, bangTinhTien.DonGiaPhong, bangTinhTien.TienPhong,
                    bangTinhTien.TienDichVu, bangTinhTien.TongTien);

                lblThanhToan.Text = string.Format("Mã TT: {0}\r\nTrạng thái: {1}",
                    string.IsNullOrEmpty(bangTinhTien.MaThanhToan) ? "Chưa tạo QR" : bangTinhTien.MaThanhToan,
                    DichTrangThaiThanhToan(bangTinhTien.TrangThaiThanhToan));

                gridDichVu.DataSource = bangTinhTien.DichVuSuDung ?? new List<SuDungDichVuItem>();
                DinhDangCotBangDichVu();
                bool choSua = !bangTinhTien.HasCheckedOut;
                btnThemDichVu.Enabled = btnSuaSoLuong.Enabled = btnHuyDichVu.Enabled = btnLapHoaDonTraPhong.Enabled = dtpNgayTra.Enabled = choSua;
            }
            catch (Exception ex)
            {
                if (!IsDisposed) MessageBox.Show(this, ex.Message, "Tính tiền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async Task ThemDichVuAsync()
        {
            if (dangXuLy || !(cboDichVu.SelectedItem is DichVuItem dv)) return;
            dangXuLy = true;
            btnThemDichVu.Enabled = false;
            try
            {
                await DichVuHoaDonService.GhiDichVuLuuTruAsync(stayId, dv.Id, (int)numSoLuong.Value, txtGhiChu.Text);
                txtGhiChu.Clear();
                numSoLuong.Value = 1;
                await TinhLaiTienAsync();
            }
            catch (Exception ex)
            {
                if (!IsDisposed) MessageBox.Show(this, ex.Message, "Lỗi thêm dịch vụ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                dangXuLy = false;
                if (!IsDisposed) btnThemDichVu.Enabled = bangTinhTien != null && !bangTinhTien.HasCheckedOut;
            }
        }

        private async Task SuaSoLuongAsync()
        {
            var item = gridDichVu.CurrentRow?.DataBoundItem as SuDungDichVuItem;
            if (item == null || item.DaHuy)
            {
                MessageBox.Show(this, "Chọn một dòng dịch vụ đang hiệu lực để sửa số lượng.");
                return;
            }
            int soMoi = (int)numSoLuong.Value;
            if (MessageBox.Show(this, $"Đổi số lượng \"{item.TenDichVu}\" từ {item.SoLuong} thành {soMoi}?",
                "Sửa số lượng", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                await DichVuHoaDonService.SuaSoLuongDichVuAsync(item.Id, soMoi);
                await TinhLaiTienAsync();
            }
            catch (Exception ex)
            {
                if (!IsDisposed) MessageBox.Show(this, ex.Message, "Lỗi sửa dịch vụ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task HuyDichVuAsync()
        {
            var item = gridDichVu.CurrentRow?.DataBoundItem as SuDungDichVuItem;
            if (item == null || item.DaHuy)
            {
                MessageBox.Show(this, "Chọn một dòng dịch vụ đang hiệu lực để hủy.");
                return;
            }
            if (MessageBox.Show(this, $"Hủy dịch vụ \"{item.TenDichVu}\"?",
                "Xác nhận hủy", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            try
            {
                await DichVuHoaDonService.HuyDichVuLuuTruAsync(item.Id);
                await TinhLaiTienAsync();
            }
            catch (Exception ex)
            {
                if (!IsDisposed) MessageBox.Show(this, ex.Message, "Lỗi hủy dịch vụ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task LapHoaDonTraPhongAsync()
        {
            if (dangXuLy || bangTinhTien == null) return;
            if (MessageBox.Show(this,
                $"Chốt hóa đơn tổng {bangTinhTien.TongTien:N0} đ và trả phòng {bangTinhTien.RoomNumber}?",
                "Xác nhận trả phòng", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;

            dangXuLy = true;
            btnLapHoaDonTraPhong.Enabled = false;
            try
            {
                string phuongThuc = cboPhuongThuc.SelectedIndex == 1 ? "vietqr" : "tien_mat";
                var hd = await DichVuHoaDonService.XuatHoaDonVaTraPhongAsync(stayId, dtpNgayTra.Value.Date, phuongThuc);
                DaTraPhong = true;
                await TinhLaiTienAsync();
                if (!IsDisposed)
                    MessageBox.Show(this, $"Đã lập hóa đơn {hd.MaHoaDon} và trả phòng thành công.", "Hoàn tất",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) MessageBox.Show(this, ex.Message, "Lỗi trả phòng", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                dangXuLy = false;
                if (!IsDisposed && bangTinhTien != null) btnLapHoaDonTraPhong.Enabled = !bangTinhTien.HasCheckedOut;
            }
        }

        private void XemVaInHoaDon()
        {
            if (bangTinhTien == null) return;
            using (var doc = new PrintDocument())
            {
                doc.DocumentName = string.IsNullOrEmpty(bangTinhTien.MaHoaDon)
                    ? "TamTinh_Phong_" + bangTinhTien.RoomNumber
                    : bangTinhTien.MaHoaDon;
                doc.PrintPage += VeTrangHoaDon;
                using (var preview = new PrintPreviewDialog { Document = doc, Width = 860, Height = 640 })
                {
                    preview.ShowDialog(this);
                }
            }
        }

        private void VeTrangHoaDon(object sender, PrintPageEventArgs e)
        {
            Graphics g = e.Graphics;
            float x = 60, y = 60;
            using (var fTitle = new Font("Segoe UI", 16, FontStyle.Bold))
            using (var fBold = new Font("Segoe UI", 10, FontStyle.Bold))
            using (var fReg = new Font("Segoe UI", 10))
            {
                g.DrawString("KHÁCH SẠN HOTELDESK - HÓA ĐƠN THANH TOÁN", fTitle, Brushes.Black, x, y);
                y += 38;
                g.DrawString("Mã hóa đơn: " + (string.IsNullOrEmpty(bangTinhTien.MaHoaDon) ? "(Tạm tính)" : bangTinhTien.MaHoaDon), fBold, Brushes.Black, x, y);
                y += 24;
                g.DrawString($"Khách hàng: {bangTinhTien.CustomerName}  |  SĐT: {bangTinhTien.Phone}  |  Phòng: {bangTinhTien.RoomNumber}", fReg, Brushes.Black, x, y);
                y += 22;
                g.DrawString($"Nhận phòng: {bangTinhTien.CheckIn}  |  Trả phòng: {bangTinhTien.CheckOut}  |  Số đêm: {bangTinhTien.SoDem}", fReg, Brushes.Black, x, y);
                y += 22;
                g.DrawString($"Trạng thái thanh toán: {DichTrangThaiThanhToan(bangTinhTien.TrangThaiThanhToan)}", fReg, Brushes.Black, x, y);
                y += 32;

                g.DrawLine(Pens.Gray, x, y, x + 680, y);
                y += 10;
                g.DrawString($"1. Tiền phòng ({bangTinhTien.SoDem} đêm × {bangTinhTien.DonGiaPhong:N0} đ)", fBold, Brushes.Black, x, y);
                g.DrawString($"{bangTinhTien.TienPhong:N0} đ", fBold, Brushes.Black, x + 520, y);
                y += 28;

                int stt = 2;
                foreach (var dv in bangTinhTien.DichVuSuDung ?? new List<SuDungDichVuItem>())
                {
                    if (dv.DaHuy) continue;
                    g.DrawString($"{stt++}. {dv.TenDichVu} ({dv.SoLuong} {dv.DonViTinh} × {dv.DonGia:N0} đ)", fReg, Brushes.Black, x, y);
                    g.DrawString($"{dv.ThanhTien:N0} đ", fReg, Brushes.Black, x + 520, y);
                    y += 24;
                }

                y += 10;
                g.DrawLine(Pens.Gray, x, y, x + 680, y);
                y += 14;
                g.DrawString($"TỔNG CỘNG: {bangTinhTien.TongTien:N0} đ", fTitle, Brushes.Black, x + 360, y);
            }
        }

        private void DinhDangCotBangDichVu()
        {
            if (gridDichVu.Columns["MaDichVu"] != null) gridDichVu.Columns["MaDichVu"].Visible = false;
            if (gridDichVu.Columns["TrangThai"] != null) gridDichVu.Columns["TrangThai"].Visible = false;
            if (gridDichVu.Columns["DaHuy"] != null) gridDichVu.Columns["DaHuy"].Visible = false;

            if (gridDichVu.Columns["Id"] != null) { gridDichVu.Columns["Id"].HeaderText = "Mã"; gridDichVu.Columns["Id"].FillWeight = 45; }
            if (gridDichVu.Columns["TenDichVu"] != null) { gridDichVu.Columns["TenDichVu"].HeaderText = "Tên dịch vụ"; gridDichVu.Columns["TenDichVu"].FillWeight = 140; }
            if (gridDichVu.Columns["DonViTinh"] != null) { gridDichVu.Columns["DonViTinh"].HeaderText = "Đơn vị"; gridDichVu.Columns["DonViTinh"].FillWeight = 70; }
            if (gridDichVu.Columns["DonGia"] != null)
            {
                gridDichVu.Columns["DonGia"].HeaderText = "Đơn giá";
                gridDichVu.Columns["DonGia"].DefaultCellStyle.Format = "N0";
                gridDichVu.Columns["DonGia"].FillWeight = 85;
            }
            if (gridDichVu.Columns["SoLuong"] != null) { gridDichVu.Columns["SoLuong"].HeaderText = "SL"; gridDichVu.Columns["SoLuong"].FillWeight = 50; }
            if (gridDichVu.Columns["ThanhTien"] != null)
            {
                gridDichVu.Columns["ThanhTien"].HeaderText = "Thành tiền";
                gridDichVu.Columns["ThanhTien"].DefaultCellStyle.Format = "N0";
                gridDichVu.Columns["ThanhTien"].FillWeight = 95;
            }
            if (gridDichVu.Columns["GhiChu"] != null) { gridDichVu.Columns["GhiChu"].HeaderText = "Ghi chú"; gridDichVu.Columns["GhiChu"].FillWeight = 120; }
            if (gridDichVu.Columns["TrangThaiHienThi"] != null) { gridDichVu.Columns["TrangThaiHienThi"].HeaderText = "Trạng thái"; gridDichVu.Columns["TrangThaiHienThi"].FillWeight = 80; }
        }

        private static string DichTrangThaiThanhToan(string trangThai)
        {
            switch (trangThai)
            {
                case "da_thanh_toan": return "Đã thanh toán (VietQR)";
                case "thanh_toan_tai_quay": return "Đã thanh toán tại quầy";
                case "cho_thanh_toan": return "Đang chờ thanh toán QR";
                default: return "Chưa thanh toán";
            }
        }
    }
}
