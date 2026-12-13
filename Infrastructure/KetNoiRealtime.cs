using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace HotelData
{
    // Kênh chỉ báo dữ liệu đã đổi. Dữ liệu thật luôn được đọc lại qua API có RLS.
    internal sealed class KetNoiRealtime : IDisposable
    {
        private static readonly TimeSpan HanVaoKenh = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan ChuKyHeartbeat = TimeSpan.FromSeconds(25);
        private static readonly TimeSpan HanPhanHoiHeartbeat = TimeSpan.FromSeconds(10);
        private readonly Uri diaChi;
        private readonly string[] cacKenh;
        private readonly Func<Task<string>> layAccessToken;
        private readonly Action<string> nhanThayDoi;
        private readonly Action<bool> doiTrangThai;
        private readonly CancellationTokenSource dung = new CancellationTokenSource();
        private readonly object khoa = new object();
        private ClientWebSocket socketDangDung;
        private Task tacVu;
        private bool daHuy;
        private int dangKetNoi;
        private long soThuTu;

        public KetNoiRealtime(SupabaseSettings settings, string[] kenh,
            Func<Task<string>> layAccessToken, Action<string> nhanThayDoi, Action<bool> doiTrangThai)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            this.layAccessToken = layAccessToken ?? throw new ArgumentNullException(nameof(layAccessToken));
            this.nhanThayDoi = nhanThayDoi ?? throw new ArgumentNullException(nameof(nhanThayDoi));
            this.doiTrangThai = doiTrangThai ?? throw new ArgumentNullException(nameof(doiTrangThai));
            cacKenh = (kenh ?? new string[0]).Where(k => !string.IsNullOrWhiteSpace(k))
                .Distinct(StringComparer.Ordinal).Select(k => "realtime:" + k).ToArray();
            if (cacKenh.Length == 0) throw new ArgumentException("Cần ít nhất một kênh Realtime.", nameof(kenh));
            var uri = new UriBuilder(settings.ProjectUrl)
            {
                Scheme = "wss", Port = -1, Path = "realtime/v1/websocket",
                Query = "apikey=" + Uri.EscapeDataString(settings.PublishableKey) + "&vsn=1.0.0"
            };
            diaChi = uri.Uri;
        }

        public void BatDau()
        {
            lock (khoa)
            {
                if (daHuy) throw new ObjectDisposedException(nameof(KetNoiRealtime));
                if (tacVu == null) tacVu = Task.Run(ChayAsync);
            }
        }

        private async Task ChayAsync()
        {
            int soLanLoi = 0;
            var ngauNhien = new Random();
            try
            {
                while (!dung.IsCancellationRequested)
                {
                    bool daVaoKenh = false;
                    try
                    {
                        await KetNoiAsync(() => { daVaoKenh = true; }).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (dung.IsCancellationRequested) { break; }
                    catch (Exception)
                    {
                        // Không hiển thị exception WebSocket: nó có thể chứa URL/API key.
                        // Khi lỗi mạng, UI vẫn tải lại qua HTTP và hiện trạng thái dự phòng.
                    }
                    finally { BaoTrangThai(false); }
                    if (dung.IsCancellationRequested) break;
                    soLanLoi = daVaoKenh ? 0 : Math.Min(soLanLoi + 1, 5);
                    int giayCho = Math.Min(30, 1 << Math.Max(0, soLanLoi - 1));
                    await Task.Delay(giayCho * 1000 + ngauNhien.Next(0, 500), dung.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (dung.IsCancellationRequested) { }
            finally { BaoTrangThai(false); }
        }

        private async Task KetNoiAsync(Action daVaoKenh)
        {
            string token = await LayTokenAsync(dung.Token).ConfigureAwait(false);
            using (var socket = new ClientWebSocket())
            using (var huyKetNoi = CancellationTokenSource.CreateLinkedTokenSource(dung.Token))
            using (var khoaGui = new SemaphoreSlim(1, 1))
            {
                // .NET Framework không tự dùng proxy hệ thống cho ClientWebSocket.
                // Dùng cùng đường mạng với HTTP của SupabaseClient.
                socket.Options.Proxy = WebRequest.DefaultWebProxy;
                lock (khoa)
                {
                    if (daHuy) return;
                    socketDangDung = socket;
                }
                Task nhan = null, giuKetNoi = null, capNhatToken = null;
                try
                {
                    using (var gioiHan = CancellationTokenSource.CreateLinkedTokenSource(huyKetNoi.Token))
                    {
                        gioiHan.CancelAfter(TimeSpan.FromSeconds(15));
                        await socket.ConnectAsync(diaChi, gioiHan.Token).ConfigureAwait(false);
                    }
                    var phien = new PhienKetNoi(cacKenh.ToDictionary(k => k, k => MaMoi(), StringComparer.Ordinal));
                    // Khởi chạy bộ nhận trước khi gửi join để không bỏ lỡ phản hồi nhanh.
                    nhan = NhanAsync(socket, phien, huyKetNoi.Token, daVaoKenh);
                    foreach (var kenh in phien.MaVaoKenh)
                    {
                        await GuiAsync(socket, khoaGui, kenh.Key, "phx_join", new
                        {
                            config = new
                            {
                                broadcast = new { ack = false, self = false },
                                presence = new { enabled = false },
                                postgres_changes = new object[0],
                                @private = true
                            },
                            access_token = token
                        }, kenh.Value, kenh.Value, huyKetNoi.Token).ConfigureAwait(false);
                    }
                    giuKetNoi = GiuKetNoiAsync(socket, khoaGui, phien, huyKetNoi.Token);
                    capNhatToken = CapNhatTokenAsync(socket, khoaGui, phien, token, huyKetNoi.Token);
                    Task hoanTat = await Task.WhenAny(nhan, giuKetNoi, capNhatToken).ConfigureAwait(false);
                    await hoanTat.ConfigureAwait(false);
                }
                finally
                {
                    huyKetNoi.Cancel();
                    socket.Abort();
                    // Chờ các tác vụ dừng trước khi giải phóng socket và khóa gửi.
                    if (nhan != null) await KetThucAsync(nhan).ConfigureAwait(false);
                    if (giuKetNoi != null) await KetThucAsync(giuKetNoi).ConfigureAwait(false);
                    if (capNhatToken != null) await KetThucAsync(capNhatToken).ConfigureAwait(false);
                    lock (khoa) { if (ReferenceEquals(socketDangDung, socket)) socketDangDung = null; }
                }
            }
        }

        private async Task NhanAsync(ClientWebSocket socket, PhienKetNoi phien,
            CancellationToken huy, Action daVaoKenh)
        {
            var boDem = new byte[4096];
            while (!huy.IsCancellationRequested)
            {
                using (var tin = new MemoryStream())
                {
                    WebSocketReceiveResult phan;
                    do
                    {
                        phan = await socket.ReceiveAsync(new ArraySegment<byte>(boDem), huy).ConfigureAwait(false);
                        if (phan.MessageType == WebSocketMessageType.Close)
                            throw new IOException("Kênh Realtime đã đóng.");
                        if (phan.MessageType != WebSocketMessageType.Text || tin.Length + phan.Count > 65536)
                            throw new IOException("Thông báo Realtime không hợp lệ.");
                        tin.Write(boDem, 0, phan.Count);
                    } while (!phan.EndOfMessage);
                    var tinNhan = new JavaScriptSerializer { MaxJsonLength = 65536 }
                        .Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(tin.ToArray()));
                    if (tinNhan == null) continue;
                    string kenh = Chuoi(tinNhan, "topic"), suKien = Chuoi(tinNhan, "event"), ma = Chuoi(tinNhan, "ref");
                    var noiDung = DoiTuong(tinNhan, "payload");
                    if (kenh == "phoenix" && suKien == "phx_reply" && ma != null)
                    {
                        if (Chuoi(noiDung, "status") == "ok")
                            NhanPhanHoiHeartbeat(phien, ma);
                        continue;
                    }
                    string maVao;
                    if (kenh == null || !phien.MaVaoKenh.TryGetValue(kenh, out maVao)) continue;
                    if (suKien == "phx_error" || suKien == "phx_close"
                        || (suKien == "system" && Chuoi(noiDung, "status") == "error"))
                        throw new IOException("Cần kết nối lại Realtime.");
                    if (suKien == "phx_reply")
                    {
                        if (Chuoi(noiDung, "status") == "error")
                            throw new IOException("Chưa được phép vào kênh Realtime.");
                        if (ma == maVao && Chuoi(noiDung, "status") == "ok" && phien.CacKenhDaVao.Add(kenh)
                            && phien.CacKenhDaVao.Count == phien.MaVaoKenh.Count)
                        {
                            phien.DaVaoHetKenh = true;
                            daVaoKenh();
                            BaoTrangThai(true);
                            BaoThayDoi("RESYNC");
                        }
                    }
                    else if (suKien == "broadcast" && phien.CacKenhDaVao.Contains(kenh)
                        && Chuoi(noiDung, "event") == "du_lieu_thay_doi")
                    {
                        string chuDe = Chuoi(DoiTuong(noiDung, "payload"), "chu_de");
                        if (ChuDeHopLe(kenh, chuDe)) BaoThayDoi(chuDe);
                    }
                }
            }
        }

        private async Task GiuKetNoiAsync(ClientWebSocket socket, SemaphoreSlim khoaGui,
            PhienKetNoi phien, CancellationToken huy)
        {
            var dongHo = Stopwatch.StartNew();
            TimeSpan nhipCuoi = TimeSpan.Zero;
            while (!huy.IsCancellationRequested)
            {
                await Task.Delay(1000, huy).ConfigureAwait(false);
                TimeSpan daQua = dongHo.Elapsed;
                if (!phien.DaVaoHetKenh && daQua > HanVaoKenh)
                    throw new IOException("Quá thời gian vào kênh Realtime.");
                TimeSpan tuNhipCuoi = daQua - nhipCuoi;
                if (Volatile.Read(ref phien.NhipChoPhanHoi) != null && tuNhipCuoi > HanPhanHoiHeartbeat)
                    throw new IOException("Realtime không còn phản hồi.");
                if (tuNhipCuoi < ChuKyHeartbeat) continue;
                nhipCuoi = daQua;
                string maNhip = MaMoi();
                Volatile.Write(ref phien.NhipChoPhanHoi, maNhip);
                await GuiAsync(socket, khoaGui, "phoenix", "heartbeat", new { }, maNhip, null, huy).ConfigureAwait(false);
            }
        }

        private static void NhanPhanHoiHeartbeat(PhienKetNoi phien, string maPhanHoi)
        {
            string maDangCho = Volatile.Read(ref phien.NhipChoPhanHoi);
            // Mã đọc từ JSON có cùng nội dung nhưng là đối tượng string khác.
            if (maDangCho != null && maDangCho == maPhanHoi)
                Interlocked.CompareExchange(ref phien.NhipChoPhanHoi, null, maDangCho);
        }

        private async Task CapNhatTokenAsync(ClientWebSocket socket, SemaphoreSlim khoaGui,
            PhienKetNoi phien, string token, CancellationToken huy)
        {
            while (!huy.IsCancellationRequested)
            {
                // Tách HTTP làm mới phiên khỏi heartbeat, tránh mất WebSocket khi HTTP chậm.
                await Task.Delay(20000, huy).ConfigureAwait(false);
                string tokenMoi = await LayTokenAsync(huy).ConfigureAwait(false);
                if (tokenMoi == token) continue;
                foreach (var kenh in phien.MaVaoKenh)
                    await GuiAsync(socket, khoaGui, kenh.Key, "access_token", new { access_token = tokenMoi },
                        MaMoi(), kenh.Value, huy).ConfigureAwait(false);
                token = tokenMoi;
            }
        }

        private async Task<string> LayTokenAsync(CancellationToken huy)
        {
            // Việc lấy token dùng HTTP của phiên; không chặn Dispose khi HTTP đang chờ.
            using (var gioiHan = CancellationTokenSource.CreateLinkedTokenSource(huy))
            {
                Task<string> lay = layAccessToken();
                if (await Task.WhenAny(lay, Task.Delay(35000, gioiHan.Token)).ConfigureAwait(false) != lay)
                {
                    _ = lay.ContinueWith(t => { var loi = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                    huy.ThrowIfCancellationRequested();
                    throw new IOException("Chưa lấy được phiên Realtime.");
                }
                gioiHan.Cancel();
                string token = await lay.ConfigureAwait(false);
                huy.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(token)) throw new IOException("Chưa có phiên Realtime.");
                return token;
            }
        }

        private static async Task GuiAsync(ClientWebSocket socket, SemaphoreSlim khoaGui,
            string kenh, string suKien, object noiDung, string ma, string maVao, CancellationToken huy)
        {
            byte[] tin = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new
            {
                topic = kenh, @event = suKien, payload = noiDung, @ref = ma, join_ref = maVao
            }));
            await khoaGui.WaitAsync(huy).ConfigureAwait(false);
            try
            {
                using (var gioiHan = CancellationTokenSource.CreateLinkedTokenSource(huy))
                {
                    gioiHan.CancelAfter(TimeSpan.FromSeconds(15));
                    await socket.SendAsync(new ArraySegment<byte>(tin), WebSocketMessageType.Text, true, gioiHan.Token).ConfigureAwait(false);
                }
            }
            finally { khoaGui.Release(); }
        }

        private static bool ChuDeHopLe(string kenh, string chuDe)
        {
            switch (kenh)
            {
                case "realtime:hotel:catalog": return chuDe == "ROOMS_CHANGED";
                case "realtime:hotel:staff": return chuDe == "ROOMS_CHANGED" || chuDe == "CUSTOMERS_CHANGED" || chuDe == "BOOKINGS_CHANGED" || chuDe == "PAYMENTS_CHANGED";
                case "realtime:hotel:admin": return chuDe == "EMPLOYEES_CHANGED" || chuDe == "ACCOUNTS_CHANGED";
                default: return kenh.StartsWith("realtime:hotel:user:", StringComparison.Ordinal) && chuDe == "PROFILE_CHANGED";
            }
        }

        private static string Chuoi(Dictionary<string, object> tin, string ten)
        {
            object giaTri;
            return tin != null && tin.TryGetValue(ten, out giaTri) ? giaTri as string : null;
        }

        private static Dictionary<string, object> DoiTuong(Dictionary<string, object> tin, string ten)
        {
            object giaTri;
            return tin != null && tin.TryGetValue(ten, out giaTri) ? giaTri as Dictionary<string, object> : null;
        }

        private string MaMoi() => Interlocked.Increment(ref soThuTu).ToString(System.Globalization.CultureInfo.InvariantCulture);
        private void BaoTrangThai(bool ketNoi)
        {
            if (ketNoi && dung.IsCancellationRequested) return;
            if (Interlocked.Exchange(ref dangKetNoi, ketNoi ? 1 : 0) == (ketNoi ? 1 : 0)) return;
            try { doiTrangThai(ketNoi); } catch (Exception) { /* UI có thể đã đóng. */ }
        }
        private void BaoThayDoi(string chuDe)
        {
            if (dung.IsCancellationRequested) return;
            try { nhanThayDoi(chuDe); } catch (Exception) { /* Subscriber không làm dừng bộ nhận. */ }
        }
        private static async Task KetThucAsync(Task nhiemVu)
        {
            try { await nhiemVu.ConfigureAwait(false); } catch (Exception) { }
        }

        public void Dispose()
        {
            lock (khoa)
            {
                if (daHuy) return;
                daHuy = true;
                dung.Cancel();
                socketDangDung?.Abort();
                if (tacVu == null) dung.Dispose();
                else _ = tacVu.ContinueWith(t => { var loi = t.Exception; dung.Dispose(); }, TaskScheduler.Default);
            }
            BaoTrangThai(false);
        }

        private sealed class PhienKetNoi
        {
            public readonly Dictionary<string, string> MaVaoKenh;
            public readonly HashSet<string> CacKenhDaVao = new HashSet<string>(StringComparer.Ordinal);
            public volatile bool DaVaoHetKenh;
            public string NhipChoPhanHoi;
            public PhienKetNoi(Dictionary<string, string> maVaoKenh) { MaVaoKenh = maVaoKenh; }
        }
    }
}
