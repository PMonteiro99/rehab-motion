import { CheckCircle2, Circle, LogOut, MoveHorizontal, Play, PlugZap, PersonStanding } from "lucide-react";
import { Brand, MotionArc } from "../shared/MotionArc.jsx";
import { daysAgoText, greeting, jointName, KIND_LABEL, todayText, whenText } from "../format.js";

export default function ExerciseSelection({
  patient, exercises = [], messages = [], error, onSelect, onDismissMessage, onLogout,
}) {
  return (
    <div className="page">
      <header className="topbar">
        <Brand />
        <div className="topbar-right">
          <span className="who" title="O seu código de paciente">{patient}</span>
          <button type="button" className="btn quiet" onClick={onLogout}>
            <LogOut size={20} aria-hidden="true" /> Sair
          </button>
        </div>
      </header>

      <main className="home">
        <section className="plan" aria-labelledby="plan-title">
          <div className="plan-head">
            <p className="today">{todayText()}</p>
            <h1 id="plan-title">{greeting()}</h1>
            <p className="lead">
              {exercises.length === 0
                ? "O seu especialista ainda não lhe atribuiu exercícios."
                : exercises.length === 1
                  ? "Tem um exercício no seu plano."
                  : `Tem ${exercises.length} exercícios no seu plano. Faça-os pela ordem que preferir.`}
            </p>
          </div>

          {error && <p className="alert error" role="alert">{error}</p>}

          {exercises.length > 0 ? (
            <ul className="exercise-list">
              {exercises.map((ex) => <ExerciseRow key={ex.id} ex={ex} onSelect={onSelect} />)}
            </ul>
          ) : (
            <div className="empty">
              <p>Quando o plano estiver pronto, os exercícios aparecem aqui.</p>
              <p className="muted">Pode sair e voltar a entrar mais tarde.</p>
            </div>
          )}
          {exercises.length > 0 && (
            <section aria-labelledby="prep-title" className="prep">
              <h2 id="prep-title">Antes de começar</h2>
              <ul>
                <li><PlugZap size={22} aria-hidden="true" /><span>Ligue o portátil à tomada. Sem carregador, a câmara fica mais lenta.</span></li>
                <li><MoveHorizontal size={22} aria-hidden="true" /><span>Afaste-se da câmara até ver a cabeça, os ombros e os braços no ecrã.</span></li>
                <li><PersonStanding size={22} aria-hidden="true" /><span>Quando a aplicação pedir, afaste os braços do corpo durante 3 segundos. Depois conta 3, 2, 1.</span></li>
              </ul>
            </section>
          )}
        </section>

        <aside className="side">
          <section aria-labelledby="msg-title" className="side-block">
            <h2 id="msg-title">Do seu especialista</h2>
            {messages.length === 0 ? (
              <p className="muted">Não há mensagens novas.</p>
            ) : (
              <div className="messages">
                {messages.map((m) => (
                  <article key={m.id} className="note" data-kind={m.kind}>
                    <div className="note-head">
                      <strong>{KIND_LABEL[m.kind] || "Mensagem"}</strong>
                      <span>{whenText(m.created_at)}</span>
                    </div>
                    <p className="note-body">{m.body}</p>
                    {m.exercise_name && <p className="note-about">Sobre: {m.exercise_name}</p>}
                    <button type="button" className="btn ghost note-ok" onClick={() => onDismissMessage(m.id)}>
                      <CheckCircle2 size={20} aria-hidden="true" /> Li a mensagem
                    </button>
                  </article>
                ))}
              </div>
            )}
          </section>

        </aside>
      </main>
    </div>
  );
}

function ExerciseRow({ ex, onSelect }) {
  const done = Boolean(ex.last_done_at);
  return (
    <li className="exercise">
      <div className="exercise-figure">
        <MotionArc joint={ex.joint} start={ex.start_angle} target={ex.target_angle} size={92}
                   title={`${ex.name}: de ${Math.round(ex.start_angle)}° até ${Math.round(ex.target_angle)}°`} />
      </div>
      <div className="exercise-text">
        <h2>{ex.name}</h2>
        <p className="exercise-spec">
          <span>{jointName(ex.joint)}</span>
          <span className="num">{ex.reps} repetições</span>
          <span className="num">{Math.round(ex.start_angle)}° até {Math.round(ex.target_angle)}°</span>
        </p>
        <p className={done ? "last done" : "last"}>
          {done ? <CheckCircle2 size={18} aria-hidden="true" /> : <Circle size={18} aria-hidden="true" />}
          {done
            ? <span>Última vez {daysAgoText(ex.last_done_at)}: <strong className="num">{ex.last_reps_valid} de {ex.last_reps_total}</strong> repetições certas</span>
            : <span>Ainda não fez este exercício</span>}
        </p>
      </div>
      <button type="button" className="btn primary large start" onClick={() => onSelect?.(ex)}>
        <Play size={20} fill="currentColor" aria-hidden="true" /> Começar
      </button>
    </li>
  );
}
