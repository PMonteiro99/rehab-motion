"""Modelo da base de dados (SQLAlchemy).

Desenvolvimento: SQLite (ficheiro rehabmotion.db, sem instalar nada).
Produção:        Supabase (PostgreSQL) -> definir RM_DATABASE_URL no ficheiro
                 analysis/.env (ver .env.example). As regras de acesso dos
                 especialistas (RLS) estão em analysis/supabase/rls.sql.

Privacidade (RGPD): os pacientes são identificados apenas por um CÓDIGO
anónimo (ex.: P001). Nomes e contactos ficam fora desta base de dados.
"""
import os
from datetime import datetime, timezone

from sqlalchemy import (JSON, Boolean, DateTime, Float, ForeignKey, Integer, String,
                        UniqueConstraint, create_engine, func, inspect, text, true)
from sqlalchemy.orm import DeclarativeBase, Mapped, mapped_column, relationship, sessionmaker

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_URL = "sqlite:///" + os.path.join(HERE, "..", "data", "rehabmotion.db")
DATABASE_URL = os.environ.get("RM_DATABASE_URL", DEFAULT_URL)


def utcnow():
    return datetime.now(timezone.utc)


class Base(DeclarativeBase):
    pass


class Patient(Base):
    __tablename__ = "patients"

    id: Mapped[int] = mapped_column(primary_key=True)
    code: Mapped[str] = mapped_column(String(32), unique=True, index=True)  # ex.: P001
    # Especialista responsável (id do utilizador no Supabase Auth). Define quem vê o paciente.
    specialist_id: Mapped[str | None] = mapped_column(String(36), index=True)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow,
                                                 server_default=func.now())

    # Dados clínicos básicos (definidos pelo especialista no dashboard).
    # Ano de nascimento em vez de data completa: chega para a idade e expõe menos (RGPD).
    birth_year: Mapped[int | None]
    weight_kg: Mapped[float | None]
    height_cm: Mapped[float | None]
    notes: Mapped[str | None] = mapped_column(String(4000))

    # Acesso à app: PIN de 6 dígitos guardado só como hash bcrypt (gerado pela função
    # set_patient_pin no Supabase). Nunca é legível pelo dashboard.
    pin_hash: Mapped[str | None] = mapped_column(String(100))
    pin_updated_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))

    sessions: Mapped[list["ExerciseSession"]] = relationship(
        back_populates="patient", order_by="ExerciseSession.started_at")
    prescriptions: Mapped[list["Prescription"]] = relationship(
        back_populates="patient", cascade="all, delete-orphan")


class Exercise(Base):
    """Catálogo de exercícios. code = nome do asset ExerciseDefinition no Unity (ex.: FlexaoCotovelo)."""
    __tablename__ = "exercises"

    code: Mapped[str] = mapped_column(String(64), primary_key=True)
    name: Mapped[str] = mapped_column(String(128))
    joint: Mapped[str] = mapped_column(String(32))
    default_start_angle: Mapped[float]
    default_target_angle: Mapped[float]
    default_reps: Mapped[int] = mapped_column(Integer, default=10, server_default="10")
    active: Mapped[bool] = mapped_column(Boolean, default=True, server_default=true())


class Prescription(Base):
    """Plano: um exercício atribuído a um paciente, com os valores definidos pelo especialista.

    start_angle / target_angle são as duas pontas do movimento (ex.: cotovelo 160° -> 60°).
    """
    __tablename__ = "prescriptions"
    __table_args__ = (UniqueConstraint("patient_id", "exercise_code", name="uq_prescription_patient_exercise"),)

    id: Mapped[int] = mapped_column(primary_key=True)
    patient_id: Mapped[int] = mapped_column(ForeignKey("patients.id", ondelete="CASCADE"), index=True)
    exercise_code: Mapped[str] = mapped_column(ForeignKey("exercises.code"))
    reps: Mapped[int]
    start_angle: Mapped[float]
    target_angle: Mapped[float]
    active: Mapped[bool] = mapped_column(Boolean, default=True, server_default=true())
    updated_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow,
                                                 onupdate=utcnow, server_default=func.now())

    patient: Mapped[Patient] = relationship(back_populates="prescriptions")
    exercise: Mapped[Exercise] = relationship()


class PatientMessage(Base):
    """Mensagem curta do especialista para o paciente (aparece na app no próximo login).

    kind: "elogio" | "melhorar" | "lembrete". read_at fica preenchido quando o paciente a vê.
    """
    __tablename__ = "patient_messages"

    id: Mapped[int] = mapped_column(primary_key=True)
    patient_id: Mapped[int] = mapped_column(ForeignKey("patients.id", ondelete="CASCADE"), index=True)
    specialist_id: Mapped[str | None] = mapped_column(String(36))
    session_uid: Mapped[str | None] = mapped_column(String(64))   # sessão a que se refere (opcional)
    kind: Mapped[str] = mapped_column(String(16), default="elogio", server_default="elogio")
    body: Mapped[str] = mapped_column(String(500))
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow,
                                                 server_default=func.now())
    read_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))

    patient: Mapped[Patient] = relationship()


class ExerciseSession(Base):
    __tablename__ = "sessions"

    id: Mapped[int] = mapped_column(primary_key=True)
    uid: Mapped[str] = mapped_column(String(64), unique=True, index=True)  # gerado no Unity
    patient_id: Mapped[int] = mapped_column(ForeignKey("patients.id"), index=True)

    # Exercício
    exercise: Mapped[str] = mapped_column(String(64))
    exercise_name: Mapped[str | None] = mapped_column(String(128))
    joint: Mapped[str] = mapped_column(String(32))
    rest_threshold: Mapped[float]
    target_threshold: Mapped[float]
    calib_raw_rest: Mapped[float | None]
    calib_raw_flex: Mapped[float | None]

    # Execução
    started_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    duration_s: Mapped[float]
    n_frames: Mapped[int]
    fps_real: Mapped[float | None]
    frames_valid_pct: Mapped[float]

    # Resultados
    reps_goal: Mapped[int | None]
    reps_game: Mapped[int | None]
    reps_total: Mapped[int]
    reps_valid: Mapped[int]
    pct_valid: Mapped[float]
    rom_mean: Mapped[float | None]
    rom_max: Mapped[float | None]
    peak_mean: Mapped[float | None]
    rep_duration_mean: Mapped[float | None]
    vel_max_mean: Mapped[float | None]
    warnings: Mapped[list] = mapped_column(JSON, default=list)
    result_json: Mapped[dict] = mapped_column(JSON)   # resultado completo da análise

    # Ficheiro original (permite reanalisar se a fórmula mudar)
    raw_file: Mapped[str] = mapped_column(String(512))
    analyzed_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)

    # Espaço para o especialista
    specialist_notes: Mapped[str | None] = mapped_column(String(4000))
    reviewed: Mapped[bool] = mapped_column(Boolean, default=False)

    patient: Mapped[Patient] = relationship(back_populates="sessions")
    repetitions: Mapped[list["Repetition"]] = relationship(
        back_populates="session", cascade="all, delete-orphan", order_by="Repetition.n")


class Repetition(Base):
    __tablename__ = "repetitions"

    id: Mapped[int] = mapped_column(primary_key=True)
    session_id: Mapped[int] = mapped_column(ForeignKey("sessions.id"), index=True)
    n: Mapped[int]
    t_start: Mapped[float]
    t_peak: Mapped[float]
    t_end: Mapped[float]
    duration_s: Mapped[float]
    peak_angle: Mapped[float]
    rest_angle: Mapped[float]
    rom: Mapped[float]
    vel_max: Mapped[float]
    reached_target: Mapped[bool]
    returned_rest: Mapped[bool]
    valid: Mapped[bool]

    session: Mapped[ExerciseSession] = relationship(back_populates="repetitions")


if DATABASE_URL.startswith("sqlite:///"):
    os.makedirs(os.path.dirname(os.path.abspath(DATABASE_URL[len("sqlite:///"):])), exist_ok=True)

if DATABASE_URL.startswith("postgres://"):  # formato copiado do Supabase
    DATABASE_URL = "postgresql+psycopg://" + DATABASE_URL[len("postgres://"):]
elif DATABASE_URL.startswith("postgresql://"):
    DATABASE_URL = "postgresql+psycopg://" + DATABASE_URL[len("postgresql://"):]

engine = create_engine(DATABASE_URL, pool_pre_ping=True, connect_args=(
    {"check_same_thread": False} if DATABASE_URL.startswith("sqlite") else {}))
SessionLocal = sessionmaker(bind=engine, expire_on_commit=False)


# Colunas acrescentadas depois da 1.ª versão: bases já existentes (SQLite local ou Supabase)
# recebem-nas automaticamente ao arrancar a API.
_NEW_PATIENT_COLUMNS = {
    "specialist_id": "VARCHAR(36)",
    "birth_year": "INTEGER",
    "weight_kg": "FLOAT",
    "height_cm": "FLOAT",
    "notes": "VARCHAR(4000)",
    "pin_hash": "VARCHAR(100)",
    "pin_updated_at": "TIMESTAMP WITH TIME ZONE",
}


def init_db(bind=None):
    bind = bind or engine
    Base.metadata.create_all(bind)
    cols = {c["name"] for c in inspect(bind).get_columns("patients")}
    with bind.begin() as conn:
        for name, sqltype in _NEW_PATIENT_COLUMNS.items():
            if name not in cols:
                if bind.dialect.name == "sqlite":
                    sqltype = sqltype.replace(" WITH TIME ZONE", "")
                conn.execute(text(f"ALTER TABLE patients ADD COLUMN {name} {sqltype}"))
