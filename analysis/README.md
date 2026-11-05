# RehabMotion — Análise e API

Fluxo: **Unity grava a sessão (.jsonl) → envia para a API → NumPy/SciPy analisam → resultados na base de dados → especialista consulta.**

## Instalar (uma vez)
```powershell
cd C:\dev\rehab-motion\analysis
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r requirements.txt
```

## Arrancar a API
```powershell
cd C:\dev\rehab-motion\analysis
.\.venv\Scripts\Activate.ps1
uvicorn server.api:app --reload
```
- Documentação interativa: http://127.0.0.1:8000/docs
- Base de dados (SQLite): `data/rehabmotion.db`
- Ficheiros originais recebidos: `data/raw/`

## Endpoints
| Método | Caminho | Para quê |
|---|---|---|
| POST | `/sessions?patient=P001` | Unity envia o .jsonl; devolve o resumo da análise |
| GET | `/patients` | Lista de pacientes (códigos anónimos) |
| GET | `/patients/{code}/sessions` | Evolução de um paciente |
| GET | `/sessions/{uid}` | Detalhe de uma sessão, com repetições |
| PATCH | `/sessions/{uid}/review` | Especialista marca como revista e deixa notas |

## Testar sem Unity
```powershell
python test_angles.py
python generate_test_data.py --joint elbow
python send_test_session.py sessions\teste_flexao_cotovelo.jsonl
```

## Estrutura
- `rehab_analysis/` — cálculos (ângulos, filtro, repetições, métricas). Espelha `AngleCalculator`, `UpperLimbAnglesProvider` e `RepetitionCounter.Correct` do Unity: **se mudarem as contas no Unity, mudem aqui.**
- `analyze.py` — análise de um ficheiro (também funciona sozinho: `python analyze.py <ficheiro>`)
- `server/` — API FastAPI + modelo da base de dados (SQLAlchemy)
- `config/analysis.json` — parâmetros do filtro e da deteção. Os limiares clínicos vêm do `ExerciseDefinition`.

## Produção
- PostgreSQL: definir `RM_DATABASE_URL=postgresql+psycopg://user:pass@host:5432/rehabmotion` e `pip install psycopg[binary]`
- Proteção: definir `RM_API_KEY=<segredo>` e pôr o mesmo valor no campo **Api Key** do `SessionRecorder`
- Usar HTTPS (ex.: atrás de um Nginx)

## Privacidade (RGPD)
Pacientes identificados **só por código anónimo** (P001…). Nomes e contactos não entram nesta base de dados.
