using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace HotelData
{
    internal static class HotelSession
    {
        private static readonly SemaphoreSlim sessionLock = new SemaphoreSlim(1, 1);
        private static SupabaseClient client;
        private static string accessToken;
        private static string refreshToken;
        private static DateTime expiresAt;
        private static LuuPhienDangNhap khoLuuPhien;
        private static string diaChiProject;
        private static bool ghiNhoDangNhap;
        private static readonly object khoaRealtime = new object();
        private static KetNoiRealtime ketNoiRealtime;
        private static long phienHienTai;
        private static int realtimeDaKetNoi;
        private static DateTime lanKiemTraHoSoTiepTheo;
        public static StaffAccount CurrentAccount { get; private set; }
        public static string CanhBaoLuuPhien { get; private set; }
        public static long PhienHienTai => Interlocked.Read(ref phienHienTai);
        public static bool RealtimeDaKetNoi => Volatile.Read(ref realtimeDaKetNoi) == 1;
        public static int ChuKyDoiSoatDuLieu => RealtimeDaKetNoi ? 60000 : 15000;

        public static event Action Authenticated;
        public static event Action AuthenticationLost;
        public static event Action<string> DataChanged;
        public static event Action RealtimeChanged;
        private static SupabaseClient Client
        {
            get
            {
                if (client == null)
                {
                    var cauHinh = SupabaseSettings.Load();
                    diaChiProject = cauHinh.ProjectUrl.AbsoluteUri;
                    client = new SupabaseClient(cauHinh);
                }
                return client;
            }
        }
        private static LuuPhienDangNhap KhoLuuPhien => khoLuuPhien ?? (khoLuuPhien = new LuuPhienDangNhap());
        private static string DiaChiProject => diaChiProject ?? (diaChiProject = SupabaseSettings.Load().ProjectUrl.AbsoluteUri);

        public static async Task<StaffAccount> LoginAsync(string usernameOrEmail, string password)
        {
            string email = LoginIdentity.ToEmail(usernameOrEmail);
            await sessionLock.WaitAsync().ConfigureAwait(false);
            try
            {
                ClearSession();
                AuthenticationLost?.Invoke();
                var session = await Client.SendAsync<AuthResponse>(HttpMethod.Post, "auth/v1/token?grant_type=password", new { email, password }).ConfigureAwait(false);
                var hoSo = await TaiHoSoAsync(session).ConfigureAwait(false);
                SetTokens(session);
                CurrentAccount = hoSo;
            }
            finally
            {
                sessionLock.Release();
            }

            BatDauRealtime();
            Authenticated?.Invoke();
            return CurrentAccount;
        }

        public static async Task<StaffAccount> LoginWithGoogleAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            var cauHinh = SupabaseSettings.Load();
            var ketQuaOAuth = await DichVuDangNhapGoogle.LayMaXacThucAsync(cauHinh.ProjectUrl, cancellationToken).ConfigureAwait(false);

            await sessionLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                ClearSession();
                AuthenticationLost?.Invoke();
                var session = await Client.SendAsync<AuthResponse>(
                    HttpMethod.Post,
                    "auth/v1/token?grant_type=pkce",
                    new { auth_code = ketQuaOAuth.AuthCode, code_verifier = ketQuaOAuth.CodeVerifier }
                ).ConfigureAwait(false);
                var hoSo = await TaiHoSoAsync(session).ConfigureAwait(false);
                SetTokens(session);
                CurrentAccount = hoSo;
            }
            finally
            {
                sessionLock.Release();
            }

            BatDauRealtime();
            Authenticated?.Invoke();
            return CurrentAccount;
        }

        public static void DatGhiNhoDangNhap(bool ghiNho)
        {
            sessionLock.Wait();
            try
            {
                CanhBaoLuuPhien = null;
                if (!ghiNho)
                {
                    ghiNhoDangNhap = false;
                    // Xóa cả phiên của lần mở app trước, dù cờ trong bộ nhớ là false.
                    KhoLuuPhien.Xoa();
                    return;
                }
                if (CurrentAccount == null || string.IsNullOrEmpty(refreshToken))
                    throw new IOException("Vui lòng đăng nhập trước khi ghi nhớ phiên.");
                ghiNhoDangNhap = true;
                LuuTokenDangNho();
            }
            finally { sessionLock.Release(); }
        }

        public static async Task<bool> KhoiPhucDangNhapAsync()
        {
            bool thanhCong = false;
            bool phienHetHieuLuc = false;
            await sessionLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (CurrentAccount != null) return true;
                CanhBaoLuuPhien = null;
                string maDaLuu = KhoLuuPhien.Doc(DiaChiProject);
                if (string.IsNullOrEmpty(maDaLuu)) return false;
                ghiNhoDangNhap = true;
                try
                {
                    var phien = await Client.SendAsync<AuthResponse>(HttpMethod.Post,
                        "auth/v1/token?grant_type=refresh_token", new { refresh_token = maDaLuu }).ConfigureAwait(false);
                    KiemTraPhien(phien);
                    // Supabase có thể xoay refresh token. Lưu mã mới ngay trước
                    // khi đọc profile để mất mạng sau đó không làm mất mã mới.
                    SetTokens(phien);
                    CurrentAccount = await TaiHoSoAsync(phien).ConfigureAwait(false);
                    thanhCong = true;
                }
                catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.BadRequest
                    || ex.StatusCode == HttpStatusCode.Unauthorized || ex.StatusCode == HttpStatusCode.Forbidden)
                {
                    try { KhoLuuPhien.Xoa(); }
                    finally { ClearSession(); }
                    phienHetHieuLuc = true;
                }
                catch (IOException)
                {
                    // Lỗi mạng không có nghĩa refresh token đã bị thu hồi.
                    ClearSession();
                    throw;
                }
            }
            finally { sessionLock.Release(); }
            if (thanhCong)
            {
                BatDauRealtime();
                Authenticated?.Invoke();
            }
            else if (phienHetHieuLuc) AuthenticationLost?.Invoke();
            return thanhCong;
        }

        private static async Task<StaffAccount> TaiHoSoAsync(AuthResponse phien)
        {
            KiemTraPhien(phien);
            var hoSo = await Client.SendAsync<List<StaffAccount>>(HttpMethod.Get,
                "rest/v1/profiles?select=UserId:user_id,Email:email,DisplayName:display_name,Role:role,IsActive:is_active&is_active=eq.true&user_id=eq."
                + Uri.EscapeDataString(phien.user.id), token: phien.access_token).ConfigureAwait(false);
            if (hoSo == null) throw new IOException("Chưa đọc được hồ sơ tài khoản từ Supabase.");
            if (hoSo.Count == 0)
            {
                string tenHienThi = LayTenHienThiTuMetadata(phien.user);
                object thamSo = string.IsNullOrEmpty(tenHienThi)
                    ? (object)new { }
                    : new { p_ten_hien_thi = tenHienThi };
                var moi = await Client.SendAsync<StaffAccount>(HttpMethod.Post,
                    "rest/v1/rpc/khoi_tao_ho_so_khach_hang", thamSo, phien.access_token).ConfigureAwait(false);
                if (moi != null) hoSo.Add(moi);
            }
            if (hoSo.Count != 1 || hoSo[0].UserId != phien.user.id)
                throw new SupabaseException(HttpStatusCode.Forbidden, "Tài khoản chưa có hồ sơ hoạt động. Vui lòng liên hệ quản trị viên.");
            if (!hoSo[0].LaNhanVien && !hoSo[0].LaKhachHang)
                throw new SupabaseException(HttpStatusCode.Forbidden, "Quyền tài khoản không được hỗ trợ.");
            return hoSo[0];
        }

        private static void KiemTraPhien(AuthResponse phien)
        {
            if (string.IsNullOrWhiteSpace(phien?.access_token) || string.IsNullOrWhiteSpace(phien.refresh_token)
                || string.IsNullOrWhiteSpace(phien.user?.id))
                throw new IOException("Supabase chưa trả về phiên đăng nhập hợp lệ.");
        }

        public static async Task<T> SendAsync<T>(HttpMethod method, string path, object body = null)
        {
            long phien = PhienHienTai;
            string token = await GetAccessTokenAsync().ConfigureAwait(false);
            if (phien != PhienHienTai) throw new IOException("Phiên đã thay đổi. Vui lòng thử lại thao tác.");
            try
            {
                var ketQua = await Client.SendAsync<T>(method, path, body, token).ConfigureAwait(false);
                if (phien != PhienHienTai) throw new IOException("Phiên đã thay đổi. Vui lòng tải lại dữ liệu.");
                return ketQua;
            }
            catch (SupabaseException ex)when (ex.StatusCode == HttpStatusCode.Unauthorized)
            {
                // Một yêu cầu cũ không được đăng xuất tài khoản vừa đăng nhập sau đó.
                await KetThucPhienCuAsync(phien).ConfigureAwait(false);
                throw;
            }
        }

        private static async Task<string> GetAccessTokenAsync()
        {
            await sessionLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (CurrentAccount == null)
                    throw new IOException("Vui lòng đăng nhập Supabase.");
                if (DateTime.UtcNow >= expiresAt)
                {
                    try
                    {
                        var renewed = await Client.SendAsync<AuthResponse>(HttpMethod.Post, "auth/v1/token?grant_type=refresh_token", new { refresh_token = refreshToken }).ConfigureAwait(false);
                        SetTokens(renewed);
                    }
                    catch (SupabaseException ex)when (ex.StatusCode == HttpStatusCode.BadRequest || ex.StatusCode == HttpStatusCode.Unauthorized || ex.StatusCode == HttpStatusCode.Forbidden)
                    {
                        try { if (ghiNhoDangNhap) KhoLuuPhien.Xoa(); }
                        finally { ClearSession(); }
                        AuthenticationLost?.Invoke();
                        throw;
                    }
                }

                return accessToken;
            }
            finally
            {
                sessionLock.Release();
            }
        }

        public static async Task LogoutAsync(bool revoke = true)
        {
            await sessionLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (revoke && accessToken != null)
                {
                    try
                    {
                        await Client.SendAsync<object>(HttpMethod.Post, "auth/v1/logout?scope=local", token: accessToken).ConfigureAwait(false);
                    }
                    finally
                    {
                        try { if (ghiNhoDangNhap) KhoLuuPhien.Xoa(); }
                        finally { ClearSession(); }
                    }
                }
                else
                {
                    try { if (ghiNhoDangNhap) KhoLuuPhien.Xoa(); }
                    finally { ClearSession(); }
                }
            }
            finally
            {
                sessionLock.Release();
                AuthenticationLost?.Invoke();
            }
        }

        public static void NotifyChanged(string topic)
        {
            DataChanged?.Invoke(topic);
        }

        private static void BatDauRealtime()
        {
            lock (khoaRealtime)
            {
                var taiKhoan = CurrentAccount;
                if (taiKhoan == null || ketNoiRealtime != null) return;
                long phien = PhienHienTai;
                var kenh = new List<string> { "hotel:user:" + taiKhoan.UserId, "hotel:catalog" };
                if (taiKhoan.LaNhanVien) kenh.Add("hotel:staff");
                if (taiKhoan.IsAdmin) kenh.Add("hotel:admin");
                ketNoiRealtime = new KetNoiRealtime(SupabaseSettings.Load(), kenh.ToArray(),
                    async () =>
                    {
                        if (phien != PhienHienTai) throw new IOException("Phiên đã thay đổi.");
                        string token = await GetAccessTokenAsync().ConfigureAwait(false);
                        await TaiLaiHoSoRealtimeAsync(phien, false).ConfigureAwait(false);
                        if (phien != PhienHienTai) throw new IOException("Phiên đã thay đổi.");
                        return token;
                    },
                    chuDe => NhanThayDoiRealtime(phien, chuDe),
                    daKetNoi =>
                    {
                        lock (khoaRealtime)
                        {
                            if (phien != PhienHienTai) return;
                            Interlocked.Exchange(ref realtimeDaKetNoi, daKetNoi ? 1 : 0);
                        }
                        RealtimeChanged?.Invoke();
                    });
                ketNoiRealtime.BatDau();
            }
        }

        private static async void NhanThayDoiRealtime(long phien, string chuDe)
        {
            if (phien != PhienHienTai) return;
            try
            {
                if (chuDe == "PROFILE_CHANGED" || chuDe == "RESYNC")
                    await TaiLaiHoSoRealtimeAsync(phien, true).ConfigureAwait(false);
                if (phien != PhienHienTai || CurrentAccount == null) return;
                if (chuDe == "RESYNC")
                {
                    // Broadcast không phát lại tin đã bỏ lỡ khi mất mạng.
                    foreach (string muc in new[] { "ROOMS_CHANGED", "CUSTOMERS_CHANGED", "EMPLOYEES_CHANGED", "ACCOUNTS_CHANGED", "BOOKINGS_CHANGED", "PAYMENTS_CHANGED" })
                        NotifyChanged(muc);
                }
                else if (chuDe != "PROFILE_CHANGED") NotifyChanged(chuDe);
            }
            catch (IOException) { /* Lỗi mạng: giữ phiên, thử lại qua heartbeat và tải định kỳ. */ }
        }

        private static async Task TaiLaiHoSoRealtimeAsync(long phien, bool batBuoc)
        {
            bool matPhien = false;
            bool doiTen = false;
            await sessionLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (phien != PhienHienTai || CurrentAccount == null) return;
                if (!batBuoc && DateTime.UtcNow < lanKiemTraHoSoTiepTheo) return;
                var hoSo = await Client.SendAsync<List<StaffAccount>>(HttpMethod.Get,
                    "rest/v1/profiles?select=UserId:user_id,Email:email,DisplayName:display_name,Role:role,IsActive:is_active&is_active=eq.true&user_id=eq."
                    + Uri.EscapeDataString(CurrentAccount.UserId), token: accessToken).ConfigureAwait(false);
                if (hoSo == null) throw new IOException("Chưa đọc được hồ sơ tài khoản.");
                if (hoSo.Count != 1 || !hoSo[0].IsActive || hoSo[0].Role != CurrentAccount.Role)
                {
                    // Khi đổi vai trò, đăng nhập lại để mở đúng không gian làm việc.
                    try { if (ghiNhoDangNhap) KhoLuuPhien.Xoa(); }
                    finally { ClearSession(); matPhien = true; }
                }
                else
                {
                    doiTen = hoSo[0].DisplayName != CurrentAccount.DisplayName || hoSo[0].Email != CurrentAccount.Email;
                    CurrentAccount = hoSo[0];
                    lanKiemTraHoSoTiepTheo = DateTime.UtcNow.AddSeconds(60);
                }
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized || ex.StatusCode == HttpStatusCode.Forbidden)
            {
                try { if (ghiNhoDangNhap) KhoLuuPhien.Xoa(); }
                finally { ClearSession(); matPhien = true; }
            }
            finally
            {
                sessionLock.Release();
                if (matPhien) AuthenticationLost?.Invoke();
                else if (doiTen) Authenticated?.Invoke();
            }
        }

        private static async Task KetThucPhienCuAsync(long phien)
        {
            bool daXoa = false;
            await sessionLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (phien != PhienHienTai) return;
                try { if (ghiNhoDangNhap) KhoLuuPhien.Xoa(); }
                finally { ClearSession(); daXoa = true; }
            }
            finally
            {
                sessionLock.Release();
                if (daXoa) AuthenticationLost?.Invoke();
            }
        }

        internal static void CapNhatHoSoHienTai(StaffAccount hoSo)
        {
            if (hoSo == null || CurrentAccount == null || hoSo.UserId != CurrentAccount.UserId || !hoSo.IsActive)
                throw new IOException("Phiên đã thay đổi. Vui lòng đăng nhập lại trước khi sửa hồ sơ.");
            // Không nhận quyền mới từ giao diện; hoSo là phản hồi RPC đã kiểm quyền.
            CurrentAccount = hoSo;
            Authenticated?.Invoke();
        }

        private static void SetTokens(AuthResponse response)
        {
            KiemTraPhien(response);
            accessToken = response.access_token;
            refreshToken = response.refresh_token;
            expiresAt = DateTime.UtcNow.AddSeconds(Math.Max(0, response.expires_in - 60));
            LuuTokenDangNho();
        }

        private static void LuuTokenDangNho()
        {
            if (!ghiNhoDangNhap) return;
            try { KhoLuuPhien.Ghi(DiaChiProject, refreshToken); CanhBaoLuuPhien = null; }
            catch (IOException) { CanhBaoLuuPhien = "Đã đăng nhập nhưng chưa lưu được phiên. Lần mở sau có thể cần đăng nhập lại."; }
        }

        private static void ClearSession()
        {
            Interlocked.Increment(ref phienHienTai);
            CurrentAccount = null;
            accessToken = refreshToken = null;
            ghiNhoDangNhap = false;
            lanKiemTraHoSoTiepTheo = DateTime.MinValue;
            lock (khoaRealtime)
            {
                ketNoiRealtime?.Dispose();
                ketNoiRealtime = null;
                Interlocked.Exchange(ref realtimeDaKetNoi, 0);
            }
            RealtimeChanged?.Invoke();
        }

        public static void Dispose()
        {
            ClearSession();
            client?.Dispose();
        }

        private static string LayTenHienThiTuMetadata(AuthUser user)
        {
            var meta = user?.user_metadata;
            if (meta == null) return null;
            foreach (string key in new[] { "display_name", "full_name", "name" })
            {
                object value;
                if (meta.TryGetValue(key, out value) && value != null)
                {
                    string text = Convert.ToString(value).Trim();
                    if (!string.IsNullOrEmpty(text))
                        return text.Length > 100 ? text.Substring(0, 100) : text;
                }
            }
            return null;
        }

        private sealed class AuthResponse
        {
            public string access_token { get; set; }
            public string refresh_token { get; set; }
            public int expires_in { get; set; }
            public AuthUser user { get; set; }
        }

        private sealed class AuthUser
        {
            public string id { get; set; }
            public Dictionary<string, object> user_metadata { get; set; }
        }
    }
}
