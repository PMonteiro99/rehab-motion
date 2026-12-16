# FPS + plano de exercícios por paciente — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Deteção perto de 30 fps no PC; especialista gere dados, acesso (código+PIN) e plano de exercícios de cada paciente; a app faz login e usa o plano.

**Architecture:** Unity → API FastAPI (auth do paciente, plano, upload) → Supabase Postgres. O dashboard React escreve diretamente no Supabase protegido por RLS; o PIN é gerado por uma função SQL `set_patient_pin` (bcrypt via pgcrypto) e verificado pela API com `bcrypt`.

**Tech Stack:** Unity C# (MediaPipeUnityPlugin), Python 3.11 FastAPI + SQLAlchemy 2 + PyJWT + bcrypt, Supabase (Postgres, RLS, pgcrypto), React + Vite + supabase-js.

**Spec:** `docs/superpowers/specs/2026-12-16-plano-paciente-fps-design.md`

## Global Constraints
- Pacientes só por código anónimo `^[A-Za-z0-9_-]{1,32}$`; sem nomes/emails.
- PIN: 6 dígitos; nunca guardado em claro; `pin_hash` nunca legível por `authenticated`.
- Token: JWT HS256, segredo `RM_TOKEN_SECRET` (.env), validade 12 h, claim `sub` = código do paciente.
- Bloqueio: 5 falhas por código → 5 min de recusa (HTTP 429).
- Upload sem token só com `RM_ALLOW_ANON_UPLOAD=1`.
- Limiares: repouso = start + 0.20·(target−start); alvo = target − 0.10·(target−start).
- Nenhum asset `ExerciseDefinition` é alterado em runtime (usar `Instantiate`).
- Chaves Supabase nunca no Unity; `.env` fora do Git.

## Review Focus
1. PIN errado repetido → 401 até à 5.ª falha, depois 429; PIN certo durante o bloqueio também recusado.
2. Paciente sem PIN definido (`pin_hash` nulo) tenta login → 401, sem erro 500.
3. Plano vazio (nenhum exercício atribuído) → `GET /me/plan` devolve `[]`; a app mostra aviso em vez de ficar presa.
4. Exercício do plano sem asset correspondente no Unity → ignorado com aviso na consola.
5. Token expirado/inválido no upload → 401; o Unity mantém o ficheiro na pasta de pendentes.

---

### Task 1: Modelo de dados (patients+, exercises, prescriptions)
**Files:** Modify `analysis/server/database.py`; Test `analysis/tests/test_api_plan.py`
**Produces:** `Patient.birth_year:int|None, weight_kg:float|None, height_cm:float|None, notes:str|None, pin_hash:str|None, pin_updated_at`; `Exercise(code PK str, name, joint, default_start_angle, default_target_angle, default_reps, active)`; `Prescription(id, patient_id, exercise_code, reps, start_angle, target_angle, active, updated_at)` com `UniqueConstraint(patient_id, exercise_code)`; `Patient.prescriptions`. Defaults de servidor (`server_default=func.now()`, `true`). `init_db()` acrescenta colunas novas a bases antigas.
- [ ] Teste: `init_db()` numa SQLite temporária cria as 5 tabelas e as colunas novas de `patients` (também numa BD criada com o esquema antigo).
- [ ] Implementar; teste passa.

### Task 2: Auth do paciente + plano + upload autenticado (API)
**Files:** Create `analysis/server/auth.py`; Modify `analysis/server/api.py`, `analysis/requirements.txt` (+`PyJWT>=2.8`, `bcrypt>=4.1`), `analysis/.env.example`; Test `analysis/tests/test_api_plan.py`
**Produces:** `POST /auth/patient {code,pin} → {token, patient, expires_in}`; `GET /me/plan → [{exercise, name, joint, reps, start_angle, target_angle}]`; `POST /sessions` usa `sub` do token.
- [ ] Testes (TestClient, SQLite, PIN posto com `bcrypt.hashpw`): login ok devolve token; PIN errado 401; sem PIN 401; 5 falhas → 429 mesmo com PIN certo; `/me/plan` só ativas; sem token 401; plano vazio `[]`; upload com token grava no paciente do token (ignora `patient` do ficheiro); upload sem token 401 salvo `RM_ALLOW_ANON_UPLOAD=1`.
- [ ] Implementar; testes passam.

### Task 3: SQL do Supabase
**Files:** Create `analysis/supabase/02_plano_pacientes.sql`
- [ ] `create extension pgcrypto`; defaults `now()`; grants por coluna (select em patients sem `pin_hash`; insert/update dos campos clínicos); políticas para patients (insert/update próprios), exercises (select), prescriptions (all nos próprios); função `set_patient_pin(p_patient_id int) returns text` security definer que verifica dono, gera 6 dígitos, grava `crypt(pin, gen_salt('bf'))`; seed `FlexaoCotovelo` (175→45, 10) e `AbducaoOmbro` (10→90, 10).
- [ ] Verificar: hash `$2a$` gerado por pgcrypto é aceite por `bcrypt.checkpw` (teste Python com hash fixo).

### Task 4: Dashboard
**Files:** Create `dashboard/src/components/PatientForm.jsx`, `AccessCard.jsx`, `PlanEditor.jsx`; Modify `pages/Patients.jsx`, `pages/Patient.jsx`, `styles.css`
- [ ] "Novo paciente" (código sugerido P00N), ficha editável, "Gerar PIN" (rpc `set_patient_pin`, mostra uma vez), editor do plano (upsert/ativo).
- [ ] `npm run build` sem erros.

### Task 5: FPS (Unity)
**Files:** Modify `PoseLandmarkDetectionConfig.cs` (Lite por omissão), `PoseLandmarkerRunner.cs` (timestamp para a ponte; saltar fotograma repetido), `PoseResultBridge.cs` (fila `TryDequeue`), `PoseProvider.cs` (tempo do MediaPipe), `CameraSelector.cs` (640×480 no PC); Create `Scripts/Pose/DetectionFpsOverlay.cs`
- [ ] Gravar sessão de 30 s antes/depois; `fps_real` na API sobe (meta ≥ 25).

### Task 6: Login e plano na app (Unity)
**Files:** Create `Scripts/Data/PatientSession.cs`, `Scripts/Data/RehabApiClient.cs`, `Scripts/PatientLoginScreen.cs`; Modify `ExerciseDefinition.cs` (`CreateRuntimeCopy(reps,start,target)`, limiares pela regra global), `GameStateManager.cs` (`SetExercises(ExerciseDefinition[])`, arranca só após login), `Data/SessionRecorder.cs` (código + Bearer)
- [ ] Testar no Editor: login P001 → só exercícios atribuídos, objetivo e ângulos do plano no HUD, sessão chega ao dashboard com os limiares derivados.

### Task 7: Verificação final
- [ ] Testes Python verdes; build do dashboard; percurso completo especialista → paciente → sessão → dashboard.
