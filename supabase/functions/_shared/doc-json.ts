export class LoiHttp extends Error {
  readonly status: number;

  constructor(status: number) {
    super("Yêu cầu không hợp lệ hoặc chưa xử lý được.");
    this.status = status;
  }
}

// Giới hạn cả số byte thực tế lẫn thời gian đọc, kể cả khi không có Content-Length.
export async function docJson(request: Request, toiDa: number, thoiGianCho: number): Promise<Record<string, unknown>> {
  if (request.headers.get("Content-Type")?.split(";")[0].trim().toLowerCase() !== "application/json")
    throw new LoiHttp(415);
  const doDai = request.headers.get("Content-Length");
  if (doDai !== null && (!/^\d+$/.test(doDai) || Number(doDai) > toiDa)) throw new LoiHttp(413);
  if (!request.body) throw new LoiHttp(400);

  const reader = request.body.getReader();
  const duLieu = new Uint8Array(toiDa);
  let tong = 0;
  let henGio: ReturnType<typeof setTimeout> | undefined;
  const hetGio = new Promise<never>((_, reject) => {
    henGio = setTimeout(() => {
      reject(new LoiHttp(408));
      void reader.cancel().catch(() => {});
    }, thoiGianCho);
  });
  try {
    while (true) {
      const phan = await Promise.race([reader.read(), hetGio]);
      if (phan.done) break;
      if (tong + phan.value.byteLength > toiDa) {
        void reader.cancel().catch(() => {});
        throw new LoiHttp(413);
      }
      duLieu.set(phan.value, tong);
      tong += phan.value.byteLength;
    }
  } finally {
    clearTimeout(henGio);
    reader.releaseLock();
  }

  let body: unknown;
  try { body = JSON.parse(new TextDecoder("utf-8", { fatal: true }).decode(duLieu.subarray(0, tong))); }
  catch { throw new LoiHttp(400); }
  if (body === null || typeof body !== "object" || Array.isArray(body)) throw new LoiHttp(400);
  return body as Record<string, unknown>;
}
