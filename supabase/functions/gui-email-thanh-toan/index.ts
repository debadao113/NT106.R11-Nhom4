import nodemailer from "npm:nodemailer@10.6.4";
import { chacChanSmtpChuaNhan, createHandler, LoiGuiEmail } from "./handler.ts";
import { emailHopLe } from "./mau-email.ts";
import type { ThuXacNhan } from "./mau-email.ts";

const emailGui = (Deno.env.get("EMAIL_SMTP_USERNAME") ?? "").trim().toLowerCase();
const matKhau = (Deno.env.get("EMAIL_SMTP_PASSWORD") ?? "").replace(/\s/g, "");
const tenGui = (Deno.env.get("EMAIL_FROM_NAME") ?? "HotelDesk").trim();
const daCauHinhSmtp = emailHopLe(emailGui) && /^[A-Za-z0-9]{16}$/.test(matKhau)
  && tenGui.length > 0 && tenGui.length <= 100 && !/[\x00-\x1f\x7f]/.test(tenGui);

async function guiThu(thu: ThuXacNhan): Promise<string> {
  // Cổng 465 dùng TLS ngay từ đầu; Supabase không cho kết nối ra cổng 25/587.
  const ketNoi = nodemailer.createTransport({
    host: "smtp.gmail.com", port: 465, secure: true,
    auth: { user: emailGui, pass: matKhau },
    connectionTimeout: 10000, greetingTimeout: 10000, socketTimeout: 15000,
    logger: false, debug: false, disableFileAccess: true, disableUrlAccess: true, maxRecipients: 1,
  });
  try {
    const ketQua = await ketNoi.sendMail({
      from: { name: tenGui, address: emailGui },
      to: thu.to, subject: thu.subject, text: thu.text, html: thu.html, messageId: thu.messageId,
      envelope: { from: emailGui, to: [thu.to] }, signal: AbortSignal.timeout(25000),
    });
    const daNhan = (ketQua.accepted ?? []).some(diaChi =>
      typeof diaChi === "string" && diaChi.toLowerCase() === thu.to.toLowerCase());
    if (!daNhan) throw new LoiGuiEmail((ketQua.rejected ?? []).length > 0);
    return thu.messageId;
  } catch (error) {
    if (error instanceof LoiGuiEmail) throw error;
    throw new LoiGuiEmail(chacChanSmtpChuaNhan(error));
  } finally { ketNoi.close(); }
}

Deno.serve(createHandler({
  projectUrl: Deno.env.get("SUPABASE_URL") ?? "",
  serviceKey: Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") ?? "",
  workerKey: Deno.env.get("EMAIL_WORKER_KEY") ?? "",
  emailGui, daCauHinhSmtp, guiThu,
}));
