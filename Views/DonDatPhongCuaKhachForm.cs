using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ChuuongTrinhQuanLyKhachSan.UI;
using Guna.UI2.WinForms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    internal sealed class DonDatPhongCuaKhachForm : Form
    {
        private readonly DataGridView danhSach = new DataGridView { Dock = DockStyle.Fill };
        private readonly Label trangThai = UiTheme.Label("", 10);
        private readonly Label tieuDeQr = UiTheme.Label("VietQR", 14, true);
        private readonly Label demNguoc = UiTheme.Label("", 11, true);
        private readonly RowStyle hangAnhQr = new RowStyle(SizeType.Percent, 100);
        private readonly PictureBox anhQr = new PictureBox
        {
            Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White,
            AccessibleName = "Mã VietQR của đơn đặt phòng"
        };
        private readonly TextBox thongTinQr = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            BackColor = Color.White, BorderStyle = BorderStyle.None, AccessibleName = "Thông tin chuyển khoản"
        };
        private readonly Guna2Button nutTao;
        private readonly Guna2Button nutTai;
        private readonly Guna2Button nutHuy;
        private readonly Timer dongHo = new Timer { Interval = 1000 };
        private readonly Timer doiSoat = new Timer { Interval = 15000 };
        private readonly long phienMo = HotelSession.PhienHienTai;
        private Stopwatch dongHoYeuCau;
        private TimeSpan thoiHan;
        private string noiDungDangHien;
        private bool dangTai;

        public DonDatPhongCuaKhachForm(int? maDonMoi = null)
        {
            Text = "HotelDesk | Đơn đặt phòng";
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(920, 560);
            MinimumSize = new Size(835, 530);
            Font = new Font("Segoe UI", 10);
            BackColor = UiTheme.Canvas;

            var boCuc = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 4
            };
            boCuc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            boCuc.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 314));
            boCuc.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            boCuc.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            boCuc.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            boCuc.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(boCuc);

            var tieuDe = UiTheme.Label("Đơn đặt phòng của tôi", 21, true);
            tieuDe.Margin = new Padding(0, 0, 0, 16);
            boCuc.Controls.Add(tieuDe, 0, 0);
            boCuc.SetColumnSpan(tieuDe, 2);

            UiTheme.StyleGrid(danhSach, dinhDangCotTuDong: false);
            danhSach.AutoGenerateColumns = false;
            danhSach.AccessibleName = "Danh sách đơn đặt phòng";
            danhSach.Columns.AddRange(
                Cot(nameof(DonDatPhongCuaKhach.MaDon), "Mã đơn", 85),
                Cot(nameof(DonDatPhongCuaKhach.NgayNhan), "Ngày đến", 100),
                Cot(nameof(DonDatPhongCuaKhach.NgayTra), "Ngày đi", 100),
                Cot(nameof(DonDatPhongCuaKhach.SoTienHienThi), "Số tiền", 94),
                Cot(nameof(DonDatPhongCuaKhach.TrangThai), "Trạng thái", 120));
            danhSach.Columns[4].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            danhSach.CellFormatting += DinhDangCot;
            danhSach.Margin = new Padding(0, 0, 12, 0);
            boCuc.Controls.Add(danhSach, 0, 1);
            var panelQr = TaoPanelQr();
            boCuc.Controls.Add(panelQr, 1, 1);
            boCuc.SetRowSpan(panelQr, 2);

            var tai = UiTheme.Button("Tải lại");
            tai.Width = 82;
            var tao = UiTheme.Button("Tạo mã VietQR", true);
            tao.Width = 132;
            var huy = UiTheme.Button("Hủy đơn");
            huy.Width = 94;
            var dong = UiTheme.Button("Đóng");
            dong.Width = 86;
            nutTai = tai;
            nutTao = tao;
            nutHuy = huy;
            var thaoTac = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(0, 10, 0, 0),
                WrapContents = false
            };
            thaoTac.Controls.AddRange(new Control[] { tao, huy, tai, dong });
            boCuc.Controls.Add(thaoTac, 0, 2);
            trangThai.Dock = DockStyle.Fill;
            trangThai.MinimumSize = new Size(0, 26);
            trangThai.MaximumSize = new Size(780, 0);
            boCuc.Controls.Add(trangThai, 0, 3);
            boCuc.SetColumnSpan(trangThai, 2);

            Shown += async delegate
            {
                doiSoat.Start();
                await XuLyAsync("Đang tải các đơn đặt phòng…", () => NapDanhSachAsync(maDonMoi));
            };
            tai.Click += async delegate { await TaiDonAsync(); };
            tao.Click += async delegate { await CapNhatQrAsync(true); };
            huy.Click += async delegate { await HuyDonAsync(); };
            dong.Click += delegate { Close(); };
            CancelButton = dong;
            danhSach.CurrentCellChanged += delegate { if (!dangTai) HienDonHienTai(); };
            dongHo.Tick += async delegate
            {
                CapNhatDemNguoc();
                if (anhQr.Image == null) await TaiDonAsync(thongBao: false);
            };
            doiSoat.Tick += async delegate
            {
                if (anhQr.Image != null) await CapNhatQrAsync(false);
                else if (danhSach.DataSource == null || danhSach.Rows.Cast<DataGridViewRow>()
                    .Any(hang => (hang.DataBoundItem as DonDatPhongCuaKhach)?.TrangThai == "pending_payment"))
                    await TaiDonAsync(thongBao: false);
            };
            HotelSession.AuthenticationLost += KiemTraPhien;
            HotelSession.Authenticated += KiemTraPhien;
            Disposed += delegate
            {
                HotelSession.AuthenticationLost -= KiemTraPhien;
                HotelSession.Authenticated -= KiemTraPhien;
                XoaQr();
                dongHo.Dispose();
                doiSoat.Dispose();
            };
            CapNhatNut();
        }

        private bool PhienHopLe => !IsDisposed && phienMo == HotelSession.PhienHienTai
            && HotelSession.CurrentAccount?.LaKhachHang == true;
        private DonDatPhongCuaKhach DonHienTai => danhSach.CurrentRow?.DataBoundItem as DonDatPhongCuaKhach;
        private bool CoTheTaoQr => DonHienTai?.TrangThai == "pending_payment"
            && DonHienTai.QrDaBat && !DonHienTai.DaThanhToan;
        private bool CoTheHuy => DonHienTai?.TrangThai == "pending_payment" && !DonHienTai.DaThanhToan;

        private Control TaoPanelQr()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(12),
                BackColor = Color.White, ColumnCount = 1, RowCount = 4
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            panel.RowStyles.Add(hangAnhQr);
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            panel.Controls.Add(tieuDeQr, 0, 0);
            panel.Controls.Add(anhQr, 0, 1);
            panel.Controls.Add(demNguoc, 0, 2);
            panel.Controls.Add(thongTinQr, 0, 3);
            return panel;
        }

        private static DataGridViewTextBoxColumn Cot(string ten, string nhan, int rong)
        {
            return new DataGridViewTextBoxColumn
            {
                DataPropertyName = ten, HeaderText = nhan, FillWeight = rong,
                MinimumWidth = 70, SortMode = DataGridViewColumnSortMode.NotSortable
            };
        }

        private void DinhDangCot(object sender, DataGridViewCellFormattingEventArgs e)
        {
            string ten = danhSach.Columns[e.ColumnIndex].DataPropertyName;
            if (ten == nameof(DonDatPhongCuaKhach.TrangThai))
            {
                switch (e.Value as string)
                {
                    case "pending_payment": e.Value = "Chờ thanh toán"; break;
                    case "checked_in": e.Value = "Đã nhận phòng"; break;
                    case "confirmed":
                        var don = danhSach.Rows[e.RowIndex].DataBoundItem as DonDatPhongCuaKhach;
                        e.Value = don?.DaThanhToan == true ? "Đã thanh toán" : "Đã xác nhận";
                        break;
                    case "cancelled": e.Value = "Đã hủy"; break;
                    case "expired": e.Value = "Hết hạn giữ chỗ"; break;
                }
                e.FormattingApplied = true;
            }
            else if (e.Value is long soTien)
            {
                e.Value = UiTheme.Money(soTien);
                e.FormattingApplied = true;
            }
            else if ((ten == nameof(DonDatPhongCuaKhach.NgayNhan) || ten == nameof(DonDatPhongCuaKhach.NgayTra))
                && DateTime.TryParseExact(e.Value as string, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime ngay))
            {
                e.Value = ngay.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                e.FormattingApplied = true;
            }
        }

        private Task TaiDonAsync(bool thongBao = true)
        {
            return XuLyAsync(thongBao ? "Đang tải các đơn đặt phòng…" : null,
                () => NapDanhSachAsync(DonHienTai?.Id));
        }

        private async Task HuyDonAsync()
        {
            var don = DonHienTai;
            if (don == null || !CoTheHuy) return;
            if (MessageBox.Show(this, "Hủy đơn " + don.MaDon + " và trả lại phòng đang giữ chỗ?", "Hủy đơn đặt phòng",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            await XuLyAsync("Đang hủy đơn…", async () =>
            {
                if (!await RoomService.HuyDonDatPhongAsync(don.Id))
                    throw new InvalidOperationException("Chưa nhận được xác nhận hủy đơn.");
                if (!PhienHopLe) return;
                XoaQr();
                await NapDanhSachAsync(don.Id);
            });
        }

        private async Task NapDanhSachAsync(int? maDonDangChon)
        {
            var cacDon = await DichVuThanhToan.DocDonDatPhongCuaKhachAsync();
            if (!PhienHopLe) return;
            if (cacDon == null) throw new InvalidOperationException("Chưa đọc được danh sách đơn đặt phòng.");
            int hangDau = danhSach.FirstDisplayedScrollingRowIndex;
            danhSach.DataSource = cacDon;
            if (maDonDangChon.HasValue)
            {
                int viTri = cacDon.FindIndex(don => don.Id == maDonDangChon.Value);
                if (viTri >= 0) danhSach.CurrentCell = danhSach.Rows[viTri].Cells[0];
            }
            if (hangDau >= 0 && hangDau < danhSach.Rows.Count)
                danhSach.FirstDisplayedScrollingRowIndex = hangDau;
            HienDonHienTai();
        }

        private async Task CapNhatQrAsync(bool tao)
        {
            var don = DonHienTai;
            if (don == null || (tao ? !CoTheTaoQr : anhQr.Image == null)) return;

            await XuLyAsync(tao ? "Đang tạo mã VietQR…" : null, async () =>
            {
                var thoiGianGoi = Stopwatch.StartNew();
                var qr = tao
                    ? await DichVuThanhToan.TaoVietQrDatPhongAsync(don.Id)
                    : await DichVuThanhToan.DocVietQrDatPhongAsync(don.Id);
                if (!PhienHopLe || don != DonHienTai) return;

                if (qr == null || !DateTimeOffset.TryParse(qr.GioMayChu, CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal, out DateTimeOffset gioMayChu)
                    || !DateTimeOffset.TryParse(qr.HetHanLuc, CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal, out DateTimeOffset hetHan)
                    || hetHan - gioMayChu <= thoiGianGoi.Elapsed)
                {
                    XoaQr();
                    await NapDanhSachAsync(don.Id);
                    if (PhienHopLe && DonHienTai?.Id == don.Id && CoTheTaoQr)
                        trangThai.Text = "Mã QR không còn hiệu lực. Hãy kiểm tra lại trước khi chuyển khoản.";
                    return;
                }

                if (anhQr.Image == null || noiDungDangHien != qr.NoiDungQr)
                    DoiAnhQr(TaoAnhQr.Tao(qr.NoiDungQr));
                noiDungDangHien = qr.NoiDungQr;
                thoiHan = hetHan - gioMayChu;
                dongHoYeuCau = thoiGianGoi;
                tieuDeQr.Text = UiTheme.Money(qr.SoTien);
                thongTinQr.Text = qr.TenNganHang + " · " + qr.SoTaiKhoan + Environment.NewLine
                    + qr.TenNguoiNhan + Environment.NewLine + "Nội dung: " + qr.MaThanhToan;
                trangThai.Text = "Đơn " + qr.MaDon + " · Kiểm tra người nhận, số tiền và giữ nguyên nội dung chuyển khoản.";
                CapNhatDemNguoc();
                if (anhQr.Image != null) dongHo.Start();
            });
        }

        private async Task XuLyAsync(string thongBao, Func<Task> thaoTac)
        {
            if (!PhienHopLe || dangTai) return;
            dangTai = true;
            CapNhatNut();
            if (thongBao != null) trangThai.Text = thongBao;
            try { await thaoTac(); }
            catch (Exception ex)
            {
                if (!PhienHopLe) return;
                if (DonHienTai?.DaThanhToan != true) XoaQr();
                trangThai.Text = "Chưa cập nhật được dữ liệu. " + ex.Message;
            }
            finally
            {
                dangTai = false;
                if (PhienHopLe) CapNhatNut();
            }
        }

        private void HienDonHienTai()
        {
            XoaQr();
            var don = DonHienTai;
            if (don == null) trangThai.Text = "Bạn chưa có đơn đặt phòng.";
            else if (don.DaThanhToan) HienXacNhanThanhToan(don);
            else if (don.TrangThai == "expired") trangThai.Text = "Đã hết thời hạn giữ chỗ.";
            else if (don.TrangThai == "cancelled") trangThai.Text = "Đơn đặt phòng đã bị hủy.";
            else if (don.TrangThai != "pending_payment") trangThai.Text = "Đơn này hiện không chờ thanh toán.";
            else
            {
                string hanGiuCho = DateTimeOffset.TryParse(don.GiuChoDen, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out DateTimeOffset hetHan)
                    ? "Giữ chỗ đến " + hetHan.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm dd/MM", CultureInfo.InvariantCulture) + ". "
                    : "";
                trangThai.Text = hanGiuCho + (don.QrDaBat
                    ? "Bấm Tạo mã VietQR để xem thông tin chuyển khoản."
                    : "Thanh toán VietQR cho đặt phòng chưa được bật.");
            }
            CapNhatNut();
        }

        private void HienXacNhanThanhToan(DonDatPhongCuaKhach don)
        {
            tieuDeQr.Text = "Đã thanh toán";
            anhQr.Visible = false;
            hangAnhQr.SizeType = SizeType.Absolute;
            hangAnhQr.Height = 12;
            demNguoc.ForeColor = UiTheme.Primary;
            demNguoc.Text = "Đã nhận " + UiTheme.Money(don.SoTienDaTra.Value);
            thongTinQr.AccessibleName = "Chi tiết thanh toán";
            thongTinQr.Text = "Mã đơn: " + don.MaDon;
            if (DateTimeOffset.TryParse(don.ThanhToanLuc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out DateTimeOffset lucNhan))
                thongTinQr.AppendText(Environment.NewLine + "Nhận lúc: " + lucNhan.ToOffset(TimeSpan.FromHours(7))
                    .ToString("HH:mm · dd/MM/yyyy", CultureInfo.InvariantCulture));
            trangThai.Text = don.TrangThai == "cancelled"
                ? "Đơn đã hủy. Vui lòng liên hệ khách sạn về khoản đã thanh toán."
                : "SePay đã xác nhận khoản thanh toán cho đơn " + don.MaDon + ".";
        }

        private void CapNhatNut()
        {
            danhSach.Enabled = !dangTai;
            nutTai.Enabled = !dangTai;
            nutTao.Enabled = !dangTai && CoTheTaoQr && anhQr.Image == null;
            nutHuy.Enabled = !dangTai && CoTheHuy;
        }

        private void CapNhatDemNguoc()
        {
            if (dongHoYeuCau == null) return;
            TimeSpan conLai = thoiHan - dongHoYeuCau.Elapsed;
            if (conLai <= TimeSpan.Zero)
            {
                XoaQr();
                trangThai.Text = "Đang kiểm tra trạng thái đơn…";
                return;
            }
            demNguoc.Text = "Còn " + (int)conLai.TotalMinutes + ":" + conLai.Seconds.ToString("00");
        }

        private void XoaQr()
        {
            dongHo.Stop();
            dongHoYeuCau = null;
            noiDungDangHien = null;
            DoiAnhQr(null);
            demNguoc.Text = "";
            demNguoc.ForeColor = UiTheme.Ink;
            hangAnhQr.SizeType = SizeType.Percent;
            hangAnhQr.Height = 100;
            anhQr.Visible = true;
            thongTinQr.AccessibleName = "Thông tin chuyển khoản";
            thongTinQr.Clear();
            tieuDeQr.Text = "VietQR";
        }

        private void DoiAnhQr(Image anhMoi)
        {
            var anhCu = anhQr.Image;
            anhQr.Image = anhMoi;
            anhCu?.Dispose();
        }

        private void KiemTraPhien()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { if (!IsDisposed && !PhienHopLe) Close(); })); }
            catch (InvalidOperationException) { }
        }
    }
}
