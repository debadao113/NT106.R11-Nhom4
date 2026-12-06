using System.Collections.Generic;
using System;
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
