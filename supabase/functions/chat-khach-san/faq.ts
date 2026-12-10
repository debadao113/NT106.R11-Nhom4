// Nội dung chung dựa trên các luồng HotelDesk đã có. Cập nhật tại đây sau khi nhóm duyệt thay đổi.
export const faq = [
  {
    Ma: "tim_phong", Nhan: "Phòng trống và giá",
    CauHoi: "Tìm phòng trống theo ngày và xem giá ở đâu?",
    TraLoi: "Quý khách có thể xem phòng trống và giá trong mục Tìm và đặt phòng. Chọn ngày đến, ngày đi rồi bấm Tìm phòng để xem loại phòng, loại giường, giá mỗi đêm và tổng tiền.",
  },
  {
    Ma: "giu_cho", Nhan: "Đặt phòng và giữ chỗ",
    CauHoi: "Làm sao đặt phòng và giữ chỗ được bao lâu?",
    TraLoi: "Đơn chờ thanh toán được giữ phòng trong 15 phút. Để giữ chỗ, quý khách chọn phòng trống, nhập họ tên và số điện thoại rồi bấm Giữ chỗ. Thời hạn cụ thể nằm trong mục Đơn đặt phòng của tôi.",
  },
  {
    Ma: "huy_don", Nhan: "Hủy đơn đặt phòng",
    CauHoi: "Tôi có thể hủy đơn đặt phòng không?",
    TraLoi: "Quý khách có thể hủy đơn chưa thanh toán còn hạn giữ chỗ trong mục Đơn đặt phòng của tôi. Với đơn đã thanh toán, vui lòng liên hệ lễ tân.",
  },
  {
    Ma: "vietqr", Nhan: "Thanh toán VietQR",
    CauHoi: "Thanh toán VietQR và kiểm tra kết quả ở đâu?",
    TraLoi: "Nếu khách sạn hỗ trợ VietQR, quý khách mở đơn chờ thanh toán và bấm Tạo mã VietQR. Vui lòng kiểm tra người nhận, số tiền và giữ nguyên nội dung chuyển khoản. Trạng thái thanh toán cập nhật trên đơn sau khi đối soát.",
  },
  {
    Ma: "nhan_phong", Nhan: "Nhận phòng theo mã",
    CauHoi: "Tôi cần chuẩn bị gì để nhận phòng theo mã đơn?",
    TraLoi: "Quý khách vui lòng xuất trình mã đặt phòng và CCCD hoặc hộ chiếu tại quầy lễ tân khi đến trong thời gian lưu trú đã xác nhận.",
  },
  {
    Ma: "tien_ich", Nhan: "Tiện ích và giờ nhận/trả",
    CauHoi: "Khách sạn có tiện ích gì và giờ nhận, trả phòng là mấy giờ?",
    TraLoi: "HotelDesk chưa có thông tin về tiện ích và giờ nhận, trả phòng. Quý khách vui lòng liên hệ lễ tân để xác nhận trước khi đặt.",
  },
] as const;
