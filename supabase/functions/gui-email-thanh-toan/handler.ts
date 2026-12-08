import { congViecHopLe, emailHopLe, mauUuid, taoThuXacNhan } from "./mau-email.ts";
import type { ThuXacNhan } from "./mau-email.ts";

export type Options = {
  projectUrl: string;
  serviceKey: string;
  workerKey: string;
  emailGui: string;
  daCauHinhSmtp: boolean;
  guiThu: (thu: ThuXacNhan) => Promise<string>;
  fetchImpl?: typeof fetch;
};

export class LoiGuiEmail extends Error {
  chacChanChuaGui: boolean;
  constructor(chacChanChuaGui: boolean) {
    super("Chưa hoàn tất gửi email.");
    this.chacChanChuaGui = chacChanChuaGui;
  }
}

class LoiXuLy extends Error {
  status: number;
  constructor(status: number) { super("Chưa xử lý được email."); this.status = status; }
}

const traJson = (status: number, duLieu: Record<string, unknown>) => new Response(JSON.stringify(duLieu), {
  status, headers: { "Content-Type": "application/json", "Cache-Control": "no-store" },
});

async function dungKhoaWorker(khoaNhan: string, khoaDaLuu: string): Promise<boolean> {
  const bam = (khoa: string) => crypto.subtle.digest("SHA-256", new TextEncoder().encode(khoa));
  const [a, b] = await Promise.all([bam(khoaNhan), bam(khoaDaLuu)]);
  const nhan = new Uint8Array(a), luu = new Uint8Array(b);
  let khac = 0;
  for (let i = 0; i < nhan.length; i++) khac |= nhan[i] ^ luu[i];
  return khac === 0 && /^[a-f0-9]{64}$/i.test(khoaNhan) && /^[a-f0-9]{64}$/i.test(khoaDaLuu);
}

async function docBody(request: Request): Promise<{ YeuCauId?: string }> {
  if (request.headers.get("Content-Type")?.split(";")[0].trim().toLowerCase() !== "application/json") throw new LoiXuLy(415);
  const doDai = request.headers.get("Content-Length");
  if (doDai !== null && (!/^\d+$/.test(doDai) || Number(doDai) > 4096)) throw new LoiXuLy(413);
  if (!request.body) throw new LoiXuLy(400);
  const reader = request.body.getReader();
  const cacPhan: Uint8Array[] = [];
  let tong = 0;
  let henGio: ReturnType<typeof setTimeout>;
  const hetGio = new Promise<never>((_, reject) => {
    henGio = setTimeout(() => { reject(new LoiXuLy(408)); void reader.cancel().catch(() => {}); }, 5000);
  });
  try {
    while (true) {
      const phan = await Promise.race([reader.read(), hetGio]);
      if (phan.done) break;
      tong += phan.value.byteLength;
      if (tong > 4096) { void reader.cancel().catch(() => {}); throw new LoiXuLy(413); }
      cacPhan.push(phan.value);
    }
  } finally { clearTimeout(henGio!); reader.releaseLock(); }
  const duLieu = new Uint8Array(tong);
  let viTri = 0;
  for (const phan of cacPhan) { duLieu.set(phan, viTri); viTri += phan.length; }
  let body: unknown;
  try { body = JSON.parse(new TextDecoder("utf-8", { fatal: true }).decode(duLieu)); }
  catch { throw new LoiXuLy(400); }
  if (body === null || typeof body !== "object" || Array.isArray(body)
    || Object.keys(body).some(ten => ten !== "YeuCauId")) throw new LoiXuLy(400);
  const yeuCauId = (body as { YeuCauId?: unknown }).YeuCauId;
  if (yeuCauId !== undefined && (typeof yeuCauId !== "string" || !mauUuid.test(yeuCauId))) throw new LoiXuLy(400);
  return yeuCauId === undefined ? {} : { YeuCauId: yeuCauId.toLowerCase() };
}

// Không nhận email, số tiền hoặc nội dung thư từ client; chỉ dùng bản chụp đã chốt trong database.
export function createHandler(options: Options) {
  const requestFetch = options.fetchImpl ?? fetch;
  const origin = options.projectUrl.replace(/\/$/, "");
  async function goiRpc(ham: string, body: unknown, token = options.serviceKey): Promise<Response> {
    return await requestFetch(origin + "/rest/v1/rpc/" + ham, {
      method: "POST", headers: { apikey: options.serviceKey, Authorization: "Bearer " + token, "Content-Type": "application/json" },
      body: JSON.stringify(body), signal: AbortSignal.timeout(8000),
    });
  }

  return async (request: Request): Promise<Response> => {
    try {
      if (request.method !== "POST") throw new LoiXuLy(405);
      if (!origin || !options.serviceKey) throw new LoiXuLy(503);
      const authorization = request.headers.get("Authorization") ?? "";
      const khoa = /^Apikey ([a-f0-9]{64})$/i.exec(authorization);
      const token = /^Bearer ([A-Za-z0-9_.-]{20,8192})$/i.exec(authorization);
      const laWorker = !!khoa && await dungKhoaWorker(khoa[1], options.workerKey);
      if (!laWorker && !token) throw new LoiXuLy(401);
      const body = await docBody(request);
      if (!laWorker) {
        if (!body.YeuCauId) throw new LoiXuLy(400);
        // PostgREST xác minh JWT và RPC kiểm tra nhân viên đang hoạt động.
        const quyen = await goiRpc("doc_email_thanh_toan", { p_yeu_cau_id: body.YeuCauId }, token![1]);
        if (quyen.status === 401 || quyen.status === 403) throw new LoiXuLy(quyen.status);
        if (quyen.status === 400 || quyen.status === 404) throw new LoiXuLy(404);
        if (!quyen.ok) throw new LoiXuLy(503);
        const ketQuaQuyen = await quyen.json();
        if (!ketQuaQuyen) throw new LoiXuLy(404);
        if (typeof ketQuaQuyen !== "object" || Array.isArray(ketQuaQuyen)
          || ketQuaQuyen.YeuCauId !== body.YeuCauId) throw new LoiXuLy(503);
      }
      // Thiếu cấu hình không được lấy việc ra khỏi hàng đợi.
      if (!options.daCauHinhSmtp || !emailHopLe(options.emailGui)) throw new LoiXuLy(503);

      const hanXuLy = Date.now() + 70000;
      let daXuLy = 0;
      // Hai thư mỗi lượt để cả SMTP và ghi kết quả nằm trong hạn gọi Cron 90 giây.
      const toiDa = body.YeuCauId ? 1 : 2;
      for (let i = 0; i < toiDa && Date.now() < hanXuLy; i++) {
        const nhan = await goiRpc("nhan_email_can_gui", { p_yeu_cau_id: body.YeuCauId ?? null });
        if (!nhan.ok) throw new LoiXuLy(503);
        const viec: unknown = await nhan.json();
        if (viec === null) break;
        // Không xác nhận kết quả cho công việc hỏng hoặc lẫn ID của người gọi.
        if (!congViecHopLe(viec) || (body.YeuCauId && viec.YeuCauId !== body.YeuCauId)) throw new LoiXuLy(503);
        let ketQua = "can_kiem_tra";
        let maThu = "";
        try {
          const thu = taoThuXacNhan(viec, options.emailGui);
          maThu = await options.guiThu(thu);
          if (typeof maThu !== "string" || !maThu || maThu.length > 255 || /[\x00-\x1f\x7f]/.test(maThu))
            throw new LoiGuiEmail(false);
          ketQua = "da_gui";
        } catch (error) {
          ketQua = error instanceof LoiGuiEmail && error.chacChanChuaGui ? "loi" : "can_kiem_tra";
        }
        const ghi = await goiRpc("ghi_ket_qua_email_thanh_toan", {
          p_id: viec.Id, p_ma_lan_gui: viec.MaLanGui, p_ket_qua: ketQua, p_ma_thu: ketQua === "da_gui" ? maThu : "",
        });
        // SMTP có thể đã nhận thư: không gửi lại nếu bước ghi kết quả SQL bị lỗi.
        if (!ghi.ok || await ghi.json() !== true) throw new LoiXuLy(503);
        daXuLy++;
      }
      return traJson(200, { DaXuLy: daXuLy });
    } catch (error) {
      // Không trả hoặc log exception của SMTP/SQL vì có thể chứa địa chỉ email hay bí mật.
      return traJson(error instanceof LoiXuLy ? error.status : 503, { ThanhCong: false });
    }
  };
}

// Chỉ thử lại tự động khi chắc chắn máy chủ chưa chấp nhận thư.
export function chacChanSmtpChuaNhan(error: unknown): boolean {
  if (!error || typeof error !== "object") return false;
  const loi = error as { code?: unknown; originalCode?: unknown; command?: unknown; responseCode?: unknown; timeoutType?: unknown };
  const ma = typeof loi.code === "string" ? loi.code.toUpperCase() : "";
  const lenh = typeof loi.command === "string" ? loi.command.toUpperCase() : "";
  const maGoc = typeof loi.originalCode === "string" ? loi.originalCode.toUpperCase() : "";
  const loaiHetGio = typeof loi.timeoutType === "string" ? loi.timeoutType.toUpperCase() : "";
  if (ma === "EABORT") return false;
  if (["EAUTH", "EDNS", "ECONNREFUSED", "ENOTFOUND", "EAI_AGAIN", "ECONFIG", "EREQUIRETLS"].includes(ma)) return true;
  if (["ECONNREFUSED", "ENOTFOUND", "EAI_AGAIN"].includes(maGoc)) return true;
  if (["CONNECT_TIMEOUT", "GREETING_TIMEOUT"].includes(loaiHetGio)) return true;
  const truocHoacTrongData = /^(EHLO|HELO|AUTH(?: .+)?|STARTTLS|MAIL FROM|RCPT TO|DATA)$/.test(lenh);
  if (typeof loi.responseCode === "number" && Number.isInteger(loi.responseCode)
    && loi.responseCode >= 400 && loi.responseCode <= 599 && truocHoacTrongData) return true;
  if (ma === "EENVELOPE" && /^(API|MAIL FROM|RCPT TO)$/.test(lenh)) return true;
  // Nodemailer cũng gắn command=CONN cho lỗi socket sau DATA. CONN không chứng
  // minh thư chưa được nhận; chỉ loại hết giờ kết nối/greeting mới đủ căn cứ.
  return ["ESOCKET", "ETIMEDOUT"].includes(ma) && /^(EHLO|HELO|AUTH(?: .+)?|STARTTLS)$/.test(lenh);
}
