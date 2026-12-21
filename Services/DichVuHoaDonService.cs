using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace HotelData
{
    internal static class DichVuHoaDonService
    {
        public static async Task<List<DichVuItem>> LayDanhMucDichVuAsync(bool chiDangBan = true)
        {
            try
            {
                return await HotelSession.SendAsync<List<DichVuItem>>(
                    HttpMethod.Post,
                    "rest/v1/rpc/hotel_lay_danh_muc_dich_vu",
                    new { p_chi_dang_ban = chiDangBan }).ConfigureAwait(false) ?? new List<DichVuItem>();
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                throw new InvalidOperationException("Supabase chưa có danh mục dịch vụ. Cần chạy migration 021_dich_vu_va_hoa_don.sql.", ex);
            }
        }

        public static async Task<int> LuuDichVuAsync(int? id, string ten, string donVi, long donGia, bool dangBan)
        {
            return await HotelSession.SendAsync<int>(
                HttpMethod.Post,
                "rest/v1/rpc/hotel_luu_dich_vu",
                new { p_id = id, p_ten = ten, p_don_vi = donVi, p_don_gia = donGia, p_dang_ban = dangBan }).ConfigureAwait(false);
        }

        public static async Task<int> GhiDichVuLuuTruAsync(int stayId, int dichVuId, int soLuong, string ghiChu = "")
        {
            return await HotelSession.SendAsync<int>(
                HttpMethod.Post,
                "rest/v1/rpc/hotel_ghi_dich_vu_luu_tru",
                new { p_stay_id = stayId, p_dich_vu_id = dichVuId, p_so_luong = soLuong, p_ghi_chu = ghiChu ?? "" }).ConfigureAwait(false);
        }

        public static Task<bool> SuaSoLuongDichVuAsync(int usageId, int soLuong)
        {
            return HotelSession.SendAsync<bool>(
                HttpMethod.Post,
                "rest/v1/rpc/hotel_sua_so_luong_dich_vu",
                new { p_usage_id = usageId, p_so_luong = soLuong });
        }

        public static Task<bool> HuyDichVuLuuTruAsync(int usageId)
        {
            return HotelSession.SendAsync<bool>(
                HttpMethod.Post,
                "rest/v1/rpc/hotel_huy_dich_vu_luu_tru",
                new { p_usage_id = usageId });
        }

        public static async Task<BangTinhTienLuuTru> TinhTienLuuTruAsync(int stayId, DateTime ngayTra)
        {
            try
            {
                return await HotelSession.SendAsync<BangTinhTienLuuTru>(
                    HttpMethod.Post,
                    "rest/v1/rpc/hotel_tinh_tien_luu_tru",
                    new { p_stay_id = stayId, p_ngay_tra = ngayTra.ToString("yyyy-MM-dd") }).ConfigureAwait(false);
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                throw new InvalidOperationException("Supabase chưa có chức năng tính tiền dịch vụ và hóa đơn (migration 021).", ex);
            }
        }

        public static async Task<HoaDonRecord> XuatHoaDonVaTraPhongAsync(int stayId, DateTime ngayTra, string phuongThuc = "tien_mat")
        {
            var hoaDon = await HotelSession.SendAsync<HoaDonRecord>(
                HttpMethod.Post,
                "rest/v1/rpc/hotel_xuat_hoa_don_va_tra_phong",
                new
                {
                    p_stay_id = stayId,
                    p_ngay_tra = ngayTra.ToString("yyyy-MM-dd"),
                    p_phuong_thuc = phuongThuc
                }).ConfigureAwait(false);

            HotelSession.NotifyChanged("ROOMS_CHANGED");
            HotelSession.NotifyChanged("CUSTOMERS_CHANGED");
            return hoaDon;
        }
    }
}
