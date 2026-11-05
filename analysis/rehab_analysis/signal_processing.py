"""Limpeza do sinal: reamostragem para tempo uniforme, preenchimento de falhas e filtro."""
import numpy as np
from scipy.signal import butter, filtfilt


def resample_uniform(t, values, fps):
    """Coloca o sinal numa grelha de tempo uniforme (a webcam tem FPS variável).

    Frames NaN (landmark invisível) são preenchidos por interpolação linear.
    Devolve (t_uniforme, valores, fracao_valida).
    """
    valid = ~np.isnan(values)
    fracao_valida = float(valid.mean()) if len(values) else 0.0
    if valid.sum() < 2:
        raise ValueError("Frames válidos insuficientes para análise.")

    t_u = np.arange(t[valid][0], t[valid][-1], 1.0 / fps)
    v_u = np.interp(t_u, t[valid], values[valid])
    return t_u, v_u, fracao_valida


def lowpass(values, fps, cutoff_hz=6.0, order=4):
    """Butterworth passa-baixo de fase zero (filtfilt não atrasa o sinal).

    6 Hz é um valor habitual em biomecânica para movimentos humanos voluntários.
    """
    nyq = fps / 2.0
    if cutoff_hz >= nyq:
        return values.copy()
    b, a = butter(order, cutoff_hz / nyq, btype="low")
    padlen = 3 * max(len(a), len(b))
    if len(values) <= padlen:
        return values.copy()  # sinal demasiado curto para filtrar
    return filtfilt(b, a, values)
