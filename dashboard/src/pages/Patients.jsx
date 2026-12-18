import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { supabase } from "../supabase.js";
import { fmtDate, num, sessionDate } from "../format.js";
import { ErrorBox, Kpi, Loading, Stats } from "../components/Status.jsx";
import PatientForm, { ageOf } from "../components/PatientForm.jsx";

// Próximo código livre no formato P001, P002, ...
export function nextCode(codes) {
  const nums = codes.map((c) => /^P(\d+)$/i.exec(c)).filter(Boolean).map((m) => Number(m[1]));
  const n = (nums.length ? Math.max(...nums) : 0) + 1;
  return "P" + String(n).padStart(3, "0");
}

export default function Patients() {
  const [rows, setRows] = useState(null);
  const [error, setError] = useState(null);
  const [creating, setCreating] = useState(false);
  const navigate = useNavigate();

  useEffect(() => {
    supabase
      .from("patients")
      .select("id, code, birth_year, pin_updated_at, sessions(id, started_at, analyzed_at, reviewed, pct_valid, rom_mean), prescriptions(id, active)")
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

  if (error) return <ErrorBox error={error} />;
  if (!rows) return <Loading />;

  const all = rows.flatMap((p) => p.sessions);
  const pending = all.filter((s) => !s.reviewed).length;

  return (
    <>
      <div className="page-head">
        <div className="title-row">
          <h1>Pacientes</h1>
          {!creating && <button className="btn primary push" onClick={() => setCreating(true)}>Novo paciente</button>}
        </div>
      </div>

      {creating && (
        <section className="panel">
          <h2>Novo paciente</h2>
          <PatientForm creating initial={{ code: nextCode(rows.map((p) => p.code)) }}
            submitLabel="Criar paciente" onSubmit={createPatient} onCancel={() => setCreating(false)} />
        </section>
      )}

      <Stats>
        <Kpi label="Pacientes" value={rows.length} />
        <Kpi label="Sessões registadas" value={all.length} />
        <Kpi label="Sessões por rever" value={pending} hint={pending ? "à espera da sua revisão" : "tudo revisto"} />
      </Stats>

      {rows.length === 0 ? (
        <section className="panel empty">
          <p>Ainda não tem pacientes.</p>
          <p className="small">Crie o primeiro com o botão Novo paciente. O código é gerado automaticamente.</p>
        </section>
      ) : (
        <section className="panel">
          <table>
            <thead>
              <tr><th>Paciente</th><th className="num">Idade</th><th className="num">Exercícios</th><th>Acesso à app</th><th className="num">Sessões</th><th>Última sessão</th><th className="num">ROM médio</th><th>Revisão</th></tr>
            </thead>
            <tbody>
              {rows.map((p) => {
                const ss = [...p.sessions].sort((a, b) => new Date(sessionDate(b)) - new Date(sessionDate(a)));
                const last = ss[0];
                const todo = ss.filter((s) => !s.reviewed).length;
                return (
                  <tr key={p.id} className="row-link" onClick={() => navigate(`/pacientes/${p.code}`)}>
                    <td><Link to={`/pacientes/${p.code}`} className="code-link" onClick={(e) => e.stopPropagation()}>{p.code}</Link></td>
                    <td className="num">{p.birth_year ? `${ageOf(p.birth_year)} anos` : "—"}</td>
                    <td className="num">{p.prescriptions.filter((x) => x.active).length}</td>
                    <td>{p.pin_updated_at ? <span className="badge good">✓ Com PIN</span> : <span className="badge warn">● Sem PIN</span>}</td>
                    <td className="num">{ss.length}</td>
                    <td>{last ? fmtDate(sessionDate(last)) : <span className="muted">Nenhuma</span>}</td>
                    <td className="num">{last ? num(last.rom_mean, 0, "°") : "—"}</td>
                    <td>{todo ? <span className="badge warn">● {todo} por rever</span> : ss.length ? <span className="badge good">✓ Em dia</span> : <span className="muted">—</span>}</td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </section>
      )}
    </>
  );
}
