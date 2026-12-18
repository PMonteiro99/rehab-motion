import { Brand, MotionArc } from "../shared/MotionArc.jsx";
import { jointName, KIND_LABEL, whenText } from "../format.js";

export default function ExerciseSelection({
  patient, exercises = [], messages = [], error, onSelect, onDismissMessage, onLogout,
}) {
  return (
    <div className="page">
      <header className="topbar">
        <Brand />
        <div className="topbar-right">
          <span className="who">Paciente <strong>{patient}</strong></span>
          <button type="button" className="btn ghost" onClick={onLogout}>Terminar sessão</button>
        </div>
      </header>

      <main className="content">
        {messages.length > 0 && (
          <section className="messages" aria-label="Mensagens do seu especialista">
            {messages.map((m) => (
              <article key={m.id} className="note" data-kind={m.kind}>
                <div className="note-head">
                  <strong>Mensagem do seu especialista</strong>
                  <span>{KIND_LABEL[m.kind] || "Mensagem"}{m.exercise_name ? `, sobre ${m.exercise_name.toLowerCase()}` : ""}</span>
                  <span>{whenText(m.created_at)}</span>
                </div>
                <p className="note-body">{m.body}</p>
                <div>
                  <button type="button" className="btn ghost" onClick={() => onDismissMessage(m.id)}>
                    Marcar como lida
                  </button>
                </div>
              </article>
            ))}
          </section>
        )}

        <div className="intro">
          <h1>Os seus exercícios</h1>
          <p className="lead">
            {exercises.length
              ? "Escolha um exercício. A partir daí, a câmara guia-o sem precisar de tocar no ecrã."
              : "O seu especialista ainda não lhe atribuiu exercícios."}
          </p>
        </div>

        {error && <p className="alert error" role="alert">{error}</p>}

        {exercises.length > 0 ? (
          <ul className="exercise-list">
            {exercises.map((ex) => (
              <li key={ex.id} className="exercise">
                <MotionArc joint={ex.joint} start={ex.start_angle} target={ex.target_angle} size={104}
                           title={`${ex.name}: de ${ex.start_angle}° até ${ex.target_angle}°`} />
                <div className="exercise-text">
                  <h2>{ex.name}</h2>
                  <p className="muted">{jointName(ex.joint)}</p>
                  <p className="exercise-goal num">
                    {ex.reps} repetições, de {Math.round(ex.start_angle)}° até {Math.round(ex.target_angle)}°
                  </p>
                </div>
                <button type="button" className="btn primary large" onClick={() => onSelect?.(ex)}>
                  Começar
                </button>
              </li>
            ))}
          </ul>
        ) : (
          <div className="panel empty">
            <p>Quando o plano estiver pronto, os exercícios aparecem aqui. Volte a entrar mais tarde.</p>
          </div>
        )}

        {exercises.length > 0 && (
          <section className="how" aria-labelledby="how-title">
            <h2 id="how-title">Como começa cada exercício</h2>
            <ol>
              <li><strong>Afaste-se da câmara</strong><span>até o corpo caber todo no ecrã, da cabeça às mãos.</span></li>
              <li><strong>Abra os braços</strong><span>na horizontal e fique parado três segundos. A aplicação calibra-se sozinha.</span></li>
              <li><strong>Espere pela contagem</strong><span>3, 2, 1, e comece o movimento devagar.</span></li>
            </ol>
          </section>
        )}
      </main>
    </div>
  );
}
