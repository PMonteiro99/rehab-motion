import { useState } from "react";

// Formulário dos dados do paciente (criar ou editar).
// Só código anónimo: nomes e contactos ficam fora da plataforma (RGPD).
const YEAR = new Date().getFullYear();

const toNum = (v) => (v === "" || v === null || v === undefined ? null : Number(String(v).replace(",", ".")));

export function validatePatient(v, creating) {
  const errs = [];
  if (creating && !/^[A-Za-z0-9_-]{1,32}$/.test(v.code || "")) errs.push("Código: só letras, números, - e _ (máx. 32).");
  const by = toNum(v.birth_year), w = toNum(v.weight_kg), h = toNum(v.height_cm);
  if (by !== null && !(Number.isInteger(by) && by >= 1900 && by <= YEAR)) errs.push(`Ano de nascimento entre 1900 e ${YEAR}.`);
  if (w !== null && !(w >= 1 && w <= 400)) errs.push("Peso entre 1 e 400 kg.");
  if (h !== null && !(h >= 30 && h <= 250)) errs.push("Altura entre 30 e 250 cm.");
  return errs;
}

export const ageOf = (birthYear) => (birthYear ? YEAR - birthYear : null);

export default function PatientForm({ initial, creating = false, onSubmit, onCancel, submitLabel = "Guardar" }) {
  const [v, setV] = useState({
    code: initial?.code ?? "",
    birth_year: initial?.birth_year ?? "",
    weight_kg: initial?.weight_kg ?? "",
    height_cm: initial?.height_cm ?? "",
    notes: initial?.notes ?? "",
  });
  const [errors, setErrors] = useState([]);
  const [busy, setBusy] = useState(false);
  const [saved, setSaved] = useState(false);

  const set = (k) => (e) => { setSaved(false); setV({ ...v, [k]: e.target.value }); };

  async function submit(e) {
    e.preventDefault();
    const errs = validatePatient(v, creating);
    setErrors(errs);
    if (errs.length) return;
    setBusy(true);
    const payload = {
      birth_year: toNum(v.birth_year),
      weight_kg: toNum(v.weight_kg),
      height_cm: toNum(v.height_cm),
      notes: v.notes.trim() || null,
      ...(creating ? { code: v.code.trim().toUpperCase() } : {}),
    };
    const err = await onSubmit(payload);
    setBusy(false);
    if (err) setErrors([err]);
    else setSaved(true);
  }

  const age = ageOf(toNum(v.birth_year));

  return (
    <form className="stack" onSubmit={submit} noValidate>
      <div className="form-grid">
        {creating && (
          <label className="field">Código do paciente
            <input value={v.code} onChange={set("code")} placeholder="P001" autoFocus />
          </label>
        )}
        <label className="field"><span>Ano de nascimento{age !== null && age >= 0 ? <span className="hint"> ({age} anos)</span> : null}</span>
          <input inputMode="numeric" value={v.birth_year} onChange={set("birth_year")} placeholder="1955" />
        </label>
        <label className="field">Peso (kg)
          <input inputMode="decimal" value={v.weight_kg} onChange={set("weight_kg")} placeholder="70" />
        </label>
        <label className="field">Altura (cm)
          <input inputMode="decimal" value={v.height_cm} onChange={set("height_cm")} placeholder="165" />
        </label>
      </div>
      <label className="field"><span>Notas clínicas <span className="hint">sem nomes nem contactos</span></span>
        <textarea rows={3} value={v.notes} onChange={set("notes")} maxLength={4000} />
      </label>
      {errors.length > 0 && <div className="alert error" role="alert">{errors.map((e) => <div key={e}>{e}</div>)}</div>}
      <div className="row">
        <button className="btn primary" disabled={busy}>{busy ? "A guardar…" : submitLabel}</button>
        {onCancel && <button type="button" className="btn ghost" onClick={onCancel}>Cancelar</button>}
        {saved && !creating && <span className="inline-msg ok">✓ Guardado</span>}
      </div>
    </form>
  );
}
