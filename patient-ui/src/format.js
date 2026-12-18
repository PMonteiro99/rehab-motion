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
