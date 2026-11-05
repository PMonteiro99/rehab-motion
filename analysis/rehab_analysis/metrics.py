"""Deteção de repetições e métricas.

Os limiares vêm do jogo (ExerciseDefinition / RepetitionCounter):
  rest_threshold   ângulo de repouso   (ex.: cotovelo 150°)
  target_threshold ângulo-alvo         (ex.: cotovelo 60°)
O alvo pode ser MENOR que o repouso (cotovelo) ou MAIOR (ombro). Internamente
trabalha-se com um "sinal de esforço" que sobe sempre em direção ao alvo.
"""
import numpy as np
from scipy.signal import find_peaks


def detect_repetitions(t, angle, fps, rest, target, prominence=20.0, min_interval_s=0.8):
    lower = target < rest
    effort = -angle if lower else angle            # sobe sempre em direção ao alvo
    distance = max(1, int(min_interval_s * fps))

    peaks, _ = find_peaks(effort, prominence=prominence, distance=distance)

    vel = np.abs(np.gradient(angle, t))            # graus/s
    reps = []
    for n, p in enumerate(peaks):
        # limites da repetição: ponto mais "repousado" entre este pico e os vizinhos
        lo = peaks[n - 1] if n > 0 else 0
        hi = peaks[n + 1] if n + 1 < len(peaks) else len(angle) - 1
        i0 = lo + int(np.argmin(effort[lo:p + 1]))
        i1 = p + int(np.argmin(effort[p:hi + 1]))

        peak = float(angle[p])
        rest_vals = (float(angle[i0]), float(angle[i1]))
        rest_val = max(rest_vals) if lower else min(rest_vals)   # posição mais "repousada"

        reached = peak <= target if lower else peak >= target
        returned = rest_val >= rest if lower else rest_val <= rest

        reps.append({
            "n": n + 1,
            "t_inicio": round(float(t[i0]), 3),
            "t_pico": round(float(t[p]), 3),
            "t_fim": round(float(t[i1]), 3),
            "duracao_s": round(float(t[i1] - t[i0]), 3),
            "angulo_pico": round(peak, 1),
            "angulo_repouso": round(rest_val, 1),
            "rom": round(abs(peak - rest_val), 1),
            "vel_max": round(float(vel[i0:i1 + 1].max()), 1),
            "atingiu_alvo": bool(reached),
            "voltou_repouso": bool(returned),
            "valida": bool(reached and returned),
        })
    return reps


def session_summary(reps):
    if not reps:
        return {"total_reps": 0, "reps_validas": 0, "pct_validas": 0.0}

    def stat(key):
        v = np.array([r[key] for r in reps], float)
        return {"media": round(float(v.mean()), 1),
                "dp": round(float(v.std(ddof=1)), 1) if len(v) > 1 else 0.0,
                "min": round(float(v.min()), 1),
                "max": round(float(v.max()), 1)}

    valid = sum(r["valida"] for r in reps)
    return {
        "total_reps": len(reps),
        "reps_validas": int(valid),
        "pct_validas": round(100.0 * valid / len(reps), 1),
        "rom": stat("rom"),
        "angulo_pico": stat("angulo_pico"),
        "duracao_s": stat("duracao_s"),
        "vel_max": stat("vel_max"),
    }
