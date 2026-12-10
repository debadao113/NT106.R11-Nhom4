import { createHandler } from "./handler.ts";

Deno.serve(createHandler({
  projectUrl: Deno.env.get("SUPABASE_URL") ?? "",
  publishableKey: Deno.env.get("SUPABASE_ANON_KEY") ?? "",
  geminiKey: Deno.env.get("GEMINI_API_KEY")?.trim() ?? "",
}));
