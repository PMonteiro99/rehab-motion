import { createClient } from "@supabase/supabase-js";
import { demoClient } from "./demo.js";

const url = import.meta.env.VITE_SUPABASE_URL;
const key = import.meta.env.VITE_SUPABASE_PUBLISHABLE_KEY;

// VITE_DEMO=1 -> dados de exemplo em memória (ver demo.js), sem Supabase.
export const isDemo = import.meta.env.VITE_DEMO === "1";
export const configOk = isDemo || Boolean(url && key);
export const supabase = isDemo ? demoClient : configOk ? createClient(url, key) : null;
