
import './ExerciseSelection.css'

function ExerciseSelection({
  exercises = [],
  patient = '',
  onSelect,
  onLogout
}) {
  return (
    <main className="exercise-page">

      <header className="exercise-header">
        <div className="exercise-brand">
          <div className="brand-icon">R</div>
          <span>RehabMotion</span>
        </div>

        <button
          className="logout-button"
          type="button"
          onClick={onLogout}
        >
          Terminar sessão
        </button>
      </header>

      <section className="exercise-content">

        <div className="exercise-intro">
          <span className="section-label">
            A SUA REABILITAÇÃO
          </span>

          <h1>Os seus exercícios</h1>

          <p>
            {patient
              ? `Olá, paciente ${patient}. Estes são os exercícios atribuídos pelo seu especialista.`
              : 'Escolha um dos exercícios atribuídos pelo seu especialista para começar a sua sessão.'}
          </p>
        </div>

        {exercises.length > 0 ? (

          <div className="exercise-grid">

            {exercises.map((exercise) => (
              <article
                className="exercise-card"
                key={exercise.id}
              >
                <div className="exercise-card-icon">
                  ✚
                </div>

                <h2>{exercise.name}</h2>

                <p>
                  Articulação: {exercise.joint}
                </p>

                <p>
                  Repetições: {exercise.reps}
                </p>

                <p>
                  Ângulo inicial: {exercise.start_angle}°
                </p>

                <p>
                  Ângulo objetivo: {exercise.target_angle}°
                </p>

                <button
                  type="button"
                  onClick={() => onSelect?.(exercise)}
                >
                  Começar exercício <span>→</span>
                </button>
              </article>
            ))}

          </div>

        ) : (

          <div className="empty-exercises">
            <div className="empty-icon">✚</div>

            <h2>Ainda não existem exercícios</h2>

            <p>
              Quando o seu especialista atribuir exercícios,
              eles aparecerão aqui.
            </p>
          </div>

        )}

      </section>

      <footer className="exercise-footer">
        <span>RehabMotion</span>
        <span>O seu progresso, a nossa prioridade.</span>
      </footer>

    </main>
  )
}

export default ExerciseSelection
