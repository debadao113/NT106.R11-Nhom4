using System;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;
using ChuuongTrinhQuanLyKhachSan.UI;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    internal sealed class KhachHangForm : Form
    {
        private readonly DataGridView danhMuc = new DataGridView { Dock = DockStyle.Fill };
        private readonly Label trangThai = UiTheme.Label("", 9);

        public KhachHangForm()
        {
            Text = "HotelDesk | Khách hàng";
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(760, 460);
            MinimumSize = new Size(500, 330);
            BackColor = UiTheme.Canvas;

            var boCuc = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16),
                ColumnCount = 1,
                RowCount = 4
            };
            boCuc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            boCuc.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            boCuc.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            boCuc.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            boCuc.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(boCuc);
            boCuc.Controls.Add(UiTheme.Label("Danh mục phòng", 18, true), 0, 0);

            var thaoTac = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            var lamMoi = UiTheme.Button("Làm mới", true);
            var hoSo = UiTheme.Button("Hồ sơ cá nhân");
            var dangXuat = UiTheme.Button("Đăng xuất");
            thaoTac.Controls.AddRange(new Control[] { lamMoi, hoSo, dangXuat });
            boCuc.Controls.Add(thaoTac, 0, 1);

            UiTheme.StyleGrid(danhMuc);
            danhMuc.AutoGenerateColumns = false;
            danhMuc.Columns.AddRange(
                new DataGridViewTextBoxColumn { DataPropertyName = nameof(Room.Type), HeaderText = "Loại phòng" },
                new DataGridViewTextBoxColumn { DataPropertyName = nameof(Room.Bed), HeaderText = "Giường" },
                new DataGridViewTextBoxColumn
                {
                    DataPropertyName = nameof(Room.Price),
                    HeaderText = "Giá phòng (đ)",
                    DefaultCellStyle = new DataGridViewCellStyle
                    {
                        Format = "N0",
                        FormatProvider = CultureInfo.GetCultureInfo("vi-VN"),
                        Alignment = DataGridViewContentAlignment.MiddleRight
                    }
                });
            boCuc.Controls.Add(danhMuc, 0, 2);
            trangThai.ForeColor = UiTheme.Muted;
            trangThai.Dock = DockStyle.Fill;
            boCuc.Controls.Add(trangThai, 0, 3);

            Shown += async delegate { await TaiDanhMucAsync(lamMoi); };
            lamMoi.Click += async delegate { await TaiDanhMucAsync(lamMoi); };
            hoSo.Click += async delegate
            {
                using (var cuaSo = new HoSoCaNhanForm())
                {
                    cuaSo.ShowDialog(this);
                    if (cuaSo.CanDangNhapLai) await LoginForm.DangXuatAsync(this);
                }
            };
            dangXuat.Click += async delegate { await LoginForm.DangXuatAsync(this); };
        }

        private async Task TaiDanhMucAsync(Control lamMoi)
        {
            lamMoi.Enabled = false;
            trangThai.Text = "Đang tải danh mục phòng...";
            try
            {
                var phong = await RoomService.GetRoomCatalogAsync();
                if (IsDisposed || HotelSession.CurrentAccount?.LaKhachHang != true) return;
                danhMuc.DataSource = phong;
                trangThai.Text = phong.Count == 0 ? "Danh mục phòng đang trống." : "Số phòng trong danh mục: " + phong.Count;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                danhMuc.DataSource = null;
                trangThai.Text = "Chưa tải được danh mục phòng. " + ex.Message;
            }
            finally
            {
                if (!IsDisposed) lamMoi.Enabled = true;
            }
        }
    }
}
