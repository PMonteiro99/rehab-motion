import { Link } from "react-router-dom";
import { isDemo, supabase } from "../supabase.js";
import { Brand } from "../shared/MotionArc.jsx";

export default function Layout({ user, children }) {
  return (
    <div className="app">
      <header className="topbar">
        <Link to="/" className="rm-brand-link" style={{ textDecoration: "none" }}>
          <Brand role="Área do especialista" />
        </Link>
        <div className="topbar-right">
          {isDemo && <span className="badge info demo-flag">Modo demonstração</span>}
          <span>{user.email}</span>
          <button className="btn ghost" onClick={() => supabase.auth.signOut()}>Sair</button>
        </div>
      </header>
      <main className="content">{children}</main>
    </div>
  );
}
