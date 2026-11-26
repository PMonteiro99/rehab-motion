-- RehabMotion · Regras de acesso no Supabase (Row Level Security)
-- Correr UMA vez no Supabase > SQL Editor, DEPOIS de arrancar a API pela 1.ª vez
-- (a API cria as tabelas patients, sessions e repetitions).
--
-- Quem acede a quê:
--   API Python (utilizador postgres)  -> escreve tudo (não é afetada pelo RLS)
--   Especialista com login (dashboard) -> só LÊ os seus pacientes e só ESCREVE notas/revisto
--   Anónimo (sem login)                -> nada

-- 1) Perfil dos especialistas (ligado ao login do Supabase Auth)
create table if not exists public.specialists (
  id          uuid primary key references auth.users(id) on delete cascade,
  name        text not null,
  created_at  timestamptz not null default now()
);

-- 2) Ligar RLS em todas as tabelas
alter table public.specialists  enable row level security;
alter table public.patients     enable row level security;
alter table public.sessions     enable row level security;
alter table public.repetitions  enable row level security;

-- 3) Ninguém sem login lê nada
revoke all on public.specialists, public.patients, public.sessions, public.repetitions from anon;

-- 4) Especialista com login: leitura só dos seus pacientes
revoke all on public.specialists, public.patients, public.sessions, public.repetitions from authenticated;
grant select on public.specialists, public.patients, public.sessions, public.repetitions to authenticated;
-- ...e só pode alterar estas duas colunas da sessão
grant update (specialist_notes, reviewed) on public.sessions to authenticated;

drop policy if exists "especialista ve o seu perfil" on public.specialists;
create policy "especialista ve o seu perfil" on public.specialists
  for select to authenticated using (id = auth.uid());

drop policy if exists "especialista ve os seus pacientes" on public.patients;
create policy "especialista ve os seus pacientes" on public.patients
  for select to authenticated using (specialist_id = auth.uid()::text);

drop policy if exists "especialista ve sessoes dos seus pacientes" on public.sessions;
create policy "especialista ve sessoes dos seus pacientes" on public.sessions
  for select to authenticated using (
    patient_id in (select id from public.patients where specialist_id = auth.uid()::text));

drop policy if exists "especialista revê sessoes dos seus pacientes" on public.sessions;
create policy "especialista revê sessoes dos seus pacientes" on public.sessions
  for update to authenticated
  using      (patient_id in (select id from public.patients where specialist_id = auth.uid()::text))
  with check (patient_id in (select id from public.patients where specialist_id = auth.uid()::text));

drop policy if exists "especialista ve repeticoes dos seus pacientes" on public.repetitions;
create policy "especialista ve repeticoes dos seus pacientes" on public.repetitions
  for select to authenticated using (
    session_id in (select s.id from public.sessions s
                   join public.patients p on p.id = s.patient_id
                   where p.specialist_id = auth.uid()::text));

-- 5) Atribuir pacientes a um especialista (exemplo — trocar o email):
-- insert into public.specialists (id, name)
--   select id, 'Carla Fernandes' from auth.users where email = 'carla@exemplo.pt';
-- update public.patients set specialist_id = (select id::text from auth.users where email = 'carla@exemplo.pt')
--   where code in ('P001');
