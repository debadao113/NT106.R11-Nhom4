using System.Collections.Generic;

namespace HotelData
{
    public sealed class DichVuItem
    {
        public int Id { get; set; }
        public string TenDichVu { get; set; }
        public string DonViTinh { get; set; }
        public long DonGia { get; set; }
        public bool DangBan { get; set; }

        public string HienThi => string.Format("{0} ({1:N0} đ/{2})", TenDichVu, DonGia, DonViTinh);
    }

    public sealed class SuDungDichVuItem
    {
        public int Id { get; set; }
        public int MaDichVu { get; set; }
        public string TenDichVu { get; set; }
        public string DonViTinh { get; set; }
        public long DonGia { get; set; }
        public int SoLuong { get; set; }
        public long ThanhTien { get; set; }
        public string TrangThai { get; set; }
        public string GhiChu { get; set; }

        public bool DaHuy => TrangThai == "da_huy";
        public string TrangThaiHienThi => DaHuy ? "Đã hủy" : "Hiệu lực";
    }

    public sealed class BangTinhTienLuuTru
    {
        public int StayId { get; set; }
        public string RoomNumber { get; set; }
        public string CustomerName { get; set; }
        public string Phone { get; set; }
        public string CheckIn { get; set; }
        public string CheckOut { get; set; }
        public bool HasCheckedOut { get; set; }
        public int SoDem { get; set; }
        public long DonGiaPhong { get; set; }
        public long TienPhong { get; set; }
        public long TienDichVu { get; set; }
        public long TongTien { get; set; }
        public string MaDatPhong { get; set; }
        public string MaThanhToan { get; set; }
        public string TrangThaiThanhToan { get; set; }
        public string MaHoaDon { get; set; }
        public List<SuDungDichVuItem> DichVuSuDung { get; set; }
    }

    public sealed class HoaDonRecord
    {
        public int Id { get; set; }
        public string MaHoaDon { get; set; }
        public int MaLuuTru { get; set; }
        public string MaDatPhong { get; set; }
        public string SoPhong { get; set; }
        public string TenKhach { get; set; }
        public string NgayNhan { get; set; }
        public string NgayTra { get; set; }
        public int SoDem { get; set; }
        public long DonGiaPhong { get; set; }
        public long TienPhong { get; set; }
        public long TienDichVu { get; set; }
        public long TongTien { get; set; }
        public string MaThanhToan { get; set; }
        public string TrangThaiThanhToan { get; set; }
        public string PhuongThuc { get; set; }
    }
}
