using System.Collections.Generic;
using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace HotelData
{
    internal static class RoomService
    {
        public static Task<List<Room>> GetRoomsAsync()
        {
            return HotelSession.SendAsync<List<Room>>(HttpMethod.Post, "rest/v1/rpc/hotel_get_rooms", new { });
        }

        public static Task<List<Room>> GetRoomCatalogAsync()
        {
            return HotelSession.SendAsync<List<Room>>(HttpMethod.Post, "rest/v1/rpc/khach_hang_xem_danh_muc_phong", new { });
        }

        public static Task<List<Room>> TimPhongTrongAsync(DateTime ngayNhan, DateTime ngayTra)
        {
            return GoiDatPhongAsync<List<Room>>("khach_hang_tim_phong_trong", new
            {
                p_ngay_nhan = NgayIso(ngayNhan),
                p_ngay_tra = NgayIso(ngayTra)
            });
        }

        public static Task<DonDatPhongCuaKhach> DatPhongAsync(Room phong, DateTime ngayNhan, DateTime ngayTra,
            string ten, string dienThoai, Guid maYeuCau)
        {
            return GoiDatPhongAsync<DonDatPhongCuaKhach>("khach_hang_tao_don_dat_phong", new
            {
                p_phong = phong.Id,
                p_ngay_nhan = NgayIso(ngayNhan),
                p_ngay_tra = NgayIso(ngayTra),
                p_ten = ten,
                p_dien_thoai = dienThoai,
                p_gia_dem = phong.Price,
                p_ma_yeu_cau = maYeuCau
            });
        }

        public static Task<bool> HuyDonDatPhongAsync(int maDon)
        {
            return GoiDatPhongAsync<bool>("khach_hang_huy_don_dat_phong", new { p_ma_dat_phong = maDon });
        }

        private static string NgayIso(DateTime ngay) => ngay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        private static async Task<T> GoiDatPhongAsync<T>(string ham, object duLieu)
        {
            try
            {
                return await HotelSession.SendAsync<T>(HttpMethod.Post, "rest/v1/rpc/" + ham, duLieu).ConfigureAwait(false);
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.NotFound
                && ex.Message.IndexOf("function", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                throw new InvalidOperationException("Tính năng đặt phòng cần migration 015 trên Supabase.", ex);
            }
        }

        public static async Task SaveRoomAsync(Room room)
        {
            RequireAdmin();
            bool editing = room.Id > 0;
            string path = "rest/v1/rooms?select=Id:id";
            if (editing) path += "&id=eq." + room.Id;
            List<Room> saved;
            try
            {
                saved = await HotelSession.SendAsync<List<Room>>(editing ? new HttpMethod("PATCH") : HttpMethod.Post, path,
                    new { number = room.Number, room_type = room.Type, bed = room.Bed, price = room.Price }).ConfigureAwait(false);
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
            {
                throw new InvalidOperationException("Số phòng đã tồn tại.", ex);
            }
            if (saved.Count == 0)
                throw new InvalidOperationException("Không tìm thấy phòng hoặc bạn chưa có quyền sửa.");
            HotelSession.NotifyChanged("ROOMS_CHANGED");
        }

        public static async Task DeleteRoomAsync(int roomId)
        {
            RequireAdmin();
            List<Room> deleted;
            try
            {
                deleted = await HotelSession.SendAsync<List<Room>>(HttpMethod.Delete,
                    "rest/v1/rooms?select=Id:id&id=eq." + roomId).ConfigureAwait(false);
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
            {
                throw new InvalidOperationException("Không thể xóa phòng đã có đơn đặt hoặc lịch sử lưu trú.", ex);
            }
            if (deleted.Count == 0)
                throw new InvalidOperationException("Không tìm thấy phòng hoặc bạn chưa có quyền xóa.");
            HotelSession.NotifyChanged("ROOMS_CHANGED");
        }

        public static async Task SetCleaningAsync(int roomId, bool needsCleaning)
        {
            await HotelSession.SendAsync<bool>(HttpMethod.Post, "rest/v1/rpc/hotel_set_room_cleaning",
                new { p_room_id = roomId, p_needs_cleaning = needsCleaning }).ConfigureAwait(false);
            HotelSession.NotifyChanged("ROOMS_CHANGED");
        }

        private static void RequireAdmin()
        {
            if (HotelSession.CurrentAccount?.IsAdmin != true)
                throw new InvalidOperationException("Chỉ admin được thêm, sửa hoặc xóa phòng.");
        }
    }
}
