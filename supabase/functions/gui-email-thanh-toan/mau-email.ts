type DuLieuThanhToan = {
  MaThanhToan: string;
  NgayNhan: string;
  NgayTra: string;
  SoTien: number;
  ThanhToanLuc: string;
  MaGiaoDich: string;
};

export type CongViecEmail = {
  Id: string;
  MaLanGui: string;
  EmailNhan: string;
  SoLanThu: number;
} & ({
  YeuCauId: string;
  DuLieu: DuLieuThanhToan & {
    MaDatPhong?: string | null;
    SoPhong: string;
    SoDem: number;
    DonGia: number;
  };
} | {
  YeuCauId: null;
  DuLieu: DuLieuThanhToan & { Loai: "dat_phong"; MaDatPhong: string };
});

export type ThuXacNhan = {
  to: string;
  subject: string;
  text: string;
  html: string;
  messageId: string;
};

export const mauUuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function emailHopLe(email: unknown): email is string {
  if (typeof email !== "string" || email.length > 254 || email.length < 3
    || email !== email.trim() || /[^\x21-\x7e]/.test(email)) return false;
  const phan = email.split("@");
  if (phan.length !== 2 || phan[0].length > 64 || phan[0].startsWith(".")
    || phan[0].endsWith(".") || phan[0].includes("..")) return false;
  return /^[A-Za-z0-9.!#$%&'*+/=?^_`{|}~-]+$/.test(phan[0])
    && phan[1].length <= 253 && phan[1].includes(".")
    && phan[1].split(".").every(nhan => /^[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?$/.test(nhan));
}

function chuoiHopLe(value: unknown, toiDa: number): value is string {
  return typeof value === "string" && value.trim().length > 0 && value.length <= toiDa
    && !/[\x00-\x1f\x7f]/.test(value);
}

function ngayHopLe(ngay: unknown): ngay is string {
  if (typeof ngay !== "string" || !/^\d{4}-\d{2}-\d{2}$/.test(ngay)) return false;
  const giaTri = new Date(ngay + "T00:00:00Z");
  return Number.isFinite(giaTri.getTime()) && giaTri.toISOString().slice(0, 10) === ngay;
}

export function congViecHopLe(value: unknown): value is CongViecEmail {
  if (!value || typeof value !== "object" || Array.isArray(value)) return false;
  const viec = value as CongViecEmail;
  if (![viec.Id, viec.MaLanGui].every(id => typeof id === "string" && mauUuid.test(id))
    || !emailHopLe(viec.EmailNhan) || !Number.isInteger(viec.SoLanThu) || viec.SoLanThu < 1 || viec.SoLanThu > 5
    || !viec.DuLieu || typeof viec.DuLieu !== "object" || Array.isArray(viec.DuLieu)) return false;
  const duLieu = viec.DuLieu;
  const duLieuChungHopLe = typeof duLieu.MaThanhToan === "string"
    && ngayHopLe(duLieu.NgayNhan) && ngayHopLe(duLieu.NgayTra)
    && duLieu.NgayTra >= duLieu.NgayNhan
    && Number.isSafeInteger(duLieu.SoTien) && duLieu.SoTien > 0 && duLieu.SoTien <= 9999999999999
    && typeof duLieu.ThanhToanLuc === "string"
    && /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,6})?(?:Z|[+-]\d{2}:\d{2})$/.test(duLieu.ThanhToanLuc)
    && Number.isFinite(new Date(duLieu.ThanhToanLuc).getTime())
    && new Date(duLieu.ThanhToanLuc.slice(0, 19) + "Z").toISOString().slice(0, 19) === duLieu.ThanhToanLuc.slice(0, 19)
    && typeof duLieu.MaGiaoDich === "string" && /^[1-9][0-9]{0,19}$/.test(duLieu.MaGiaoDich);
  if (!duLieuChungHopLe) return false;

  if (viec.YeuCauId === null) {
    return viec.DuLieu.Loai === "dat_phong" && /^DP[A-F0-9]{16}$/.test(duLieu.MaThanhToan)
      && chuoiHopLe(duLieu.MaDatPhong, 32) && duLieu.NgayTra > duLieu.NgayNhan;
  }
  const luuTru = viec.DuLieu;
  return typeof viec.YeuCauId === "string" && mauUuid.test(viec.YeuCauId)
    && /^HD[A-F0-9]{16}$/.test(luuTru.MaThanhToan)
    && (luuTru.MaDatPhong == null || luuTru.MaDatPhong === "" || chuoiHopLe(luuTru.MaDatPhong, 32))
    && chuoiHopLe(luuTru.SoPhong, 100)
    && Number.isSafeInteger(luuTru.SoDem) && luuTru.SoDem > 0
    && luuTru.SoDem === Math.max(1, (Date.parse(luuTru.NgayTra + "T00:00:00Z")
      - Date.parse(luuTru.NgayNhan + "T00:00:00Z")) / 86400000)
    && Number.isSafeInteger(luuTru.DonGia) && luuTru.DonGia > 0
    && BigInt(luuTru.SoDem) * BigInt(luuTru.DonGia) === BigInt(luuTru.SoTien);
}

function htmlAnToan(value: string): string {
  return value.replace(/[&<>"']/g, kyTu => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[kyTu]!));
}

function dinhDangNgay(ngay: string): string { return ngay.slice(8, 10) + "/" + ngay.slice(5, 7) + "/" + ngay.slice(0, 4); }

export function taoThuXacNhan(viec: CongViecEmail, emailGui: string): ThuXacNhan {
  if (!congViecHopLe(viec) || !emailHopLe(emailGui)) throw new Error("Dữ liệu xác nhận chưa hợp lệ.");
  const duLieu = viec.DuLieu;
  const soTien = new Intl.NumberFormat("vi-VN").format(duLieu.SoTien) + " đ";
  const lucThanhToan = new Intl.DateTimeFormat("vi-VN", {
    timeZone: "Asia/Ho_Chi_Minh", day: "2-digit", month: "2-digit", year: "numeric",
    hour: "2-digit", minute: "2-digit", second: "2-digit", hourCycle: "h23",
  }).format(new Date(duLieu.ThanhToanLuc)) + " (GMT+7)";
  const datPhong = viec.YeuCauId === null;
  const tieuDe = datPhong ? "Xác nhận đặt phòng" : "Xác nhận thanh toán tiền phòng";
  const moDau = datPhong ? "Đơn đặt phòng của quý khách đã được xác nhận sau khi chúng tôi nhận được thanh toán."
    : "Chúng tôi đã nhận được thanh toán của quý khách.";
  const luuY = datPhong ? "Vui lòng cung cấp mã đặt phòng cho lễ tân khi đến nhận phòng."
    : "Xác nhận này ghi nhận tiền phòng, chưa bao gồm các dịch vụ phát sinh và không thay thế hóa đơn. Thanh toán không tự hoàn tất thủ tục trả phòng.";
  const thongTin: [string, string][] = [["Mã thanh toán", duLieu.MaThanhToan]];
  if (duLieu.MaDatPhong) thongTin.push(["Mã đặt phòng", duLieu.MaDatPhong]);
  if (viec.YeuCauId !== null) thongTin.push(["Phòng", viec.DuLieu.SoPhong]);
  thongTin.push(["Ngày nhận", dinhDangNgay(duLieu.NgayNhan)],
    [datPhong ? "Ngày trả" : "Ngày trả dự kiến", dinhDangNgay(duLieu.NgayTra)]);
  if (viec.YeuCauId !== null) thongTin.push(["Số đêm", String(viec.DuLieu.SoDem)]);
  thongTin.push(["Số tiền đã nhận", soTien], ["Ngân hàng ghi nhận lúc", lucThanhToan], ["Mã giao dịch", duLieu.MaGiaoDich]);
  const phanMaThu = viec.YeuCauId === null ? "datphong." + viec.Id : "thanhtoan." + viec.YeuCauId;
  return {
    to: viec.EmailNhan,
    subject: datPhong ? "HotelDesk - Xác nhận đặt phòng " + duLieu.MaDatPhong
      : "HotelDesk - Xác nhận thanh toán " + duLieu.MaThanhToan,
    messageId: "<" + phanMaThu.toLowerCase() + "@" + emailGui.split("@")[1].toLowerCase() + ">",
    text: "HOTELDESK\n" + tieuDe.toUpperCase() + "\n\n" + moDau + "\n\n"
      + thongTin.map(([ten, giaTri]) => ten + ": " + giaTri).join("\n") + "\n\n" + luuY
      + "\n\nCảm ơn quý khách! Nếu có thắc mắc, vui lòng liên hệ lễ tân khách sạn.",
    html: '<!doctype html><html lang="vi"><head><meta charset="UTF-8"></head>'
      + '<body style="margin:0;background:#f5f9fd;color:#181818;font-family:Arial,sans-serif">'
      + '<main style="max-width:620px;margin:24px auto;padding:28px;background:white;border:1px solid #dde7ef;border-radius:16px">'
      + '<div style="font-size:28px;font-weight:bold;color:#0078d4">HotelDesk</div>'
      + '<h1 style="font-size:22px">' + htmlAnToan(tieuDe) + '</h1>'
      + '<p>' + htmlAnToan(moDau) + '</p>'
      + '<p style="font-size:30px;font-weight:bold;color:#15803d">' + htmlAnToan(soTien) + '</p>'
      + '<table style="width:100%;border-collapse:collapse">'
      + thongTin.map(([ten, giaTri]) => '<tr><th scope="row" style="padding:10px 0;text-align:left;vertical-align:top;border-bottom:1px solid #edf2f7;color:#64696e">'
        + htmlAnToan(ten) + '</th><td style="padding:10px 0 10px 16px;border-bottom:1px solid #edf2f7">' + htmlAnToan(giaTri) + '</td></tr>').join("")
      + '</table><p style="font-size:13px;line-height:1.6;color:#64696e">' + htmlAnToan(luuY)
      + '</p><p>Cảm ơn quý khách! Nếu có thắc mắc, vui lòng liên hệ lễ tân khách sạn.</p></main></body></html>',
  };
}
