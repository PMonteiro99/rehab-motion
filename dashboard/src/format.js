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
