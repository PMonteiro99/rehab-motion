// Estados: sempre ícone + texto, nunca só cor
export function Reviewed({ value }) {
  return value
    ? <span className="badge good">✓ Revista</span>
    : <span className="badge warn">● Por rever</span>;
}

export function Valid({ value }) {
  return value
    ? <span className="badge good">✓ Válida</span>
    : <span className="badge bad">✕ Inválida</span>;
}

export function Kpi({ label, value, hint }) {
  return (
    <div className="kpi">
      <div className="kpi-label">{label}</div>
      <div className="kpi-value">{value}</div>
      {hint && <div className="kpi-hint">{hint}</div>}
    </div>
  );
}

export function Loading() { return <p className="muted">A carregar…</p>; }

export function ErrorBox({ error }) {
  return <div className="error">Erro: {error.message || String(error)}</div>;
}
