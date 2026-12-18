
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Gree.UnityWebView;

namespace RehabMotion
{
    public class PatientWebView : MonoBehaviour
    {
        private WebViewObject webView;
        private GameStateManager gsm;
        private SessionRecorder recorder;

        private readonly List<ExerciseDefinition> planExercises =
            new List<ExerciseDefinition>();

        private readonly List<ExerciseData> exerciseData =
            new List<ExerciseData>();

        private bool busy;
        private bool pageLoaded;

        // Tamanho do ecrã da última vez que a página foi ajustada
        private int lastScreenWidth;
        private int lastScreenHeight;
        private DetectionFpsOverlay fpsOverlay;

        [Serializable]
        private class ReactRequest
        {
            public string action;
            public string code;
            public string pin;
            public string exercise;
            public int messageId;
        }

        [Serializable]
        private class ExerciseData
        {
            public string id;
            public string name;
            public string joint;
            public int reps;
            public float start_angle;
            public float target_angle;
            public string last_done_at;
            public int last_reps_valid;
            public int last_reps_total;
        }

        [Serializable]
        private class ReactResponse
        {
            public string type;
            public bool success;
            public string message;
            public string patient;
            public ExerciseData[] exercises;
            public PatientMessage[] messages;
        }

        private void Start()
        {
            gsm = FindFirstObjectByType<GameStateManager>();

            recorder = FindFirstObjectByType<SessionRecorder>(
                FindObjectsInactive.Include
            );

            if (gsm == null)
            {
                Debug.LogError("[PatientWebView] GameStateManager não encontrado.");
                return;
            }

            if (recorder == null)
            {
                Debug.LogError("[PatientWebView] SessionRecorder não encontrado.");
                return;
            }

            if (!gsm.UseWebViewPatientUI)
            {
                Debug.LogWarning(
                    "[PatientWebView] A interface WebView está desativada no GameManager."
                );
                return;
            }

            webView = gameObject.AddComponent<WebViewObject>();

            webView.Init(
                cb: OnReactMessage,
                err: error =>
                {
                    Debug.LogError("[PatientWebView] Erro: " + error);
                },
                ld: message =>
                {
                    Debug.Log("[PatientWebView] Página carregada: " + message);
                    pageLoaded = true;
                }
            );

            FitToScreen();
            ShowWebView(true);
            webView.LoadURL("http://localhost:5173/");

            // Botão "Voltar aos exercícios" do resumo
            gsm.OnExerciseListRequested += ShowExerciseList;
        }

        // -------------------------------------------------
        // Ecrã inteiro
        // -------------------------------------------------

        // Em Windows o plugin fixa o tamanho da página quando arranca. Ao entrar em Play
        // (ou ao redimensionar a janela) o ecrã muda e a página ficava mais pequena,
        // com a câmara a aparecer por trás. Aqui reajusta-se sempre que o tamanho muda.
        private void Update()
        {
            if (webView == null) return;
            if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight)
                FitToScreen();
        }

        private void FitToScreen()
        {
            lastScreenWidth = Screen.width;
            lastScreenHeight = Screen.height;

            // O plugin ignora SetMargins com os mesmos valores da última vez (e 0,0,0,0 já é o
            // valor inicial), por isso não recalculava o tamanho. Uma margem de 1 px seguida
            // de 0 obriga-o a medir outra vez o ecrã atual.
            webView.SetMargins(0, 0, 0, 1);
            webView.SetMargins(0, 0, 0, 0);
        }

        // Mostra/esconde a app React. Enquanto está visível, o contador de FPS da deteção
        // não se desenha por cima (só faz sentido durante o exercício).
        private void ShowWebView(bool visible)
        {
            if (webView == null) return;

            if (visible) FitToScreen();
            webView.SetVisibility(visible);

            if (fpsOverlay == null) fpsOverlay = FindFirstObjectByType<DetectionFpsOverlay>();
            if (fpsOverlay != null) fpsOverlay.enabled = !visible;
        }

        // -------------------------------------------------
        // Mensagens recebidas do React
        // -------------------------------------------------

        private void OnReactMessage(string message)
        {
            Debug.Log("[PatientWebView] Mensagem React: " + message);

            ReactRequest request;

            try
            {
                request = JsonUtility.FromJson<ReactRequest>(message);
            }
            catch (Exception e)
            {
                Debug.LogError("[PatientWebView] JSON inválido: " + e.Message);
                return;
            }

            if (request == null || string.IsNullOrEmpty(request.action))
                return;

            switch (request.action)
            {
                case "login":
                    if (!busy)
                        StartCoroutine(LoginPatient(request.code, request.pin));
                    break;

                case "selectExercise":
                    SelectExercise(request.exercise);
                    break;

                case "logout":
                    LogoutPatient();
                    break;

                case "markMessageRead":
                    if (PatientSession.IsLoggedIn && request.messageId > 0)
                    {
                        PatientSession.RemoveMessage(request.messageId);
                        StartCoroutine(RehabApiClient.MarkMessageRead(
                            recorder.ApiUrl, recorder.ApiKey, request.messageId,
                            error => { if (error != null) Debug.LogWarning("[PatientWebView] Mensagem não marcada como lida: " + error); }));
                    }
                    break;

                default:
                    Debug.LogWarning(
                        "[PatientWebView] Ação desconhecida: " + request.action
                    );
                    break;
            }
        }

        // -------------------------------------------------
        // Login do paciente
        // -------------------------------------------------

        private IEnumerator LoginPatient(string code, string pin)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            pin = (pin ?? "").Trim();

            if (string.IsNullOrEmpty(code))
            {
                SendError("Introduza o código do paciente.");
                yield break;
            }

            if (pin.Length != 6)
            {
                SendError("O PIN deve ter 6 algarismos.");
                yield break;
            }

            busy = true;

            string loginError = null;

            yield return RehabApiClient.Login(
                recorder.ApiUrl,
                recorder.ApiKey,
                code,
                pin,
                error => loginError = error
            );

            if (loginError != null)
            {
                busy = false;
                SendLoginError(loginError);
                yield break;
            }

            string planError = null;

            yield return RehabApiClient.LoadPlan(
                recorder.ApiUrl,
                recorder.ApiKey,
                error => planError = error
            );

            if (planError != null)
            {
                PatientSession.Logout();
                busy = false;
                SendLoginError(planError);
                yield break;
            }

            // Mensagens do especialista: se falhar, o login continua sem elas
            string messagesError = null;
            yield return RehabApiClient.LoadMessages(
                recorder.ApiUrl,
                recorder.ApiKey,
                error => messagesError = error
            );
            if (messagesError != null)
            {
                Debug.LogWarning("[PatientWebView] Mensagens não carregadas: " + messagesError);
                PatientSession.SetMessages(null);
            }

            recorder.RetryPending();

            BuildPlanExercises();

            ReactResponse response = new ReactResponse
            {
                type = "login",
                success = true,
                message = "Sessão iniciada com sucesso.",
                patient = PatientSession.Code,
                exercises = exerciseData.ToArray(),
                messages = CurrentMessages()
            };

            busy = false;

            SendResponse(response);
        }

        // -------------------------------------------------
        // Construção do plano
        // -------------------------------------------------

        private void BuildPlanExercises()
        {
            planExercises.Clear();
            exerciseData.Clear();

            ExerciseDefinition[] assets = gsm.AvailableExercises;

            foreach (var item in PatientSession.Plan)
            {
                ExerciseDefinition asset = null;

                foreach (var a in assets)
                {
                    if (a != null &&
                        string.Equals(
                            a.name,
                            item.exercise,
                            StringComparison.OrdinalIgnoreCase
                        ))
                    {
                        asset = a;
                        break;
                    }
                }

                if (asset == null)
                {
                    Debug.LogWarning(
                        "[PatientWebView] Exercício não encontrado: " +
                        item.exercise
                    );

                    continue;
                }

                ExerciseDefinition copy = asset.CreateRuntimeCopy(
                    item.reps,
                    item.start_angle,
                    item.target_angle
                );

                planExercises.Add(copy);

                exerciseData.Add(new ExerciseData
                {
                    id = item.exercise,
                    name = item.name,
                    joint = item.joint,
                    reps = item.reps,
                    start_angle = item.start_angle,
                    target_angle = item.target_angle,
                    last_done_at = item.last_done_at,
                    last_reps_valid = item.last_reps_valid,
                    last_reps_total = item.last_reps_total
                });
            }

            Debug.Log(
                "[PatientWebView] Exercícios carregados: " +
                planExercises.Count
            );
        }

        // -------------------------------------------------
        // Seleção do exercício
        // -------------------------------------------------

        private void SelectExercise(string exerciseCode)
        {
            if (!PatientSession.IsLoggedIn)
            {
                SendError("É necessário iniciar sessão.");
                return;
            }

            int index = exerciseData.FindIndex(
                item => string.Equals(
                    item.id,
                    exerciseCode,
                    StringComparison.OrdinalIgnoreCase
                )
            );

            if (index < 0 || index >= planExercises.Count)
            {
                SendError("Não foi possível encontrar esse exercício.");
                return;
            }

            ExerciseDefinition selected = planExercises[index];

            Debug.Log(
                "[PatientWebView] Exercício selecionado: " +
                selected.DisplayName
            );

            ShowWebView(false);

            gsm.BeginWithExercises(
                planExercises.ToArray(),
                selected
            );
        }

        // -------------------------------------------------
        // Voltar à lista (depois do resumo do exercício)
        // -------------------------------------------------

        private void ShowExerciseList()
        {
            if (webView == null) return;

            ShowWebView(true);

            if (PatientSession.IsLoggedIn)
                StartCoroutine(RefreshMessages());
        }

        // Atualiza a lista depois de um exercício: plano (com a última sessão) e mensagens novas.
        // Se algum pedido falhar, mantém o que já estava no ecrã.
        private IEnumerator RefreshMessages()
        {
            string planError = null;
            yield return RehabApiClient.LoadPlan(recorder.ApiUrl, recorder.ApiKey, e => planError = e);
            if (planError == null) BuildPlanExercises();

            string messagesError = null;
            yield return RehabApiClient.LoadMessages(recorder.ApiUrl, recorder.ApiKey, e => messagesError = e);

            SendResponse(new ReactResponse
            {
                type = "refresh",
                success = true,
                patient = PatientSession.Code,
                exercises = exerciseData.ToArray(),
                messages = CurrentMessages()
            });
        }

        private static PatientMessage[] CurrentMessages()
        {
            var list = new List<PatientMessage>(PatientSession.Messages);
            return list.ToArray();
        }

        // -------------------------------------------------
        // Logout
        // -------------------------------------------------

        private void LogoutPatient()
        {
            if (busy)
                return;

            PatientSession.Logout();

            planExercises.Clear();
            exerciseData.Clear();

            ReactResponse response = new ReactResponse
            {
                type = "logout",
                success = true,
                message = "Sessão terminada."
            };

            ShowWebView(true);

            SendResponse(response);
        }

        // -------------------------------------------------
        // Respostas para React
        // -------------------------------------------------

        private void SendLoginError(string error)
        {
            SendResponse(new ReactResponse
            {
                type = "login",
                success = false,
                message = error
            });
        }

        private void SendError(string error)
        {
            SendResponse(new ReactResponse
            {
                type = "error",
                success = false,
                message = error
            });
        }

        private void SendResponse(ReactResponse response)
        {
            if (webView == null || !pageLoaded)
            {
                Debug.LogWarning(
                    "[PatientWebView] WebView ainda não está pronto."
                );
                return;
            }

            string json = JsonUtility.ToJson(response);

            webView.EvaluateJS(
                "if (typeof window.onUnityMessage === 'function') {" +
                "window.onUnityMessage(" + json + ");" +
                "}"
            );
        }

        private void OnDestroy()
        {
            if (gsm != null) gsm.OnExerciseListRequested -= ShowExerciseList;

            if (webView != null)
            {
                ShowWebView(false);
                Destroy(webView);
            }
        }
    }
}
