"""Confirma que o Python calcula os ângulos como o Unity.

Correr: python test_angles.py
Para comparar com o Unity, calcula o caso de referência com
AngleCalculator.AngleAt(new Vector3(0.1f,0.4f,0.2f), new Vector3(0f,0.1f,0f), new Vector3(0.3f,-0.2f,0.1f))
e confirma que dá o mesmo valor (diferença < 0.01°).
"""
from rehab_analysis.angles import joint_angle, correct_elbow

CASES = [
    ((1, 0, 0), (0, 0, 0), (0, 1, 0), 90.0),
    ((1, 0, 0), (0, 0, 0), (-1, 0, 0), 180.0),
    ((1, 0, 0), (0, 0, 0), (1, 0, 0), 0.0),
    ((1, 0, 0), (0, 0, 0), (1, 1, 0), 45.0),
    ((0, 0, 0), (0, 0, 0), (1, 0, 0), 0.0),   # vetor nulo -> 0 (como Vector3.Angle)
]
for a, b, c, exp in CASES:
    v = float(joint_angle(a, b, c))
    assert abs(v - exp) < 1e-6, (a, b, c, v)

# Correção do cotovelo (RepetitionCounter.Correct): 150 -> 175, 85 -> 40
assert abs(correct_elbow(150, 150, 85) - 175) < 1e-6
assert abs(correct_elbow(85, 150, 85) - 40) < 1e-6
assert correct_elbow(100, 150, 145) == 100      # calibração inválida (< 10°) -> sem correção

ref = float(joint_angle((0.1, 0.4, 0.2), (0.0, 0.1, 0.0), (0.3, -0.2, 0.1)))
print(f"OK. Valor de referência para comparar com o Unity: {ref:.4f}°")
