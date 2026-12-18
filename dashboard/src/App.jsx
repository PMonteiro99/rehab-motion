import { useEffect, useState } from "react";
import { HashRouter, Navigate, Route, Routes } from "react-router-dom";
import { configOk, supabase } from "./supabase.js";
import Layout from "./components/Layout.jsx";
import Login from "./pages/Login.jsx";
import Patients from "./pages/Patients.jsx";
import Patient from "./pages/Patient.jsx";
import Session from "./pages/Session.jsx";

export default function App() {
  const [session, setSession] = useState(undefined); // undefined = a carregar

  useEffect(() => {
    if (!configOk) return;
    supabase.auth.getSession().then(({ data }) => setSession(data.session));
    const { data: sub } = supabase.auth.onAuthStateChange((_e, s) => setSession(s));
    return () => sub.subscription.unsubscribe();
  }, []);

  if (!configOk) {
    return (
      <div className="center-page">
        <div className="panel">
          <h1>Falta configurar o Supabase</h1>
          <p>Crie o ficheiro <code>dashboard/.env</code> a partir de <code>.env.example</code> e reinicie o <code>npm run dev</code>.</p>
          <p className="muted small">Para ver o dashboard com dados de exemplo, ponha <code>VITE_DEMO=1</code> no mesmo ficheiro.</p>
        </div>
      </div>
    );
  }
  if (session === undefined) return <div className="center-page muted">A carregar…</div>;
  if (!session) return <Login />;

  return (
    <HashRouter>
      <Layout user={session.user}>
        <Routes>
          <Route path="/" element={<Patients />} />
          <Route path="/pacientes/:code" element={<Patient />} />
          <Route path="/sessoes/:uid" element={<Session />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </Layout>
    </HashRouter>
  );
}
