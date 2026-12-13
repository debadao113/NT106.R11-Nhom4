import { createHandler } from "../create-admin/handler.ts";

// Endpoint mới để client không gửi Quyen đến bản create-admin cũ chưa cập nhật.
Deno.serve(createHandler({
  projectUrl: Deno.env.get("SUPABASE_URL") ?? "",
  serviceKey: Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") ?? "",
  allowCustomer: true,
}));
