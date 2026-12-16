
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

        [Serializable]
        private class ReactRequest
        {
            public string action;
            public string code;
            public string pin;
            public string exercise;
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
        }

        [Serializable]
        private class ReactResponse
        {
            public string type;
            public bool success;
            public string message;
            public string patient;
            public ExerciseData[] exercises;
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

            webView.SetVisibility(true);
            webView.LoadURL("http://localhost:5173/");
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

            recorder.RetryPending();

            BuildPlanExercises();

            ReactResponse response = new ReactResponse
            {
                type = "login",
                success = true,
                message = "Sessão iniciada com sucesso.",
                patient = PatientSession.Code,
                exercises = exerciseData.ToArray()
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
                    target_angle = item.target_angle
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

            webView.SetVisibility(false);

            gsm.BeginWithExercises(
                planExercises.ToArray(),
                selected
            );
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

            webView.SetVisibility(true);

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
            if (webView != null)
            {
                webView.SetVisibility(false);
                Destroy(webView);
            }
        }
    }
}
