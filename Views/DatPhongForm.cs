using System;
using System.Drawing;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using ChuuongTrinhQuanLyKhachSan.UI;
using Guna.UI2.WinForms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    internal sealed class DatPhongForm : Form
    {
        private static DateTime HomNay => DateTime.UtcNow.AddHours(7).Date;
        private readonly long phienMo = HotelSession.PhienHienTai;
        private readonly DateTimePicker ngayNhan = TaoBoChonNgay("Ngày đến", HomNay);
        private readonly DateTimePicker ngayTra = TaoBoChonNgay("Ngày đi", HomNay.AddDays(1));
        private readonly TextBox hoTen = new TextBox { Width = 200, MaxLength = 150, AccessibleName = "Họ tên" };
        private readonly TextBox dienThoai = new TextBox { Width = 150, MaxLength = 21, AccessibleName = "Số điện thoại" };
        private readonly DataGridView danhSach = new DataGridView { Dock = DockStyle.Fill, AccessibleName = "Phòng trống" };
        private readonly Label trangThai = UiTheme.Label("", 10);
        private readonly Guna2Button nutTim = UiTheme.Button("Tìm phòng");
        private readonly Guna2Button nutDat = UiTheme.Button("Giữ chỗ", true);
        private bool dangXuLy;
        private Guid maYeuCau;
        private string thongTinYeuCau;
        public int MaDonMoi { get; private set; }

        private bool PhienHopLe => !IsDisposed && phienMo == HotelSession.PhienHienTai
            && HotelSession.CurrentAccount?.LaKhachHang == true;
        private Room PhongChon => danhSach.CurrentRow?.DataBoundItem as Room;

        public DatPhongForm()
        {
            Text = "HotelDesk | Tìm và đặt phòng";
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(730, 475);
            MinimumSize = new Size(585, 400);
            Font = new Font("Segoe UI", 10);
            BackColor = UiTheme.Canvas;
            nutTim.Width = nutDat.Width = 104;
            nutTim.Height = nutDat.Height = 34;
            nutTim.Margin = nutDat.Margin = new Padding(3, 0, 0, 0);
            hoTen.Text = HotelSession.CurrentAccount?.DisplayName ?? "";

            var boCuc = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 5
            };
            boCuc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            boCuc.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            boCuc.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            boCuc.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            boCuc.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            boCuc.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            Controls.Add(boCuc);
            boCuc.Controls.Add(UiTheme.Label("Tìm và đặt phòng", 19, true), 0, 0);
            boCuc.Controls.Add(Hang(Nhan("Ngày đến"), ngayNhan, Nhan("Ngày đi"), ngayTra, nutTim), 0, 1);

            UiTheme.StyleGrid(danhSach, dinhDangCotTuDong: false);
            danhSach.AutoGenerateColumns = false;
            danhSach.Columns.Add(Cot(nameof(Room.Type), "Loại phòng"));
            danhSach.Columns.Add(Cot(nameof(Room.Bed), "Giường"));
            danhSach.Columns.Add(Cot(nameof(Room.Price), "Giá / đêm"));
            danhSach.Columns.Add(Cot("", "Tổng tiền"));
            danhSach.CellFormatting += delegate (object sender, DataGridViewCellFormattingEventArgs e)
            {
                if (e.RowIndex < 0 || !(danhSach.Rows[e.RowIndex].DataBoundItem is Room phong)) return;
                if (e.ColumnIndex == 2) e.Value = UiTheme.Money(phong.Price);
                else if (e.ColumnIndex == 3) e.Value = UiTheme.Money(phong.Price * (ngayTra.Value.Date - ngayNhan.Value.Date).Days);
                else return;
                e.FormattingApplied = true;
            };
            boCuc.Controls.Add(danhSach, 0, 2);
            boCuc.Controls.Add(Hang(Nhan("Họ tên"), hoTen, Nhan("Điện thoại"), dienThoai, nutDat), 0, 3);
            trangThai.Dock = DockStyle.Fill;
            trangThai.ForeColor = UiTheme.Muted;
            boCuc.Controls.Add(trangThai, 0, 4);

            Shown += async delegate { await TimPhongAsync(); };
            nutTim.Click += async delegate { await TimPhongAsync(); };
            nutDat.Click += async delegate { await DatPhongAsync(); };
            ngayNhan.ValueChanged += NgayThayDoi;
            ngayTra.ValueChanged += NgayThayDoi;
            hoTen.TextChanged += delegate { if (!dangXuLy && PhongChon != null) HienSoPhong(); };
            dienThoai.TextChanged += delegate { if (!dangXuLy && PhongChon != null) HienSoPhong(); };
            danhSach.CurrentCellChanged += delegate { CapNhatNut(); };
            HotelSession.AuthenticationLost += KiemTraPhien;
            HotelSession.Authenticated += KiemTraPhien;
            Disposed += delegate
            {
                HotelSession.AuthenticationLost -= KiemTraPhien;
                HotelSession.Authenticated -= KiemTraPhien;
            };
            CapNhatNut();
        }

        private static DateTimePicker TaoBoChonNgay(string ten, DateTime ngay)
        {
            return new DateTimePicker { Width = 122, AccessibleName = ten, Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy", Value = ngay };
        }

        private static Label Nhan(string text)
        {
            var nhan = UiTheme.Label(text);
            nhan.Margin = new Padding(3, 7, 5, 0);
            return nhan;
        }

        private static FlowLayoutPanel Hang(params Control[] controls)
        {
            var hang = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 6, 0, 4) };
            hang.Controls.AddRange(controls);
            return hang;
        }

        private static DataGridViewTextBoxColumn Cot(string thuocTinh, string tieuDe)
        {
            return new DataGridViewTextBoxColumn
            {
                DataPropertyName = thuocTinh, HeaderText = tieuDe, SortMode = DataGridViewColumnSortMode.NotSortable
            };
        }

        private void NgayThayDoi(object sender, EventArgs e)
        {
            danhSach.DataSource = null;
            trangThai.Text = "Bấm Tìm phòng để cập nhật kết quả theo ngày mới.";
            CapNhatNut();
        }

        private async Task TimPhongAsync()
        {
            if (ngayNhan.Value.Date < HomNay || ngayTra.Value.Date <= ngayNhan.Value.Date)
            {
                trangThai.Text = "Ngày đến phải từ hôm nay và ngày đi phải sau ngày đến.";
                return;
            }
            danhSach.DataSource = null;
            await XuLyAsync("Đang tìm phòng…", async () =>
            {
                var phong = await RoomService.TimPhongTrongAsync(ngayNhan.Value.Date, ngayTra.Value.Date);
                if (!PhienHopLe) return;
                danhSach.DataSource = phong;
                HienSoPhong();
            });
        }

        private void HienSoPhong()
        {
            int soPhong = danhSach.Rows.Count;
            trangThai.Text = soPhong == 0 ? "Không có phòng trống cho những ngày đã chọn."
                : $"Có {soPhong} phòng trống. Chọn phòng và nhập thông tin để giữ chỗ 15 phút.";
        }

        private async Task DatPhongAsync()
        {
            var phong = PhongChon;
            if (phong == null) return;
            string ten = hoTen.Text.Trim();
            string soDienThoai = dienThoai.Text.Trim();
            if (ten.Length == 0 || !Regex.IsMatch(soDienThoai, @"\A\+?[0-9]{6,20}\z"))
            {
                trangThai.Text = "Nhập họ tên và số điện thoại từ 6 đến 20 chữ số, có thể bắt đầu bằng dấu +.";
                return;
            }
            DateTime den = ngayNhan.Value.Date, di = ngayTra.Value.Date;
            long tong = phong.Price * (di - den).Days;
            if (MessageBox.Show(this, $"{phong.Type} · {phong.Bed}\n{den:dd/MM/yyyy} – {di:dd/MM/yyyy}\nTổng tiền: {UiTheme.Money(tong)}\nGiữ chỗ 15 phút?",
                "Xác nhận đặt phòng", MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;

            string thongTin = $"{phong.Id}|{phong.Price}|{den.Ticks}|{di.Ticks}|{soDienThoai}|{ten}";
            if (thongTinYeuCau != thongTin)
            {
                thongTinYeuCau = thongTin;
                maYeuCau = Guid.NewGuid();
            }
            await XuLyAsync("Đang giữ chỗ…", async () =>
            {
                try
                {
                    var don = await RoomService.DatPhongAsync(phong, den, di, ten, soDienThoai, maYeuCau);
                    if (!PhienHopLe) return;
                    if (don == null || don.Id <= 0) throw new InvalidOperationException("Chưa nhận được mã đơn.");
                    MaDonMoi = don.Id;
                    DialogResult = DialogResult.OK;
                }
                catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
                {
                    if (PhienHopLe) danhSach.DataSource = null;
                    throw;
                }
            });
        }

        private async Task XuLyAsync(string thongBao, Func<Task> thaoTac)
        {
            if (dangXuLy || !PhienHopLe) return;
            dangXuLy = true;
            CapNhatNut();
            trangThai.Text = thongBao;
            try { await thaoTac(); }
            catch (Exception ex) { if (PhienHopLe) trangThai.Text = ex.Message; }
            finally
            {
                dangXuLy = false;
                if (PhienHopLe) CapNhatNut();
            }
        }

        private void CapNhatNut()
        {
            ngayNhan.Enabled = ngayTra.Enabled = hoTen.Enabled = dienThoai.Enabled = !dangXuLy;
            nutTim.Enabled = danhSach.Enabled = !dangXuLy;
            nutDat.Enabled = !dangXuLy && PhongChon != null;
        }

        private void KiemTraPhien()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { if (!IsDisposed && !PhienHopLe) Close(); })); }
            catch (InvalidOperationException) { }
        }
    }
}
