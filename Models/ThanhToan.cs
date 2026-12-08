namespace HotelData
{
    public sealed class DonDatPhongCuaKhach
    {
        public int Id { get; set; }
        public string MaDon { get; set; }
        public string NgayNhan { get; set; }
        public string NgayTra { get; set; }
        public string GiuChoDen { get; set; }
        public long? SoTien { get; set; }
        public long? SoTienDaTra { get; set; }
        public string ThanhToanLuc { get; set; }
        public bool DaThanhToan => SoTienDaTra.GetValueOrDefault() > 0;
        public long? SoTienHienThi => SoTienDaTra ?? SoTien;
        public string TrangThai { get; set; }
        public bool QrDaBat { get; set; }
    }

    public sealed class VietQrDatPhong
    {
        public string MaDon { get; set; }
        public string MaThanhToan { get; set; }
        public long SoTien { get; set; }
        public string TenNganHang { get; set; }
        public string SoTaiKhoan { get; set; }
        public string TenNguoiNhan { get; set; }
        public string HetHanLuc { get; set; }
        public string GioMayChu { get; set; }
        public string NoiDungQr { get; set; }
    }

    public sealed class EmailThanhToan
    {
        public string YeuCauId { get; set; }
        public string EmailNhan { get; set; }
        public string TrangThai { get; set; }
        public int SoLanThu { get; set; }
        public string GuiLuc { get; set; }
        public string ThongBao { get; set; }
        public bool CoTheGuiLai { get; set; }
    }

    // Chỉ admin sửa cấu hình. Mỗi yêu cầu giữ bản chụp tài khoản nhận tiền.
    public sealed class CauHinhThanhToan
    {
        public bool DangBat { get; set; }
        public string MaNganHang { get; set; }
        public string TenNganHang { get; set; }
        public string SoTaiKhoan { get; set; }
        public string TenNguoiNhan { get; set; }
    }

    public sealed class YeuCauThanhToan
    {
        public string Id { get; set; }
        public string MaThanhToan { get; set; }
        public int MaLuuTru { get; set; }
        public string SoPhong { get; set; }
        public string NgayNhan { get; set; }
        public string NgayTra { get; set; }
        public int SoDem { get; set; }
        public long DonGia { get; set; }
        public long SoTien { get; set; }
        public string MaNganHang { get; set; }
        public string TenNganHang { get; set; }
        public string SoTaiKhoan { get; set; }
        public string TenNguoiNhan { get; set; }
        public string TrangThai { get; set; }
        // Chuỗi ISO 8601 từ server; giao diện không dùng giờ máy để chốt thanh toán.
        public string HetHanLuc { get; set; }
        public string GioMayChu { get; set; }
        public string NoiDungQr { get; set; }
        public string ThanhToanLuc { get; set; }
        public string MaGiaoDich { get; set; }
        public string GhiChuThanhToan { get; set; }
    }
}
