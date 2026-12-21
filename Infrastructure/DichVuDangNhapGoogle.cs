using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HotelData
{
    // Luồng OAuth 2.0 PKCE cho ứng dụng desktop: mở trình duyệt hệ thống,
    // lắng nghe callback trên 127.0.0.1 và trả về authorization code + code_verifier.
    internal static class DichVuDangNhapGoogle
    {
        public sealed class KetQuaOAuthGoogle
        {
            public string AuthCode { get; set; }
            public string CodeVerifier { get; set; }
        }

        public static async Task<KetQuaOAuthGoogle> LayMaXacThucAsync(Uri projectUrl, CancellationToken cancellationToken)
        {
            if (projectUrl == null)
                throw new ArgumentNullException(nameof(projectUrl));

            string codeVerifier = TaoChuoiNgauNhienBase64Url(32);
            string codeChallenge = TaoCodeChallengeS256(codeVerifier);
            int port = TimCongTrong();
            string prefix = $"http://127.0.0.1:{port}/";
            string redirectUri = $"http://127.0.0.1:{port}/callback";

            string authorizeUrl = new Uri(projectUrl, "auth/v1/authorize").AbsoluteUri
                + "?provider=google"
                + "&redirect_to=" + Uri.EscapeDataString(redirectUri)
                + "&code_challenge=" + Uri.EscapeDataString(codeChallenge)
                + "&code_challenge_method=S256";

            using (var listener = new HttpListener())
            {
                listener.Prefixes.Add(prefix);
                try
                {
                    listener.Start();
                }
                catch (HttpListenerException ex)
                {
                    throw new IOException("Không thể mở cổng lắng nghe callback đăng nhập Google trên máy.", ex);
                }

                using (cancellationToken.Register(() =>
                {
                    try { listener.Stop(); }
                    catch (Exception) { }
                }))
                {
                    MoTrinhDuyet(authorizeUrl);

                    while (true)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        HttpListenerContext context;
                        try
                        {
                            context = await listener.GetContextAsync().ConfigureAwait(false);
                        }
                        catch (HttpListenerException) when (cancellationToken.IsCancellationRequested)
                        {
                            throw new OperationCanceledException("Đã hủy đăng nhập Google.", cancellationToken);
                        }
                        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
                        {
                            throw new OperationCanceledException("Đã hủy đăng nhập Google.", cancellationToken);
                        }

                        string path = context.Request.Url?.AbsolutePath ?? "/";
                        if (!path.StartsWith("/callback", StringComparison.OrdinalIgnoreCase))
                        {
                            await GuiPhanHoiHtmlAsync(context.Response, 404, "Không tìm thấy", "Đường dẫn không hợp lệ.").ConfigureAwait(false);
                            continue;
                        }

                        var query = context.Request.QueryString;
                        string error = query["error"];
                        string errorDescription = query["error_description"];
                        string code = query["code"];

                        if (!string.IsNullOrWhiteSpace(error))
                        {
                            await GuiPhanHoiHtmlAsync(
                                context.Response,
                                400,
                                "Đăng nhập chưa hoàn tất",
                                "Đăng nhập Google đã bị hủy hoặc không thành công. Bạn có thể đóng tab này và quay lại ứng dụng HotelDesk."
                            ).ConfigureAwait(false);

                            if (string.Equals(error, "access_denied", StringComparison.OrdinalIgnoreCase))
                                throw new OperationCanceledException("Bạn đã hủy đăng nhập Google trên trình duyệt.");

                            throw new IOException(string.IsNullOrWhiteSpace(errorDescription)
                                ? "Đăng nhập Google thất bại (" + error + ")."
                                : errorDescription);
                        }

                        if (string.IsNullOrWhiteSpace(code))
                        {
                            await GuiPhanHoiHtmlAsync(
                                context.Response,
                                400,
                                "Thiếu mã xác thực",
                                "Không nhận được mã xác thực từ Google/Supabase. Vui lòng thử lại trong ứng dụng HotelDesk."
                            ).ConfigureAwait(false);
                            throw new IOException("Không nhận được mã xác thực từ Google. Vui lòng thử lại.");
                        }

                        await GuiPhanHoiHtmlAsync(
                            context.Response,
                            200,
                            "Đăng nhập thành công",
                            "Xác thực Google thành công! Bạn có thể đóng tab này và quay lại ứng dụng HotelDesk."
                        ).ConfigureAwait(false);

                        return new KetQuaOAuthGoogle
                        {
                            AuthCode = code,
                            CodeVerifier = codeVerifier
                        };
                    }
                }
            }
        }

        private static void MoTrinhDuyet(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                throw new IOException("Không thể mở trình duyệt mặc định để đăng nhập Google.", ex);
            }
        }

        private static int TimCongTrong()
        {
            var tcp = new TcpListener(IPAddress.Loopback, 0);
            tcp.Start();
            int port = ((IPEndPoint)tcp.LocalEndpoint).Port;
            tcp.Stop();
            return port;
        }

        private static string TaoChuoiNgauNhienBase64Url(int soByte)
        {
            byte[] buffer = new byte[soByte];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(buffer);
            }
            return ChuyenBase64Url(buffer);
        }

        private static string TaoCodeChallengeS256(string codeVerifier)
        {
            using (var sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(Encoding.ASCII.GetBytes(codeVerifier));
                return ChuyenBase64Url(hash);
            }
        }

        private static string ChuyenBase64Url(byte[] data)
        {
            return Convert.ToBase64String(data)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        private static async Task GuiPhanHoiHtmlAsync(HttpListenerResponse response, int statusCode, string tieuDe, string noiDung)
        {
            string html = "<!DOCTYPE html><html lang='vi'><head><meta charset='utf-8'/>"
                + "<title>" + WebUtility.HtmlEncode(tieuDe) + "</title>"
                + "<style>body{font-family:'Segoe UI',sans-serif;background:#f5f9fd;color:#181818;display:flex;align-items:center;justify-content:center;height:100vh;margin:0;}"
                + ".card{background:#fff;padding:32px 36px;border-radius:16px;box-shadow:0 8px 30px rgba(0,0,0,.08);max-width:420px;text-align:center;}"
                + "h2{margin:0 0 12px;color:#0078d4;font-size:20px;}p{margin:0;line-height:1.5;color:#555;}</style></head>"
                + "<body><div class='card'><h2>" + WebUtility.HtmlEncode(tieuDe) + "</h2>"
                + "<p>" + WebUtility.HtmlEncode(noiDung) + "</p></div></body></html>";

            byte[] buffer = Encoding.UTF8.GetBytes(html);
            response.StatusCode = statusCode;
            response.ContentType = "text/html; charset=utf-8";
            response.ContentLength64 = buffer.Length;
            try
            {
                await response.OutputStream.WriteAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                response.OutputStream.Close();
            }
            catch (Exception) { }
        }
    }
}
