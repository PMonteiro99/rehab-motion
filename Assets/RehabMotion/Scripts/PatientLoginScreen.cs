
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RehabMotion
{
    // Ecrã de entrada do paciente e lista de exercícios.
    // Só é criado quando a interface React não está ativa.
    public class PatientLoginScreen : MonoBehaviour
    {
        [Tooltip("Só no Editor: botão para jogar sem login.")]
        [SerializeField] private bool allowSkipInEditor = true;

        private GameStateManager gsm;
        private SessionRecorder recorder;

        private ExerciseDefinition[] assets;
        private readonly List<ExerciseDefinition> planExercises =
            new List<ExerciseDefinition>();

        private GameObject canvasGo;
        private GameObject loginPanel;
        private GameObject listPanel;
        private GameObject listButtons;
        private GameObject backButton;

        private TMP_InputField codeInput;
        private TMP_InputField pinInput;

        private TMP_Text status;
        private TMP_Text listTitle;
        private TMP_Text listStatus;

        private Button loginButton;
        private bool busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<PatientLoginScreen>() != null)
                return;

            var g = FindFirstObjectByType<GameStateManager>();

            if (g == null || !g.RequirePatientLogin)
                return;

            // Não criar o login Unity se o React estiver ativo.
            if (g.UseWebViewPatientUI)
                return;

            new GameObject("PatientLoginScreen")
                .AddComponent<PatientLoginScreen>();
        }

        private void Start()
        {
            gsm = FindFirstObjectByType<GameStateManager>();

            recorder = FindFirstObjectByType<SessionRecorder>(
                FindObjectsInactive.Include
            );

            assets = gsm != null && gsm.AvailableExercises != null
                ? (ExerciseDefinition[])gsm.AvailableExercises.Clone()
                : new ExerciseDefinition[0];

            EnsureEventSystem();
            BuildUi();

            if (gsm != null)
                gsm.OnStateChanged += OnState;

            ShowLogin();
        }

        private void OnDestroy()
        {
            if (gsm != null)
                gsm.OnStateChanged -= OnState;
        }

        private void Update()
        {
            if (loginPanel != null &&
                loginPanel.activeSelf &&
                !busy &&
                (Input.GetKeyDown(KeyCode.Return) ||
                 Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                OnLoginClicked();
            }
        }

        private void OnState(GameState state)
        {
            if (backButton != null)
            {
                backButton.SetActive(
                    state == GameState.Summary &&
                    PatientSession.IsLoggedIn
                );
            }
        }

        private void ShowLogin()
        {
            canvasGo.SetActive(true);
            loginPanel.SetActive(true);
            listPanel.SetActive(false);
            backButton.SetActive(false);

            pinInput.text = "";
            status.text = "";

            codeInput.Select();
        }

        private void OnLoginClicked()
        {
            if (busy) return;

            string code = codeInput.text.Trim().ToUpperInvariant();
            string pin = pinInput.text.Trim();

            if (code.Length == 0)
            {
                status.text = "Escreva o código do paciente.";
                return;
            }

            if (pin.Length != 6)
            {
                status.text = "O PIN tem 6 algarismos.";
                return;
            }

            if (recorder == null)
            {
                status.text =
                    "Falta o SessionRecorder na cena.";
                return;
            }

            busy = true;
            loginButton.interactable = false;
            status.text = "A entrar...";

            StartCoroutine(
                RehabApiClient.Login(
                    recorder.ApiUrl,
                    recorder.ApiKey,
                    code,
                    pin,
                    err =>
                    {
                        if (err != null)
                        {
                            Done(err);
                            return;
                        }

                        status.text = "A carregar o plano...";

                        StartCoroutine(
                            RehabApiClient.LoadPlan(
                                recorder.ApiUrl,
                                recorder.ApiKey,
                                err2 =>
                                {
                                    if (err2 != null)
                                        PatientSession.Logout();

                                    Done(err2);

                                    if (err2 == null)
                                    {
                                        recorder.RetryPending();
                                        BuildPlanExercises();
                                        ShowPlan();
                                    }
                                }
                            )
                        );
                    }
                )
            );
        }

        private void Done(string error)
        {
            busy = false;
            loginButton.interactable = true;
            status.text = error ?? "";
        }

        private void ShowPlan()
        {
            loginPanel.SetActive(false);
            listPanel.SetActive(true);
            canvasGo.SetActive(true);
            backButton.SetActive(false);

            foreach (Transform child in listButtons.transform)
                Destroy(child.gameObject);

            listTitle.text =
                $"Olá! Paciente {PatientSession.Code}\n" +
                "<size=70%>Escolha o exercício</size>";

            if (planExercises.Count == 0)
            {
                listStatus.text =
                    "Ainda não tem exercícios atribuídos.\n" +
                    "Fale com o seu fisioterapeuta.";

                return;
            }

            listStatus.text = "";

            foreach (var ex in planExercises)
            {
                var chosen = ex;

                string dir = ex.TargetAngle < ex.StartAngle
                    ? "fletir"
                    : "elevar";

                MakeButton(
                    listButtons.transform,
                    $"{ex.DisplayName}\n" +
                    $"<size=70%>{ex.Repetitions} repetições · " +
                    $"{ex.StartAngle:0}° até {ex.TargetAngle:0}° ({dir})</size>",
                    () => StartExercise(chosen),
                    110f
                );
            }
        }

        private void BuildPlanExercises()
        {
            planExercises.Clear();

            foreach (var item in PatientSession.Plan)
            {
                ExerciseDefinition asset = null;

                foreach (var a in assets)
                {
                    if (a != null &&
                        string.Equals(
                            a.name,
                            item.exercise,
                            System.StringComparison.OrdinalIgnoreCase
                        ))
                    {
                        asset = a;
                        break;
                    }
                }

                if (asset == null)
                {
                    Debug.LogWarning(
                        $"[PatientLogin] O plano tem '{item.exercise}', " +
                        "mas não existe um ExerciseDefinition com esse nome."
                    );

                    continue;
                }

                planExercises.Add(
                    asset.CreateRuntimeCopy(
                        item.reps,
                        item.start_angle,
                        item.target_angle
                    )
                );
            }
        }

        private void StartExercise(ExerciseDefinition ex)
        {
            canvasGo.SetActive(false);

            gsm.BeginWithExercises(
                planExercises.ToArray(),
                ex
            );
        }

        private void SkipLogin()
        {
            if (assets.Length == 0)
            {
                status.text =
                    "Não há exercícios em Available Exercises.";

                return;
            }

            canvasGo.SetActive(false);
            gsm.BeginWithExercises(assets, assets[0]);
        }

        private void Logout()
        {
            PatientSession.Logout();
            ShowLogin();
        }

        private static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null)
                return;

            new GameObject(
                "EventSystem",
                typeof(EventSystem),
                typeof(StandaloneInputModule)
            );
        }

        private void BuildUi()
        {
            canvasGo = new GameObject(
                "LoginCanvas",
                typeof(RectTransform)
            );

            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode =
                CanvasScaler.ScaleMode.ScaleWithScreenSize;

            bool portrait = Screen.height > Screen.width;

            scaler.referenceResolution = portrait
                ? new Vector2(1080f, 1920f)
                : new Vector2(1920f, 1080f);

            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var bg = MakeRect(
                "Fundo",
                canvasGo.transform,
                Vector2.zero,
                Vector2.one
            );

            bg.gameObject.AddComponent<Image>().color =
                new Color(0.05f, 0.07f, 0.1f, 0.96f);

            // Login
            loginPanel = Panel("Login", bg);

            Label(
                loginPanel.transform,
                "RehabMotion",
                64,
                90f,
                FontStyles.Bold
            );

            Label(
                loginPanel.transform,
                "Entre com o código e o PIN que o seu fisioterapeuta lhe deu.",
                30,
                90f
            );

            codeInput = MakeInput(
                loginPanel.transform,
                "Código (ex.: P001)",
                false
            );

            pinInput = MakeInput(
                loginPanel.transform,
                "PIN (6 algarismos)",
                true
            );

            loginButton = MakeButton(
                loginPanel.transform,
                "Entrar",
                OnLoginClicked,
                95f
            );

            status = Label(
                loginPanel.transform,
                "",
                28,
                80f
            );

            status.color = new Color(1f, 0.75f, 0.45f);

#if UNITY_EDITOR
            if (allowSkipInEditor)
            {
                MakeButton(
                    loginPanel.transform,
                    "<size=70%>Continuar sem login (só no Editor)</size>",
                    SkipLogin,
                    60f,
                    ghost: true
                );
            }
#endif

            // Lista de exercícios
            listPanel = Panel("Plano", bg);

            listTitle = Label(
                listPanel.transform,
                "",
                48,
                130f,
                FontStyles.Bold
            );

            listButtons = new GameObject(
                "Exercicios",
                typeof(RectTransform)
            );

            listButtons.transform.SetParent(
                listPanel.transform,
                false
            );

            var vl = listButtons.AddComponent<VerticalLayoutGroup>();

            vl.spacing = 16;
            vl.childControlHeight = true;
            vl.childControlWidth = true;
            vl.childForceExpandHeight = false;

            listStatus = Label(
                listPanel.transform,
                "",
                30,
                110f
            );

            MakeButton(
                listPanel.transform,
                "Sair",
                Logout,
                70f,
                ghost: true
            );

            // Botão para voltar à lista
            var backCanvas = new GameObject(
                "VoltarCanvas",
                typeof(RectTransform)
            );

            backCanvas.transform.SetParent(transform, false);

            var bc = backCanvas.AddComponent<Canvas>();
            bc.renderMode = RenderMode.ScreenSpaceOverlay;
            bc.sortingOrder = 220;

            var bs = backCanvas.AddComponent<CanvasScaler>();
            bs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            bs.referenceResolution = scaler.referenceResolution;
            bs.matchWidthOrHeight = 0.5f;

            backCanvas.AddComponent<GraphicRaycaster>();

            var holder = MakeRect(
                "Holder",
                backCanvas.transform,
                new Vector2(0.62f, 0.925f),
                new Vector2(0.97f, 0.995f)
            );

            backButton = MakeButton(
                holder,
                "Outro exercício",
                ShowPlan,
                0f
            ).gameObject;

            var brt = (RectTransform)backButton.transform;

            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = brt.offsetMax = Vector2.zero;
        }

        private static RectTransform MakeRect(
            string name,
            Transform parent,
            Vector2 min,
            Vector2 max
        )
        {
            var go = new GameObject(
                name,
                typeof(RectTransform)
            );

            go.transform.SetParent(parent, false);

            var rt = (RectTransform)go.transform;

            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            return rt;
        }

        private static GameObject Panel(
            string name,
            Transform parent
        )
        {
            var rt = MakeRect(
                name,
                parent,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f)
            );

            rt.sizeDelta = new Vector2(760f, 0f);

            var vl = rt.gameObject.AddComponent<VerticalLayoutGroup>();

            vl.spacing = 18;
            vl.childAlignment = TextAnchor.MiddleCenter;
            vl.childControlHeight = true;
            vl.childControlWidth = true;
            vl.childForceExpandHeight = false;

            rt.gameObject.AddComponent<ContentSizeFitter>()
                .verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            return rt.gameObject;
        }

        private static TMP_Text Label(
            Transform parent,
            string text,
            float size,
            float height,
            FontStyles style = FontStyles.Normal
        )
        {
            var go = new GameObject(
                "Texto",
                typeof(RectTransform)
            );

            go.transform.SetParent(parent, false);

            var t = go.AddComponent<TextMeshProUGUI>();

            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white;
            t.raycastTarget = false;

            go.AddComponent<LayoutElement>().preferredHeight = height;

            return t;
        }

        private static Button MakeButton(
            Transform parent,
            string text,
            UnityEngine.Events.UnityAction onClick,
            float height,
            bool ghost = false
        )
        {
            var go = new GameObject(
                "Botao",
                typeof(RectTransform)
            );

            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();

            img.color = ghost
                ? new Color(1f, 1f, 1f, 0.08f)
                : new Color(0.16f, 0.45f, 0.85f, 1f);

            var b = go.AddComponent<Button>();

            b.targetGraphic = img;
            b.onClick.AddListener(onClick);

            if (height > 0f)
            {
                go.AddComponent<LayoutElement>()
                    .preferredHeight = height;
            }

            var t = MakeRect(
                "Texto",
                go.transform,
                Vector2.zero,
                Vector2.one
            );

            t.offsetMin = new Vector2(16f, 6f);
            t.offsetMax = new Vector2(-16f, -6f);

            var label = t.gameObject.AddComponent<TextMeshProUGUI>();

            label.text = text;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18;
            label.fontSizeMax = 40;
            label.raycastTarget = false;

            return b;
        }

        private static TMP_InputField MakeInput(
            Transform parent,
            string placeholder,
            bool pin
        )
        {
            var go = new GameObject(
                pin ? "PIN" : "Codigo",
                typeof(RectTransform)
            );

            go.SetActive(false);
            go.transform.SetParent(parent, false);

            go.AddComponent<Image>().color =
                new Color(1f, 1f, 1f, 0.95f);

            go.AddComponent<LayoutElement>()
                .preferredHeight = 90f;

            var area = MakeRect(
                "Text Area",
                go.transform,
                Vector2.zero,
                Vector2.one
            );

            area.offsetMin = new Vector2(20f, 8f);
            area.offsetMax = new Vector2(-20f, -8f);

            area.gameObject.AddComponent<RectMask2D>();

            var ph = MakeRect(
                "Placeholder",
                area,
                Vector2.zero,
                Vector2.one
            ).gameObject.AddComponent<TextMeshProUGUI>();

            ph.text = placeholder;
            ph.fontSize = 36;
            ph.color = new Color(0f, 0f, 0f, 0.4f);
            ph.alignment = TextAlignmentOptions.MidlineLeft;
            ph.fontStyle = FontStyles.Italic;

            var txt = MakeRect(
                "Text",
                area,
                Vector2.zero,
                Vector2.one
            ).gameObject.AddComponent<TextMeshProUGUI>();

            txt.fontSize = 40;
            txt.color = Color.black;
            txt.alignment = TextAlignmentOptions.MidlineLeft;

            var input = go.AddComponent<TMP_InputField>();

            input.textViewport = area;
            input.textComponent = txt;
            input.placeholder = ph;

            input.contentType = pin
                ? TMP_InputField.ContentType.Pin
                : TMP_InputField.ContentType.Standard;

            input.characterLimit = pin ? 6 : 32;
            input.lineType = TMP_InputField.LineType.SingleLine;

            go.SetActive(true);

            return input;
        }
    }
}
