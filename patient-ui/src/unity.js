// Ponte React <-> Unity (WebView).
//
// React -> Unity:  window.Unity.call(JSON) com { action: "login" | "selectExercise" | "logout" | "markMessageRead", ... }
// Unity -> React:  window.onUnityMessage({ type: "login" | "error" | "logout" | "messages" | "refresh", ... })
//
// Modo demonstração: abrir no browser com ?demo no endereço (ex.: http://localhost:5173/?demo).
// Simula o Unity com dados de exemplo, para testar o design sem abrir o projeto Unity.

export const isDemo = typeof window !== "undefined" && new URLSearchParams(window.location.search).has("demo");

export function unityAvailable() {
  return Boolean(window.Unity && typeof window.Unity.call === "function");
}

export function sendToUnity(payload) {
  if (!unityAvailable()) return false;
  window.Unity.call(JSON.stringify(payload));
  return true;
}

if (isDemo && !unityAvailable()) {
  const minutesAgo = (m) => new Date(Date.now() - m * 60000).toISOString();
  const exercises = [
    { id: "FlexaoCotovelo", name: "Flexão do cotovelo", joint: "RightElbow", reps: 8, start_angle: 160, target_angle: 60,
      last_done_at: minutesAgo(60 * 26), last_reps_valid: 6, last_reps_total: 8 },
    { id: "AbducaoOmbro", name: "Abdução do ombro", joint: "RightShoulder", reps: 10, start_angle: 15, target_angle: 80,
      last_done_at: null, last_reps_valid: 0, last_reps_total: 0 },
  ];
  let messages = [
    { id: 2, kind: "elogio", exercise_name: "Flexão do cotovelo", created_at: minutesAgo(95),
      body: "Excelente sessão ontem! Fez as 8 repetições até ao fim e o cotovelo já dobra mais 12° do que na semana passada. Continue assim." },
    { id: 1, kind: "melhorar", exercise_name: "Abdução do ombro", created_at: minutesAgo(60 * 26),
      body: "Na abdução, tente descer o braço mais devagar, a contar até três. Assim o ombro trabalha nos dois sentidos." },
  ];
  const reply = (msg, delay = 450) => setTimeout(() => window.onUnityMessage?.(msg), delay);

  window.Unity = {
    call(json) {
      const req = JSON.parse(json);
      if (req.action === "login") {
        if (req.pin === "000000") return reply({ type: "login", success: false, message: "Código ou PIN errados." });
        return reply({ type: "login", success: true, patient: (req.code || "P001").toUpperCase(), exercises, messages });
      }
      if (req.action === "markMessageRead") {
        messages = messages.filter((m) => m.id !== req.messageId);
        return;
      }
      if (req.action === "logout") return reply({ type: "logout", success: true }, 100);
      if (req.action === "selectExercise") console.info("[demo] O Unity abria agora o exercício", req.exercise);
    },
  };
}
