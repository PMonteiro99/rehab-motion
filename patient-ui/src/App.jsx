import { useEffect, useState } from "react";
import { isDemo, sendToUnity, unityAvailable } from "./unity.js";
import Login from "./pages/Login.jsx";
import ExerciseSelection from "./pages/ExerciseSelection.jsx";

// Dois ecrãs: login e lista de exercícios. Sem router: dentro do WebView do Unity
// a página pode ser servida por http:// ou file://, e um estado simples funciona nos dois.
export default function App() {
  const [patient, setPatient] = useState("");
  const [exercises, setExercises] = useState([]);
  const [messages, setMessages] = useState([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    window.onUnityMessage = (response) => {
      if (typeof response === "string") {
        try { response = JSON.parse(response); }
        catch { setLoading(false); setError("A aplicação enviou uma resposta inválida. Tente de novo."); return; }
      }
      switch (response?.type) {
        case "login":
          setLoading(false);
          if (response.success) {
            setPatient(response.patient || "");
            setExercises(response.exercises || []);
            setMessages(response.messages || []);
            setError("");
          } else {
            setError(response.message || "Não foi possível entrar. Confirme o código e o PIN.");
          }
          break;
        case "messages":
          setMessages(response.messages || []);
          break;
        case "refresh":   // de volta à lista depois de um exercício
          if (response.exercises) setExercises(response.exercises);
          setMessages(response.messages || []);
          break;
        case "error":
          setLoading(false);
          setError(response.message || "Ocorreu um erro. Tente de novo.");
          break;
        case "logout":
          setPatient(""); setExercises([]); setMessages([]); setLoading(false); setError("");
          break;
        default:
          break;
      }
    };
    return () => { delete window.onUnityMessage; };
  }, []);

  function login(code, pin) {
    setError("");
    if (!sendToUnity({ action: "login", code: code.trim(), pin })) {
      setError("Abra esta página através da aplicação RehabMotion. Para testar no browser, acrescente ?demo ao endereço.");
      return;
    }
    setLoading(true);
  }

  function dismissMessage(id) {
    setMessages((list) => list.filter((m) => m.id !== id));
    sendToUnity({ action: "markMessageRead", messageId: id });
  }

  if (!patient) {
    return <Login onLogin={login} loading={loading} error={error} demo={isDemo} />;
  }

  return (
    <ExerciseSelection
      patient={patient}
      exercises={exercises}
      messages={messages}
      error={error}
      onSelect={(ex) => sendToUnity({ action: "selectExercise", exercise: ex.id })}
      onDismissMessage={dismissMessage}
      onLogout={() => (unityAvailable() ? sendToUnity({ action: "logout" }) : setPatient(""))}
    />
  );
}
