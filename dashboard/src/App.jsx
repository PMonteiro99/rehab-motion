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
        <div className="card narrow">
          <h1>Falta configurar</h1>
          <p>Cria o ficheiro <code>dashboard/.env</code> a partir de <code>.env.example</code> e reinicia o <code>npm run dev</code>.</p>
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
