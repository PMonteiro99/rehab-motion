import { useState } from "react";
import { supabase } from "../supabase.js";

export default function Login() {
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  async function submit(e) {
    e.preventDefault();
    setBusy(true); setError(null);
    const { error } = await supabase.auth.signInWithPassword({ email, password });
    if (error) setError(error.message === "Invalid login credentials" ? "Email ou password errados." : error.message);
    setBusy(false);
  }

  return (
    <div className="center-page">
      <form className="card narrow" onSubmit={submit}>
        <div className="brand big"><span className="brand-mark" aria-hidden="true" />RehabMotion</div>
        <p className="muted">Área do especialista</p>
        <label>Email
          <input type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)} />
        </label>
        <label>Password
          <input type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} />
        </label>
        {error && <div className="error">{error}</div>}
        <button className="btn primary" disabled={busy}>{busy ? "A entrar…" : "Entrar"}</button>
      </form>
    </div>
  );
}
