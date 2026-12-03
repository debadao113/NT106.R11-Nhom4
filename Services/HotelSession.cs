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
        public static StaffAccount CurrentAccount { get; private set; }
        public static string CanhBaoLuuPhien { get; private set; }

        public static event Action Authenticated;
        public static event Action AuthenticationLost;
        public static event Action<string> DataChanged;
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
            if (thanhCong) Authenticated?.Invoke();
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
                var moi = await Client.SendAsync<StaffAccount>(HttpMethod.Post,
                    "rest/v1/rpc/khoi_tao_ho_so_khach_hang", new { }, phien.access_token).ConfigureAwait(false);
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
            string token = await GetAccessTokenAsync().ConfigureAwait(false);
            try
            {
                return await Client.SendAsync<T>(method, path, body, token).ConfigureAwait(false);
            }
            catch (SupabaseException ex)when (ex.StatusCode == HttpStatusCode.Unauthorized)
            {
                await LogoutAsync(false).ConfigureAwait(false);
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

        public static Task<object> CheckConnectionAsync()
        {
            return SendAsync<object>(HttpMethod.Get, "rest/v1/profiles?select=user_id&limit=1");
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
            CurrentAccount = null;
            accessToken = refreshToken = null;
            ghiNhoDangNhap = false;
        }

        public static void Dispose()
        {
            ClearSession();
            client?.Dispose();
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
        }
    }
}
