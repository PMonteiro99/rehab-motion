import { useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { supabase } from "../supabase.js";
import { fmtDate, jointName, num, sessionDate } from "../format.js";
import { ErrorBox, Kpi, Loading, Reviewed, Valid } from "../components/Status.jsx";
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
      .select("*, patients(code), repetitions(*)")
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
    setSaved({ ok: true, msg: "Guardado." });
  }

  if (error) return <ErrorBox error={error} />;
  if (!s) return <Loading />;

  const res = s.result_json || {};
  const reps = s.repetitions;
  const code = s.patients?.code;

  return (
    <>
      <div className="crumbs"><Link to="/">Pacientes</Link> / <Link to={`/pacientes/${code}`}>{code}</Link> / Sessão</div>
      <div className="title-row">
        <h1>{s.exercise_name || s.exercise} <span className="muted">· {jointName(s.joint)}</span></h1>
        <Reviewed value={s.reviewed} />
      </div>
      <p className="muted">{code} · {fmtDate(sessionDate(s))} · {num(s.duration_s, 0, " s")}</p>

      <div className="kpis">
        <Kpi label="Repetições válidas" value={`${s.reps_valid}/${s.reps_total}`} hint={s.reps_goal ? `objetivo: ${s.reps_goal}` : null} />
        <Kpi label="ROM médio" value={num(s.rom_mean, 0, "°")} hint={`máx. ${num(s.rom_max, 0, "°")}`} />
        <Kpi label="Ângulo de pico médio" value={num(s.peak_mean, 0, "°")} />
        <Kpi label="Duração média / rep." value={num(s.rep_duration_mean, 1, " s")} />
      </div>

      {s.warnings?.length > 0 && (
        <div className="card warnbox">
          <strong>⚠ Avisos da análise</strong>
          <ul>{s.warnings.map((w, i) => <li key={i}>{w}</li>)}</ul>
        </div>
      )}

      <div className="card">
        <h2>Ângulo ao longo da sessão</h2>
        <AngleChart serie={res.serie} reps={reps} rest={s.rest_threshold} target={s.target_threshold} />
      </div>

      <div className="grid-2">
        <div className="card">
          <h2>Repetições</h2>
          {reps.length === 0 ? <p className="muted">Nenhuma repetição detetada.</p> : (
            <table>
              <thead><tr><th>#</th><th className="num">Pico</th><th className="num">ROM</th><th className="num">Duração</th><th className="num">Vel. máx.</th><th>Resultado</th></tr></thead>
              <tbody>
                {reps.map((r) => (
                  <tr key={r.n}>
                    <td>{r.n}</td>
                    <td className="num">{num(r.peak_angle, 0, "°")}</td>
                    <td className="num">{num(r.rom, 0, "°")}</td>
                    <td className="num">{num(r.duration_s, 1, " s")}</td>
                    <td className="num">{num(r.vel_max, 0, "°/s")}</td>
                    <td><Valid value={r.valid} />
                      {!r.valid && <div className="muted small">{!r.reached_target ? "não atingiu o alvo" : !r.returned_rest ? "não voltou ao repouso" : ""}</div>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>

        <div className="card">
          <h2>Avaliação do especialista</h2>
          <form onSubmit={save} className="stack">
            <textarea rows={8} maxLength={4000} placeholder="Observações clínicas sobre esta sessão…"
                      value={notes} onChange={(e) => setNotes(e.target.value)} />
            <label className="check">
              <input type="checkbox" checked={reviewed} onChange={(e) => setReviewed(e.target.checked)} />
              Marcar sessão como revista
            </label>
            <div className="row">
              <button className="btn primary" disabled={saving}>{saving ? "A guardar…" : "Guardar"}</button>
              {saved && <span className={saved.ok ? "ok small" : "error small"}>{saved.msg}</span>}
            </div>
          </form>

          <h3>Qualidade da captação</h3>
          <dl className="facts">
            <dt>Frames válidos</dt><dd>{num(s.frames_valid_pct, 0, "%")}</dd>
            <dt>FPS real da deteção</dt><dd>{num(s.fps_real, 1)}{s.fps_real != null && s.fps_real < 20 ? " ⚠ baixo" : ""}</dd>
            <dt>Calibração</dt><dd>{s.calib_raw_rest != null ? `${num(s.calib_raw_rest, 0, "°")} → ${num(s.calib_raw_flex, 0, "°")}` : "não aplicável"}</dd>
            <dt>Repetições contadas pelo jogo</dt><dd>{s.reps_game ?? "—"}</dd>
          </dl>
        </div>
      </div>
    </>
  );
}
