
-- RehabMotion · Dados do paciente, acesso à app (PIN) e plano de exercícios
-- Correr UMA vez no Supabase > SQL Editor, DEPOIS de:
--   1) já ter corrido o rls.sql;
--   2) reiniciar a API (cria as tabelas exercises/prescriptions e as colunas novas de patients).
-- Pode voltar a correr-se sem estragar nada.

-- 0) Encriptação do PIN (bcrypt) ---------------------------------------------
create extension if not exists pgcrypto with schema extensions;

-- 1) Valores por omissão (para inserts feitos pelo dashboard) ------------------
alter table public.patients      alter column created_at set default now();
alter table public.prescriptions alter column updated_at set default now();
alter table public.prescriptions alter column active     set default true;
alter table public.exercises     alter column active     set default true;

-- 2) Validações ----------------------------------------------------------------
alter table public.patients drop constraint if exists patients_code_formato;
alter table public.patients add  constraint patients_code_formato check (code ~ '^[A-Za-z0-9_-]{1,32}$');
alter table public.patients drop constraint if exists patients_dados_validos;
alter table public.patients add  constraint patients_dados_validos check (
  (birth_year is null or birth_year between 1900 and extract(year from now())::int) and
  (weight_kg  is null or weight_kg  between 1 and 400) and
  (height_cm  is null or height_cm  between 30 and 250));

alter table public.prescriptions drop constraint if exists prescriptions_valores_validos;
alter table public.prescriptions add  constraint prescriptions_valores_validos check (
  reps between 1 and 100 and
  start_angle between 0 and 180 and target_angle between 0 and 180 and
  abs(start_angle - target_angle) >= 10);

-- updated_at automático
create or replace function public.touch_updated_at() returns trigger
language plpgsql as $$ begin new.updated_at := now(); return new; end $$;
drop trigger if exists prescriptions_touch on public.prescriptions;
create trigger prescriptions_touch before update on public.prescriptions
  for each row execute function public.touch_updated_at();

-- 3) RLS nas tabelas novas -----------------------------------------------------
alter table public.exercises     enable row level security;
alter table public.prescriptions enable row level security;
revoke all on public.exercises, public.prescriptions from anon;
revoke all on public.exercises, public.prescriptions from authenticated;

-- 4) patients: o especialista lê (SEM pin_hash), cria e edita os seus ----------
revoke select, insert, update on public.patients from authenticated;
grant select (id, code, specialist_id, created_at, birth_year, weight_kg, height_cm, notes, pin_updated_at)
  on public.patients to authenticated;
grant insert (code, specialist_id, birth_year, weight_kg, height_cm, notes) on public.patients to authenticated;
grant update (birth_year, weight_kg, height_cm, notes) on public.patients to authenticated;
grant usage on sequence public.patients_id_seq to authenticated;

drop policy if exists "especialista cria os seus pacientes" on public.patients;
create policy "especialista cria os seus pacientes" on public.patients
  for insert to authenticated with check (specialist_id = auth.uid()::text);

drop policy if exists "especialista edita os seus pacientes" on public.patients;
create policy "especialista edita os seus pacientes" on public.patients
  for update to authenticated
  using      (specialist_id = auth.uid()::text)
  with check (specialist_id = auth.uid()::text);

-- 5) exercises: catálogo só de leitura -----------------------------------------
grant select on public.exercises to authenticated;
drop policy if exists "especialistas leem o catalogo" on public.exercises;
create policy "especialistas leem o catalogo" on public.exercises
  for select to authenticated using (true);

-- 6) prescriptions: o especialista gere o plano dos seus pacientes ---------------
grant select, delete on public.prescriptions to authenticated;
grant insert (patient_id, exercise_code, reps, start_angle, target_angle, active) on public.prescriptions to authenticated;
grant update (reps, start_angle, target_angle, active) on public.prescriptions to authenticated;
grant usage on sequence public.prescriptions_id_seq to authenticated;

drop policy if exists "especialista gere planos dos seus pacientes" on public.prescriptions;
create policy "especialista gere planos dos seus pacientes" on public.prescriptions
  for all to authenticated
  using      (patient_id in (select id from public.patients where specialist_id = auth.uid()::text))
  with check (patient_id in (select id from public.patients where specialist_id = auth.uid()::text));

-- 7) Gerar/renovar o PIN de acesso à app -----------------------------------------
-- Devolve o PIN em texto UMA vez (para o especialista entregar ao paciente);
-- na base de dados fica só o hash bcrypt, que a API compara no login.
create or replace function public.set_patient_pin(p_patient_id integer)
returns text
language plpgsql
security definer
set search_path = public, extensions
as $$
declare
  v_pin text;
begin
  if not exists (select 1 from public.patients
                 where id = p_patient_id and specialist_id = auth.uid()::text) then
    raise exception 'Paciente não encontrado ou não é seu.' using errcode = '42501';
  end if;

  -- 6 dígitos com gerador criptográfico (não random())
  v_pin := lpad(((('x' || encode(gen_random_bytes(4), 'hex'))::bit(32)::bigint) % 1000000)::text, 6, '0');

  update public.patients
     set pin_hash = crypt(v_pin, gen_salt('bf', 10)),
         pin_updated_at = now()
   where id = p_patient_id;

  return v_pin;
end $$;

revoke all on function public.set_patient_pin(integer) from public, anon;
grant execute on function public.set_patient_pin(integer) to authenticated;

-- 8) Catálogo inicial (code = nome do asset ExerciseDefinition no Unity) ----------
insert into public.exercises (code, name, joint, default_start_angle, default_target_angle, default_reps, active) values
  ('FlexaoCotovelo', 'Flexão do cotovelo', 'RightElbow', 175, 45, 10, true),
  ('AbducaoOmbro', 'Abdução do ombro', 'RightShoulder', 10, 90, 10, true),
  ('FlexaoJoelho', 'Flexão do joelho', 'RightKnee', 170, 90, 10, true),
  ('DorsiflexaoTornozeloDireito', 'Dorsiflexão do tornozelo direito', 'RightAnkle', 90, 110, 10, true),
  ('DorsiflexaoTornozeloEsquerdo', 'Dorsiflexão do tornozelo esquerdo', 'LeftAnkle', 90, 110, 10, true)
on conflict (code) do nothing;

-- Quando for criado um exercício novo no Unity, acrescentar aqui uma linha
-- com o MESMO nome do asset ExerciseDefinition.
