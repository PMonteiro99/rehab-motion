import { useEffect, useState } from "react";
import { supabase } from "../supabase.js";
import { jointName } from "../format.js";
import { ErrorBox, Loading } from "./Status.jsx";
import { MotionArc } from "../shared/MotionArc.jsx";

// Plano de exercícios do paciente: que exercícios faz e, para cada um,
// repetições e as duas pontas do movimento (ângulo inicial -> ângulo alvo).
// "" -> NaN (Number("") daria 0); aceita vírgula decimal
export const parseNum = (v) => (String(v ?? "").trim() === "" ? NaN : Number(String(v).replace(",", ".")));

export function validateRow(r) {
  const reps = parseNum(r.reps), a = parseNum(r.start_angle), b = parseNum(r.target_angle);
  if (!Number.isInteger(reps) || reps < 1 || reps > 100) return "Repetições entre 1 e 100.";
  if (!(a >= 0 && a <= 180) || !(b >= 0 && b <= 180)) return "Ângulos entre 0° e 180°.";
  if (Math.abs(a - b) < 10) return "A amplitude tem de ser pelo menos 10°.";
  return null;
}

export default function PlanEditor({ patientId }) {
  const [rows, setRows] = useState(null);
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState(null);

  async function load() {
    const [ex, pr] = await Promise.all([
      supabase.from("exercises").select("code, name, joint, default_start_angle, default_target_angle, default_reps, active").order("name"),
      supabase.from("prescriptions").select("id, exercise_code, reps, start_angle, target_angle, active").eq("patient_id", patientId),
    ]);
    if (ex.error || pr.error) return setError(ex.error || pr.error);
    const byCode = new Map(pr.data.map((p) => [p.exercise_code, p]));
    setRows(ex.data
      .filter((e) => e.active || byCode.has(e.code))
      .map((e) => {
        const p = byCode.get(e.code);
        return {
          code: e.code, name: e.name, joint: e.joint, id: p?.id ?? null,
          wasActive: !!p?.active, active: !!p?.active,
          reps: p?.reps ?? e.default_reps,
          start_angle: p?.start_angle ?? e.default_start_angle,
          target_angle: p?.target_angle ?? e.default_target_angle,
        };
      }));
  }

  useEffect(() => { load(); }, [patientId]); // eslint-disable-line react-hooks/exhaustive-deps

  const set = (i, k) => (e) => {
    setMsg(null);
    const val = k === "active" ? e.target.checked : e.target.value;
    setRows(rows.map((r, j) => (j === i ? { ...r, [k]: val } : r)));
  };

  async function save() {
    const bad = rows.find((r) => r.active && validateRow(r));
    if (bad) return setMsg({ error: `${bad.name}: ${validateRow(bad)}` });
    setBusy(true); setMsg(null);
    for (const r of rows) {
      const values = { reps: parseNum(r.reps), start_angle: parseNum(r.start_angle), target_angle: parseNum(r.target_angle), active: r.active };
      let res = null;
      if (r.id) {
        if (!r.active && !r.wasActive) continue;                       // nada a mudar
        res = await supabase.from("prescriptions").update(r.active ? values : { active: false }).eq("id", r.id);
      } else if (r.active) {
        res = await supabase.from("prescriptions").insert({ patient_id: patientId, exercise_code: r.code, ...values });
      }
      if (res?.error) { setBusy(false); return setMsg({ error: `${r.name}: ${res.error.message}` }); }
    }
    await load();
    setBusy(false);
    setMsg({ ok: "✓ Plano guardado. A app usa-o no próximo login do paciente." });
  }

  if (error) return <ErrorBox error={error} />;
  if (!rows) return <Loading />;
  if (!rows.length) return <p className="muted">O catálogo de exercícios está vazio (ver <code>analysis/supabase/02_plano_pacientes.sql</code>).</p>;

  return (
    <>
      <table className="plan">
        <thead>
          <tr><th>Atribuído</th><th>Exercício</th><th className="num">Repetições</th><th className="num">Ângulo inicial</th><th className="num">Ângulo alvo</th><th>Amplitude</th></tr>
        </thead>
        <tbody>
          {rows.map((r, i) => {
            const err = r.active ? validateRow(r) : null;
            return (
              <tr key={r.code} className={r.active ? "" : "inactive"}>
                <td><label className="check"><input type="checkbox" checked={r.active} onChange={set(i, "active")} aria-label={`Atribuir ${r.name}`} /></label></td>
                <td><div className="exercise-cell"><MotionArc joint={r.joint} start={parseNum(r.start_angle)} target={parseNum(r.target_angle)} size={44} /><div><strong>{r.name}</strong><div className="sub">{jointName(r.joint)}</div></div></div></td>
                <td className="num"><input className="num-input" inputMode="numeric" value={r.reps} onChange={set(i, "reps")} disabled={!r.active} aria-label="Repetições" /></td>
                <td className="num"><input className="num-input" inputMode="decimal" value={r.start_angle} onChange={set(i, "start_angle")} disabled={!r.active} aria-label="Ângulo inicial" /> °</td>
                <td className="num"><input className="num-input" inputMode="decimal" value={r.target_angle} onChange={set(i, "target_angle")} disabled={!r.active} aria-label="Ângulo alvo" /> °</td>
                <td>{err ? <span className="inline-msg error">{err}</span>
                  : <span className="muted num">{Math.abs(parseNum(r.start_angle) - parseNum(r.target_angle))}° de amplitude</span>}</td>
              </tr>
            );
          })}
        </tbody>
      </table>
      <div className="row" style={{ marginTop: "0.9rem" }}>
        <button className="btn primary" onClick={save} disabled={busy}>{busy ? "A guardar…" : "Guardar plano"}</button>
        {msg?.ok && <span className="inline-msg ok">{msg.ok}</span>}
        {msg?.error && <span className="inline-msg error">{msg.error}</span>}
      </div>
    </>
  );
}
