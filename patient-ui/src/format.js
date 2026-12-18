// Textos comuns (pt-PT). Os nomes das articulações são os mesmos do dashboard (dashboard/src/format.js).
const JOINTS = {
  LeftElbow: "Cotovelo esquerdo", RightElbow: "Cotovelo direito",
  LeftShoulder: "Ombro esquerdo", RightShoulder: "Ombro direito",
  LeftKnee: "Joelho esquerdo", RightKnee: "Joelho direito",
  LeftHip: "Anca esquerda", RightHip: "Anca direita",
};
export const jointName = (j) => JOINTS[j] || j || "";

export const KIND_LABEL = {
  elogio: "Gostou da sessão",
  melhorar: "Um ponto a melhorar",
  lembrete: "Lembrete",
};

// "há 20 minutos", "ontem", "12 de dezembro"
export function whenText(iso) {
  if (!iso) return "";
  const d = new Date(iso);
  const min = Math.round((Date.now() - d.getTime()) / 60000);
  if (min < 1) return "agora mesmo";
  if (min < 60) return `há ${min} ${min === 1 ? "minuto" : "minutos"}`;
  const h = Math.round(min / 60);
  const today = new Date(); today.setHours(0, 0, 0, 0);
  if (d >= today) return `há ${h} ${h === 1 ? "hora" : "horas"}`;
  const yesterday = new Date(today); yesterday.setDate(today.getDate() - 1);
  if (d >= yesterday) return "ontem";
  return d.toLocaleDateString("pt-PT", { day: "numeric", month: "long" });
}

// "Bom dia" / "Boa tarde" / "Boa noite"
export function greeting(now = new Date()) {
  const h = now.getHours();
  return h < 6 ? "Boa noite" : h < 13 ? "Bom dia" : h < 20 ? "Boa tarde" : "Boa noite";
}

// "Sexta-feira, 18 de dezembro"
export function todayText(now = new Date()) {
  const s = now.toLocaleDateString("pt-PT", { weekday: "long", day: "numeric", month: "long" });
  return s.charAt(0).toUpperCase() + s.slice(1);
}

// "hoje", "ontem", "há 3 dias", "a 12 de dezembro"
export function daysAgoText(iso) {
  if (!iso) return "";
  const d = new Date(iso); const day = new Date(d); day.setHours(0, 0, 0, 0);
  const today = new Date(); today.setHours(0, 0, 0, 0);
  const n = Math.round((today - day) / 86400000);
  if (n <= 0) return "hoje";
  if (n === 1) return "ontem";
  if (n < 7) return `há ${n} dias`;
  return "a " + d.toLocaleDateString("pt-PT", { day: "numeric", month: "long" });
}
