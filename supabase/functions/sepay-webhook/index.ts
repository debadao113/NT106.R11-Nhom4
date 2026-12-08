import { createHandler } from "./handler.ts";

// Hai khóa riêng: webhook Test mode không thể xác nhận đã nhận tiền thật.
Deno.serve(createHandler({
  projectUrl: Deno.env.get("SUPABASE_URL") ?? "",
  serviceKey: Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") ?? "",
  testKey: Deno.env.get("SEPAY_WEBHOOK_KEY_THU_NGHIEM") ?? "",
  liveKey: Deno.env.get("SEPAY_WEBHOOK_KEY_THUC_TE") ?? "",
  testBankBin: Deno.env.get("SEPAY_BANK_BIN_THU_NGHIEM") ?? "",
  testGateway: Deno.env.get("SEPAY_GATEWAY_THU_NGHIEM") ?? "",
  liveBankBin: Deno.env.get("SEPAY_BANK_BIN_THUC_TE") ?? "",
  liveGateway: Deno.env.get("SEPAY_GATEWAY_THUC_TE") ?? "",
}));
