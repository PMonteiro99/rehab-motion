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
                        create_engine)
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
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)

    sessions: Mapped[list["ExerciseSession"]] = relationship(
        back_populates="patient", order_by="ExerciseSession.started_at")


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


def init_db():
    Base.metadata.create_all(engine)
    # Bases criadas antes da coluna specialist_id (ex.: o SQLite local) -> acrescentá-la
    from sqlalchemy import inspect, text
    cols = [c["name"] for c in inspect(engine).get_columns("patients")]
    if "specialist_id" not in cols:
        with engine.begin() as conn:
            conn.execute(text("ALTER TABLE patients ADD COLUMN specialist_id VARCHAR(36)"))
