"""Leitura das sessões gravadas pelo SessionRecorder (Unity) em JSON Lines (.jsonl).

Tipos de linha:
  session  cabeçalho (exercício, limiares do ExerciseDefinition, fps)
  frame    {"t":s, "cal":0|1, "landmarks":[[x,y,z,vis] x33]}
  rep      repetição contada pelo jogo (para comparação)
  end      contexto final (lado detetado, calibração, limiares efetivos, reps do jogo)
"""
import json
import numpy as np

N_LANDMARKS = 33


class Session:
    def __init__(self, meta, end, t, landmarks, calibrating, game_reps, ignored_lines):
        self.meta = meta                  # dict do cabeçalho
        self.end = end                    # dict da linha final (ou {} se a app fechou a meio)
        self.t = t                        # (N,)
        self.landmarks = landmarks        # (N, 33, 4)
        self.calibrating = calibrating    # (N,) bool
        self.game_reps = game_reps        # lista de dicts
        self.ignored_lines = ignored_lines

    def get(self, key, default=None):
        """Procura primeiro na linha final (valores efetivos), depois no cabeçalho."""
        if self.end.get(key) is not None:
            return self.end[key]
        return self.meta.get(key, default)


def load_session(path):
    meta, end = None, {}
    times, frames, cal, reps = [], [], [], []
    ignored = 0

    with open(path, "r", encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            try:
                obj = json.loads(line)
            except json.JSONDecodeError:
                ignored += 1          # ex.: última linha cortada se a app fechou a meio
                continue

            kind = obj.get("type")
            if kind == "session":
                meta = obj
            elif kind == "frame":
                lm = obj.get("landmarks")
                if lm is None or len(lm) != N_LANDMARKS:
                    ignored += 1
                    continue
                times.append(float(obj["t"]))
                frames.append(lm)
                cal.append(bool(obj.get("cal", 0)))
            elif kind == "rep":
                reps.append(obj)
            elif kind == "end":
                end = obj

    if meta is None:
        raise ValueError(f"{path}: falta a linha de cabeçalho 'session'.")
    if not frames:
        raise ValueError(f"{path}: não tem frames válidos.")

    t = np.asarray(times, float)
    order = np.argsort(t, kind="stable")
    return Session(meta, end, t[order], np.asarray(frames, float)[order],
                   np.asarray(cal, bool)[order], reps, ignored)
