"""Login do paciente na app: código + PIN de 6 dígitos -> token assinado (JWT HS256).

- O PIN é gerado pelo especialista no dashboard (função set_patient_pin no Supabase) e
  guardado só como hash bcrypt. Aqui apenas se verifica.
- Depois de MAX_FAILURES tentativas erradas para o mesmo código, esse código fica
  bloqueado LOCK_SECONDS (protege contra tentar os 1 000 000 de PINs).
- O token identifica o paciente (claim "sub" = código) e vale TOKEN_LIFETIME_S.
"""
import os
import threading
import time

import bcrypt
import jwt

TOKEN_LIFETIME_S = 12 * 3600
MAX_FAILURES = 5
LOCK_SECONDS = 5 * 60
ALGORITHM = "HS256"

_lock = threading.Lock()
_failures: dict[str, list[float]] = {}     # código -> instantes das falhas recentes
_locked_until: dict[str, float] = {}
_in_flight: dict[str, int] = {}           # código -> tentativas a ser verificadas agora (bcrypt)


def _secret() -> str:
    secret = os.environ.get("RM_TOKEN_SECRET")
    if not secret or len(secret) < 32:
        raise RuntimeError("Defina RM_TOKEN_SECRET no analysis/.env (pelo menos 32 caracteres).")
    return secret


def check_pin(pin: str, pin_hash: str | None) -> bool:
    """Compara o PIN com o hash bcrypt (aceita $2a$ do pgcrypto e $2b$ do Python)."""
    if not pin_hash:
        return False
    try:
        return bcrypt.checkpw(pin.encode(), pin_hash.encode())
    except ValueError:
        return False


def dummy_hash() -> str:
    """Hash válido de um valor aleatório (para comparar quando o código não existe).
    Mesmo custo e formato do pgcrypto (gen_salt('bf', 10)) para a resposta demorar o mesmo."""
    return bcrypt.hashpw(os.urandom(16).hex().encode(), bcrypt.gensalt(rounds=10, prefix=b"2a")).decode()


def make_token(code: str, lifetime_s: int = TOKEN_LIFETIME_S) -> str:
    now = int(time.time())
    return jwt.encode({"sub": code, "iat": now, "exp": now + lifetime_s, "aud": "rehabmotion-app"},
                      _secret(), algorithm=ALGORITHM)


def decode_token(token: str) -> str | None:
    """Devolve o código do paciente, ou None se o token for inválido/expirado."""
    try:
        data = jwt.decode(token, _secret(), algorithms=[ALGORITHM], audience="rehabmotion-app")
    except jwt.PyJWTError:
        return None
    sub = data.get("sub")
    return sub if isinstance(sub, str) else None


def is_locked(code: str) -> bool:
    with _lock:
        until = _locked_until.get(code)
        if until is None:
            return False
        if time.monotonic() >= until:
            _locked_until.pop(code, None)
            _failures.pop(code, None)
            return False
        return True


def begin_attempt(code: str) -> bool:
    """Reserva uma tentativa ANTES de verificar o PIN (atómico).

    Conta as falhas recentes + as tentativas ainda em verificação, para que pedidos em
    paralelo não consigam testar mais do que MAX_FAILURES PINs por janela.
    Devolve False se o código está bloqueado ou já esgotou as tentativas."""
    now = time.monotonic()
    with _lock:
        until = _locked_until.get(code)
        if until is not None and now < until:
            return False
        if until is not None:
            _locked_until.pop(code, None)
            _failures.pop(code, None)
        recent = [t for t in _failures.get(code, []) if now - t < LOCK_SECONDS]
        _failures[code] = recent
        if len(recent) + _in_flight.get(code, 0) >= MAX_FAILURES:
            return False
        _in_flight[code] = _in_flight.get(code, 0) + 1
        return True


def end_attempt(code: str, ok: bool) -> bool:
    """Fecha a tentativa reservada. Devolve True se o código ficou bloqueado agora."""
    with _lock:
        _in_flight[code] = max(0, _in_flight.get(code, 0) - 1)
        if _in_flight[code] == 0:
            _in_flight.pop(code, None)
    if ok:
        register_success(code)
        return False
    return register_failure(code)


def register_failure(code: str) -> bool:
    """Regista uma falha. Devolve True se o código ficou bloqueado com esta falha."""
    now = time.monotonic()
    with _lock:
        recent = [t for t in _failures.get(code, []) if now - t < LOCK_SECONDS] + [now]
        _failures[code] = recent
        if len(recent) >= MAX_FAILURES:
            _locked_until[code] = now + LOCK_SECONDS
            return True
        return False


def register_success(code: str) -> None:
    with _lock:
        _failures.pop(code, None)


def reset_failures() -> None:
    with _lock:
        _failures.clear()
        _locked_until.clear()
        _in_flight.clear()
