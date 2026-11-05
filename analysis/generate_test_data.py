"""Gera uma sessão sintética (.jsonl) no MESMO formato do SessionRecorder,
para testar a análise sem webcam.

Inclui: 3 s de calibração no início, FPS variável, ruído, 3% de fotogramas
pouco visíveis, uma repetição incompleta (a 3.ª) e uma linha cortada no fim.

Uso:
    python generate_test_data.py --joint elbow      (cotovelo, com compressão 3D + calibração)
    python generate_test_data.py --joint shoulder
"""
import argparse
import json
import os

import numpy as np

CAL_S = 3.0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--joint", choices=["elbow", "shoulder"], default="elbow")
    ap.add_argument("--reps", type=int, default=6)
    ap.add_argument("--seed", type=int, default=1)
    args = ap.parse_args()
    rng = np.random.default_rng(args.seed)

    period = 3.0
    dur = CAL_S + 0.5 + args.reps * period + 1.0
    dt = rng.normal(1 / 30, 0.004, size=int(dur * 40)).clip(0.02, 0.05)
    t = np.cumsum(dt)
    t = t[t < dur]

    phase = np.clip((t - CAL_S - 0.5) / period, 0, None)
    rep_idx = np.floor(phase).astype(int)
    wave = 0.5 * (1 - np.cos(2 * np.pi * phase))
    wave[t < CAL_S + 0.5] = 0
    partial = rep_idx == 2                        # 3.ª repetição só vai a meio

    if args.joint == "elbow":
        joint, raw_rest, raw_flex = "RightElbow", 150.0, 85.0
        # ângulo REAL 175 -> 40, mas a câmara "vê" comprimido 150 -> 85
        real = 175 - (175 - 40) * wave * np.where(partial, 0.45, 1.0)
        raw = raw_rest - (175 - real) / (175 - 40) * (raw_rest - raw_flex)
        header = dict(exercise="flexao_cotovelo", exercise_name="Flexão do cotovelo",
                      joint=joint, start_angle=170, target_angle=40,
                      low_threshold=60, high_threshold=150)
        rest_thr, target_thr, correctable = 150, 60, True
    else:
        joint, raw_rest, raw_flex = "RightShoulder", None, None
        real = 15 + (165 - 15) * wave * np.where(partial, 0.6, 1.0)
        raw = real
        header = dict(exercise="flexao_ombro", exercise_name="Flexão do ombro",
                      joint=joint, start_angle=20, target_angle=160,
                      low_threshold=40, high_threshold=150)
        rest_thr, target_thr, correctable = 40, 150, False

    raw = raw + rng.normal(0, 2.0, size=len(t))
    th = np.radians(raw)

    os.makedirs("sessions", exist_ok=True)
    out = os.path.join("sessions", f"teste_{header['exercise']}.jsonl")
    reps_game = args.reps - 1
    with open(out, "w", encoding="utf-8") as f:
        f.write(json.dumps({"type": "session", "session_id": "teste",
                            "uid": f"{rng.integers(0, 2**63):016x}",
                            "started_at": "2026-11-05T15:00:00.1234567Z", "patient": "P002", **header,
                            "repetitions_goal": args.reps, "fps_target": 30,
                            "swap_applied": True, "landmark_model": "mediapipe_pose_33_world",
                            "units": "m"}) + "\n")
        rep_n = 0
        for i, ti in enumerate(t):
            lm = [[0.0, 0.0, 0.0, 0.9] for _ in range(33)]
            sh, hip = np.zeros(3), np.array([0.0, -0.5, 0.0])
            if joint == "RightElbow":
                el = sh + np.array([0.0, -0.30, 0.0])
                wr = el + 0.25 * np.array([np.sin(th[i]), np.cos(th[i]), 0.0])
                pts = {12: sh, 14: el, 16: wr, 24: hip}
            else:
                el = sh + 0.30 * np.array([0.0, -np.cos(th[i]), np.sin(th[i])])
                pts = {12: sh, 14: el, 24: hip}
            for k, p in pts.items():
                lm[k] = [*p, 0.95]
            if rng.random() < 0.03:
                lm[14][3] = 0.2
            f.write(json.dumps({"type": "frame", "t": round(float(ti), 4),
                                "cal": int(ti < CAL_S),
                                "landmarks": [[round(v, 5) for v in p] for p in lm]}) + "\n")
            # o jogo conta a repetição no fim de cada ciclo completo (não a incompleta)
            if i > 0 and rep_idx[i] > rep_idx[i - 1] and rep_idx[i - 1] != 2 and phase[i] > 0.5:
                rep_n += 1
                f.write(json.dumps({"type": "rep", "t": round(float(ti), 3), "n": rep_n}) + "\n")
        end = {"type": "end", "t": round(float(t[-1]), 3), "joint": joint,
               "correctable": correctable, "rest_threshold": rest_thr,
               "target_threshold": target_thr, "reps_game": reps_game}
        if correctable:
            end.update(calib_raw_rest=raw_rest, calib_raw_flex=raw_flex,
                       corrected_extended=175, corrected_flexed=40)
        f.write(json.dumps(end) + "\n")
        f.write('{"type":"frame","t":99')        # linha cortada

    print(f"Gerado: {out}  ({len(t)} frames, {args.reps} reps, a 3.ª incompleta)")


if __name__ == "__main__":
    main()
