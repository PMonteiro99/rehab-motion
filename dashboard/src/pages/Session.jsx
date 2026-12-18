import { useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { supabase } from "../supabase.js";
import { fmtDate, jointName, num, sessionDate } from "../format.js";
import { ErrorBox, Kpi, Loading, Reviewed, Stats, Valid } from "../components/Status.jsx";
import MessageComposer from "../components/MessageComposer.jsx";
import AngleChart from "../components/AngleChart.jsx";

export default function Session() {
  const { uid } = useParams();
  const [s, setS] = useState(null);
  const [error, setError] = useState(null);
  const [notes, setNotes] = useState("");
  const [reviewed, setReviewed] = useState(false);
  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(null);

  useEffect(() => {
    supabase
      .from("sessions")
      .select("*, patients(id, code), repetitions(*)")
      .eq("uid", uid)
      .maybeSingle()
      .then(({ data, error }) => {
        if (error) return setError(error);
        if (!data) return setError(new Error("Sessão não encontrada ou sem acesso."));
        data.repetitions.sort((a, b) => a.n - b.n);
        setS(data); setNotes(data.specialist_notes || ""); setReviewed(data.reviewed);
      });
  }, [uid]);

  async function save(e) {
    e.preventDefault();
    setSaving(true); setSaved(null);
    const { error } = await supabase.from("sessions")
      .update({ specialist_notes: notes || null, reviewed })
      .eq("uid", uid);
    setSaving(false);
    if (error) return setSaved({ ok: false, msg: error.message });
    setS({ ...s, specialist_notes: notes, reviewed });
    setSaved({ ok: true, msg: "✓ Notas guardadas" });
  }

  if (error) return <ErrorBox error={error} />;
  if (!s) return <Loading />;

  const res = s.result_json || {};
  const reps = s.repetitions;
  const code = s.patients?.code;

  return (
    <>
      <div className="page-head">
        <nav className="crumbs">
          <Link to="/">Pacientes</Link><span>/</span><Link to={`/pacientes/${code}`}>{code}</Link><span>/</span><span>Sessão</span>
        </nav>
        <div className="title-row">
          <h1>{s.exercise_name || s.exercise}</h1>
          <Reviewed value={s.reviewed} />
        </div>
        <p className="meta">
          <span>Paciente {code}</span>
          <span>{jointName(s.joint)}</span>
          <span>{fmtDate(sessionDate(s))}</span>
          <span>{num(s.duration_s, 0, " s")} de duração</span>
        </p>
      </div>

      <Stats>
        <Kpi label="Repetições válidas" value={`${s.reps_valid} de ${s.reps_total}`} hint={s.reps_goal ? `objetivo ${s.reps_goal}` : null} />
        <Kpi label="ROM médio" value={num(s.rom_mean, 0, "°")} hint={`máximo ${num(s.rom_max, 0, "°")}`} />
        <Kpi label="Ângulo de pico médio" value={num(s.peak_mean, 0, "°")} />
        <Kpi label="Duração média por repetição" value={num(s.rep_duration_mean, 1, " s")} />
      </Stats>

      {s.warnings?.length > 0 && (
        <section className="panel warn" role="note">
          <strong>⚠ Avisos da análise</strong>
          <ul className="warnlist">{s.warnings.map((w, i) => <li key={i}>{w}</li>)}</ul>
        </section>
      )}

      <section className="panel">
        <h2>Ângulo ao longo da sessão</h2>
        <AngleChart serie={res.serie} reps={reps} rest={s.rest_threshold} target={s.target_threshold} />
      </section>

      <div className="grid-2">
        <div className="stack">
          <section className="panel">
            <h2>Repetições</h2>
            {reps.length === 0 ? <p className="muted">Não foi detetada nenhuma repetição.</p> : (
              <table>
                <thead><tr><th className="num">N.º</th><th className="num">Pico</th><th className="num">ROM</th><th className="num">Duração</th><th className="num">Vel. máx.</th><th>Resultado</th></tr></thead>
                <tbody>
                  {reps.map((r) => (
                    <tr key={r.n}>
                      <td className="num">{r.n}</td>
                      <td className="num">{num(r.peak_angle, 0, "°")}</td>
                      <td className="num">{num(r.rom, 0, "°")}</td>
                      <td className="num">{num(r.duration_s, 1, " s")}</td>
                      <td className="num">{num(r.vel_max, 0, "°/s")}</td>
                      <td><Valid value={r.valid} />
                        {!r.valid && <div className="sub">{!r.reached_target ? "Não atingiu o alvo" : !r.returned_rest ? "Não voltou ao repouso" : ""}</div>}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>

          <section className="panel">
            <h2>Qualidade da captação</h2>
            <dl className="facts">
              <dt>Frames válidos</dt><dd>{num(s.frames_valid_pct, 0, "%")}</dd>
              <dt>FPS real da deteção</dt><dd>{num(s.fps_real, 1)}{s.fps_real != null && s.fps_real < 20 ? " ⚠ baixo (portátil ligado à tomada?)" : ""}</dd>
              <dt>Calibração</dt><dd>{s.calib_raw_rest != null ? `${num(s.calib_raw_rest, 0, "°")} esticado, ${num(s.calib_raw_flex, 0, "°")} dobrado` : "Não aplicável"}</dd>
              <dt>Repetições contadas pelo jogo</dt><dd>{s.reps_game ?? "—"}</dd>
            </dl>
          </section>
        </div>

        <div className="stack">
          <section className="panel">
            <div className="panel-head">
              <h2>Notas clínicas</h2>
              <p>Só o especialista vê.</p>
            </div>
            <form onSubmit={save} className="stack">
              <label className="field">
                <span className="sr-only">Notas clínicas</span>
                <textarea rows={5} maxLength={4000} placeholder="Observações sobre esta sessão"
                          value={notes} onChange={(e) => setNotes(e.target.value)} />
              </label>
              <label className="check">
                <input type="checkbox" checked={reviewed} onChange={(e) => setReviewed(e.target.checked)} />
                Sessão revista
              </label>
              <div className="row">
                <button className="btn primary" disabled={saving}>{saving ? "A guardar…" : "Guardar notas"}</button>
                {saved && <span className={saved.ok ? "inline-msg ok" : "inline-msg error"} role="status">{saved.msg}</span>}
              </div>
            </form>
          </section>

          <section className="panel">
            <div className="panel-head">
              <h2>Mensagem para o paciente</h2>
              <p>Aparece na app do paciente.</p>
            </div>
            {s.patients?.id
              ? <MessageComposer patientId={s.patients.id} sessionUid={s.uid} exerciseName={s.exercise_name || s.exercise} />
              : <p className="muted">Não foi possível identificar o paciente desta sessão.</p>}
          </section>
        </div>
      </div>
    </>
  );
}
