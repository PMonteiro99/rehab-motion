"""Analisa uma sessão gravada pelo SessionRecorder e escreve o JSON de resultados.

Uso:
    python analyze.py sessions/2026-11-05_14-40-00_flexao_cotovelo.jsonl
    python analyze.py <sessao.jsonl> -o results
"""
import argparse
import json
import os
from datetime import datetime, timezone

import numpy as np

from rehab_analysis import (load_session, angle_series, correct_elbow, resample_uniform,
                            lowpass, detect_repetitions, session_summary)

HERE = os.path.dirname(os.path.abspath(__file__))
CONFIG_PATH = os.path.join(HERE, "config", "analysis.json")

# Valores por omissão do RepetitionCounter (fallbackRawRest / fallbackRawFlex)
DEFAULT_RAW_REST, DEFAULT_RAW_FLEX = 150.0, 85.0


def thresholds(s):
    """Repouso e alvo: os efetivos do jogo (linha end) ou deduzidos do ExerciseDefinition."""
    rest, target = s.end.get("rest_threshold"), s.end.get("target_threshold")
    if rest is not None and target is not None:
        return float(rest), float(target)
    starts_high = s.meta["start_angle"] > s.meta["target_angle"]
    lo, hi = s.meta["low_threshold"], s.meta["high_threshold"]
    return (hi, lo) if starts_high else (lo, hi)


def analyze(session_path, config_path=CONFIG_PATH):
    with open(config_path, encoding="utf-8") as f:
        cfg = json.load(f)

    s = load_session(session_path)
    avisos = []
    if not s.end:
        avisos.append("Sem linha 'end' (a app fechou a meio?): lado e calibração deduzidos do cabeçalho.")

    joint = s.get("joint")
    fps = float(s.meta.get("fps_target", 30))
    rest, target = thresholds(s)

    # 1) ângulo cru, tal como no UpperLimbAnglesProvider
    ang = angle_series(s.landmarks, joint, cfg["min_visibility"])

    # 2) mesma correção do cotovelo que o RepetitionCounter aplica
    correctable = s.end.get("correctable", "Elbow" in joint)
    if correctable:
        raw_rest = s.end.get("calib_raw_rest", DEFAULT_RAW_REST)
        raw_flex = s.end.get("calib_raw_flex", DEFAULT_RAW_FLEX)
        ang = correct_elbow(ang, raw_rest, raw_flex,
                            s.end.get("corrected_extended", 175.0), s.end.get("corrected_flexed", 40.0))

    # 3) excluir os fotogramas de calibração / deteção de lado
    keep = ~s.calibrating
    if keep.sum() < 2:
        raise ValueError("Sessão sem fotogramas fora da calibração.")
    t, ang = s.t[keep], ang[keep]

    # 4) tempo uniforme + filtro
    t_u, ang_u, frac_valid = resample_uniform(t, ang, fps)
    ang_f = lowpass(ang_u, fps, cfg["cutoff_hz"])

    # 5) repetições e métricas
    reps = detect_repetitions(t_u, ang_f, fps, rest, target,
                              cfg["proeminencia_min"], cfg["intervalo_min_entre_reps_s"])
    resumo = session_summary(reps)

    reps_game = s.end.get("reps_game", len(s.game_reps))
    # O jogo só conta repetições completas -> comparar com as válidas da análise
    if reps_game != resumo["reps_validas"]:
        avisos.append(f"Contagem diferente: jogo={reps_game}, análise (válidas)={resumo['reps_validas']}.")

    dur = float(s.t[-1] - s.t[0])
    # Curva filtrada reduzida a ~10 pontos/s para o gráfico da dashboard
    passo = max(1, int(round(fps / 10)))
    serie = {"t": [round(float(x), 2) for x in t_u[::passo]],
             "angulo": [round(float(x), 1) for x in ang_f[::passo]]}
    return {
        "session_id": s.meta.get("session_id"),
        "exercise": s.meta.get("exercise"),
        "exercise_name": s.meta.get("exercise_name"),
        "joint": joint,
        "analisado_em": datetime.now(timezone.utc).isoformat(timespec="seconds"),
        "limiares": {"repouso": rest, "alvo": target},
        "calibracao": ({"raw_rest": raw_rest, "raw_flex": raw_flex} if correctable else None),
        "duracao_s": round(dur, 2),
        "n_frames": int(len(s.t)),
        "n_frames_calibracao": int(s.calibrating.sum()),
        "fps_real": round(len(s.t) / dur, 1) if dur > 0 else None,
        "frames_validos_pct": round(100 * frac_valid, 1),
        "reps_objetivo": s.meta.get("repetitions_goal"),
        "reps_jogo": reps_game,
        "repeticoes": reps,
        "serie": serie,
        "resumo": resumo,
        "avisos": avisos + ([f"{s.ignored_lines} linha(s) ignorada(s)."] if s.ignored_lines else []),
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("session", help="ficheiro .jsonl gravado pelo Unity")
    ap.add_argument("-o", "--out", default="results", help="pasta de saída")
    args = ap.parse_args()

    res = analyze(args.session)
    os.makedirs(args.out, exist_ok=True)
    name = os.path.splitext(os.path.basename(args.session))[0] + "_results.json"
    out_path = os.path.join(args.out, name)
    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(res, f, ensure_ascii=False, indent=2)

    r = res["resumo"]
    print(f"Resultados: {out_path}")
    print(f"  {res['joint']}: reps={r['total_reps']} (jogo={res['reps_jogo']})  "
          f"válidas={r['reps_validas']} ({r['pct_validas']}%)  "
          f"ROM médio={r.get('rom', {}).get('media')}°  frames válidos={res['frames_validos_pct']}%")
    for a in res["avisos"]:
        print(f"  AVISO: {a}")


if __name__ == "__main__":
    main()
