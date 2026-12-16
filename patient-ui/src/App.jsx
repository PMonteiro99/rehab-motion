
import { useEffect, useState } from 'react'
import {
  BrowserRouter,
  Routes,
  Route,
  useNavigate
} from 'react-router-dom'

import ExerciseSelection from './pages/ExerciseSelection'
import './App.css'

function Login({ onLogin, loading, error }) {
  const [patientCode, setPatientCode] = useState('')
  const [password, setPassword] = useState('')

  function handleLogin(event) {
    event.preventDefault()

    if (!patientCode.trim()) {
      return
    }

    if (!/^\d{6}$/.test(password)) {
      return
    }

    onLogin(patientCode, password)
  }

  return (
    <main className="login-page">
      <section className="login-container">

        <div className="login-brand">
          <div className="brand-icon">R</div>
          <span>RehabMotion</span>
        </div>

        <div className="login-content">
          <div className="welcome-icon">✚</div>

          <h1>Bem-vindo de volta!</h1>

          <p className="subtitle">
            Entre na sua conta para continuar a sua reabilitação.
          </p>

          <form onSubmit={handleLogin}>
            <div className="form-group">
              <label htmlFor="patientCode">
                Código do paciente
              </label>

              <input
                id="patientCode"
                type="text"
                placeholder="Introduza o seu código"
                value={patientCode}
                onChange={(e) => setPatientCode(e.target.value)}
                required
              />
            </div>

            <div className="form-group">
              <label htmlFor="password">
                Palavra-passe
              </label>

              <input
                id="password"
                type="password"
                placeholder="Introduza o seu PIN"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                maxLength={6}
                inputMode="numeric"
                pattern="[0-9]{6}"
                required
              />
            </div>

            {error && (
              <p className="login-error">
                {error}
              </p>
            )}

            <button
              type="submit"
              className="login-button"
              disabled={loading}
            >
              {loading ? 'A entrar...' : 'Iniciar sessão'}
              <span>→</span>
            </button>
          </form>

          <p className="help-text">
            Precisa de ajuda? Contacte o seu especialista.
          </p>
        </div>

        <footer>
          <span>RehabMotion</span>
          <span>O seu progresso, a nossa prioridade.</span>
        </footer>

      </section>

      <section className="login-side">
        <div className="side-overlay">
          <div className="side-label">
            REABILITAÇÃO INTELIGENTE
          </div>

          <h2>
            Cada movimento<br />
            é um passo em frente.
          </h2>

          <p>
            Acompanhe a sua evolução e alcance os seus objetivos,
            um exercício de cada vez.
          </p>

          <div className="side-decoration">
            <div className="decoration-circle">R</div>
          </div>
        </div>
      </section>
    </main>
  )
}

function AppContent() {
  const navigate = useNavigate()

  const [exercises, setExercises] = useState([])
  const [patient, setPatient] = useState('')
  const [loginLoading, setLoginLoading] = useState(false)
  const [loginError, setLoginError] = useState('')

  useEffect(() => {
    window.onUnityMessage = (response) => {
      console.log('Resposta do Unity:', response)

      if (typeof response === 'string') {
        try {
          response = JSON.parse(response)
        } catch (error) {
          console.error('Resposta JSON inválida:', error)
          setLoginLoading(false)
          setLoginError('Resposta inválida recebida do Unity.')
          return
        }
      }

      if (response.type === 'login') {
        setLoginLoading(false)

        if (response.success) {
          setPatient(response.patient || '')
          setExercises(response.exercises || [])
          setLoginError('')

          navigate('/exercises')
        } else {
          setLoginError(
            response.message || 'Não foi possível iniciar sessão.'
          )
        }
      }

      if (response.type === 'error') {
        setLoginLoading(false)
        setLoginError(
          response.message || 'Ocorreu um erro.'
        )
      }

      if (response.type === 'logout') {
        setPatient('')
        setExercises([])
        setLoginLoading(false)
        setLoginError('')

        navigate('/')
      }
    }

    return () => {
      delete window.onUnityMessage
    }
  }, [navigate])

  function handleLogin(code, pin) {
    if (!window.Unity || typeof window.Unity.call !== 'function') {
      setLoginError(
        'Não foi possível comunicar com o Unity. Abra a aplicação através do Unity.'
      )
      return
    }

    setLoginLoading(true)
    setLoginError('')

    window.Unity.call(
      JSON.stringify({
        action: 'login',
        code: code.trim(),
        pin: pin
      })
    )
  }

  function handleSelectExercise(exercise) {
    if (!window.Unity || typeof window.Unity.call !== 'function') {
      console.error('Comunicação com Unity indisponível.')
      return
    }

    window.Unity.call(
      JSON.stringify({
        action: 'selectExercise',
        exercise: exercise.id
      })
    )
  }

  function handleLogout() {
    if (!window.Unity || typeof window.Unity.call !== 'function') {
      console.error('Comunicação com Unity indisponível.')
      return
    }

    window.Unity.call(
      JSON.stringify({
        action: 'logout'
      })
    )
  }

  return (
    <Routes>
      <Route
        path="/"
        element={
          <Login
            onLogin={handleLogin}
            loading={loginLoading}
            error={loginError}
          />
        }
      />

      <Route
        path="/exercises"
        element={
          <ExerciseSelection
            exercises={exercises}
            patient={patient}
            onSelect={handleSelectExercise}
            onLogout={handleLogout}
          />
        }
      />
    </Routes>
  )
}

function App() {
  return (
    <BrowserRouter>
      <AppContent />
    </BrowserRouter>
  )
}

export default App
