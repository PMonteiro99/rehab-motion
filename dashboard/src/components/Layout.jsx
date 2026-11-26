import { Link } from "react-router-dom";
import { supabase } from "../supabase.js";

export default function Layout({ user, children }) {
  return (
    <div className="app">
      <header className="topbar">
        <Link to="/" className="brand">
          <span className="brand-mark" aria-hidden="true" />
          RehabMotion <span className="muted">· Área do especialista</span>
        </Link>
        <div className="topbar-right">
          <span className="muted small">{user.email}</span>
          <button className="btn ghost" onClick={() => supabase.auth.signOut()}>Sair</button>
        </div>
      </header>
      <main className="content">{children}</main>
    </div>
  );
}
