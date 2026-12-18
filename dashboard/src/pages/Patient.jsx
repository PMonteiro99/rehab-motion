import { useEffect, useMemo, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { supabase } from "../supabase.js";
import { fmtDate, jointName, num, sessionDate } from "../format.js";
import { ErrorBox, Loading, Reviewed } from "../components/Status.jsx";
import ProgressChart from "../components/ProgressChart.jsx";
import PatientForm, { ageOf } from "../components/PatientForm.jsx";
import AccessCard from "../components/AccessCard.jsx";
import PlanEditor from "../components/PlanEditor.jsx";
import MessageComposer from "../components/MessageComposer.jsx";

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
      if (!m.has(k)) m.set(k, { key: k, label: `${s.exercise_name || s.exercise} (${jointName(s.joint).toLowerCase()})` });
    });
    return [...m.values()];
  }, [sessions]);

  useEffect(() => { if (groups.length && !filter) setFilter(groups[0].key); }, [groups, filter]);

  if (error) return <ErrorBox error={error} />;
  if (patient === undefined || !sessions) return <Loading />;
  if (patient === null) return (
    <>
      <nav className="crumbs"><Link to="/">Pacientes</Link><span>/</span><span>{code}</span></nav>
      <section className="panel empty"><p>O paciente {code} não existe ou não está associado à sua conta.</p></section>
    </>
  );

  const shown = sessions.filter((s) => `${s.exercise}|${s.joint}` === filter);
  const age = ageOf(patient.birth_year);
  const bmi = patient.weight_kg && patient.height_cm ? patient.weight_kg / (patient.height_cm / 100) ** 2 : null;

  return (
    <>
      <div className="page-head">
        <nav className="crumbs"><Link to="/">Pacientes</Link><span>/</span><span>{code}</span></nav>
        <div className="title-row"><h1>Paciente {code}</h1></div>
        <p className="meta">
          <span>{age !== null ? `${age} anos` : "Idade por preencher"}</span>
          <span>{num(patient.weight_kg, 1, " kg")}</span>
          <span>{num(patient.height_cm, 0, " cm")}</span>
          {bmi ? <span>IMC {num(bmi, 1)}</span> : null}
        </p>
      </div>

      <div className="grid-2">
        <section className="panel">
          <h2>Dados do paciente</h2>
          <PatientForm key={patient.id} initial={patient} onSubmit={savePatient} />
        </section>
        <AccessCard patient={patient} onChanged={loadPatient} />
      </div>

      <section className="panel">
        <div className="panel-head">
          <h2>Plano de exercícios</h2>
          <p>Só os exercícios atribuídos aparecem na app. O ângulo inicial e o alvo são as duas pontas do movimento.</p>
        </div>
        <PlanEditor patientId={patient.id} />
      </section>

      {sessions.length === 0 ? (
        <section className="panel empty">
          <p>Ainda não há sessões registadas.</p>
          <p className="small">Aparecem aqui assim que o paciente fizer o primeiro exercício na app.</p>
        </section>
      ) : (
        <>
          <section className="panel">
            <div className="panel-head">
              <h2>Evolução da amplitude</h2>
              <div className="filters">
                <label className="field">
                  <span className="sr-only">Exercício</span>
                  <select value={filter} onChange={(e) => setFilter(e.target.value)} aria-label="Exercício">
                    {groups.map((g) => <option key={g.key} value={g.key}>{g.label}</option>)}
                  </select>
                </label>
              </div>
            </div>
            <ProgressChart sessions={shown} />
            <h3>Sessões</h3>
            <table>
              <thead>
                <tr><th>Data</th><th>Exercício</th><th className="num">Repetições válidas</th><th className="num">ROM médio</th><th className="num">ROM máx.</th><th className="num">Frames válidos</th><th>Revisão</th><th /></tr>
              </thead>
              <tbody>
                {[...shown].reverse().map((s) => (
                  <tr key={s.uid}>
                    <td>{fmtDate(sessionDate(s))}</td>
                    <td>{s.exercise_name || s.exercise}<div className="sub">{jointName(s.joint)}</div></td>
                    <td className="num">{s.reps_valid} de {s.reps_total}{s.reps_goal ? <div className="sub">objetivo {s.reps_goal}</div> : null}</td>
                    <td className="num">{num(s.rom_mean, 0, "°")}</td>
                    <td className="num">{num(s.rom_max, 0, "°")}</td>
                    <td className="num">{num(s.frames_valid_pct, 0, "%")}</td>
                    <td><div className="row" style={{ gap: "0.3rem" }}><Reviewed value={s.reviewed} />{s.warnings?.length ? <span className="badge warn" title={s.warnings.join("\n")}>⚠ {s.warnings.length} {s.warnings.length === 1 ? "aviso" : "avisos"}</span> : null}</div></td>
                    <td className="num"><Link to={`/sessoes/${s.uid}`}>Abrir sessão</Link></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>
        </>
      )}

      <section className="panel">
        <div className="panel-head">
          <h2>Mensagem para o paciente</h2>
          <p>Para uma mensagem sobre uma sessão concreta, abra a sessão.</p>
        </div>
        <MessageComposer patientId={patient.id} compact />
      </section>
    </>
  );
}
