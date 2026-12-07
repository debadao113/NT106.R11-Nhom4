using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan.UI
{
    // Một màn hình giữ một lượt tải; thông báo dồn dập được gom trước khi đọc lại API.
    internal sealed class CloudScreen
    {
        private readonly UserControl owner;
        private readonly Func<Task> refresh;
        private readonly Action clear;
        private readonly string topic;
        private readonly Label status;
        private bool loading, pending, writing;
        private DateTime? lanCapNhat;
        private string loiGanNhat;
        private readonly Timer refreshTimer = new Timer { Interval = 15000 };
        private readonly Timer gomThongBao = new Timer { Interval = 300 };

        public CloudScreen(UserControl owner, string topic, Func<Task> refresh, Action clear)
        {
            this.owner = owner;
            this.topic = topic;
            this.refresh = refresh;
            this.clear = clear;
            status = System.Linq.Enumerable.FirstOrDefault(owner.Controls.Find("PageStatus", true)) as Label;
            if (status == null)
            {
                status = new Label
                {
                    Dock = DockStyle.Bottom, Height = 38,
                    ForeColor = Color.FromArgb(100, 105, 110),
                    Text = "Sẵn sàng cập nhật dữ liệu."
                };
                owner.Controls.Add(status);
                status.BringToFront();
            }
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;

            refreshTimer.Tick += delegate { if (owner.Visible) Schedule(); };
            gomThongBao.Tick += async delegate
            {
                gomThongBao.Stop();
                await RefreshAsync();
            };
            owner.VisibleChanged += VisibleChanged;
            owner.HandleCreated += delegate { if (owner.Visible) Schedule(); };
            HotelSession.Authenticated += OnAuthenticated;
            HotelSession.AuthenticationLost += OnDisconnected;
            HotelSession.DataChanged += OnEvent;
            HotelSession.RealtimeChanged += OnRealtimeChanged;
            owner.Disposed += delegate
            {
                HotelSession.Authenticated -= OnAuthenticated;
                HotelSession.AuthenticationLost -= OnDisconnected;
                HotelSession.DataChanged -= OnEvent;
                HotelSession.RealtimeChanged -= OnRealtimeChanged;
                refreshTimer.Dispose();
                gomThongBao.Dispose();
            };
            refreshTimer.Interval = HotelSession.RealtimeDaKetNoi ? 60000 : 15000;
            refreshTimer.Start();
        }

        private void VisibleChanged(object sender, EventArgs e)
        {
            if (owner.Visible) Schedule();
            else gomThongBao.Stop();
        }

        private void OnAuthenticated() { Schedule(); }
        private void OnEvent(string changedTopic) { if (changedTopic == topic) Schedule(); }

        private void OnRealtimeChanged()
        {
            Post(() =>
            {
                refreshTimer.Interval = HotelSession.RealtimeDaKetNoi ? 60000 : 15000;
                if (!loading && loiGanNhat == null) HienTrangThai();
            });
        }

        private void OnDisconnected()
        {
            Post(() =>
            {
                pending = false;
                gomThongBao.Stop();
                clear();
                lanCapNhat = null;
                loiGanNhat = null;
                status.Text = "Phiên đã kết thúc. Vui lòng đăng nhập lại.";
            });
        }

        private void Schedule()
        {
            Post(() =>
            {
                if (!owner.Visible || HotelSession.CurrentAccount == null) return;
                if (loading) pending = true;
                else if (!gomThongBao.Enabled) gomThongBao.Start();
            });
        }

        private void Post(Action action)
        {
            if (owner.IsDisposed || !owner.IsHandleCreated) return;
            try
            {
                owner.BeginInvoke(new Action(() => { if (!owner.IsDisposed) action(); }));
            }
            catch (InvalidOperationException) { }
        }

        private void HienTrangThai()
        {
            if (HotelSession.CurrentAccount == null)
            {
                status.Text = "Phiên đã kết thúc. Vui lòng đăng nhập lại.";
                return;
            }
            string cheDo = HotelSession.RealtimeDaKetNoi
                ? "Đồng bộ trực tiếp"
                : "Đang kết nối Realtime · Tự tải lại mỗi 15 giây";
            status.Text = cheDo + (lanCapNhat.HasValue ? " · Cập nhật " + lanCapNhat.Value.ToString("HH:mm:ss") : "");
        }

        public async Task RefreshAsync()
        {
            if (owner.IsDisposed || !owner.Visible || HotelSession.CurrentAccount == null) return;
            pending = true;
            if (loading) return;
            loading = true;
            gomThongBao.Stop();
            try
            {
                do
                {
                    pending = false;
                    long phien = HotelSession.PhienHienTai;
                    string quyen = HotelSession.CurrentAccount?.Role;
                    status.Text = "Đang cập nhật dữ liệu...";
                    try
                    {
                        await refresh();
                        if (owner.IsDisposed) return;
                        if (phien != HotelSession.PhienHienTai || quyen != HotelSession.CurrentAccount?.Role)
                        {
                            // Delegate có thể vừa gán dữ liệu từ phiên cũ; xóa trước khi UI vẽ lại.
                            clear();
                            pending = HotelSession.CurrentAccount != null;
                            continue;
                        }
                        loiGanNhat = null;
                        lanCapNhat = DateTime.Now;
                        HienTrangThai();
                    }
                    catch (Exception ex)
                    {
                        if (owner.IsDisposed) return;
                        clear();
                        if (phien != HotelSession.PhienHienTai)
                        {
                            pending = HotelSession.CurrentAccount != null;
                            continue;
                        }
                        loiGanNhat = ex.Message;
                        status.Text = HotelSession.CurrentAccount == null
                            ? "Phiên đã kết thúc. Vui lòng đăng nhập lại."
                            : ex.Message + " Hệ thống sẽ tự thử tải lại.";
                    }
                }
                while (pending && !owner.IsDisposed && owner.Visible && HotelSession.CurrentAccount != null);
            }
            finally { loading = false; }
        }

        public async Task WriteAsync(Control button, Func<Task> operation)
        {
            if (writing || owner.IsDisposed) return;
            writing = true;
            button.Enabled = false;
            try { await operation(); }
            catch (Exception ex)
            {
                if (!owner.IsDisposed)
                    MessageBox.Show(owner, ex.Message, "Supabase", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                writing = false;
                if (!owner.IsDisposed) button.Enabled = true;
            }
        }
    }
}
