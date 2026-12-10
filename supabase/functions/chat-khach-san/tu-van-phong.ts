export const chuDePhong = ["gia_phong", "phong_trong", "phong_trong_hien_tai", "suc_chua", "uu_dai"] as const;

export function ngayTaiKhachSan(): string {
  return new Date().toLocaleDateString("sv-SE", { timeZone: "Asia/Ho_Chi_Minh" });
}

function ngayHopLe(ngay: string): boolean {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(ngay)) return false;
  const date = new Date(`${ngay}T00:00:00Z`);
  return Number.isFinite(date.getTime()) && date.toISOString().slice(0, 10) === ngay;
}

function dinhDangNgay(ngay: string): string {
  return ngay.split("-").reverse().join("/");
}

function ngayKeTiep(ngay: string): string {
  const date = new Date(`${ngay}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + 1);
  return date.toISOString().slice(0, 10);
}

const tien = new Intl.NumberFormat("vi-VN");

function khoangGia(thap: number, cao: number): string {
  return thap === cao ? `${tien.format(thap)} đ/đêm` : `${tien.format(thap)}–${tien.format(cao)} đ/đêm`;
}

function tomTatGia(data: unknown): string | null {
  if (!Array.isArray(data)) throw new Error("Invalid room catalog");
  const theoLoai = new Map<string, { thap: number; cao: number }>();
  for (const phong of data) {
    if (!phong || typeof phong.Type !== "string" || !Number.isSafeInteger(phong.Price) || phong.Price <= 0) continue;
    const loai = phong.Type.trim() || "Phòng tiêu chuẩn";
    const gia = theoLoai.get(loai);
    theoLoai.set(loai, gia ? { thap: Math.min(gia.thap, phong.Price), cao: Math.max(gia.cao, phong.Price) }
      : { thap: phong.Price, cao: phong.Price });
  }
  if (!theoLoai.size) return null;
  const cacLoai = [...theoLoai.entries()].sort((a, b) => a[1].thap - b[1].thap || a[0].localeCompare(b[0], "vi"));
  const danhSach = cacLoai.slice(0, 5).map(([loai, gia]) => `• ${loai} — ${khoangGia(gia.thap, gia.cao)}`).join("\n");
  return cacLoai.length <= 5 ? danhSach : `${danhSach}\nDanh mục còn ${cacLoai.length - 5} loại phòng khác.`;
}

type GoiRpc = (ten: string, data: object) => Promise<Response>;

async function soPhongSanSang(goiRpc: GoiRpc): Promise<number> {
  const response = await goiRpc("hotel_get_rooms", {});
  if (!response.ok) throw new Error("Room status unavailable");
  const data = await response.json();
  if (!Array.isArray(data)) throw new Error("Invalid room status");
  return data.filter(phong => phong?.IsOccupied === false && phong?.NeedsCleaning === false).length;
}

export async function traLoiVePhong(ma: readonly string[], ngayNhan: string, ngayTra: string,
  homNay: string, goiRpc: GoiRpc): Promise<string[]> {
  const dap: string[] = [];
  const hienTai = ma.includes("phong_trong_hien_tai") && !ma.includes("phong_trong");
  if (hienTai) {
    ngayNhan = homNay;
    ngayTra = ngayKeTiep(homNay);
  }
  if (hienTai || ma.includes("phong_trong")) {
    if (!ngayHopLe(ngayNhan) || !ngayHopLe(ngayTra) || ngayNhan < homNay || ngayTra <= ngayNhan) {
      dap.push("Quý khách vui lòng gửi ngày đến và ngày đi theo dạng ngày/tháng/năm. Ngày đến cần từ hôm nay và ngày đi cần sau ngày đến.");
    } else {
      try {
        const response = await goiRpc("khach_hang_tim_phong_trong", { p_ngay_nhan: ngayNhan, p_ngay_tra: ngayTra });
        if (response.status === 403) {
          dap.push(hienTai
            ? `Hiện có ${await soPhongSanSang(goiRpc)} phòng sẵn sàng theo trạng thái lễ tân. Số này chưa đối chiếu đơn giữ chỗ.`
            : "Quý khách có thể tra phòng trống theo ngày trong mục Tìm và đặt phòng bằng tài khoản khách.");
        } else {
          if (!response.ok) throw new Error("Room search unavailable");
          const phongTrong = await response.json();
          const gia = tomTatGia(phongTrong);
          const khoangNgay = `Từ ${dinhDangNgay(ngayNhan)} đến ${dinhDangNgay(ngayTra)}`;
          dap.push(gia ? `${khoangNgay} còn ${phongTrong.length} phòng có thể đặt.\n${gia}`
            : `${khoangNgay} đã hết phòng có thể đặt. Quý khách có thể kiểm tra một khoảng ngày khác.`);
          // Kết quả theo ngày đã có giá hoặc đã xác nhận không có phòng.
          ma = ma.filter(chuDe => chuDe !== "gia_phong");
        }
      } catch {
        dap.push("HotelDesk chưa tra được phòng trống lúc này. Quý khách vui lòng thử lại trong mục Tìm và đặt phòng.");
      }
    }
  }
  if (ma.includes("gia_phong")) {
    try {
      const response = await goiRpc("khach_hang_xem_danh_muc_phong", {});
      if (!response.ok) throw new Error("Room catalog unavailable");
      const gia = tomTatGia(await response.json());
      const hoiNgay = dap.length ? "" : "\n\nQuý khách có thể gửi ngày đến và ngày đi để kiểm tra phòng còn đặt được.";
      dap.push(gia ? `Giá phòng niêm yết mỗi đêm\n${gia}${hoiNgay}`
        : "Danh mục chưa có giá phòng. Quý khách vui lòng liên hệ lễ tân để hỏi giá.");
    } catch {
      dap.push("HotelDesk chưa lấy được giá phòng lúc này. Quý khách có thể xem giá trong mục Tìm và đặt phòng hoặc hỏi lễ tân.");
    }
  }
  if (ma.includes("suc_chua"))
    dap.push("HotelDesk chưa có thông tin số khách tối đa mỗi phòng. Quý khách vui lòng liên hệ lễ tân để xác nhận phòng phù hợp với số người.");
  if (ma.includes("uu_dai"))
    dap.push("HotelDesk chưa có thông tin khuyến mãi. Quý khách có thể hỏi lễ tân về ưu đãi cho ngày lưu trú.");
  return dap;
}
