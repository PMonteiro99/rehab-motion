# Como pôr a funcionar e testar (FPS + plano por paciente)

## 1. API (PowerShell, pasta analysis)
```powershell
cd C:\dev\rehab-motion\analysis
.\.venv\Scripts\Activate.ps1
python -m pip install -r requirements.txt
python -c "import secrets; print(secrets.token_urlsafe(48))"
```
No `analysis\.env` acrescentar (o valor é o que o comando acima imprimiu):
```
RM_TOKEN_SECRET=<valor gerado>
RM_ALLOW_ANON_UPLOAD=1
```
Testes e arranque:
```powershell
python -m pytest tests -q          # deve dar 19 passed
python -m uvicorn server.api:app --reload
```
O arranque cria no Supabase as tabelas `exercises`, `prescriptions` e as colunas novas de `patients`.

## 2. Supabase (uma vez)
Supabase > SQL Editor > colar e correr `analysis/supabase/02_plano_pacientes.sql`.

## 3. Dashboard
```powershell
cd C:\dev\rehab-motion\dashboard
npm run dev
```
Em http://localhost:5173: + Novo paciente -> abrir a ficha -> Gerar PIN (anotar) -> Plano de exercícios: atribuir e Guardar plano.

## 4. Unity
1. Abrir a cena Main e carregar Play.
2. Canto superior direito: "Deteção: XX fps" (F2 esconde). Anotar o valor.
3. Ecrã de login: código + PIN -> lista com os exercícios atribuídos -> escolher.
4. Confirmar no HUD as repetições e os ângulos do plano.
5. No fim, a sessão aparece no dashboard nesse paciente.
No Editor há "Continuar sem login" para testar sem API.

## 5. Depois de a app fazer login sempre
Pôr `RM_ALLOW_ANON_UPLOAD=0` no `analysis\.env` (deixa de aceitar sessões sem login).
