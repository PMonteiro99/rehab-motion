"""Exporta os resultados de uma sessão para o painel (3 ficheiros JSON {rows, meta}).

Uso: python export_dashboard.py <sessao.jsonl> <pasta_saida>
"""
import json
import os
import sys

from analyze import analyze, DEFAULT_RAW_REST, DEFAULT_RAW_FLEX
from rehab_analysis import load_session, angle_series, correct_elbow, resample_uniform, lowpass

src, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
code = open(os.path.abspath(__file__), encoding="utf-8").read()
meta = [{"label": "export_dashboard.py", "value": code, "type": "code", "lang": "python"},
        {"label": "Input", "value": os.path.basename(src)}]

res = analyze(src)
s = load_session(src)

# Série do ângulo (mesmo pipeline do analyze.py: correção do cotovelo, reamostragem, filtro)
ang = angle_series(s.landmarks, res["joint"])
if res["calibracao"]:
    ang = correct_elbow(ang, res["calibracao"]["raw_rest"], res["calibracao"]["raw_flex"])
fps = res["fps_real"]
t_u, ang_u, _ = resample_uniform(s.t[~s.calibrating], ang[~s.calibrating], fps)
ang_f = lowpass(ang_u, fps)
series = [{"t": round(float(t), 2), "angulo_bruto": round(float(a), 1), "angulo_filtrado": round(float(f), 1)}
          for t, a, f in zip(t_u, ang_u, ang_f)]

reps = [{"n": r["n"], "t_pico": r["t_pico"], "angulo_pico": r["angulo_pico"],
         "angulo_repouso": r["angulo_repouso"], "rom": r["rom"], "duracao_s": r["duracao_s"],
         "vel_max": r["vel_max"], "valida": "sim" if r["valida"] else "não"} for r in res["repeticoes"]]

session = [{"paciente": s.meta.get("patient"), "exercicio": res["exercise_name"], "articulacao": res["joint"],
            "inicio": s.meta.get("started_at", "")[:19].replace("T", " "), "duracao_s": res["duracao_s"],
            "n_frames": res["n_frames"], "fps_real": res["fps_real"], "frames_validos_pct": res["frames_validos_pct"],
            "limiar_repouso": res["limiares"]["repouso"], "limiar_alvo": res["limiares"]["alvo"],
            "reps_objetivo": res["reps_objetivo"], "reps_jogo": res["reps_jogo"]}]

for name, rows in [("serie_angulo", series), ("repeticoes", reps), ("sessao", session)]:
    with open(os.path.join(out, f"{name}.json"), "w", encoding="utf-8") as f:
        json.dump({"rows": rows, "meta": meta}, f, ensure_ascii=False)
print("ok", len(series), len(reps))
