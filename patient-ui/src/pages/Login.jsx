import { useEffect, useRef, useState } from "react";
import { Delete } from "lucide-react";
import { Brand } from "../shared/MotionArc.jsx";

const KEYS = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "clear", "0", "back"];

// Login com teclado numérico grande: muitos pacientes são mais velhos e usam um portátil
// ou tablet à distância. O PIN também se escreve com o teclado físico.
export default function Login({ onLogin, loading, error, demo }) {
  const [code, setCode] = useState("");
  const [pin, setPin] = useState("");
  const [touched, setTouched] = useState(false);
  const codeRef = useRef(null);

  const codeOk = code.trim().length > 0;
  const pinOk = pin.length === 6;
  const localError = touched && !error
    ? (!codeOk ? "Escreva o código do paciente." : !pinOk ? "O PIN tem 6 algarismos." : "")
    : "";
  const message = error || localError;

  function press(key) {
    if (loading) return;
    if (key === "back") setPin((p) => p.slice(0, -1));
    else if (key === "clear") setPin("");
    else setPin((p) => (p.length < 6 ? p + key : p));
  }

  function submit(e) {
    e?.preventDefault();
    setTouched(true);
    if (!codeOk) { codeRef.current?.focus(); return; }
    if (pinOk) onLogin(code, pin);
  }

  // Teclado físico: algarismos e apagar vão para o PIN quando o cursor não está no código
  useEffect(() => {
    function onKey(e) {
      if (document.activeElement === codeRef.current) return;
      if (/^\d$/.test(e.key)) press(e.key);
      else if (e.key === "Backspace") press("back");
      else if (e.key === "Enter") submit();
    }
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  });

  // Erro do servidor: limpa o PIN para tentar de novo
  useEffect(() => { if (error) setPin(""); }, [error]);

  return (
    <div className="login-page">
      <header className="login-top">
        <Brand />
      </header>

      <main className="login-main">
        <form className="login-form" onSubmit={submit} noValidate>
          <div className="login-intro">
            <h1>Entrar</h1>
            <p className="lead">Use o código e o PIN que recebeu do seu especialista.</p>

            <div className="field">
              <label htmlFor="code">Código do paciente</label>
              <input
                id="code" ref={codeRef} value={code}
                onChange={(e) => setCode(e.target.value.toUpperCase().replace(/\s/g, ""))}
                placeholder="P001" autoComplete="username" autoCapitalize="characters" spellCheck={false}
                className="code-input" aria-invalid={touched && !codeOk}
                aria-describedby={message ? "login-msg" : undefined}
                onKeyDown={(e) => { if (e.key === "Enter") { e.preventDefault(); e.currentTarget.blur(); } }}
              />
            </div>

            <p className="muted small help">Esqueceu-se do PIN? Peça um novo ao seu especialista.</p>
            {demo && <p className="badge info demo-note">Demonstração: qualquer código entra; o PIN 000000 simula um erro.</p>}
          </div>

          <div className="login-pin">
            <div className="field">
              <span id="pin-label">PIN</span>
              <div className="pin-dots" role="img" aria-label={`PIN: ${pin.length} de 6 algarismos escritos`}>
                {Array.from({ length: 6 }, (_, i) => (
                  <span key={i} className={i < pin.length ? "dot on" : i === pin.length ? "dot next" : "dot"} />
                ))}
              </div>
            </div>

            <div className="keypad" role="group" aria-label="Teclado do PIN">
              {KEYS.map((k) => (
                <button key={k} type="button" className={`key key-${k.length > 1 ? k : "digit"}`}
                        onClick={() => press(k)} disabled={loading}
                        aria-label={k === "back" ? "Apagar o último algarismo" : k === "clear" ? "Apagar o PIN" : k}>
                  {k === "back" ? <Delete size={26} aria-hidden="true" /> : k === "clear" ? "Limpar" : k}
                </button>
              ))}
            </div>

            <p id="login-msg" className={message ? "alert error" : "sr-only"} role="alert">{message}</p>

            <button type="submit" className="btn primary large block" disabled={loading}>
              {loading ? "A entrar…" : "Entrar"}
            </button>
          </div>
        </form>
      </main>
    </div>
  );
}
