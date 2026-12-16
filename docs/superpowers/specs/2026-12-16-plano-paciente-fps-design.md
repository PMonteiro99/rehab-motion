# RehabMotion — FPS da deteção + plano de exercícios por paciente (design)

Data: 2026-12-16 · Autor: Paulo Monteiro (com Claude) · Prazo: demo AC3, 21 dez 2026

## Porquê
1. A deteção corre a ~11 fps; o sinal fica pobre e a análise reamostra a partir de poucos pontos.
2. Reunião com os orientadores: cada especialista gere os seus pacientes — dados (idade, peso, altura),
   exercícios atribuídos e, por exercício, nº de repetições e ângulo inicial/final. O especialista
   também dá ao paciente um acesso à app, onde este vê só os exercícios atribuídos.

## Objetivos
- Subir a deteção real para perto de 30 fps no PC e medi-la (antes/depois).
- Dashboard: criar paciente, editar dados, gerar PIN de acesso, atribuir/ajustar exercícios.
- App: login do paciente (código + PIN), carregar o plano e usar esses valores no jogo.
- Sessões enviadas ficam ligadas ao paciente autenticado.

## Não-objetivos
- Recuperação de PIN automática (só via especialista). Emails/nomes de pacientes (RGPD: só código anónimo).
- Interface final da app (é do Igor); aqui fica um ecrã de login funcional e simples.
- Catálogo de exercícios editável no dashboard (é semeado por SQL; o Igor acrescenta).

## Abordagens (login do paciente)
- A) Conta Supabase (email + palavra-passe) — rejeitada: pacientes sem email, exige chave admin, põe Supabase no Unity.
- **B) Código + PIN de 6 dígitos validado pela nossa API (escolhida)** — sem email, anónimo,
  e fecha a falha atual de qualquer um poder enviar sessões em nome de qualquer paciente.

## Decisões
### FPS (Unity)
- Modelo Lite por omissão no PC; webcam a 640×480/30 fps no PC.
- PoseResultBridge passa a fila (não perde resultados) e guarda o timestamp do MediaPipe.
- PoseProvider usa o timestamp do MediaPipe (convertido para o relógio do Unity), não o do Update.
- O runner só envia ao MediaPipe fotogramas novos da webcam.
- Overlay de fps (deteção) ligável, para medir.

### Mínimo/máximo
São as duas pontas do movimento: ângulo inicial (repouso) e ângulo alvo. Os limiares de contagem
derivam deles com margem: repouso = inicial deslocado 20 % da amplitude para o alvo; alvo = alvo
deslocado 10 % para o inicial (constantes num único sítio, para a Carla ajustar).

### Base de dados (Supabase)
- patients: + birth_year, weight_kg, height_cm, notes, pin_hash, pin_updated_at (pin_hash nunca legível pelo dashboard).
- exercises (catálogo): code (= nome do asset ExerciseDefinition, ex. FlexaoCotovelo), name, joint,
  default_start_angle, default_target_angle, default_reps, active.
- prescriptions: patient_id, exercise_code, reps, start_angle, target_angle, active, updated_at;
  único (patient_id, exercise_code).
- RLS: o especialista lê/cria/edita os seus pacientes e as prescrições deles; lê o catálogo.
- Função set_patient_pin(patient_id) (security definer, pgcrypto/bcrypt): gera PIN, guarda o hash,
  devolve o PIN uma única vez; só para pacientes do próprio especialista.

### API (FastAPI)
- POST /auth/patient {code, pin} → token assinado (JWT HS256, 12 h). Bloqueio 5 min após 5 falhas por código.
- GET /me/plan (Bearer) → prescrições ativas + dados do exercício.
- POST /sessions: com Bearer, o paciente vem do token. Sem token só se RM_ALLOW_ANON_UPLOAD=1 (transição).

### Dashboard (React)
- Lista: botão "Novo paciente" (código sugerido P00N, ano de nascimento, peso, altura, notas).
- Ficha: dados editáveis; "Acesso à app" (gerar/renovar PIN, mostrado uma vez); "Plano de exercícios"
  (catálogo com atribuir sim/não, repetições, ângulo inicial, ângulo alvo).

### App (Unity)
- PatientSession (token, código, plano) + ApiClient (login, plano).
- PatientLoginScreen simples (código + PIN) antes do posicionamento; o Igor pode trocar o visual.
- O plano é aplicado a cópias em runtime dos ExerciseDefinition (nunca altera os assets);
  GameStateManager só mostra os exercícios atribuídos.
- SessionRecorder usa o código do paciente autenticado e envia o token.

## Restrições
- Chaves do Supabase fora do Unity; .env fora do Git. Igor mexe na interface em paralelo:
  alterações mínimas em GameStateManager/ExerciseHud.

## Fica para quem implementa
- Estilo do ecrã de login; texto exato das mensagens; ordenação do catálogo.
