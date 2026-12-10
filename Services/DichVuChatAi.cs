using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace HotelData
{
    internal sealed class MucFaq
    {
        public string Nhan { get; set; }
        public string CauHoi { get; set; }
        public string TraLoi { get; set; }
    }

    internal static class DichVuChatAi
    {
        public static async Task<List<MucFaq>> TaiFaqAsync()
        {
            return (await GoiAsync(new { HanhDong = "faq" }).ConfigureAwait(false))?.Faq
                ?? throw new InvalidOperationException("Chưa tải được danh sách FAQ.");
        }

        public static async Task<string> HoiAsync(string cauHoi)
        {
            string traLoi = (await GoiAsync(new { HanhDong = "hoi", CauHoi = cauHoi }).ConfigureAwait(false))?.TraLoi;
            if (string.IsNullOrWhiteSpace(traLoi)) throw new InvalidOperationException("Chưa nhận được câu trả lời.");
            return traLoi;
        }

        private static async Task<KetQua> GoiAsync(object duLieu)
        {
            try
            {
                return await HotelSession.SendAsync<KetQua>(HttpMethod.Post, "functions/v1/chat-khach-san", duLieu).ConfigureAwait(false);
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                throw new InvalidOperationException("Edge Function chat-khach-san chưa được triển khai trên Supabase.", ex);
            }
        }

        private sealed class KetQua
        {
            public List<MucFaq> Faq { get; set; }
            public string TraLoi { get; set; }
        }
    }
}
