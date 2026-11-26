# RehabMotion · Dashboard do especialista

React (Vite) + Supabase. Lê os resultados que a API Python grava no Supabase.
O acesso é controlado pelas regras RLS em `analysis/supabase/rls.sql`:
cada especialista só vê os pacientes que lhe estão atribuídos.

## Correr no PC
```powershell
cd dashboard
copy .env.example .env      # e preencher os 2 valores (Supabase > Project Settings > API Keys)
npm install
npm run dev                 # abre em http://localhost:5173
```

## Ecrãs
- **Pacientes** – lista, sessões e sessões por rever
- **Paciente** – evolução do ROM médio por exercício e lista de sessões
- **Sessão** – curva do ângulo com as repetições assinaladas, tabela de repetições,
  qualidade da captação e notas/revisão do especialista

## Publicar (Vercel)
Importar o repositório na Vercel, *Root Directory* = `dashboard`, e definir as
variáveis `VITE_SUPABASE_URL` e `VITE_SUPABASE_PUBLISHABLE_KEY`.
