import { useEffect, useMemo, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { AlertTriangle, ArrowDownRight, ArrowUpRight, CheckCircle2, Search, UserPlus } from "lucide-react";
import { supabase } from "../supabase.js";
import { jointName, num, relDay, sessionDate } from "../format.js";
import { ErrorBox, Loading } from "../components/Status.jsx";
import PatientForm, { ageOf } from "../components/PatientForm.jsx";

// Próximo código livre no formato P001, P002, ...
export function nextCode(codes) {
  const nums = codes.map((c) => /^P(\d+)$/i.exec(c)).filter(Boolean).map((m) => Number(m[1]));
  const n = (nums.length ? Math.max(...nums) : 0) + 1;
  return "P" + String(n).padStart(3, "0");
}

const SESSION_COLS = "uid, exercise, exercise_name, joint, started_at, analyzed_at, reviewed, reps_valid, reps_total, rom_mean, warnings";

export default function Patients() {
  const [rows, setRows] = useState(null);
  const [error, setError] = useState(null);
  const [creating, setCreating] = useState(false);
  const [query, setQuery] = useState("");
  const navigate = useNavigate();

  useEffect(() => {
    supabase
      .from("patients")
      .select(`id, code, birth_year, pin_updated_at, sessions(${SESSION_COLS}), prescriptions(id, active)`)
      .order("code")
      .then(({ data, error }) => (error ? setError(error) : setRows(data)));
  }, []);

  async function createPatient(values) {
    const { data: u } = await supabase.auth.getUser();
    const { error } = await supabase.from("patients").insert({ ...values, specialist_id: u.user.id });
    if (error) return error.code === "23505" ? `Já existe um paciente com o código ${values.code}.` : error.message;
    navigate(`/pacientes/${values.code}`);
    return null;
  }

  const pending = useMemo(() => (rows || [])
    .flatMap((p) => p.sessions.filter((s) => !s.reviewed).map((s) => ({ ...s, code: p.code })))
    .sort((a, b) => new Date(sessionDate(b)) - new Date(sessionDate(a))), [rows]);

  if (error) return <ErrorBox error={error} />;
  if (!rows) return <Loading />;

  const q = query.trim().toUpperCase();
  const shown = q ? rows.filter((p) => p.code.toUpperCase().includes(q)) : rows;

  return (
    <>
      <div className="page-head">
        <div className="title-row">
          <h1>Pacientes</h1>
          {!creating && (
            <button className="btn primary push" onClick={() => setCreating(true)}>
              <UserPlus size={18} aria-hidden="true" /> Novo paciente
            </button>
          )}
        </div>
      </div>

      {creating && (
        <section className="panel">
          <h2>Novo paciente</h2>
          <PatientForm creating initial={{ code: nextCode(rows.map((p) => p.code)) }}
            submitLabel="Criar paciente" onSubmit={createPatient} onCancel={() => setCreating(false)} />
        </section>
      )}

      <section className="panel queue" aria-labelledby="queue-title">
        <div className="panel-head">
          <h2 id="queue-title">Para rever <span className="count">{pending.length}</span></h2>
          <p>Sessões que os pacientes fizeram e que ainda não viu.</p>
        </div>
        {pending.length === 0 ? (
          <p className="all-clear"><CheckCircle2 size={20} aria-hidden="true" /> Está tudo revisto.</p>
        ) : (
          <ul className="queue-list">
            {pending.slice(0, 6).map((s) => {
              const ok = s.reps_total > 0 && s.reps_valid === s.reps_total;
              return (
                <li key={s.uid}>
                  <Link to={`/sessoes/${s.uid}`} className="queue-item">
                    <span className="queue-code">{s.code}</span>
                    <span className="queue-main">
                      <strong>{s.exercise_name || s.exercise}</strong>
                      <span className="sub">{jointName(s.joint)}, {relDay(sessionDate(s))}</span>
                    </span>
                    <span className={ok ? "queue-reps ok" : "queue-reps"}>
                      <strong className="num">{s.reps_valid}/{s.reps_total}</strong>
                      <span className="sub">repetições válidas</span>
                    </span>
                    <span className="queue-flags">
                      {s.warnings?.length ? <span className="badge warn"><AlertTriangle size={13} aria-hidden="true" />{s.warnings.length === 1 ? "1 aviso" : `${s.warnings.length} avisos`}</span> : null}
                    </span>
                    <span className="queue-go">Rever</span>
                  </Link>
                </li>
              );
            })}
          </ul>
        )}
        {pending.length > 6 && <p className="muted small">E mais {pending.length - 6}. Abra o paciente para ver todas.</p>}
      </section>

      <section className="panel" aria-labelledby="list-title">
        <div className="panel-head">
          <h2 id="list-title">Todos os pacientes <span className="count">{rows.length}</span></h2>
          {rows.length > 5 && (
            <label className="search">
              <Search size={18} aria-hidden="true" />
              <span className="sr-only">Procurar paciente pelo código</span>
              <input value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Procurar código" />
            </label>
          )}
        </div>

        {rows.length === 0 ? (
          <div className="empty">
            <p>Ainda não tem pacientes.</p>
            <p className="small">Crie o primeiro com o botão Novo paciente. O código é gerado automaticamente.</p>
          </div>
        ) : (
          <table>
            <thead>
              <tr>
                <th>Paciente</th><th className="num">Idade</th><th className="num">Plano</th><th>Acesso à app</th>
                <th>Última sessão</th><th className="num">ROM médio</th><th>Evolução</th>
              </tr>
            </thead>
            <tbody>
              {shown.map((p) => {
                const ss = [...p.sessions].sort((a, b) => new Date(sessionDate(b)) - new Date(sessionDate(a)));
                const last = ss[0];
                const prev = last && ss.find((s, i) => i > 0 && s.exercise === last.exercise && s.joint === last.joint);
                const delta = last && prev && last.rom_mean != null && prev.rom_mean != null ? last.rom_mean - prev.rom_mean : null;
                const plan = p.prescriptions.filter((x) => x.active).length;
                return (
                  <tr key={p.id} className="row-link" tabIndex={0} onClick={() => navigate(`/pacientes/${p.code}`)}
                      onKeyDown={(e) => { if (e.key === "Enter") navigate(`/pacientes/${p.code}`); }}>
                    <td><Link to={`/pacientes/${p.code}`} className="code-link" onClick={(e) => e.stopPropagation()}>{p.code}</Link></td>
                    <td className="num">{p.birth_year ? `${ageOf(p.birth_year)} anos` : "—"}</td>
                    <td className="num">{plan ? `${plan} ${plan === 1 ? "exercício" : "exercícios"}` : <span className="muted">Sem plano</span>}</td>
                    <td>{p.pin_updated_at ? <span className="badge good">✓ Com PIN</span> : <span className="badge warn">● Sem PIN</span>}</td>
                    <td>{last ? <>{relDay(sessionDate(last))}<div className="sub">{last.exercise_name || last.exercise}</div></> : <span className="muted">Nenhuma</span>}</td>
                    <td className="num">{last ? num(last.rom_mean, 0, "°") : "—"}</td>
                    <td>{delta == null ? <span className="muted">—</span>
                      : delta >= 0
                        ? <span className="trend up"><ArrowUpRight size={16} aria-hidden="true" />+{num(delta, 0, "°")}</span>
                        : <span className="trend down"><ArrowDownRight size={16} aria-hidden="true" />{num(delta, 0, "°")}</span>}</td>
                  </tr>
                );
              })}
              {shown.length === 0 && <tr><td colSpan={7} className="muted">Nenhum paciente com “{query}”.</td></tr>}
            </tbody>
          </table>
        )}
      </section>
    </>
  );
}
