"""API RehabMotion: recebe sessões do Unity, analisa com NumPy/SciPy e guarda na BD.

Arrancar (dentro da pasta analysis/, com o venv ativo):
    uvicorn server.api:app --reload
Documentação interativa (testar pedidos no browser):
    http://127.0.0.1:8000/docs

Fluxo da app (paciente):
    POST /auth/patient {code, pin}  -> token (válido 12 h)
    GET  /me/plan                   -> exercícios atribuídos pelo especialista
    GET  /me/messages               -> mensagens do especialista ainda por ler
    POST /me/messages/{id}/read     -> o paciente viu a mensagem
    POST /sessions                  -> envia a sessão (o paciente vem do token)
Todos com o header "Authorization: Bearer <token>" (exceto o login).
"""
import hashlib
import json
import os
import re
from datetime import datetime

from fastapi import Depends, FastAPI, Header, HTTPException, Query, Request
from pydantic import BaseModel, Field
from sqlalchemy import select

from analyze import analyze
from . import auth
from .database import (ExerciseSession, Patient, PatientMessage, Prescription, Repetition,
                       SessionLocal, init_db, utcnow)

HERE = os.path.dirname(os.path.abspath(__file__))
RAW_DIR = os.path.join(HERE, "..", "data", "raw")
API_KEY = os.environ.get("RM_API_KEY")          # se definida, todos os pedidos têm de a enviar
MAX_UPLOAD_BYTES = 50 * 1024 * 1024
PATIENT_RE = re.compile(r"^[A-Za-z0-9_-]{1,32}$")
# Hash fixo usado quando o código não existe: a resposta demora o mesmo e não revela
# se um código de paciente existe ou não.
_DUMMY_HASH = auth.dummy_hash()

app = FastAPI(title="RehabMotion API", version="0.2")


@app.on_event("startup")
def _startup():
    os.makedirs(RAW_DIR, exist_ok=True)
    init_db()
    if len(os.environ.get("RM_TOKEN_SECRET", "")) < 32:
        print("AVISO: RM_TOKEN_SECRET em falta ou curto no analysis/.env -> o login dos pacientes não funciona.")


def check_key(x_api_key: str | None = Header(default=None)):
    if API_KEY and x_api_key != API_KEY:
        raise HTTPException(401, "API key inválida ou em falta (header X-API-Key).")


def anon_upload_allowed() -> bool:
    """Transição: aceitar sessões sem login (como antes) só se RM_ALLOW_ANON_UPLOAD=1."""
    return os.environ.get("RM_ALLOW_ANON_UPLOAD") == "1"


def bearer_code(authorization: str | None) -> str | None:
    """Código do paciente do header 'Authorization: Bearer ...'; None se não houver header.
    Header presente mas inválido/expirado -> 401."""
    if not authorization:
        return None
    scheme, _, token = authorization.partition(" ")
    code = auth.decode_token(token.strip()) if scheme.lower() == "bearer" else None
    if code is None:
        raise HTTPException(401, "Sessão expirada ou inválida. Volte a entrar com o código e o PIN.")
    return code


def db():
    s = SessionLocal()
    try:
        yield s
    finally:
        s.close()


def parse_iso(value):
    """Aceita o formato 'o' do C# (7 casas decimais + Z)."""
    if not value:
        return None
    m = re.match(r"(\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2})(\.\d+)?(Z|[+-]\d{2}:\d{2})?", value)
    if not m:
        return None
    base, frac, tz = m.groups()
    frac = frac[:7] if frac else ""          # "." + 6 dígitos (microssegundos)
    tz = "+00:00" if tz in (None, "Z") else tz
    return datetime.fromisoformat(base + frac + tz)


def summary(s: ExerciseSession):
    return {
        "uid": s.uid, "patient": s.patient.code, "exercise": s.exercise,
        "exercise_name": s.exercise_name, "joint": s.joint,
        "started_at": s.started_at, "duration_s": s.duration_s,
        "reps_goal": s.reps_goal, "reps_game": s.reps_game,
        "reps_total": s.reps_total, "reps_valid": s.reps_valid, "pct_valid": s.pct_valid,
        "rom_mean": s.rom_mean, "rom_max": s.rom_max, "peak_mean": s.peak_mean,
        "rep_duration_mean": s.rep_duration_mean, "frames_valid_pct": s.frames_valid_pct,
        "warnings": s.warnings, "reviewed": s.reviewed, "specialist_notes": s.specialist_notes,
    }


# ------------------------------------------------------------------ endpoints

@app.get("/health")
def health():
    return {"status": "ok"}


class PatientLogin(BaseModel):
    code: str = Field(pattern=r"^[A-Za-z0-9_-]{1,32}$")
    pin: str = Field(pattern=r"^\d{6}$")


@app.post("/auth/patient", dependencies=[Depends(check_key)])
def patient_login(body: PatientLogin, database=Depends(db)):
    """Login do paciente na app com o código e o PIN dados pelo especialista."""
    code = body.code
    if not auth.begin_attempt(code):
        raise HTTPException(429, "Demasiadas tentativas. Aguarde 5 minutos e tente de novo.")

    ok = False
    try:
        pat = database.scalar(select(Patient).where(Patient.code == code))
        stored = pat.pin_hash if pat is not None else None
        # Compara sempre com um hash (o fictício se não houver), para o tempo de resposta
        # não revelar se o código existe ou se tem PIN.
        ok = auth.check_pin(body.pin, stored or _DUMMY_HASH) and stored is not None
    finally:
        locked_now = auth.end_attempt(code, ok)
    if not ok:
        if locked_now:
            raise HTTPException(429, "Demasiadas tentativas. Aguarde 5 minutos e tente de novo.")
        raise HTTPException(401, "Código ou PIN errados.")

    return {"token": auth.make_token(code), "patient": code, "expires_in": auth.TOKEN_LIFETIME_S}


def current_patient(authorization: str | None = Header(default=None), database=Depends(db)) -> Patient:
    code = bearer_code(authorization)
    if code is None:
        raise HTTPException(401, "Falta o login (header Authorization: Bearer <token>).")
    pat = database.scalar(select(Patient).where(Patient.code == code))
    if pat is None:
        raise HTTPException(401, "Paciente já não existe.")
    return pat


@app.get("/me/plan", dependencies=[Depends(check_key)])
def my_plan(pat: Patient = Depends(current_patient), database=Depends(db)):
    """Exercícios atribuídos (ativos) ao paciente com login. Lista vazia se não houver nenhum."""
    rows = database.scalars(
        select(Prescription)
        .where(Prescription.patient_id == pat.id, Prescription.active.is_(True))
        .order_by(Prescription.exercise_code)).all()
    # Última sessão de cada exercício: a app mostra "Última vez há 2 dias: 6 de 8"
    last = {}
    for sess in database.scalars(
            select(ExerciseSession)
            .where(ExerciseSession.patient_id == pat.id)
            .order_by(ExerciseSession.started_at.desc(), ExerciseSession.id.desc())):
        last.setdefault(sess.exercise, sess)

    def last_fields(code):
        s = last.get(code)
        if s is None:
            return {"last_done_at": None, "last_reps_valid": 0, "last_reps_total": 0}
        when = s.started_at or s.analyzed_at
        return {"last_done_at": when.isoformat() if when else None,
                "last_reps_valid": s.reps_valid, "last_reps_total": s.reps_total}

    return [{"exercise": p.exercise_code, "name": p.exercise.name, "joint": p.exercise.joint,
             "reps": p.reps, "start_angle": p.start_angle, "target_angle": p.target_angle,
             **last_fields(p.exercise_code)}
            for p in rows]


@app.get("/me/messages", dependencies=[Depends(check_key)])
def my_messages(pat: Patient = Depends(current_patient), database=Depends(db)):
    """Mensagens do especialista que o paciente ainda não viu (mais recentes primeiro, máx. 5)."""
    rows = database.scalars(
        select(PatientMessage)
        .where(PatientMessage.patient_id == pat.id, PatientMessage.read_at.is_(None))
        .order_by(PatientMessage.created_at.desc(), PatientMessage.id.desc())
        .limit(5)).all()
    uids = [m.session_uid for m in rows if m.session_uid]
    names = {}
    if uids:
        for uid, name, ex in database.execute(
                select(ExerciseSession.uid, ExerciseSession.exercise_name, ExerciseSession.exercise)
                .where(ExerciseSession.uid.in_(uids))):
            names[uid] = name or ex
    return [{"id": m.id, "kind": m.kind, "body": m.body,
             "created_at": m.created_at.isoformat() if m.created_at else None,
             "exercise_name": names.get(m.session_uid)} for m in rows]


@app.post("/me/messages/{message_id}/read", dependencies=[Depends(check_key)])
def read_message(message_id: int, pat: Patient = Depends(current_patient), database=Depends(db)):
    """Marca a mensagem como vista. Só funciona para mensagens do próprio paciente."""
    msg = database.get(PatientMessage, message_id)
    if msg is None or msg.patient_id != pat.id:
        raise HTTPException(404, "Mensagem não encontrada.")
    if msg.read_at is None:
        msg.read_at = utcnow()
        database.commit()
    return {"id": msg.id, "read_at": msg.read_at.isoformat()}


@app.post("/sessions", dependencies=[Depends(check_key)])
async def upload_session(request: Request,
                         patient: str | None = Query(None, description="Só sem login (transição): código anónimo, ex.: P001"),
                         authorization: str | None = Header(default=None),
                         database=Depends(db)):
    """Recebe o .jsonl do Unity (corpo do pedido), analisa e guarda. Reenviar a mesma sessão é seguro.

    Com login, o paciente é SEMPRE o do token (ignora o que vem no ficheiro)."""
    token_code = bearer_code(authorization)
    if token_code is None and not anon_upload_allowed():
        raise HTTPException(401, "Falta o login (header Authorization: Bearer <token>).")
    body = await request.body()
    if not body:
        raise HTTPException(400, "Corpo vazio.")
    if len(body) > MAX_UPLOAD_BYTES:
        raise HTTPException(413, "Sessão demasiado grande.")

    # uid da sessão: o que o Unity gerou ou, em último caso, o hash do conteúdo
    try:
        meta = json.loads(body.split(b"\n", 1)[0])
    except json.JSONDecodeError:
        raise HTTPException(400, "A primeira linha não é JSON válido.")
    patient = token_code or patient or meta.get("patient")
    if not patient or not PATIENT_RE.match(patient):
        raise HTTPException(422, "Código de paciente inválido ou em falta (só letras, números, - e _).")
    uid = str(meta.get("uid") or hashlib.sha256(body).hexdigest()[:32])
    if not re.match(r"^[A-Za-z0-9_-]{1,64}$", uid):
        raise HTTPException(400, "uid inválido.")

    existing = database.scalar(select(ExerciseSession).where(ExerciseSession.uid == uid))
    if existing:
        return {"status": "already_exists", **summary(existing)}

    raw_path = os.path.join(RAW_DIR, f"{uid}.jsonl")
    with open(raw_path, "wb") as f:
        f.write(body)

    try:
        res = analyze(raw_path)
    except Exception as e:
        raise HTTPException(422, f"Erro na análise: {e}")

    pat = database.scalar(select(Patient).where(Patient.code == patient))
    if pat is None:
        pat = Patient(code=patient)
        database.add(pat)

    r = res["resumo"]
    cal = res.get("calibracao") or {}
    sess = ExerciseSession(
        uid=uid, patient=pat,
        exercise=res["exercise"], exercise_name=res.get("exercise_name"), joint=res["joint"],
        rest_threshold=res["limiares"]["repouso"], target_threshold=res["limiares"]["alvo"],
        calib_raw_rest=cal.get("raw_rest"), calib_raw_flex=cal.get("raw_flex"),
        started_at=parse_iso(meta.get("started_at")), duration_s=res["duracao_s"],
        n_frames=res["n_frames"], fps_real=res["fps_real"], frames_valid_pct=res["frames_validos_pct"],
        reps_goal=res.get("reps_objetivo"), reps_game=res.get("reps_jogo"),
        reps_total=r["total_reps"], reps_valid=r["reps_validas"], pct_valid=r["pct_validas"],
        rom_mean=r.get("rom", {}).get("media"), rom_max=r.get("rom", {}).get("max"),
        peak_mean=r.get("angulo_pico", {}).get("media"),
        rep_duration_mean=r.get("duracao_s", {}).get("media"),
        vel_max_mean=r.get("vel_max", {}).get("media"),
        warnings=res["avisos"], result_json=res, raw_file=raw_path,
    )
    for rep in res["repeticoes"]:
        sess.repetitions.append(Repetition(
            n=rep["n"], t_start=rep["t_inicio"], t_peak=rep["t_pico"], t_end=rep["t_fim"],
            duration_s=rep["duracao_s"], peak_angle=rep["angulo_pico"], rest_angle=rep["angulo_repouso"],
            rom=rep["rom"], vel_max=rep["vel_max"], reached_target=rep["atingiu_alvo"],
            returned_rest=rep["voltou_repouso"], valid=rep["valida"]))
    database.add(sess)
    database.commit()
    return {"status": "created", **summary(sess)}


@app.get("/patients", dependencies=[Depends(check_key)])
def list_patients(database=Depends(db)):
    pats = database.scalars(select(Patient).order_by(Patient.code)).all()
    return [{"code": p.code, "sessions": len(p.sessions),
             "last_session": p.sessions[-1].started_at if p.sessions else None} for p in pats]


@app.get("/patients/{code}/sessions", dependencies=[Depends(check_key)])
def patient_sessions(code: str, database=Depends(db)):
    pat = database.scalar(select(Patient).where(Patient.code == code))
    if pat is None:
        raise HTTPException(404, "Paciente não encontrado.")
    return [summary(s) for s in pat.sessions]


@app.get("/sessions/{uid}", dependencies=[Depends(check_key)])
def session_detail(uid: str, database=Depends(db)):
    s = database.scalar(select(ExerciseSession).where(ExerciseSession.uid == uid))
    if s is None:
        raise HTTPException(404, "Sessão não encontrada.")
    return {**summary(s), "repetitions": s.result_json["repeticoes"],
            "thresholds": {"rest": s.rest_threshold, "target": s.target_threshold}}


class Review(BaseModel):
    reviewed: bool = True
    specialist_notes: str | None = None


@app.patch("/sessions/{uid}/review", dependencies=[Depends(check_key)])
def review_session(uid: str, body: Review, database=Depends(db)):
    """O especialista marca a sessão como revista e deixa notas."""
    s = database.scalar(select(ExerciseSession).where(ExerciseSession.uid == uid))
    if s is None:
        raise HTTPException(404, "Sessão não encontrada.")
    s.reviewed = body.reviewed
    if body.specialist_notes is not None:
        s.specialist_notes = body.specialist_notes[:4000]
    database.commit()
    return summary(s)
