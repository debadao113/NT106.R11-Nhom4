const email = /[\p{L}\p{N}._%+\-]+\s*@\s*[\p{L}\p{N}.\-]+/u;
const maHotelDesk = /\b(?:BK[A-F0-9]{12}|(?:DP|HD)[A-F0-9]{16})\b/i;
const soHoChieu = /\b[A-Z]{1,2}\d{7}\b/i;
const maCoNhan = /\b(?:ma|so)\s+(?:don(?:\s+dat\s+phong)?|dat\s+phong|giao\s+dich|thanh\s+toan|tai\s+khoan|the|ho\s+chieu|cccd|cmnd)\s*[:#=]?\s*(?:la\s+)?(?=[A-Z0-9_-]*\d)[A-Z0-9][A-Z0-9_-]{2,}\b/i;
const thongTinCaNhanCoNhan = /\b(?:(?:ho\s+)?ten\s+(?:cua\s+)?toi|toi\s+ten|dia\s+chi(?:\s+nha)?\s+(?:cua\s+)?toi|ngay\s+sinh\s+(?:cua\s+)?toi)\s*(?:[:=]|la\b)\s*\S/i;
const truongThongTinCaNhan = /\b(?:ho\s+(?:va\s+)?ten|ten\s+khach|ngay\s+sinh|dia\s+chi\s+nha)\s*[:=]\s*\S/i;
const ngayLich = /(?<!\d)(?:(?:19|20)\d{2}-(?:0?[1-9]|1[0-2])-(?:0?[1-9]|[12]\d|3[01])|(?:0?[1-9]|[12]\d|3[01])([.\/-])(?:0?[1-9]|1[0-2])\1(?:19|20)\d{2})(?![.\/-]?\d)/g;

export function coDuLieuNhayCam(cauHoi: string): boolean {
  const vanBan = cauHoi.normalize("NFKC").replace(/\p{Cf}/gu, "").replace(/[\u2010-\u2015\u2212]/g, "-");
  if (email.test(vanBan) || maHotelDesk.test(vanBan) || soHoChieu.test(vanBan)) return true;

  const khongDau = vanBan.normalize("NFD").replace(/\p{M}/gu, "").replace(/đ/gi, "d");
  if (maCoNhan.test(khongDau) || thongTinCaNhanCoNhan.test(khongDau) || truongThongTinCaNhan.test(khongDau)) return true;

  const boNgay = vanBan.replace(ngayLich, "|");
  for (const ketQua of boNgay.matchAll(/\+?\d(?:[\s().-]*\d){8,}/g)) {
    const so = ketQua[0];
    const sauSo = boNgay.slice(ketQua.index + so.length);
    // Dạng giá có phân cách hàng nghìn và đơn vị tiền, ví dụ 100.000.000 đồng.
    if (/^[1-9]\d{0,2}(?:\.\d{3}){2,}$/.test(so) && /^\s*(?:đ(?:ồng)?|vnd)(?=$|[\s.,?!/])/iu.test(sauSo)) continue;
    return true;
  }
  return false;
}
