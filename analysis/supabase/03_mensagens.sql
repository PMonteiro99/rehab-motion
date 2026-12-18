-- RehabMotion · Mensagens do especialista para o paciente
-- Correr UMA vez no Supabase > SQL Editor, DEPOIS do 02_plano_pacientes.sql.
-- Pode voltar a correr-se sem estragar nada.
--
-- O especialista escreve uma mensagem curta (elogio, algo a melhorar ou um lembrete)
-- no dashboard; a app mostra-a ao paciente no próximo login e marca-a como lida
-- através da API (POST /me/messages/{id}/read).

-- 1) Tabela (a API também a cria ao arrancar; este bloco só corre se ainda não existir)
create table if not exists public.patient_messages (
  id            serial primary key,
  patient_id    integer not null references public.patients(id) on delete cascade,
  specialist_id varchar(36),
  session_uid   varchar(64),
  kind          varchar(16) not null default 'elogio',
  body          varchar(500) not null,
  created_at    timestamptz not null default now(),
  read_at       timestamptz
);
create index if not exists ix_patient_messages_patient_id on public.patient_messages (patient_id);

alter table public.patient_messages alter column created_at set default now();
alter table public.patient_messages alter column kind set default 'elogio';
alter table public.patient_messages alter column specialist_id set default (auth.uid())::text;

alter table public.patient_messages drop constraint if exists patient_messages_validas;
alter table public.patient_messages add  constraint patient_messages_validas check (
  kind in ('elogio', 'melhorar', 'lembrete') and
  length(btrim(body)) between 1 and 500);

-- 2) RLS: o especialista só vê, envia e anula mensagens dos seus pacientes
alter table public.patient_messages enable row level security;
revoke all on public.patient_messages from anon;
revoke all on public.patient_messages from authenticated;

grant select on public.patient_messages to authenticated;
grant insert (patient_id, session_uid, kind, body) on public.patient_messages to authenticated;
grant delete on public.patient_messages to authenticated;
grant usage on sequence public.patient_messages_id_seq to authenticated;

drop policy if exists "especialista ve mensagens dos seus pacientes" on public.patient_messages;
create policy "especialista ve mensagens dos seus pacientes" on public.patient_messages
  for select to authenticated
  using (patient_id in (select id from public.patients where specialist_id = auth.uid()::text));

drop policy if exists "especialista envia mensagens aos seus pacientes" on public.patient_messages;
create policy "especialista envia mensagens aos seus pacientes" on public.patient_messages
  for insert to authenticated
  with check (
    specialist_id = auth.uid()::text and
    patient_id in (select id from public.patients where specialist_id = auth.uid()::text));

-- Só pode anular mensagens que o paciente ainda não leu
drop policy if exists "especialista anula mensagens por ler" on public.patient_messages;
create policy "especialista anula mensagens por ler" on public.patient_messages
  for delete to authenticated
  using (
    read_at is null and
    patient_id in (select id from public.patients where specialist_id = auth.uid()::text));
