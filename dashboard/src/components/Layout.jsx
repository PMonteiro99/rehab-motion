import { NavLink } from "react-router-dom";
import { LogOut, Users } from "lucide-react";
import { isDemo, supabase } from "../supabase.js";
import { Brand } from "../shared/MotionArc.jsx";

export default function Layout({ user, children }) {
  return (
    <div className="app">
      <header className="topbar">
        <div className="topbar-left">
          <NavLink to="/" className="brand-link" aria-label="RehabMotion, início">
            <Brand role="Área do especialista" />
          </NavLink>
          <nav className="mainnav" aria-label="Principal">
            <NavLink to="/"><Users size={18} aria-hidden="true" />Pacientes</NavLink>
          </nav>
        </div>
        <div className="topbar-right">
          {isDemo && <span className="badge info">Modo demonstração</span>}
          <span className="user" title={user.email}>{user.email}</span>
          <button className="btn quiet" onClick={() => supabase.auth.signOut()}>
            <LogOut size={18} aria-hidden="true" /> Sair
          </button>
        </div>
      </header>
      <main className="content">{children}</main>
    </div>
  );
}
