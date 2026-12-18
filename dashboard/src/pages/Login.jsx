import { useState } from "react";
import { supabase } from "../supabase.js";
import { Brand, MotionArc } from "../shared/MotionArc.jsx";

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
    <main className="login">
      <section className="login-form">
        <Brand role="Área do especialista" />
        <form className="login-box" onSubmit={submit}>
          <h1>Entrar na área do especialista</h1>
          <label className="field">Email
            <input type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)} />
          </label>
          <label className="field">Palavra-passe
            <input type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} />
          </label>
          {error && <div className="alert error" role="alert">{error}</div>}
          <button className="btn primary block" disabled={busy}>{busy ? "A entrar…" : "Entrar"}</button>
          <p className="muted small">As contas de especialista são criadas pela equipa do projeto no Supabase.</p>
        </form>
      </section>
      <aside className="login-aside on-dark" aria-hidden="true">
        <MotionArc joint="RightElbow" start={160} target={60} size={340} />
        <p>Veja cada repetição dos seus pacientes e ajuste o plano a partir daqui.</p>
      </aside>
    </main>
  );
}
