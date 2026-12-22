type Options = { projectUrl: string; serviceKey: string; fetchImpl?: typeof fetch };

class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

export function createHandler(options: Options) {
  const requestFetch = options.fetchImpl ?? fetch;
  const origin = options.projectUrl.replace(/\/$/, "");

  async function api(path: string, method = "GET", body?: unknown, token = options.serviceKey) {
    const response = await requestFetch(origin + path, {
      method,
      headers: {
        apikey: options.serviceKey,
        Authorization: `Bearer ${token}`,
        "Content-Type": "application/json",
        Prefer: "return=representation",
      },
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: AbortSignal.timeout(15000),
    });
    const text = await response.text();
    let data;
    try { data = text ? JSON.parse(text) : null; } catch { data = null; }
    return { ok: response.ok, status: response.status, data };
  }

  const json = (status: number, data: unknown) =>
    new Response(JSON.stringify(data), {
      status,
      headers: { "Content-Type": "application/json", "Cache-Control": "no-store" },
    });

  return async (request: Request): Promise<Response> => {
    try {
      if (request.method !== "POST") return json(405, { message: "Chỉ hỗ trợ POST." });
      if (!options.projectUrl || !options.serviceKey) {
        throw new ApiError(503, "Chức năng xóa tài khoản chưa được cấu hình trên Supabase.");
      }

      const authorization = request.headers.get("Authorization") ?? "";
      if (!/^Bearer [^\s]+$/i.test(authorization)) {
        throw new ApiError(401, "Vui lòng đăng nhập lại.");
      }

      // Xác minh phiên người gọi từ Supabase Auth.
      const userRes = await api("/auth/v1/user", "GET", undefined, authorization.slice(7));
      if (!userRes.ok || !userRes.data?.id) {
        throw new ApiError(401, "Phiên xác minh không hợp lệ hoặc đã hết hạn.");
      }
      const userId = String(userRes.data.id);

      // Kiểm tra điều kiện nghiệp vụ (đơn/lưu trú hiệu lực, admin cuối cùng) và lưu vết lịch sử.
      const prepRes = await api("/rest/v1/rpc/kiem_tra_va_chuan_bi_xoa_tai_khoan", "POST", {
        p_user_id: userId,
      });

      if (!prepRes.ok) {
        const msg = prepRes.data?.message || prepRes.data?.msg || "Không thể xóa tài khoản lúc này.";
        if (prepRes.status === 404 || String(prepRes.data?.code) === "PGRST202") {
          throw new ApiError(503, "Chưa triển khai migration 019_xoa_tai_khoan trên Supabase.");
        }
        throw new ApiError(prepRes.status >= 400 && prepRes.status < 500 ? prepRes.status : 409, msg);
      }

      // Xóa user trong Supabase Auth (tự động cascade xóa profiles và thu hồi toàn bộ phiên).
      const deleteRes = await api(`/auth/v1/admin/users/${encodeURIComponent(userId)}`, "DELETE");
      if (!deleteRes.ok) {
        throw new ApiError(502, "Không thể xóa tài khoản trên hệ thống xác thực. Vui lòng thử lại.");
      }

      return json(200, {
        deleted: true,
        message: "Đã xóa tài khoản thành công.",
      });
    } catch (error) {
      if (error instanceof ApiError) return json(error.status, { message: error.message });
      return json(503, { message: "Không thể kết nối dịch vụ xóa tài khoản." });
    }
  };
}
