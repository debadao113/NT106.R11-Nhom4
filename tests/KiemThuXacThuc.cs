using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using HotelData;

// Chỉ dùng HTTP giả lập; không gửi email, mật khẩu hoặc OTP lên cloud.
internal static class KiemThuXacThuc
{
    private const string Email = "khach@example.com";
    private const string MaNguoiDung = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    private const string Phien = "{\"access_token\":\"phien-tam\",\"user\":{\"id\":\"" + MaNguoiDung + "\",\"email\":\"" + Email + "\"}}";
    private const string HoSo = "{\"UserId\":\"" + MaNguoiDung + "\",\"Email\":\"" + Email + "\",\"DisplayName\":\"Khách\",\"Role\":\"customer\",\"IsActive\":true}";

    private static int Main()
    {
        try
        {
            ChayAsync().GetAwaiter().GetResult();
            Console.WriteLine("PASS: đăng ký, OTP, khôi phục/đổi mật khẩu, dọn phiên tạm, quyền sở hữu kết nối và không thay đổi HotelSession.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    private static async Task ChayAsync()
    {
        var phienDangDung = HotelSession.CurrentAccount;
        var dangKy = new MayChuGia(new[] {
            MongDoi("POST", "/auth/v1/signup", "{\"user\":{\"id\":\"moi\"}}", null, body => {
                Bang(body["email"], Email, "Chuẩn hóa email đăng ký");
                Bang(body["password"], " 123456 ", "Không được cắt khoảng trắng mật khẩu");
                var metadata = (Dictionary<string, object>)body["data"];
                Bang(metadata["display_name"], "Khách thử", "Tên hiển thị");
                Dung(!metadata.ContainsKey("role"), "Client không được tự gửi quyền đăng ký");
            }),
            MongDoi("POST", "/auth/v1/resend", "{}", null, body => Bang(body["type"], "signup", "Loại gửi lại OTP")),
            MongDoi("POST", "/auth/v1/verify", Phien, null, body => {
                Bang(body["type"], "signup", "Xác minh đăng ký phải dùng signup");
                Bang(body["token"], "12345678", "Hỗ trợ OTP dài theo cấu hình provider");
            }),
            MongDoi("POST", "/rest/v1/rpc/khoi_tao_ho_so_khach_hang", HoSo, "phien-tam"),
            MongDoi("POST", "/auth/v1/logout?scope=local", "", "phien-tam")
        });
        using (var ketNoi = TaoKetNoi(dangKy))
        using (var dichVu = new DichVuXacThuc(ketNoi))
        {
            await dichVu.DangKyAsync(" Khach@Example.com ", " Khách thử ", " 123456 ");
            await dichVu.GuiLaiMaDangKyAsync(Email);
            await dichVu.XacNhanDangKyAsync(Email, " 12345678 ");
            dangKy.DaDungHet();
        }

        var khoiPhuc = new MayChuGia(new[] {
            MongDoi("POST", "/auth/v1/recover", "{}", null, body => Bang(body["email"], Email, "Email khôi phục")),
            MongDoi("POST", "/auth/v1/verify", Phien, null, body => Bang(body["type"], "recovery", "Loại OTP khôi phục")),
            MongDoi("PUT", "/auth/v1/user", "{}", "phien-tam", body => Bang(body["password"], "mat-khau-moi", "Mật khẩu mới")),
            // Dọn phiên lỗi mạng không được biến một lần đổi mật khẩu thành thất bại.
            MongDoi("POST", "/auth/v1/logout?scope=local", "{}", "phien-tam", status: HttpStatusCode.ServiceUnavailable)
        });
        using (var ketNoi = TaoKetNoi(khoiPhuc))
        using (var dichVu = new DichVuXacThuc(ketNoi))
        {
            await dichVu.GuiMaKhoiPhucAsync(Email);
            await dichVu.DatLaiMatKhauAsync(Email, "123456", "mat-khau-moi");
            khoiPhuc.DaDungHet();
        }

        var doiMatKhau = new MayChuGia(new[] {
            MongDoi("POST", "/auth/v1/token?grant_type=password", Phien, null,
                body => Bang(body["password"], "mat-khau-cu", "Cần xác thực lại mật khẩu hiện tại")),
            MongDoi("PUT", "/auth/v1/user", "{}", "phien-tam"),
            MongDoi("POST", "/auth/v1/logout?scope=local", "", "phien-tam")
        });
        using (var ketNoi = TaoKetNoi(doiMatKhau))
        using (var dichVu = new DichVuXacThuc(ketNoi))
        {
            await dichVu.DoiMatKhauAsync(Email, "mat-khau-cu", "mat-khau-moi");
            doiMatKhau.DaDungHet();
        }

        var otpSai = new MayChuGia(new[] {
            MongDoi("POST", "/auth/v1/verify", "{\"error_code\":\"otp_expired\"}", null, status: HttpStatusCode.Forbidden)
        });
        using (var ketNoi = TaoKetNoi(otpSai))
        using (var dichVu = new DichVuXacThuc(ketNoi))
        {
            await PhaiLoiAsync<IOException>(() => dichVu.DatLaiMatKhauAsync(Email, "123456", "mat-khau-moi"));
            otpSai.DaDungHet(); // Không PUT mật khẩu và không tự retry khi OTP sai.
        }

        var taoHoSoLoi = new MayChuGia(new[] {
            MongDoi("POST", "/auth/v1/verify", Phien),
            MongDoi("POST", "/rest/v1/rpc/khoi_tao_ho_so_khach_hang", "{}", "phien-tam", status: HttpStatusCode.Forbidden),
            MongDoi("POST", "/auth/v1/logout?scope=local", "", "phien-tam")
        });
        using (var ketNoi = TaoKetNoi(taoHoSoLoi))
        using (var dichVu = new DichVuXacThuc(ketNoi))
        {
            await PhaiLoiAsync<IOException>(() => dichVu.XacNhanDangKyAsync(Email, "123456"));
            taoHoSoLoi.DaDungHet();
        }

        var phienSaiDanhTinh = new MayChuGia(new[] {
            MongDoi("POST", "/auth/v1/verify", Phien.Replace(Email, "nguoi-khac@example.com")),
            MongDoi("POST", "/auth/v1/logout?scope=local", "", "phien-tam")
        });
        using (var ketNoi = TaoKetNoi(phienSaiDanhTinh))
        using (var dichVu = new DichVuXacThuc(ketNoi))
        {
            await PhaiLoiAsync<IOException>(() => dichVu.DatLaiMatKhauAsync(Email, "123456", "mat-khau-moi"));
            phienSaiDanhTinh.DaDungHet();
        }

        var boQuaXacNhan = new MayChuGia(new[] {
            MongDoi("POST", "/auth/v1/signup", Phien),
            MongDoi("POST", "/auth/v1/logout?scope=local", "", "phien-tam")
        });
        using (var ketNoi = TaoKetNoi(boQuaXacNhan))
        using (var dichVu = new DichVuXacThuc(ketNoi))
        {
            await dichVu.DangKyAsync(Email, "Khách", "123456");
            boQuaXacNhan.DaDungHet();
        }

        var khongGoiMang = new MayChuGia(new YeuCau[0]);
        using (var ketNoi = TaoKetNoi(khongGoiMang))
        {
            var dichVu = new DichVuXacThuc(ketNoi);
            await PhaiLoiAsync<ArgumentException>(() => dichVu.DangKyAsync("khong-phai-email", "Khách", "123456"));
            await PhaiLoiAsync<ArgumentException>(() => dichVu.DangKyAsync(Email, " ", "123456"));
            await PhaiLoiAsync<ArgumentException>(() => dichVu.DangKyAsync(Email, "Khách", "123"));
            await PhaiLoiAsync<ArgumentException>(() => dichVu.GuiMaKhoiPhucAsync("nhom4@staff.hoteldesk.invalid"));
            await PhaiLoiAsync<ArgumentException>(() => dichVu.XacNhanDangKyAsync(Email, "12a456"));
            await PhaiLoiAsync<ArgumentException>(() => dichVu.DatLaiMatKhauAsync(Email, "123456", "123"));
            await PhaiLoiAsync<ArgumentException>(() => dichVu.DoiMatKhauAsync(Email, "123456", "123456"));
            khongGoiMang.DaDungHet();
            dichVu.Dispose();
            Dung(!khongGoiMang.DaDispose, "Dịch vụ không được dispose kết nối được truyền từ ngoài");
        }
        Dung(khongGoiMang.DaDispose, "Chủ kết nối phải dispose được handler");
        Dung(ReferenceEquals(phienDangDung, HotelSession.CurrentAccount), "Dịch vụ xác minh đã thay đổi phiên làm việc");
    }

    private static SupabaseClient TaoKetNoi(MayChuGia mayChu)
    {
        return new SupabaseClient(new SupabaseSettings("https://example.supabase.co", "sb_publishable_test"), mayChu);
    }

    private sealed class YeuCau
    {
        public string PhuongThuc;
        public string DuongDan;
        public string TraVe;
        public string Token;
        public HttpStatusCode TrangThai;
        public Action<Dictionary<string, object>> KiemTra;
    }

    private static YeuCau MongDoi(string phuongThuc, string duongDan, string traVe, string token = null,
        Action<Dictionary<string, object>> kiemTra = null, HttpStatusCode status = HttpStatusCode.OK)
    {
        return new YeuCau { PhuongThuc = phuongThuc, DuongDan = duongDan, TraVe = traVe,
            Token = token, KiemTra = kiemTra, TrangThai = status };
    }

    private sealed class MayChuGia : HttpMessageHandler
    {
        private readonly Queue<YeuCau> kichBan;
        public bool DaDispose { get; private set; }
        public MayChuGia(IEnumerable<YeuCau> kichBan) { this.kichBan = new Queue<YeuCau>(kichBan); }
        public void DaDungHet() { Dung(kichBan.Count == 0, "Thiếu yêu cầu HTTP trong luồng xác thực"); }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Dung(kichBan.Count > 0, "Xuất hiện HTTP ngoài luồng hoặc thao tác bị tự retry");
            var can = kichBan.Dequeue();
            Bang(request.Method.Method, can.PhuongThuc, "Sai phương thức HTTP");
            Bang(request.RequestUri.PathAndQuery, can.DuongDan, "Sai endpoint Auth");
            Bang(request.Headers.Authorization?.Parameter, can.Token, "Token tạm bị thiếu hoặc dùng nhầm phiên");
            Dung(request.RequestUri.Scheme == "https", "Xác thực chỉ được dùng HTTPS");
            Dung(request.Headers.Contains("apikey"), "Thiếu public key");
            var body = request.Content == null ? new Dictionary<string, object>() :
                new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(request.Content.ReadAsStringAsync().GetAwaiter().GetResult());
            can.KiemTra?.Invoke(body);
            return Task.FromResult(new HttpResponseMessage(can.TrangThai) { Content = new StringContent(can.TraVe) });
        }

        protected override void Dispose(bool disposing) { if (disposing) DaDispose = true; base.Dispose(disposing); }
    }

    private static void Bang(object thucTe, object mongDoi, string thongBao) { Dung(Equals(thucTe, mongDoi), thongBao); }
    private static void Dung(bool dung, string thongBao) { if (!dung) throw new Exception(thongBao); }
    private static async Task PhaiLoiAsync<T>(Func<Task> thaoTac) where T : Exception
    {
        try { await thaoTac(); }
        catch (T) { return; }
        throw new Exception("Thao tác sai đầu vào/phản hồi không bị chặn");
    }
}
