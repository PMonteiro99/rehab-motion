# Interface unificada, mensagens ao paciente e início universal do exercício

Branch `feature/frontend-mensagens` (18/12/2026).

## O que mudou

### 1. Design comum (dashboard + app do paciente)
- `design/tokens.css`: cores, tipografia, botões, campos, etiquetas e o bloco de mensagem. É a fonte de verdade.
- `design/MotionArc.jsx`: marca RehabMotion e diagrama do movimento (ângulo inicial → alvo).
- Cada app tem uma cópia em `src/shared/`. **Depois de alterar `design/`, correr na raiz:** `node design/sync.mjs`
- Fonte: Atkinson Hyperlegible Next (pacote `@fontsource`, funciona sem internet).
- A app do paciente usa letra base de 18 px; o dashboard usa 16 px.

### 2. Mensagens especialista → paciente
| Onde | O quê |
|---|---|
| BD | Tabela `patient_messages` (tipo `elogio` / `melhorar` / `lembrete`, texto até 500 caracteres, `session_uid`, `read_at`) |
| Supabase | `analysis/supabase/03_mensagens.sql`: regras de acesso (o especialista só vê/envia/anula mensagens dos seus pacientes; só anula as que ainda não foram lidas) |
| API | `GET /me/messages` (por ler, máx. 5) e `POST /me/messages/{id}/read` |
| Dashboard | Caixa "Mensagem para o paciente" no ecrã da sessão (fica ligada à sessão) e no ecrã do paciente (mensagem geral). Mostra a pré-visualização e o estado "Lida / Ainda não lida" |
| Unity | `PatientWebView` carrega as mensagens no login e envia-as ao React; "Marcar como lida" chama a API |
| App | As mensagens aparecem no topo da lista de exercícios até o paciente as marcar como lidas |

### 3. Início universal do exercício (Unity, sem cliques)
`SessionStartFlow` (MonoBehaviour, cria-se sozinho como o `ExerciseHud`):
1. **Distância**: deteta se a pessoa está perto/longe demais pela largura dos ombros na imagem; precisa de ver cabeça, ombros e cotovelos (e ancas/joelhos nos exercícios de membros inferiores).
2. **Calibração em T**: braços abertos à altura dos ombros durante 3 s; mede o ângulo do cotovelo esticado dos dois lados (`BodyCalibration`).
3. **Contagem 3, 2, 1** e passa para `Execution`.

- O ecrã de instruções com botão e a calibração em 2 passos (esticar/dobrar) deixam de ser usados.
- O valor "dobrado" passa a ser estimado a partir do esticado (`RepetitionCounter.SetRestOnlyCalibration`).
- "Repetir exercício" volta a passar pelos 3 passos. "Voltar aos exercícios" mostra outra vez a app React (estado novo `GameState.Menu`).
- O lado (esquerdo/direito) vem do plano do especialista.

**Opções no Inspector do `GameStateManager`:**
- `Use Guided Start` (ligado): desligar volta à silhueta antiga com o botão "Começar".
- `Ask Side Before Start` (desligado): ligar volta a pedir "mexa o braço que vai usar" antes de contar.

**Afinar no Inspector do `SessionStartFlow`** (o objeto aparece em Play mode; para guardar valores, criar um GameObject na cena com o script):
`Too Close Shoulder Width` (0,22), `Too Far Shoulder Width` (0,07), `Calibration Seconds` (3), `Min Elbow Angle` (135°).

## Como pôr a funcionar

1. **Supabase**: SQL Editor → correr `analysis/supabase/03_mensagens.sql`.
2. **API**: reiniciar (`uvicorn server.api:app --reload` dentro de `analysis/`). Cria a tabela se ainda não existir.
3. **Dashboard e app**: `npm install` em `dashboard/` e em `patient-ui/` (há uma dependência nova: a fonte).
4. **Unity**: abrir o projeto. Os scripts novos (`SessionStartFlow`, `Data/BodyCalibration`) não precisam de ser arrastados para nada.

## Testar sem Supabase nem Unity (modo demonstração)
- **App do paciente**: `npm run dev` em `patient-ui/` e abrir `http://localhost:5173/?demo`. Qualquer código entra; o PIN `000000` simula um erro.
- **Dashboard**: em `dashboard/.env` pôr `VITE_DEMO=1` e correr `npm run dev`. Tem 3 pacientes e 5 sessões de exemplo; nada é gravado.

## Testes
`python -m pytest tests -q` dentro de `analysis/`: 5 testes novos das mensagens.
Os 4 testes de upload já falhavam antes desta alteração: precisam de `analysis/sessions/teste_flexao_cotovelo.jsonl`, que não está no repositório.

## Codificação dos ficheiros C#
`GameStateManager.cs` e `PatientWebView.cs` passaram de Latin-1 para UTF-8. O Unity lê UTF-8, por isso os textos com acentos que estes scripts enviam à app (ex.: "É necessário iniciar sessão") apareciam estragados.
Ainda estão em Latin-1: `ExerciseDefinition`, `SilhouetteChecker`, `SilhouetteView`, `WebViewBridge`, `PoseContract`, `AngleDebugLogger`, `LowerLimb*`, `MockPoseSource` e `UpperLimbAnglesProvider`.
