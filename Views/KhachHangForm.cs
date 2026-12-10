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
        private readonly Timer gomThongBao = new Timer { Interval = 300 };
        private readonly Timer doiSoat = new Timer { Interval = 15000 };
        private Control nutLamMoi;
        private bool dangTai, canTaiLai;
        private int? soPhong;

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
            nutLamMoi = lamMoi;
            var hoSo = UiTheme.Button("Hồ sơ cá nhân");
            var donDatPhong = UiTheme.Button("Đơn đặt phòng");
            var datPhong = UiTheme.Button("Tìm và đặt phòng", true);
            var chatAi = UiTheme.Button("Chat AI và FAQ");
            var dangXuat = UiTheme.Button("Đăng xuất");
            thaoTac.Controls.AddRange(new Control[] { datPhong, donDatPhong, chatAi, lamMoi, hoSo, dangXuat });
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
            chatAi.Click += delegate
            {
                using (var chat = new ChatAiForm()) chat.ShowDialog(this);
            };
            datPhong.Click += delegate
            {
                if (HotelSession.CurrentAccount?.LaKhachHang != true) return;
                using (var timPhong = new DatPhongForm())
                {
                    if (timPhong.ShowDialog(this) != DialogResult.OK || HotelSession.CurrentAccount?.LaKhachHang != true) return;
                    using (var don = new DonDatPhongCuaKhachForm(timPhong.MaDonMoi)) don.ShowDialog(this);
                }
            };
            donDatPhong.Click += delegate
            {
                if (HotelSession.CurrentAccount?.LaKhachHang != true) return;
                using (var cuaSo = new DonDatPhongCuaKhachForm()) cuaSo.ShowDialog(this);
            };
            hoSo.Click += async delegate
            {
                using (var cuaSo = new HoSoCaNhanForm())
                {
                    cuaSo.ShowDialog(this);
                    if (cuaSo.CanDangNhapLai) await LoginForm.DangXuatAsync(this);
                }
            };
            dangXuat.Click += async delegate { await LoginForm.DangXuatAsync(this); };
            gomThongBao.Tick += async delegate { gomThongBao.Stop(); await TaiDanhMucAsync(nutLamMoi); };
            doiSoat.Tick += delegate { HenTaiLai(); };
            HotelSession.DataChanged += DuLieuThayDoi;
            HotelSession.RealtimeChanged += RealtimeThayDoi;
            HotelSession.AuthenticationLost += PhienKetThuc;
            HotelSession.Authenticated += HoSoThayDoi;
            Disposed += delegate
            {
                HotelSession.DataChanged -= DuLieuThayDoi;
                HotelSession.RealtimeChanged -= RealtimeThayDoi;
                HotelSession.AuthenticationLost -= PhienKetThuc;
                HotelSession.Authenticated -= HoSoThayDoi;
                gomThongBao.Dispose();
                doiSoat.Dispose();
            };
            doiSoat.Interval = HotelSession.RealtimeDaKetNoi ? 60000 : 15000;
            doiSoat.Start();
        }

        private void DangLenGiaoDien(Action thaoTac)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { if (!IsDisposed) thaoTac(); })); }
            catch (InvalidOperationException) { }
        }

        private void DuLieuThayDoi(string chuDe) { if (chuDe == "ROOMS_CHANGED") HenTaiLai(); }
        private void HenTaiLai()
        {
            DangLenGiaoDien(() =>
            {
                if (!Visible || HotelSession.CurrentAccount?.LaKhachHang != true) return;
                if (dangTai) canTaiLai = true;
                else if (!gomThongBao.Enabled) gomThongBao.Start();
            });
        }

        private void RealtimeThayDoi()
        {
            DangLenGiaoDien(() =>
            {
                doiSoat.Interval = HotelSession.RealtimeDaKetNoi ? 60000 : 15000;
                if (!dangTai && soPhong.HasValue) HienTrangThai();
            });
        }

        private void HoSoThayDoi()
        {
            DangLenGiaoDien(() =>
            {
                if (HotelSession.CurrentAccount?.LaKhachHang == true) HenTaiLai();
                else { danhMuc.DataSource = null; soPhong = null; trangThai.Text = "Quyền tài khoản đã thay đổi. Vui lòng đăng xuất và đăng nhập lại."; }
            });
        }

        private void PhienKetThuc()
        {
            DangLenGiaoDien(() =>
            {
                if (HotelSession.CurrentAccount != null) return;
                danhMuc.DataSource = null;
                soPhong = null;
                Close(); // LoginForm sẽ hiện lại khi phiên đã kết thúc.
            });
        }

        private void HienTrangThai()
        {
            string cheDo = HotelSession.RealtimeDaKetNoi ? "Đồng bộ trực tiếp" : "Đang kết nối Realtime · Tự tải lại mỗi 15 giây";
            trangThai.Text = "Số phòng trong danh mục: " + soPhong.GetValueOrDefault() + " · " + cheDo;
        }

        private async Task TaiDanhMucAsync(Control lamMoi)
        {
            if (IsDisposed || HotelSession.CurrentAccount?.LaKhachHang != true) return;
            if (dangTai) { canTaiLai = true; return; }
            dangTai = true;
            gomThongBao.Stop();
            lamMoi.Enabled = false;
            trangThai.Text = "Đang tải danh mục phòng...";
            try
            {
                do
                {
                    canTaiLai = false;
                    long phien = HotelSession.PhienHienTai;
                    var phong = await RoomService.GetRoomCatalogAsync();
                    if (IsDisposed || HotelSession.CurrentAccount?.LaKhachHang != true) return;
                    if (phien != HotelSession.PhienHienTai) { canTaiLai = true; continue; }
                    danhMuc.DataSource = phong;
                    soPhong = phong.Count;
                    HienTrangThai();
                } while (canTaiLai && !IsDisposed && Visible);
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                danhMuc.DataSource = null;
                soPhong = null;
                trangThai.Text = "Chưa tải được danh mục phòng. " + ex.Message;
            }
            finally
            {
                dangTai = false;
                if (!IsDisposed) lamMoi.Enabled = HotelSession.CurrentAccount?.LaKhachHang == true;
            }
        }
    }
}
