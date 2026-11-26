import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { supabase } from "../supabase.js";
import { fmtDate, num, sessionDate } from "../format.js";
import { ErrorBox, Kpi, Loading } from "../components/Status.jsx";

export default function Patients() {
  const [rows, setRows] = useState(null);
  const [error, setError] = useState(null);

  useEffect(() => {
    supabase
      .from("patients")
      .select("id, code, sessions(id, started_at, analyzed_at, reviewed, pct_valid, rom_mean)")
      .order("code")
      .then(({ data, error }) => (error ? setError(error) : setRows(data)));
  }, []);

  if (error) return <ErrorBox error={error} />;
  if (!rows) return <Loading />;

  const all = rows.flatMap((p) => p.sessions);
  const pending = all.filter((s) => !s.reviewed).length;

  return (
    <>
      <h1>Pacientes</h1>
      <div className="kpis">
        <Kpi label="Pacientes" value={rows.length} />
        <Kpi label="Sessões" value={all.length} />
        <Kpi label="Por rever" value={pending} hint={pending ? "sessões à espera da sua revisão" : "tudo revisto"} />
      </div>

      {rows.length === 0 ? (
        <div className="card empty">
          <p>Ainda não tem pacientes atribuídos.</p>
          <p className="muted small">Os pacientes aparecem aqui depois de serem associados à sua conta (ver <code>analysis/supabase/rls.sql</code>, bloco 5).</p>
        </div>
      ) : (
        <div className="card">
          <table>
            <thead>
              <tr><th>Paciente</th><th className="num">Sessões</th><th>Última sessão</th><th className="num">ROM médio (última)</th><th className="num">Por rever</th><th /></tr>
            </thead>
            <tbody>
              {rows.map((p) => {
                const ss = [...p.sessions].sort((a, b) => new Date(sessionDate(b)) - new Date(sessionDate(a)));
                const last = ss[0];
                const todo = ss.filter((s) => !s.reviewed).length;
                return (
                  <tr key={p.id}>
                    <td><Link to={`/pacientes/${p.code}`} className="strong">{p.code}</Link></td>
                    <td className="num">{ss.length}</td>
                    <td>{last ? fmtDate(sessionDate(last)) : "—"}</td>
                    <td className="num">{last ? num(last.rom_mean, 0, "°") : "—"}</td>
                    <td className="num">{todo ? <span className="badge warn">● {todo}</span> : <span className="muted">0</span>}</td>
                    <td className="num"><Link to={`/pacientes/${p.code}`}>Abrir →</Link></td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}
