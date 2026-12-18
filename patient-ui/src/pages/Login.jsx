import { useState } from "react";
import { Brand, MotionArc } from "../shared/MotionArc.jsx";

export default function Login({ onLogin, loading, error, demo }) {
  const [code, setCode] = useState("");
  const [pin, setPin] = useState("");
  const [touched, setTouched] = useState(false);

  const pinOk = /^\d{6}$/.test(pin);
  const codeOk = code.trim().length > 0;

  function submit(e) {
    e.preventDefault();
    setTouched(true);
    if (codeOk && pinOk) onLogin(code, pin);
  }

  return (
    <main className="login">
      <section className="login-form">
        <Brand />

        <form onSubmit={submit} noValidate className="login-box">
          <h1>Entre para ver os seus exercícios</h1>
          <p className="lead">Use o código e o PIN que recebeu do seu especialista.</p>

          <label className="field">
            Código do paciente
            <input
              value={code}
              onChange={(e) => setCode(e.target.value.toUpperCase())}
              placeholder="Por exemplo, P001"
              autoComplete="username"
              autoCapitalize="characters"
              spellCheck={false}
              aria-invalid={touched && !codeOk}
            />
          </label>

          <label className="field">
            PIN
            <span className="hint">6 algarismos</span>
            <input
              type="password"
              value={pin}
              onChange={(e) => setPin(e.target.value.replace(/\D/g, "").slice(0, 6))}
              inputMode="numeric"
              autoComplete="current-password"
              className="pin-input"
              aria-invalid={touched && !pinOk}
            />
          </label>

          {touched && (!codeOk || !pinOk) && !error && (
            <p className="alert error" role="alert">
              {!codeOk ? "Escreva o código do paciente." : "O PIN tem 6 algarismos."}
            </p>
          )}
          {error && <p className="alert error" role="alert">{error}</p>}

          <button type="submit" className="btn primary large block" disabled={loading}>
            {loading ? "A entrar…" : "Entrar"}
          </button>

          <p className="muted small">
            Esqueceu-se do PIN? O seu especialista pode gerar um novo.
          </p>
          {demo && <p className="badge info">Modo demonstração: qualquer código serve; o PIN 000000 simula um erro.</p>}
        </form>
      </section>

      <aside className="login-aside on-dark" aria-hidden="true">
        <MotionArc joint="RightElbow" start={160} target={60} size={380} />
        <p>
          A câmara acompanha cada repetição. O seu especialista vê a evolução
          e deixa-lhe mensagens aqui.
        </p>
      </aside>
    </main>
  );
}
