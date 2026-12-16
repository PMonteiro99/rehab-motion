import { useEffect, useMemo, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { supabase } from "../supabase.js";
import { fmtDate, jointName, num, sessionDate } from "../format.js";
import { ErrorBox, Loading, Reviewed } from "../components/Status.jsx";
import ProgressChart from "../components/ProgressChart.jsx";
import PatientForm, { ageOf } from "../components/PatientForm.jsx";
import AccessCard from "../components/AccessCard.jsx";
import PlanEditor from "../components/PlanEditor.jsx";

const PATIENT_COLS = "id, code, birth_year, weight_kg, height_cm, notes, pin_updated_at";

export default function Patient() {
  const { code } = useParams();
  const [patient, setPatient] = useState(undefined);   // undefined = a carregar, null = não existe
  const [sessions, setSessions] = useState(null);
  const [error, setError] = useState(null);
  const [filter, setFilter] = useState("");

  const loadPatient = () =>
    supabase.from("patients").select(PATIENT_COLS).eq("code", code).maybeSingle()
      .then(({ data, error }) => (error ? setError(error) : setPatient(data)));

  async function savePatient(values) {
    const { data, error } = await supabase.from("patients").update(values).eq("id", patient.id).select(PATIENT_COLS).single();
    if (error) return error.message;
    setPatient(data);
    return null;
  }

  useEffect(() => { loadPatient(); }, [code]); // eslint-disable-line react-hooks/exhaustive-deps

  useEffect(() => {
    supabase
      .from("sessions")
      .select("uid, exercise, exercise_name, joint, started_at, analyzed_at, duration_s, reps_goal, reps_total, reps_valid, pct_valid, rom_mean, rom_max, frames_valid_pct, fps_real, reviewed, warnings, patients!inner(code)")
      .eq("patients.code", code)
      .then(({ data, error }) => {
        if (error) return setError(error);
        data.sort((a, b) => new Date(sessionDate(a)) - new Date(sessionDate(b)));
        setSessions(data);
      });
  }, [code]);

  // Exercício + articulação: só faz sentido comparar sessões do mesmo tipo
  const groups = useMemo(() => {
    if (!sessions) return [];
    const m = new Map();
    sessions.forEach((s) => {
      const k = `${s.exercise}|${s.joint}`;
      if (!m.has(k)) m.set(k, { key: k, label: `${s.exercise_name || s.exercise} · ${jointName(s.joint)}` });
    });
    return [...m.values()];
  }, [sessions]);

  useEffect(() => { if (groups.length && !filter) setFilter(groups[0].key); }, [groups, filter]);

  if (error) return <ErrorBox error={error} />;
  if (patient === undefined || !sessions) return <Loading />;
  if (patient === null) return (
    <>
      <div className="crumbs"><Link to="/">Pacientes</Link> / {code}</div>
      <div className="card empty"><p>Paciente {code} não encontrado (ou não está associado à sua conta).</p></div>
    </>
  );

  const shown = sessions.filter((s) => `${s.exercise}|${s.joint}` === filter);
  const age = ageOf(patient.birth_year);
  const bmi = patient.weight_kg && patient.height_cm ? patient.weight_kg / (patient.height_cm / 100) ** 2 : null;

  return (
    <>
      <div className="crumbs"><Link to="/">Pacientes</Link> / {code}</div>
      <h1>Paciente {code}</h1>
      <p className="muted small">
        {age !== null ? `${age} anos` : "Idade —"} · {num(patient.weight_kg, 1, " kg")} · {num(patient.height_cm, 0, " cm")}
        {bmi ? ` · IMC ${num(bmi, 1)}` : ""}
      </p>

      <div className="grid-2">
        <div className="card">
          <h2>Dados do paciente</h2>
          <PatientForm key={patient.id} initial={patient} onSubmit={savePatient} />
        </div>
        <AccessCard patient={patient} onChanged={loadPatient} />
      </div>

      <div className="card" style={{ marginTop: "1.2rem" }}>
        <h2>Plano de exercícios</h2>
        <p className="muted small">Só os exercícios atribuídos aparecem na app do paciente. O ângulo inicial e o alvo são as duas pontas do movimento.</p>
        <PlanEditor patientId={patient.id} />
      </div>

      {sessions.length === 0 ? (
        <div className="card empty"><p>Sem sessões registadas.</p></div>
      ) : (
        <>
          <div className="filters">
            <label>Exercício
              <select value={filter} onChange={(e) => setFilter(e.target.value)}>
                {groups.map((g) => <option key={g.key} value={g.key}>{g.label}</option>)}
              </select>
            </label>
          </div>

          <div className="card">
            <h2>Evolução da amplitude (ROM médio por sessão)</h2>
            <ProgressChart sessions={shown} />
          </div>

          <div className="card">
            <h2>Sessões</h2>
            <table>
              <thead>
                <tr><th>Data</th><th>Exercício</th><th className="num">Repetições válidas</th><th className="num">ROM médio</th><th className="num">ROM máx.</th><th className="num">Frames válidos</th><th>Estado</th><th /></tr>
              </thead>
              <tbody>
                {[...shown].reverse().map((s) => (
                  <tr key={s.uid}>
                    <td>{fmtDate(sessionDate(s))}</td>
                    <td>{s.exercise_name || s.exercise}<div className="muted small">{jointName(s.joint)}</div></td>
                    <td className="num">{s.reps_valid}/{s.reps_total}{s.reps_goal ? <span className="muted small"> (obj. {s.reps_goal})</span> : null}</td>
                    <td className="num">{num(s.rom_mean, 0, "°")}</td>
                    <td className="num">{num(s.rom_max, 0, "°")}</td>
                    <td className="num">{num(s.frames_valid_pct, 0, "%")}</td>
                    <td><Reviewed value={s.reviewed} />{s.warnings?.length ? <span className="badge warn" title={s.warnings.join("\n")}>⚠ {s.warnings.length}</span> : null}</td>
                    <td className="num"><Link to={`/sessoes/${s.uid}`}>Ver →</Link></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </>
  );
}
