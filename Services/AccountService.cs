using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;

namespace HotelData
{
    internal static class AccountService
    {
        private static void RequireAdmin()
        {
            if (HotelSession.CurrentAccount?.IsAdmin != true)
                throw new InvalidOperationException("Chỉ admin được quản lý tài khoản.");
        }

        public static Task<List<StaffAccount>> GetAccountsAsync()
        {
            RequireAdmin();
            return HotelSession.SendAsync<List<StaffAccount>>(HttpMethod.Get,
                "rest/v1/profiles?select=UserId:user_id,Email:email,DisplayName:display_name,Role:role,IsActive:is_active&order=display_name");
        }

        public static Task<StaffAccount> CreateAdminAsync(AdminRegistration account)
        {
            RequireAdmin();
            return HotelSession.SendAsync<StaffAccount>(HttpMethod.Post, "functions/v1/create-admin", account);
        }

        public static Task<StaffAccount> TaoTaiKhoanAsync(AdminRegistration taiKhoan)
        {
            RequireAdmin();
            if (taiKhoan == null || (taiKhoan.Quyen != "admin"
                && taiKhoan.Quyen != "receptionist" && taiKhoan.Quyen != "customer"))
                throw new ArgumentException("Chọn quyền admin, lễ tân hoặc khách hàng.");
            return HotelSession.SendAsync<StaffAccount>(HttpMethod.Post, "functions/v1/tao-tai-khoan", taiKhoan);
        }

        public static Task<StaffAccount> DatTrangThaiTaiKhoanAsync(string maNguoiDung, bool hoatDong)
        {
            RequireAdmin();
            Guid ma;
            if (!Guid.TryParse(maNguoiDung, out ma)) throw new ArgumentException("Mã tài khoản không hợp lệ.");
            if (!hoatDong && maNguoiDung == HotelSession.CurrentAccount.UserId)
                throw new InvalidOperationException("Không được tự khóa tài khoản đang sử dụng.");
            return HotelSession.SendAsync<StaffAccount>(HttpMethod.Post,
                "rest/v1/rpc/quan_tri_dat_trang_thai_tai_khoan", new { p_user_id = ma, p_hoat_dong = hoatDong });
        }

        public static async Task<StaffAccount> CapNhatHoSoCaNhanAsync(string tenHienThi)
        {
            tenHienThi = (tenHienThi ?? "").Trim();
            if (tenHienThi.Length < 1 || tenHienThi.Length > 100)
                throw new ArgumentException("Tên hiển thị cần từ 1 đến 100 ký tự.");
            var hoSo = await HotelSession.SendAsync<StaffAccount>(HttpMethod.Post,
                "rest/v1/rpc/cap_nhat_ho_so_ca_nhan", new { p_ten_hien_thi = tenHienThi }).ConfigureAwait(false);
            HotelSession.CapNhatHoSoHienTai(hoSo);
            return hoSo;
        }
    }
}
