using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ChuuongTrinhQuanLyKhachSan.UI;
using Guna.UI2.WinForms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    internal sealed class ChatAiForm : Form
    {
        private const string LuuY = "Câu hỏi tự nhập có thể được gửi tới Google Gemini. Tránh nhập thông tin cá nhân hoặc thanh toán.";
        private readonly long phienMo = HotelSession.PhienHienTai;
        private readonly RichTextBox lichSu = new RichTextBox
        {
            Dock = DockStyle.Fill, ReadOnly = true, BackColor = Color.White,
            BorderStyle = BorderStyle.None, AccessibleName = "Lịch sử chat"
        };
        private readonly ListBox faq = new ListBox
        {
            Dock = DockStyle.Fill, DisplayMember = nameof(MucFaq.Nhan), AccessibleName = "Chủ đề FAQ"
        };
        private readonly Guna2TextBox cauHoi = new Guna2TextBox
        {
            Dock = DockStyle.Fill, BorderRadius = 7, MaxLength = 500,
            PlaceholderText = "Nhập câu hỏi về khách sạn…", AccessibleName = "Câu hỏi"
        };
        private readonly Guna2Button nutGui = UiTheme.Button("Gửi", true);
        private readonly Guna2Button nutXem = UiTheme.Button("Xem câu trả lời");
        private readonly Guna2Button nutThuLai = UiTheme.Button("Thử lại");
        private readonly Label trangThai = UiTheme.Label(LuuY, 9);
        private Func<Task> thuLai;
        private bool dangXuLy;
        private bool PhienHopLe => !IsDisposed && phienMo == HotelSession.PhienHienTai
            && HotelSession.CurrentAccount?.IsActive == true;

        public ChatAiForm()
        {
            Text = "HotelDesk | Chat AI và FAQ";
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(780, 495);
            MinimumSize = new Size(580, 400);
            BackColor = UiTheme.Canvas;
            Font = new Font("Segoe UI", 10);

            var boCuc = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 4 };
            boCuc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            boCuc.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 238));
            boCuc.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            boCuc.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            boCuc.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            boCuc.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            Controls.Add(boCuc);
            var tieuDe = UiTheme.Label("Chat AI và FAQ", 20, true);
            boCuc.Controls.Add(tieuDe, 0, 0);
            boCuc.SetColumnSpan(tieuDe, 2);
            lichSu.Margin = new Padding(3, 3, 12, 3);
            boCuc.Controls.Add(lichSu, 0, 1);

            var chuDe = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            chuDe.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            chuDe.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            chuDe.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            chuDe.RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
            chuDe.Controls.Add(UiTheme.Label("Câu hỏi thường gặp", 12, true), 0, 0);
            chuDe.Controls.Add(faq, 0, 1);
            nutXem.Dock = DockStyle.Fill;
            nutXem.Margin = new Padding(3, 5, 3, 3);
            chuDe.Controls.Add(nutXem, 0, 2);
            boCuc.Controls.Add(chuDe, 1, 1);

            var gui = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 5, 9, 0) };
            gui.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            gui.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
            nutGui.Dock = DockStyle.Fill;
            nutGui.Margin = new Padding(3);
            gui.Controls.Add(cauHoi, 0, 0);
            gui.Controls.Add(nutGui, 1, 0);
            boCuc.Controls.Add(gui, 0, 2);
            nutThuLai.Width = 100;
            nutThuLai.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            boCuc.Controls.Add(nutThuLai, 1, 2);
            trangThai.Dock = DockStyle.Fill;
            trangThai.ForeColor = UiTheme.Muted;
            boCuc.Controls.Add(trangThai, 0, 3);
            boCuc.SetColumnSpan(trangThai, 2);

            Shown += async delegate { await TaiFaqAsync(); };
            AcceptButton = nutGui;
            cauHoi.TextChanged += delegate { CapNhatNut(); };
            faq.SelectedIndexChanged += delegate { CapNhatNut(); };
            nutXem.Click += delegate { XemFaq(); };
            faq.MouseClick += (sender, e) =>
            {
                if (e.Button == MouseButtons.Left && faq.IndexFromPoint(e.Location) == faq.SelectedIndex)
                    XemFaq();
            };
            nutGui.Click += async delegate
            {
                string hoi = cauHoi.Text.Trim();
                if (hoi.Length == 0 || dangXuLy || !PhienHopLe) return;
                GhiTin("Bạn", hoi);
                cauHoi.Clear();
                await GuiAiAsync(hoi);
            };
            nutThuLai.Click += async delegate { if (thuLai != null) await thuLai(); };
            HotelSession.AuthenticationLost += KiemTraPhien;
            HotelSession.Authenticated += KiemTraPhien;
            Disposed += delegate
            {
                HotelSession.AuthenticationLost -= KiemTraPhien;
                HotelSession.Authenticated -= KiemTraPhien;
            };
            CapNhatNut();
        }

        private Task TaiFaqAsync() => XuLyAsync("Đang tải FAQ…", TaiFaqAsync, async () =>
        {
            var danhSach = await DichVuChatAi.TaiFaqAsync();
            if (!PhienHopLe) return;
            faq.DataSource = danhSach;
            faq.SelectedIndex = -1;
            trangThai.Text = LuuY;
        });

        private Task GuiAiAsync(string hoi) => XuLyAsync("Đang tìm câu trả lời…", () => GuiAiAsync(hoi), async () =>
        {
            string dap = await DichVuChatAi.HoiAsync(hoi);
            if (!PhienHopLe) return;
            GhiTin("HotelDesk", dap);
            trangThai.Text = LuuY;
        });

        private void XemFaq()
        {
            if (dangXuLy || !PhienHopLe || !(faq.SelectedItem is MucFaq muc)) return;
            GhiTin("Bạn", muc.CauHoi);
            GhiTin("FAQ", muc.TraLoi);
        }

        private void GhiTin(string nguoiNoi, string noiDung)
        {
            lichSu.SelectionStart = lichSu.TextLength;
            lichSu.SelectionColor = nguoiNoi == "Bạn" ? UiTheme.Primary : UiTheme.Muted;
            lichSu.AppendText(nguoiNoi + Environment.NewLine);
            lichSu.SelectionColor = UiTheme.Ink;
            lichSu.AppendText(noiDung + Environment.NewLine + Environment.NewLine);
            lichSu.SelectionStart = lichSu.TextLength;
            lichSu.ScrollToCaret();
        }

        private async Task XuLyAsync(string thongBao, Func<Task> lai, Func<Task> viec)
        {
            if (dangXuLy || !PhienHopLe) return;
            dangXuLy = true;
            thuLai = null;
            trangThai.Text = thongBao;
            CapNhatNut();
            try { await viec(); }
            catch (Exception ex)
            {
                if (!PhienHopLe) return;
                trangThai.Text = ex.Message;
                thuLai = lai;
            }
            finally
            {
                dangXuLy = false;
                if (PhienHopLe) CapNhatNut();
            }
        }

        private void CapNhatNut()
        {
            nutGui.Enabled = !dangXuLy && !string.IsNullOrWhiteSpace(cauHoi.Text);
            nutXem.Enabled = !dangXuLy && faq.SelectedIndex >= 0;
            nutThuLai.Visible = thuLai != null;
        }

        private void KiemTraPhien()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { if (!IsDisposed && !PhienHopLe) Close(); })); }
            catch (InvalidOperationException) { }
        }
    }
}
