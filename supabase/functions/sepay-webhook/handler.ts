type Options = {
  projectUrl: string;
  serviceKey: string;
  testKey: string;
  liveKey: string;
  testBankBin: string;
  testGateway: string;
  liveBankBin: string;
  liveGateway: string;
  fetchImpl?: typeof fetch;
};

class WebhookError extends Error {
  status: number;
  constructor(status: number) { super("Webhook bị từ chối."); this.status = status; }
}

const gioiHanBody = 16 * 1024;
const mauKhoa = /^[A-Za-z0-9_-]{32,128}$/;
const mauMaThanhToan = /^(?:HD|DP)[A-F0-9]{16}$/;
const traJson = (status: number, success: boolean) => new Response(JSON.stringify({ success }), {
  status,
  headers: { "Content-Type": "application/json", "Cache-Control": "no-store" },
});

async function bamKhoa(khoa: string): Promise<Uint8Array> {
  return new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(khoa)));
}

function cungGiaTri(a: Uint8Array, b: Uint8Array): boolean {
  let khac = 0;
  for (let i = 0; i < a.length; i++) khac |= a[i] ^ b[i];
  return khac === 0;
}

async function docJsonCoGioiHan(request: Request): Promise<Record<string, unknown>> {
  const doDai = request.headers.get("Content-Length");
  if (doDai !== null && (!/^\d+$/.test(doDai) || Number(doDai) > gioiHanBody))
    throw new WebhookError(413);
  if (!request.body) throw new WebhookError(400);
  const reader = request.body.getReader();
  const cacPhan: Uint8Array[] = [];
  let tong = 0;
  let henGio: ReturnType<typeof setTimeout>;
  const hetGio = new Promise<never>((_, reject) => {
    henGio = setTimeout(() => {
      reject(new WebhookError(408));
      void reader.cancel().catch(() => {});
    }, 8000);
  });
  try {
    while (true) {
      const phan = await Promise.race([reader.read(), hetGio]);
      if (phan.done) break;
      tong += phan.value.byteLength;
      if (tong > gioiHanBody) {
        void reader.cancel().catch(() => {});
        throw new WebhookError(413);
      }
      cacPhan.push(phan.value);
    }
  } finally { clearTimeout(henGio!); reader.releaseLock(); }
  const duLieu = new Uint8Array(tong);
  let viTri = 0;
  for (const phan of cacPhan) { duLieu.set(phan, viTri); viTri += phan.length; }
  let body: unknown;
  try { body = JSON.parse(new TextDecoder("utf-8", { fatal: true }).decode(duLieu)); }
  catch { throw new WebhookError(400); }
  if (body === null || typeof body !== "object" || Array.isArray(body)) throw new WebhookError(400);
  return body as Record<string, unknown>;
}

function chuoi(value: unknown, toiDa: number, choRong = false): string {
  if (typeof value !== "string" || value.length > toiDa || (!choRong && value.trim().length === 0))
    throw new WebhookError(400);
  return value;
}

function gioVietNamSangUtc(value: unknown): string {
  const gio = chuoi(value, 19);
  if (!/^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$/.test(gio)) throw new WebhookError(400);
  const thoiGian = new Date(gio.replace(" ", "T") + "+07:00");
  // Date có thể tự đổi 30/02 sang tháng sau: đối chiếu lại lịch trước khi nhận.
  if (!Number.isFinite(thoiGian.getTime())
    || new Date(thoiGian.getTime() + 7 * 3600000).toISOString().slice(0, 19).replace("T", " ") !== gio)
    throw new WebhookError(400);
  return thoiGian.toISOString();
}

function layMaThanhToan(body: Record<string, unknown>): string | null {
  const noiDung = chuoi(body.content, 4000, true).toUpperCase();
  const cacMa = new Set([...noiDung.matchAll(/(?<![A-Z0-9])(?:HD|DP)[A-F0-9]{16}(?![A-Z0-9])/g)].map(m => m[0]));
  if (cacMa.size > 1) throw new WebhookError(400);
  const ma = cacMa.size === 1 ? [...cacMa][0] : null;
  const code = body.code == null ? "" : chuoi(body.code, 100, true).trim().toUpperCase();
  if (ma && mauMaThanhToan.test(code) && ma !== code) throw new WebhookError(400);
  // Không dùng riêng `code`: mã cần có trong nội dung chuyển khoản gốc từ ngân hàng.
  return ma;
}

// Chỉ index.ts đọc Deno.env; handler thuần Web API để kiểm thử không cần tài khoản thật.
export function createHandler(options: Options) {
  const requestFetch = options.fetchImpl ?? fetch;
  const origin = options.projectUrl.replace(/\/$/, "");
  return async (request: Request): Promise<Response> => {
    try {
      if (request.method !== "POST") return traJson(405, false);
      if (!origin || !options.serviceKey || (!options.testKey && !options.liveKey)
        || (options.testKey && !mauKhoa.test(options.testKey))
        || (options.liveKey && !mauKhoa.test(options.liveKey))) return traJson(503, false);

      const authorization = request.headers.get("Authorization") ?? "";
      const match = /^Apikey ([A-Za-z0-9_-]{32,128})$/i.exec(authorization);
      // Luôn so sánh digest dài cố định cho cả hai chế độ, không dùng so sánh chuỗi khóa.
      const [nhan, thu, that] = await Promise.all([
        bamKhoa(match?.[1] ?? ""), bamKhoa(options.testKey), bamKhoa(options.liveKey),
      ]);
      if (options.testKey && options.liveKey && cungGiaTri(thu, that)) return traJson(503, false);
      const dungKhoaThu = !!options.testKey && cungGiaTri(nhan, thu);
      const dungKhoaThat = !!options.liveKey && cungGiaTri(nhan, that);
      if (!match || (!dungKhoaThu && !dungKhoaThat)) return traJson(401, false);
      // Cấu hình ngân hàng cũng tách riêng; chỉnh Test mode không thay đổi filter tiền thật.
      const binNhan = dungKhoaThu ? options.testBankBin : options.liveBankBin;
      const gatewayNhan = dungKhoaThu ? options.testGateway : options.liveGateway;
      if (!/^[0-9]{6}$/.test(binNhan) || !gatewayNhan.trim() || gatewayNhan.length > 100)
        return traJson(503, false);
      if (request.headers.get("Content-Type")?.split(";")[0].trim().toLowerCase() !== "application/json")
        return traJson(415, false);

      const body = await docJsonCoGioiHan(request);
      if (typeof body.id !== "number" || !Number.isSafeInteger(body.id) || body.id <= 0
        || typeof body.transferAmount !== "number" || !Number.isSafeInteger(body.transferAmount)
        || body.transferAmount < 1 || body.transferAmount > 9999999999999
        || (body.transferType !== "in" && body.transferType !== "out")) throw new WebhookError(400);
      const taiKhoan = chuoi(body.accountNumber, 19);
      if (!/^[0-9]{6,19}$/.test(taiKhoan)) throw new WebhookError(400);
      const nganHang = chuoi(body.gateway, 100).trim();
      const thoiGian = gioVietNamSangUtc(body.transactionDate);
      const maThanhToan = layMaThanhToan(body);
      const thamChieu = body.referenceCode == null ? "" : chuoi(body.referenceCode, 100, true).trim();
      // Báo Failed trên SePay để phát hiện sai cấu hình và có thể gửi lại sau khi sửa.
      // Không ánh xạ một ngân hàng khác sang BIN của tài khoản đã cấu hình.
      if (nganHang.toLowerCase() !== gatewayNhan.trim().toLowerCase()) return traJson(422, false);

      const response = await requestFetch(origin + "/rest/v1/rpc/xu_ly_webhook_sepay", {
        method: "POST",
        headers: {
          apikey: options.serviceKey, Authorization: `Bearer ${options.serviceKey}`,
          "Content-Type": "application/json",
        },
        body: JSON.stringify({
          p_che_do: dungKhoaThu ? "thu_nghiem" : "thuc_te",
          p_giao_dich: {
            MaGiaoDich: String(body.id), MaThamChieu: thamChieu,
            MaNganHang: binNhan, SoTaiKhoan: taiKhoan,
            ChieuGiaoDich: body.transferType, SoTien: body.transferAmount,
            ThoiGianGiaoDich: thoiGian, MaThanhToan: maThanhToan,
          },
        }),
        signal: AbortSignal.timeout(15000),
      });
      if (!response.ok) return traJson(503, false);
      const result = await response.json();
      if (!result || typeof result !== "object" || Array.isArray(result)
        || typeof result.KetQua !== "string" || !result.KetQua.trim())
        return traJson(503, false);
      // ACK sau khi RPC đã commit cả ghi nhận giao dịch và trạng thái thanh toán.
      // Trùng/sai số tiền/hết hạn là kết quả nghiệp vụ đã ghi nhận, không phải lỗi nhận webhook.
      return traJson(201, true);
    } catch (error) {
      // Không trả/log exception từ HTTP, SQL hoặc request vì có thể chứa bí mật/PII.
      return traJson(error instanceof WebhookError ? error.status : 503, false);
    }
  };
}
