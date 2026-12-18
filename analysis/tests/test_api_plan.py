"""Testes do plano por paciente: base de dados, login (código + PIN), plano e envio de sessões.

Correr (dentro de analysis/, com o venv ativo):
    python -m pytest tests -q
Usa uma base SQLite temporária; não toca no Supabase.
"""
import os
from datetime import timedelta
import sys
import tempfile

import bcrypt
import pytest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
TMP = tempfile.mkdtemp(prefix="rm_test_")
os.environ["RM_DATABASE_URL"] = "sqlite:///" + os.path.join(TMP, "test.db")
os.environ["RM_TOKEN_SECRET"] = "segredo-de-teste-com-mais-de-32-caracteres!!"
# Valores FIXOS (não apagar): a API lê o analysis/.env ao importar, mas o python-dotenv
# não substitui variáveis que já existem. Assim o .env de cada um não afeta os testes.
os.environ["RM_API_KEY"] = ""
os.environ["RM_ALLOW_ANON_UPLOAD"] = "0"
sys.path.insert(0, ROOT)

from fastapi.testclient import TestClient  # noqa: E402
from sqlalchemy import create_engine, inspect, select, text  # noqa: E402

from server import auth  # noqa: E402
from server.api import app  # noqa: E402
from server.database import (Exercise, ExerciseSession, Patient, PatientMessage,  # noqa: E402
                             Prescription, SessionLocal, init_db, utcnow)

SESSION_FILE = os.path.join(ROOT, "sessions", "teste_flexao_cotovelo.jsonl")
PIN = "482913"


def hash_pin(pin):
    return bcrypt.hashpw(pin.encode(), bcrypt.gensalt(rounds=4)).decode()


@pytest.fixture()
def client():
    with TestClient(app) as c:
        with SessionLocal() as s:
            s.execute(text("DELETE FROM patient_messages"))
            s.execute(text("DELETE FROM repetitions"))
            s.execute(text("DELETE FROM sessions"))
            s.execute(text("DELETE FROM prescriptions"))
            s.execute(text("DELETE FROM patients"))
            s.execute(text("DELETE FROM exercises"))
            s.add_all([
                Exercise(code="FlexaoCotovelo", name="Flexão do cotovelo", joint="RightElbow",
                         default_start_angle=175, default_target_angle=45, default_reps=10),
                Exercise(code="AbducaoOmbro", name="Abdução do ombro", joint="RightShoulder",
                         default_start_angle=10, default_target_angle=90, default_reps=10),
            ])
            p1 = Patient(code="P001", birth_year=1950, weight_kg=72.5, height_cm=168, pin_hash=hash_pin(PIN))
            p2 = Patient(code="P002")            # sem PIN definido
            s.add_all([p1, p2])
            s.flush()
            s.add_all([
                Prescription(patient_id=p1.id, exercise_code="FlexaoCotovelo", reps=8,
                             start_angle=160, target_angle=60, active=True),
                Prescription(patient_id=p1.id, exercise_code="AbducaoOmbro", reps=5,
                             start_angle=15, target_angle=80, active=False),
            ])
            s.commit()
        auth.reset_failures()
        yield c


def login(c, code="P001", pin=PIN):
    return c.post("/auth/patient", json={"code": code, "pin": pin})


def bearer(c):
    return {"Authorization": "Bearer " + login(c).json()["token"]}


# ------------------------------------------------------------------ base de dados

def test_init_db_cria_tabelas_e_colunas_novas(client):
    insp = inspect(create_engine(os.environ["RM_DATABASE_URL"]))
    assert {"patients", "sessions", "repetitions", "exercises", "prescriptions"} <= set(insp.get_table_names())
    cols = {c["name"] for c in insp.get_columns("patients")}
    assert {"birth_year", "weight_kg", "height_cm", "notes", "pin_hash", "pin_updated_at"} <= cols


def test_init_db_atualiza_base_antiga():
    old = "sqlite:///" + os.path.join(TMP, "antiga.db")
    eng = create_engine(old)
    with eng.begin() as conn:
        conn.execute(text("CREATE TABLE patients (id INTEGER PRIMARY KEY, code VARCHAR(32), created_at DATETIME)"))
    init_db(eng)
    cols = {c["name"] for c in inspect(eng).get_columns("patients")}
    assert {"specialist_id", "birth_year", "weight_kg", "height_cm", "notes", "pin_hash", "pin_updated_at"} <= cols


# ------------------------------------------------------------------ login

def test_login_ok_devolve_token(client):
    r = login(client)
    assert r.status_code == 200
    body = r.json()
    assert body["patient"] == "P001"
    assert body["expires_in"] == 12 * 3600
    assert auth.decode_token(body["token"]) == "P001"


def test_login_pin_errado_401(client):
    assert login(client, pin="000000").status_code == 401


def test_login_paciente_sem_pin_401(client):
    assert login(client, code="P002", pin="123456").status_code == 401


def test_login_paciente_inexistente_401(client):
    assert login(client, code="P999", pin="123456").status_code == 401


def test_login_pin_mal_formado_422(client):
    assert login(client, pin="12ab").status_code == 422


def test_bloqueio_apos_5_falhas_mesmo_com_pin_certo(client):
    for _ in range(4):
        assert login(client, pin="000000").status_code == 401
    assert login(client, pin="000000").status_code == 429
    assert login(client).status_code == 429


def test_bloqueio_expira(client, monkeypatch):
    for _ in range(5):
        login(client, pin="000000")
    real = auth.time.monotonic()
    monkeypatch.setattr(auth.time, "monotonic", lambda: real + auth.LOCK_SECONDS + 1)
    assert login(client).status_code == 200


# ------------------------------------------------------------------ plano

def test_plano_so_exercicios_ativos(client):
    r = client.get("/me/plan", headers=bearer(client))
    assert r.status_code == 200
    assert r.json() == [{"exercise": "FlexaoCotovelo", "name": "Flexão do cotovelo", "joint": "RightElbow",
                         "reps": 8, "start_angle": 160.0, "target_angle": 60.0,
                         "last_done_at": None, "last_reps_valid": 0, "last_reps_total": 0}]


def test_plano_vazio_devolve_lista_vazia(client):
    with SessionLocal() as s:
        s.execute(text("UPDATE prescriptions SET active = 0"))
        s.commit()
    assert client.get("/me/plan", headers=bearer(client)).json() == []


def test_plano_sem_token_401(client):
    assert client.get("/me/plan").status_code == 401


def test_plano_token_invalido_401(client):
    assert client.get("/me/plan", headers={"Authorization": "Bearer lixo"}).status_code == 401


def test_plano_token_expirado_401(client):
    tok = auth.make_token("P001", lifetime_s=-10)
    assert client.get("/me/plan", headers={"Authorization": "Bearer " + tok}).status_code == 401


# ------------------------------------------------------------------ envio de sessões

def body():
    with open(SESSION_FILE, "rb") as f:
        return f.read()


def test_upload_com_token_usa_paciente_do_token(client):
    r = client.post("/sessions", content=body(), headers=bearer(client))   # ficheiro diz P002
    assert r.status_code == 200, r.text
    assert r.json()["patient"] == "P001"


def test_upload_sem_token_401(client):
    assert client.post("/sessions", content=body()).status_code == 401


def test_upload_sem_token_permitido_em_transicao(client, monkeypatch):
    monkeypatch.setenv("RM_ALLOW_ANON_UPLOAD", "1")
    r = client.post("/sessions", content=body())
    assert r.status_code == 200, r.text
    assert r.json()["patient"] == "P002"


def test_upload_token_expirado_401(client):
    tok = auth.make_token("P001", lifetime_s=-10)
    assert client.post("/sessions", content=body(), headers={"Authorization": "Bearer " + tok}).status_code == 401


def test_hash_do_pgcrypto_e_aceite():
    # gerado no Postgres com: select crypt('123456', gen_salt('bf'));
    pg_hash = bcrypt.hashpw(b"123456", bcrypt.gensalt(rounds=6, prefix=b"2a")).decode()
    assert pg_hash.startswith("$2a$")
    assert auth.check_pin("123456", pg_hash)
    assert not auth.check_pin("654321", pg_hash)
    assert not auth.check_pin("123456", None)


# ------------------------------------------------------------------ revisão final

def test_bloqueio_conta_tentativas_em_curso():
    """Pedidos em paralelo: a 6.ª tentativa é recusada antes de o bcrypt terminar as anteriores."""
    auth.reset_failures()
    assert all(auth.begin_attempt("P777") for _ in range(auth.MAX_FAILURES))
    assert not auth.begin_attempt("P777")


def test_login_em_paralelo_nao_passa_do_limite(client):
    from concurrent.futures import ThreadPoolExecutor
    pins = ["000000"] * 39 + [PIN]
    with ThreadPoolExecutor(max_workers=20) as ex:
        codes = list(ex.map(lambda p: login(client, pin=p).status_code, pins))
    assert codes.count(401) <= auth.MAX_FAILURES
    assert codes[-1] != 200 or codes.count(401) < auth.MAX_FAILURES


def test_hash_ficticio_tem_o_custo_do_pgcrypto():
    from server import api
    assert api._DUMMY_HASH.startswith("$2a$10$")


# ------------------------------------------------------------------ mensagens especialista -> paciente

def add_message(code, body, kind="elogio", read=False, age_min=0):
    with SessionLocal() as s:
        pat = s.scalar(select(Patient).where(Patient.code == code))
        m = PatientMessage(patient_id=pat.id, kind=kind, body=body,
                           created_at=utcnow() - timedelta(minutes=age_min),
                           read_at=utcnow() if read else None)
        s.add(m)
        s.commit()
        return m.id


def clear_messages():
    with SessionLocal() as s:
        s.query(PatientMessage).delete()
        s.commit()


def test_mensagens_por_ler_mais_recentes_primeiro(client):
    clear_messages()
    add_message("P001", "Gostei muito da sessão.", age_min=30)
    add_message("P001", "Tente descer mais devagar.", kind="melhorar", age_min=5)
    add_message("P001", "Já lida", read=True)
    r = client.get("/me/messages", headers=bearer(client))
    assert r.status_code == 200
    data = r.json()
    assert [m["body"] for m in data] == ["Tente descer mais devagar.", "Gostei muito da sessão."]
    assert data[0]["kind"] == "melhorar"


def test_mensagens_de_outro_paciente_nao_aparecem(client):
    clear_messages()
    add_message("P002", "Para o P002")
    assert client.get("/me/messages", headers=bearer(client)).json() == []


def test_marcar_como_lida(client):
    clear_messages()
    mid = add_message("P001", "Boa!")
    h = bearer(client)
    r = client.post(f"/me/messages/{mid}/read", headers=h)
    assert r.status_code == 200 and r.json()["read_at"]
    assert client.get("/me/messages", headers=h).json() == []
    # repetir não dá erro e mantém a data
    assert client.post(f"/me/messages/{mid}/read", headers=h).json()["read_at"] [:19] == r.json()["read_at"][:19]


def test_nao_marca_mensagem_de_outro_paciente(client):
    clear_messages()
    mid = add_message("P002", "Para o P002")
    assert client.post(f"/me/messages/{mid}/read", headers=bearer(client)).status_code == 404


def test_mensagens_sem_token_401(client):
    assert client.get("/me/messages").status_code == 401


def test_plano_inclui_ultima_sessao_vazia(client):
    item = client.get("/me/plan", headers=bearer(client)).json()[0]
    assert item["last_done_at"] is None and item["last_reps_total"] == 0
