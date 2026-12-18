// Formatação comum (pt-PT)
const JOINTS = {
  LeftElbow: "Cotovelo esquerdo", RightElbow: "Cotovelo direito",
  LeftShoulder: "Ombro esquerdo", RightShoulder: "Ombro direito",
  LeftKnee: "Joelho esquerdo", RightKnee: "Joelho direito",
  LeftHip: "Anca esquerda", RightHip: "Anca direita",
};
export const jointName = (j) => JOINTS[j] || j || "—";

export const sessionDate = (s) => s.started_at || s.analyzed_at;

export const fmtDate = (iso, withTime = true) => {
  if (!iso) return "—";
  const d = new Date(iso);
  return d.toLocaleString("pt-PT", withTime
    ? { day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit" }
    : { day: "2-digit", month: "2-digit", year: "numeric" });
};

export const num = (v, dec = 0, unit = "") =>
  v === null || v === undefined || Number.isNaN(v) ? "—" : `${Number(v).toFixed(dec).replace(".", ",")}${unit}`;

// "hoje", "ontem", "há 3 dias", "12/12/2026"
export const relDay = (iso) => {
  if (!iso) return "—";
  const d = new Date(iso); const day = new Date(d); day.setHours(0, 0, 0, 0);
  const today = new Date(); today.setHours(0, 0, 0, 0);
  const n = Math.round((today - day) / 86400000);
  if (n <= 0) return "hoje";
  if (n === 1) return "ontem";
  if (n < 7) return `há ${n} dias`;
  return fmtDate(iso, false);
};
