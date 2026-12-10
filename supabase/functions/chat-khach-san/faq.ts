// Nội dung chung dựa trên các luồng HotelDesk đã có. Cập nhật tại đây sau khi nhóm duyệt thay đổi.
export const faq = [
  {
    Ma: "tim_phong", Nhan: "Phòng trống và giá",
    CauHoi: "Tìm phòng trống theo ngày và xem giá ở đâu?",
    TraLoi: "Trong màn hình khách, mở Tìm và đặt phòng, chọn ngày đến và ngày đi rồi bấm Tìm phòng. Danh sách hiển thị loại phòng, giường, giá mỗi đêm và tổng tiền theo số đêm.",
  },
  {
    Ma: "giu_cho", Nhan: "Đặt phòng và giữ chỗ",
    CauHoi: "Làm sao đặt phòng và giữ chỗ được bao lâu?",
    TraLoi: "Chọn phòng trống, nhập họ tên và số điện thoại rồi bấm Giữ chỗ. Đơn chờ thanh toán giữ phòng 15 phút. Thời hạn cụ thể hiển thị trong Đơn đặt phòng của tôi.",
  },
  {
    Ma: "huy_don", Nhan: "Hủy đơn đặt phòng",
    CauHoi: "Tôi có thể hủy đơn đặt phòng không?",
    TraLoi: "Trong Đơn đặt phòng của tôi, chọn đơn chưa thanh toán còn hạn giữ chỗ rồi bấm Hủy đơn. Nếu đơn đã thanh toán, liên hệ lễ tân để được hỗ trợ.",
  },
  {
    Ma: "vietqr", Nhan: "Thanh toán VietQR",
    CauHoi: "Thanh toán VietQR và kiểm tra kết quả ở đâu?",
    TraLoi: "Chọn đơn chờ thanh toán và bấm Tạo mã VietQR nếu khách sạn đã bật tính năng. Kiểm tra người nhận, số tiền và giữ nguyên nội dung chuyển khoản. Xem trạng thái xác nhận trên đơn sau khi hệ thống đối soát.",
  },
  {
    Ma: "nhan_phong", Nhan: "Nhận phòng theo mã",
    CauHoi: "Tôi cần chuẩn bị gì để nhận phòng theo mã đơn?",
    TraLoi: "Khi đến trong thời gian của đơn đã xác nhận, cung cấp mã đặt phòng và CCCD hoặc hộ chiếu tại quầy lễ tân. Lễ tân tra mã và xác nhận nhận phòng trên HotelDesk.",
  },
  {
    Ma: "tien_ich", Nhan: "Tiện ích và giờ nhận/trả",
    CauHoi: "Khách sạn có tiện ích gì và giờ nhận, trả phòng là mấy giờ?",
    TraLoi: "HotelDesk hiện chưa công bố danh sách tiện ích hoặc giờ nhận, trả phòng cụ thể. Bạn có thể hỏi lễ tân về Wi-Fi, bữa sáng, chỗ đỗ xe hoặc giờ phục vụ trước khi đặt.",
  },
] as const;
