using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace HotelData
{
    public sealed class NhatKyItem
    {
        public long Id { get; set; }
        public string ThoiGian { get; set; }
        public string NguoiThucHien { get; set; }
        public string VaiTro { get; set; }
        public string HanhDong { get; set; }
        public string DoiTuong { get; set; }
        public string MaDoiTuong { get; set; }
        public string MoTa { get; set; }
        public string DuLieu { get; set; }
    }

    internal static class NhatKyService
    {
        public static async Task<List<NhatKyItem>> TraCuuNhatKyAsync(
            string nguoiThucHien,
            string hanhDong,
            DateTime? tuNgay,
            DateTime? denNgay,
            int gioiHan = 200)
        {
            try
            {
                return await HotelSession.SendAsync<List<NhatKyItem>>(
                    HttpMethod.Post,
                    "rest/v1/rpc/hotel_tra_cuu_nhat_ky",
                    new
                    {
                        p_nguoi_thuc_hien = nguoiThucHien ?? "",
                        p_hanh_dong = hanhDong ?? "",
                        p_tu_ngay = tuNgay.HasValue ? tuNgay.Value.ToString("yyyy-MM-dd") : null,
                        p_den_ngay = denNgay.HasValue ? denNgay.Value.ToString("yyyy-MM-dd") : null,
                        p_gioi_han = gioiHan
                    }).ConfigureAwait(false) ?? new List<NhatKyItem>();
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                throw new InvalidOperationException("Supabase chưa có chức năng nhật ký thao tác. Cần chạy migration 022_nhat_ky_thao_tac.sql.", ex);
            }
        }
    }
}
