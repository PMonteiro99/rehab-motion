import { useState } from "react";
import { supabase } from "../supabase.js";
import { fmtDate } from "../format.js";

// Acesso do paciente à app: código + PIN de 6 dígitos.
// O PIN é gerado no Supabase (função set_patient_pin), mostrado UMA vez e guardado só encriptado.
export default function AccessCard({ patient, onChanged }) {
  const [pin, setPin] = useState(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(null);

  async function generate() {
    if (patient.pin_updated_at && !window.confirm(
      "Gerar um PIN novo? O PIN antigo deixa de funcionar na app.")) return;
    setBusy(true); setError(null); setPin(null);
    const { data, error } = await supabase.rpc("set_patient_pin", { p_patient_id: patient.id });
    setBusy(false);
    if (error) return setError(error.message);
    setPin(data);
    onChanged?.();
  }

  return (
    <section className={pin ? "panel print-me" : "panel"}>
      <h2>Acesso à app</h2>
      {patient.pin_updated_at
        ? <p className="row small"><span className="badge good">✓ Com acesso</span><span className="muted">PIN definido a {fmtDate(patient.pin_updated_at)}</span></p>
        : <p className="row small"><span className="badge warn">● Sem acesso</span><span className="muted">O paciente ainda não consegue entrar na app.</span></p>}

      {pin && (
        <div className="pin-box" role="status">
          <div className="muted small">Entregue estes dados ao paciente. O PIN não volta a ser mostrado.</div>
          <div className="pin-row"><span>Código</span><strong>{patient.code}</strong></div>
          <div className="pin-row"><span>PIN</span><strong className="pin">{pin.slice(0, 3)} {pin.slice(3)}</strong></div>
        </div>
      )}
      {error && <div className="alert error" role="alert">{error}</div>}

      <div className="row" style={{ marginTop: "1rem" }}>
        <button className="btn primary" onClick={generate} disabled={busy}>
          {busy ? "A gerar…" : patient.pin_updated_at ? "Gerar novo PIN" : "Gerar PIN"}
        </button>
        {pin && <button className="btn ghost" onClick={() => window.print()}>Imprimir</button>}
      </div>
    </section>
  );
}
