import { useEffect, useMemo, useState } from "react";
import { Link, useParams, useSearchParams } from "react-router-dom";
import { Activity, ClipboardList, KeyRound, MessageSquareText } from "lucide-react";
import { supabase } from "../supabase.js";
import { fmtDate, jointName, num, relDay, sessionDate } from "../format.js";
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
  const [params, setParams] = useSearchParams();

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
  const lastSession = sessions.length ? sessions[sessions.length - 1] : null;
  const pending = sessions.filter((s) => !s.reviewed).length;

  const TABS = [
    { id: "evolucao", label: "Evolução", icon: Activity },
    { id: "plano", label: "Plano", icon: ClipboardList },
    { id: "mensagens", label: "Mensagens", icon: MessageSquareText },
    { id: "dados", label: "Dados e acesso", icon: KeyRound },
  ];
  const tab = TABS.some((t) => t.id === params.get("tab")) ? params.get("tab") : (sessions.length ? "evolucao" : "plano");
  const go = (id) => setParams({ tab: id }, { replace: true });
  function onTabKey(e, i) {
    if (e.key !== "ArrowRight" && e.key !== "ArrowLeft") return;
    const next = TABS[(i + (e.key === "ArrowRight" ? 1 : TABS.length - 1)) % TABS.length];
    go(next.id);
    document.getElementById(`tab-${next.id}`)?.focus();
  }

  return (
    <>
      <div className="page-head">
        <nav className="crumbs" aria-label="Caminho"><Link to="/">Pacientes</Link><span aria-hidden="true">/</span><span>{code}</span></nav>
        <div className="title-row">
          <h1>{code}</h1>
          {patient.pin_updated_at ? <span className="badge good">✓ Com acesso à app</span> : <span className="badge warn">● Sem PIN</span>}
          {pending > 0 && <span className="badge warn">● {pending} por rever</span>}
        </div>
        <p className="meta">
          <span>{age !== null ? `${age} anos` : "Idade por preencher"}</span>
          {patient.weight_kg ? <span>{num(patient.weight_kg, 1, " kg")}</span> : null}
          {patient.height_cm ? <span>{num(patient.height_cm, 0, " cm")}</span> : null}
          {bmi ? <span>IMC {num(bmi, 1)}</span> : null}
          <span>{lastSession ? `Última sessão ${relDay(sessionDate(lastSession))}` : "Ainda sem sessões"}</span>
        </p>
        {patient.notes && <p className="clinical-note">{patient.notes}</p>}
      </div>

      <div className="tabs" role="tablist" aria-label="Secções do paciente">
        {TABS.map((t, i) => (
          <button key={t.id} id={`tab-${t.id}`} role="tab" type="button" aria-selected={tab === t.id}
                  aria-controls={`panel-${t.id}`} tabIndex={tab === t.id ? 0 : -1}
                  onClick={() => go(t.id)} onKeyDown={(e) => onTabKey(e, i)}>
            <t.icon size={18} aria-hidden="true" />{t.label}
          </button>
        ))}
      </div>

      {tab === "evolucao" && (
        <div role="tabpanel" id="panel-evolucao" aria-labelledby="tab-evolucao" className="tabpanel">
          {sessions.length === 0 ? (
            <section className="panel empty">
              <p>Ainda não há sessões registadas.</p>
              <p className="small">Aparecem aqui assim que o paciente fizer o primeiro exercício na app.</p>
            </section>
          ) : (
            <section className="panel">
              <div className="panel-head">
                <h2>Amplitude por sessão</h2>
                <label className="field inline-select">
                  <span className="sr-only">Exercício</span>
                  <select value={filter} onChange={(e) => setFilter(e.target.value)}>
                    {groups.map((g) => <option key={g.key} value={g.key}>{g.label}</option>)}
                  </select>
                </label>
              </div>
              <ProgressChart sessions={shown} />
              <h3>Sessões</h3>
              <table>
                <thead>
                  <tr><th>Data</th><th className="num">Repetições válidas</th><th className="num">ROM médio</th><th className="num">ROM máx.</th><th className="num">Frames válidos</th><th className="num">FPS</th><th>Revisão</th><th /></tr>
                </thead>
                <tbody>
                  {[...shown].reverse().map((s) => (
                    <tr key={s.uid}>
                      <td>{fmtDate(sessionDate(s))}<div className="sub">{relDay(sessionDate(s))}</div></td>
                      <td className="num">{s.reps_valid} de {s.reps_total}{s.reps_goal ? <div className="sub">objetivo {s.reps_goal}</div> : null}</td>
                      <td className="num">{num(s.rom_mean, 0, "°")}</td>
                      <td className="num">{num(s.rom_max, 0, "°")}</td>
                      <td className="num">{num(s.frames_valid_pct, 0, "%")}</td>
                      <td className="num">{s.fps_real != null && s.fps_real < 20
                        ? <span className="badge warn" title="Deteção lenta: resultados menos fiáveis (computador sem carregador?)">⚠ {num(s.fps_real, 0)}</span>
                        : num(s.fps_real, 0)}</td>
                      <td><div className="row tight"><Reviewed value={s.reviewed} />{s.warnings?.length ? <span className="badge warn" title={s.warnings.join("\n")}>⚠ {s.warnings.length === 1 ? "1 aviso" : `${s.warnings.length} avisos`}</span> : null}</div></td>
                      <td className="num"><Link to={`/sessoes/${s.uid}`} className="btn ghost small-btn">Abrir</Link></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
          )}
        </div>
      )}

      {tab === "plano" && (
        <section role="tabpanel" id="panel-plano" aria-labelledby="tab-plano" className="panel tabpanel">
          <div className="panel-head">
            <h2>Plano de exercícios</h2>
            <p>Só os exercícios atribuídos aparecem na app. O ângulo inicial e o alvo são as duas pontas do movimento.</p>
          </div>
          <PlanEditor patientId={patient.id} />
        </section>
      )}

      {tab === "mensagens" && (
        <section role="tabpanel" id="panel-mensagens" aria-labelledby="tab-mensagens" className="panel tabpanel narrow">
          <div className="panel-head">
            <h2>Mensagem para o paciente</h2>
            <p>Aparece na app quando o paciente entrar. Para comentar uma sessão concreta, abra a sessão.</p>
          </div>
          <MessageComposer patientId={patient.id} />
        </section>
      )}

      {tab === "dados" && (
        <div role="tabpanel" id="panel-dados" aria-labelledby="tab-dados" className="grid-2 tabpanel">
          <section className="panel">
            <h2>Dados do paciente</h2>
            <PatientForm key={patient.id} initial={patient} onSubmit={savePatient} />
          </section>
          <AccessCard patient={patient} onChanged={loadPatient} />
        </div>
      )}
    </>
  );
}
