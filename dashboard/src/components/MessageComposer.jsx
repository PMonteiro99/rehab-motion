import { useEffect, useState } from "react";
import { supabase } from "../supabase.js";
import { fmtDate } from "../format.js";

// Mensagem do especialista para o paciente. Aparece na app no próximo login,
// até o paciente a marcar como lida. As notas clínicas da sessão continuam privadas.
export const KINDS = [
  { id: "elogio", label: "Elogio", patientLabel: "Gostou da sessão" },
  { id: "melhorar", label: "A melhorar", patientLabel: "Um ponto a melhorar" },
  { id: "lembrete", label: "Lembrete", patientLabel: "Lembrete" },
];
const MAX = 500;

// Frases de arranque: o especialista escolhe uma e completa
const STARTERS = {
  elogio: [
    "Gostei muito da sua última sessão. ",
    "Fez todas as repetições até ao fim. Continue assim!",
    "Já se nota mais amplitude do que na semana passada. ",
  ],
  melhorar: [
    "Na próxima sessão, tente fazer o movimento mais devagar, sobretudo a voltar à posição inicial.",
    "Procure chegar um pouco mais longe no fim de cada repetição. ",
    "Mantenha o tronco direito durante o exercício. ",
  ],
  lembrete: [
    "Não se esqueça de fazer os exercícios três vezes por semana.",
    "Ligue o portátil à tomada antes de começar, para a câmara funcionar melhor.",
    "Antes de começar, afaste-se o suficiente para a câmara ver os seus braços abertos.",
  ],
};

const kindLabel = (k) => KINDS.find((x) => x.id === k)?.label || k;

export default function MessageComposer({ patientId, sessionUid = null, exerciseName = null, compact = false }) {
  const [kind, setKind] = useState("elogio");
  const [body, setBody] = useState("");
  const [sent, setSent] = useState(null);
  const [busy, setBusy] = useState(false);
  const [status, setStatus] = useState(null);

  async function load() {
    let q = supabase.from("patient_messages")
      .select("id, kind, body, created_at, read_at, session_uid")
      .eq("patient_id", patientId);
    if (sessionUid) q = q.eq("session_uid", sessionUid);
    const { data, error } = await q.order("created_at", { ascending: false });
    if (error) return setStatus({ error: tableHint(error) });
    setSent(data);
  }
  useEffect(() => { load(); }, [patientId, sessionUid]); // eslint-disable-line react-hooks/exhaustive-deps

  async function send(e) {
    e.preventDefault();
    const text = body.trim();
    if (!text) return setStatus({ error: "Escreva a mensagem antes de enviar." });
    if (text.length > MAX) return setStatus({ error: `A mensagem tem de ter no máximo ${MAX} caracteres.` });
    setBusy(true); setStatus(null);
    const { error } = await supabase.from("patient_messages")
      .insert({ patient_id: patientId, session_uid: sessionUid, kind, body: text });
    setBusy(false);
    if (error) return setStatus({ error: tableHint(error) });
    setBody("");
    setStatus({ ok: "✓ Enviada. O paciente vê-a quando abrir a app." });
    load();
  }

  async function cancel(id) {
    if (!window.confirm("Anular esta mensagem? O paciente deixa de a ver.")) return;
    const { error } = await supabase.from("patient_messages").delete().eq("id", id);
    if (error) return setStatus({ error: error.message });
    setStatus(null);
    load();
  }

  const k = KINDS.find((x) => x.id === kind);
  const left = MAX - body.length;

  return (
    <div className="stack">
      <form className="stack" onSubmit={send}>
        <fieldset className="kind-picker">
          <legend>Tipo de mensagem</legend>
          {KINDS.map((x) => (
            <label key={x.id} className="kind-option" data-kind={x.id}>
              <input type="radio" name={`kind-${sessionUid || patientId}`} value={x.id}
                     checked={kind === x.id} onChange={() => setKind(x.id)} />
              <span>{x.label}</span>
            </label>
          ))}
        </fieldset>

        <label className="field">
          Mensagem
          <textarea rows={compact ? 3 : 4} value={body} maxLength={MAX + 50}
                    onChange={(e) => { setStatus(null); setBody(e.target.value); }}
                    placeholder="Escreva como se estivesse a falar com o paciente." />
        </label>
        <div className="compose-tools">
          <div className="starters" aria-label="Frases para começar">
            {STARTERS[kind].map((s) => (
              <button key={s} type="button" className="starter" onClick={() => setBody(s)}>{s.trim()}</button>
            ))}
          </div>
          <span className={left < 0 ? "counter over" : "counter"}>{left} caracteres</span>
        </div>

        {body.trim() && (
          <div className="preview">
            <span className="preview-label">Como o paciente vai ver</span>
            <div className="note" data-kind={kind}>
              <div className="note-head">
                <strong>Mensagem do seu especialista</strong>
                <span>{k.patientLabel}{exerciseName ? `, sobre ${exerciseName.toLowerCase()}` : ""}</span>
              </div>
              <p className="note-body">{body.trim()}</p>
            </div>
          </div>
        )}

        <div className="row">
          <button className="btn primary" disabled={busy || !body.trim() || left < 0}>
            {busy ? "A enviar…" : "Enviar ao paciente"}
          </button>
          {status?.ok && <span className="inline-msg ok" role="status">{status.ok}</span>}
          {status?.error && <span className="inline-msg error" role="alert">{status.error}</span>}
        </div>
      </form>

      {sent?.length > 0 && (
        <div>
          <h3>{sessionUid ? "Enviadas sobre esta sessão" : "Mensagens enviadas"}</h3>
          <ul className="sent-list">
            {sent.map((m) => (
              <li key={m.id} className="sent">
                <div className="sent-head">
                  <span className={`badge ${m.kind === "melhorar" ? "warn" : m.kind === "lembrete" ? "info" : "good"}`}>{kindLabel(m.kind)}</span>
                  <span>Enviada a {fmtDate(m.created_at)}</span>
                  {m.read_at
                    ? <span className="badge neutral">✓ Lida a {fmtDate(m.read_at)}</span>
                    : <span className="badge neutral">● Ainda não lida</span>}
                  {!m.read_at && <button type="button" className="btn danger" onClick={() => cancel(m.id)}>Anular</button>}
                </div>
                <p>{m.body}</p>
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  );
}

function tableHint(error) {
  return /patient_messages/.test(error.message || "") && /does not exist|schema cache/.test(error.message || "")
    ? "Falta criar a tabela das mensagens: corra analysis/supabase/03_mensagens.sql no Supabase."
    : error.message;
}
