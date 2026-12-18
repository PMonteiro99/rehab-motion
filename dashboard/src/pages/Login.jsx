import { useState } from "react";
import { supabase } from "../supabase.js";
import { Brand } from "../shared/MotionArc.jsx";

export default function Login() {
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  async function submit(e) {
    e.preventDefault();
    setBusy(true); setError(null);
    const { error } = await supabase.auth.signInWithPassword({ email, password });
    if (error) setError(error.message === "Invalid login credentials" ? "Email ou palavra-passe errados." : error.message);
    setBusy(false);
  }

  return (
    <div className="login-page">
      <header className="login-top"><Brand role="Área do especialista" /></header>
      <main className="login-main">
        <form className="login-form" onSubmit={submit}>
          <h1>Entrar</h1>
          <p className="muted">Acompanhe as sessões dos seus pacientes e ajuste o plano de cada um.</p>
          <div className="field">
            <label htmlFor="email">Email</label>
            <input id="email" type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)}
                   aria-describedby={error ? "login-error" : undefined} />
          </div>
          <div className="field">
            <label htmlFor="password">Palavra-passe</label>
            <input id="password" type="password" autoComplete="current-password" required value={password}
                   onChange={(e) => setPassword(e.target.value)} aria-describedby={error ? "login-error" : undefined} />
          </div>
          {error && <div id="login-error" className="alert error" role="alert">{error}</div>}
          <button className="btn primary block" disabled={busy}>{busy ? "A entrar…" : "Entrar"}</button>
          <p className="muted small">As contas de especialista são criadas pela equipa do projeto.</p>
        </form>
      </main>
      <footer className="login-foot muted small">RehabMotion, ESTG-IPVC</footer>
    </div>
  );
}
