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
        private readonly Guna2Button btnSuaSoLuong = new Guna2Button();
        private readonly Guna2Button btnHuyDichVu = new Guna2Button();
        private readonly Guna2DataGridView gridDichVu = new Guna2DataGridView();
        private readonly ComboBox cboPhuongThuc = new ComboBox();
        private readonly Guna2Button btnLapHoaDonTraPhong = new Guna2Button();
        private readonly Guna2Button btnInPdf = new Guna2Button();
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
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 110F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 74F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));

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
                BorderColor = Color.FromArgb(221, 231, 239), BorderThickness = 1, Padding = new Padding(12),
                Margin = new Padding(0, 8, 0, 8)
            };
            var addLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1 };
            addLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
            addLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90F));
            addLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            addLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26F));

            cboDichVu.Dock = DockStyle.Fill; cboDichVu.DropDownStyle = ComboBoxStyle.DropDownList; cboDichVu.BorderRadius = 7;
            numSoLuong.Minimum = 1; numSoLuong.Maximum = 999; numSoLuong.Value = 1;
            numSoLuong.Dock = DockStyle.Fill; numSoLuong.Font = new Font("Segoe UI", 10F);
            txtGhiChu.Dock = DockStyle.Fill; txtGhiChu.BorderRadius = 7; txtGhiChu.PlaceholderText = "Ghi chú (nếu có)";
            btnThemDichVu.Dock = DockStyle.Fill; btnThemDichVu.BorderRadius = 7; btnThemDichVu.Text = "Thêm dịch vụ";
            btnThemDichVu.FillColor = Color.FromArgb(0, 120, 212); btnThemDichVu.ForeColor = Color.White;
            btnThemDichVu.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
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
            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = new Padding(0, 8, 0, 0) };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190F));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160F));

            btnSuaSoLuong.Text = "Sửa số lượng"; btnSuaSoLuong.Dock = DockStyle.Fill; btnSuaSoLuong.BorderRadius = 7;
            btnSuaSoLuong.FillColor = Color.FromArgb(232, 244, 255); btnSuaSoLuong.ForeColor = Color.FromArgb(0, 103, 184);
            btnSuaSoLuong.Margin = new Padding(0, 0, 6, 0);
            btnSuaSoLuong.Click += async delegate { await SuaSoLuongAsync(); };

            btnHuyDichVu.Text = "Hủy dịch vụ"; btnHuyDichVu.Dock = DockStyle.Fill; btnHuyDichVu.BorderRadius = 7;
            btnHuyDichVu.FillColor = Color.FromArgb(253, 242, 242); btnHuyDichVu.ForeColor = Color.FromArgb(175, 45, 45);
            btnHuyDichVu.Margin = new Padding(0, 0, 6, 0);
            btnHuyDichVu.Click += async delegate { await HuyDichVuAsync(); };

            cboPhuongThuc.DropDownStyle = ComboBoxStyle.DropDownList;
            cboPhuongThuc.Items.AddRange(new object[] { "Tiền mặt tại quầy", "VietQR (đã chuyển khoản)" });
            cboPhuongThuc.SelectedIndex = 0;
            cboPhuongThuc.Dock = DockStyle.Fill;

            btnLapHoaDonTraPhong.Text = "Lập hóa đơn & Trả phòng";
            btnLapHoaDonTraPhong.Dock = DockStyle.Fill; btnLapHoaDonTraPhong.BorderRadius = 7;
            btnLapHoaDonTraPhong.FillColor = Color.FromArgb(0, 120, 212); btnLapHoaDonTraPhong.ForeColor = Color.White;
            btnLapHoaDonTraPhong.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btnLapHoaDonTraPhong.Margin = new Padding(6, 0, 6, 0);
            btnLapHoaDonTraPhong.Click += async delegate { await LapHoaDonTraPhongAsync(); };

            btnInPdf.Text = "Xem & In / Xuất PDF";
            btnInPdf.Dock = DockStyle.Fill; btnInPdf.BorderRadius = 7;
            btnInPdf.FillColor = Color.FromArgb(30, 130, 76); btnInPdf.ForeColor = Color.White;
            btnInPdf.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btnInPdf.Click += delegate { XemVaInHoaDon(); };

            footer.Controls.Add(btnSuaSoLuong, 0, 0);
            footer.Controls.Add(btnHuyDichVu, 1, 0);
            footer.Controls.Add(cboPhuongThuc, 2, 0);
            footer.Controls.Add(btnLapHoaDonTraPhong, 3, 0);
            footer.Controls.Add(btnInPdf, 4, 0);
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
