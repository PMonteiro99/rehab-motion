
"""Ângulos articulares — espelho do código Unity.

- joint_angle      = AngleCalculator.AngleAt     (Vector3.Angle)
- JOINTS           = Upper/LowerLimbAnglesProvider (trios de landmarks)
- correct_elbow    = RepetitionCounter.Correct   (reescala do cotovelo após calibração)

Se mudarem alguma destas contas no Unity, mudem aqui também.
"""
import numpy as np

# TrackedJoint -> (a, b, c): ângulo no ponto b
JOINTS = {
    "LeftElbow": (11, 13, 15),
    "RightElbow": (12, 14, 16),
    "LeftShoulder": (23, 11, 13),
    "RightShoulder": (24, 12, 14),

    # Membros inferiores = LowerLimbAnglesProvider
    "LeftKnee": (23, 25, 27),
    "RightKnee": (24, 26, 28),
    "LeftHip": (11, 23, 25),
    "RightHip": (12, 24, 26),

    # Tornozelos
    "LeftAnkle": (25, 27, 31),
    "RightAnkle": (26, 28, 32),
}


def joint_angle(a, b, c):
    """Ângulo (graus) no ponto b, entre b->a e b->c. Vetorizado (N,3)."""
    a, b, c = np.asarray(a, float), np.asarray(b, float), np.asarray(c, float)
    ba, bc = a - b, c - b
    norm = np.linalg.norm(ba, axis=-1) * np.linalg.norm(bc, axis=-1)
    # Vector3.Angle devolve 0 quando um vetor é nulo
    safe = np.where(norm < 1e-15, 1.0, norm)
    cos = np.clip(np.sum(ba * bc, axis=-1) / safe, -1.0, 1.0)
    return np.where(norm < 1e-15, 0.0, np.degrees(np.arccos(cos)))


def angle_series(landmarks, joint, min_visibility=0.5):
    """Série de ângulos para uma articulação (nome TrackedJoint). NaN se pouco visível."""
    i, j, k = JOINTS[joint]
    ang = joint_angle(landmarks[:, i, :3], landmarks[:, j, :3], landmarks[:, k, :3]).astype(float)
    vis = landmarks[:, [i, j, k], 3].min(axis=1)
    ang[vis < min_visibility] = np.nan
    return ang


def correct_elbow(raw, raw_rest, raw_flex, extended=175.0, flexed=40.0):
    """Igual a RepetitionCounter.Correct: raw_rest -> 175°, raw_flex -> 40°, linear, limitado a 0..180."""
    if raw_rest is None or raw_flex is None or raw_rest - raw_flex < 10:
        return raw
    t = (raw_rest - raw) / (raw_rest - raw_flex)
    return np.clip(extended - t * (extended - flexed), 0.0, 180.0)
