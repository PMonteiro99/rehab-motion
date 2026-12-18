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

// Indicadores lado a lado, num só painel
export function Stats({ children }) {
  return <div className="stats">{children}</div>;
}

export function Kpi({ label, value, hint }) {
  return (
    <div className="stat">
      <span className="stat-label">{label}</span>
      <span className="stat-value">{value}</span>
      {hint && <span className="stat-hint">{hint}</span>}
    </div>
  );
}

export function Loading() { return <p className="muted">A carregar…</p>; }

export function ErrorBox({ error }) {
  return <div className="alert error" role="alert">Não foi possível carregar: {error.message || String(error)}</div>;
}
