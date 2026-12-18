using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabMotion
{
    // Início universal de qualquer exercício, sem cliques:
    //   1. Distância   - o paciente afasta-se até a câmara o ver por inteiro (deteção automática)
    //   2. Calibração  - braços abertos em T durante 3 s (mede o braço esticado)
    //   3. Contagem    - 3, 2, 1 e o exercício começa (estado Execution)
    //
    // MonoBehaviour que se cria sozinho ao arrancar a cena (como o ExerciseHud): não é preciso
    // arrastá-lo para nenhum objeto. Substitui o painel antigo da silhueta e o ecrã de instruções
    // com o botão "Começar" (ver GameStateManager > Use Guided Start).
    public class SessionStartFlow : MonoBehaviour
    {
        private enum Phase { Idle, Distance, Calibrate, Countdown }
        private enum Fit { NoPerson, TooClose, TooFar, PartlyHidden, Ok }

        // Índices MediaPipe Pose
        private const int Nose = 0, LShoulder = 11, RShoulder = 12, LElbow = 13, RElbow = 14,
                          LWrist = 15, RWrist = 16, LHip = 23, RHip = 24, LKnee = 25, RKnee = 26;

        // Paleta igual à da app e do dashboard (design/tokens.css)
        private static readonly Color Ink = new Color(0.07f, 0.19f, 0.17f, 0.92f);
        private static readonly Color Pine = new Color(0.11f, 0.42f, 0.36f, 1f);
        private static readonly Color Mint = new Color(0.54f, 0.85f, 0.75f, 1f);
        private static readonly Color Amber = new Color(0.96f, 0.74f, 0.33f, 1f);
        private static readonly Color Soft = new Color(0.87f, 0.92f, 0.90f, 1f);
        private static readonly Color Track = new Color(1f, 1f, 1f, 0.18f);

        [Header("Fonte de pose (vazio = procura sozinho)")]
        [SerializeField] private MonoBehaviour poseSourceBehaviour;

        [Header("Distância (largura dos ombros na imagem, 0..1)")]
        [Tooltip("Acima disto a pessoa está perto demais: os braços abertos não cabem na imagem.")]
        [SerializeField] private float tooCloseShoulderWidth = 0.22f;
        [Tooltip("Abaixo disto está longe demais: a deteção perde precisão.")]
        [SerializeField] private float tooFarShoulderWidth = 0.07f;
        [SerializeField] private float distanceHoldSeconds = 1.0f;

        [Header("Calibração em T")]
        [SerializeField] private float calibrationSeconds = 3f;
        [Tooltip("Ângulo mínimo do cotovelo (MediaPipe) para contar como braço esticado.")]
        [SerializeField] private float minElbowAngle = 135f;

        [Header("Contagem")]
        [SerializeField] private int countdownFrom = 3;

        [Header("Deteção")]
        [SerializeField] private float minVisibility = 0.5f;
        [SerializeField] private float frameMargin = 0.02f;
        [SerializeField] private float maxFrameAgeSeconds = 0.5f;
        [Tooltip("Tempo sem ver a pessoa, durante a calibração, até voltar ao passo da distância.")]
        [SerializeField] private float lostPersonSeconds = 1.2f;

        private GameStateManager gsm;
        private IPoseSource source;
        private PoseFrame lastFrame;
        private float lastFrameTime = -10f;

        private Phase phase = Phase.Idle;
        private float holdTimer;
        private float lostTimer;
        private readonly List<float> leftSamples = new List<float>();
        private readonly List<float> rightSamples = new List<float>();
        private readonly List<float> widthSamples = new List<float>();

        // Interface
        private GameObject root, card, countdownGo, figureGo;
        private TMP_Text exerciseTitle, exerciseGoal, stepText, mainText, hintText, countdownText;
        private RectTransform progressFill;
        private Image progressImg;
        private readonly Image[] stepDots = new Image[3];
        private static Sprite rounded, circle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<SessionStartFlow>() != null) return;
            var manager = FindFirstObjectByType<GameStateManager>();
            if (manager == null || !manager.UseGuidedStart) return;
            new GameObject("SessionStartFlow").AddComponent<SessionStartFlow>();
        }

        // ------------------------------------------------------------------ ciclo de vida

        private void Start()
        {
            gsm = FindFirstObjectByType<GameStateManager>();
            if (gsm == null)
            {
                Debug.LogError("SessionStartFlow: não existe GameStateManager na cena.", this);
                return;
            }

            source = FindPoseSource();
            if (source == null)
            {
                Debug.LogError("SessionStartFlow: não encontrei nenhum script IPoseSource (PoseProvider ou MockPoseSource).", this);
                return;
            }
            source.OnPoseFrame += HandleFrame;

            BuildUi();
            gsm.OnStateChanged += OnState;
            OnState(gsm.CurrentState);
        }

        private void OnDestroy()
        {
            if (source != null) source.OnPoseFrame -= HandleFrame;
            if (gsm != null) gsm.OnStateChanged -= OnState;
        }

        private IPoseSource FindPoseSource()
        {
            if (poseSourceBehaviour is IPoseSource fromInspector) return fromInspector;

            // Preferir o PoseProvider real; o MockPoseSource só se for o único ativo
            var real = FindFirstObjectByType<PoseProvider>();
            if (real != null && real.isActiveAndEnabled) return real;

            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb is IPoseSource ps && mb.isActiveAndEnabled) return ps;

            return real;
        }

        private void HandleFrame(PoseFrame frame)
        {
            lastFrame = frame;
            lastFrameTime = Time.time;
        }

        private void OnState(GameState state)
        {
            StopAllCoroutines();
            if (root == null) return;
            if (state == GameState.Positioning && gsm.Started) Begin();
            else
            {
                phase = Phase.Idle;
                root.SetActive(false);
            }
        }

        private void Begin()
        {
            ExerciseDefinition ex = gsm.SelectedExercise;
            exerciseTitle.text = ex != null ? ex.DisplayName : "Exercício";
            exerciseGoal.text = ex != null
                ? ex.Repetitions + " repetições, de " + ex.StartAngle.ToString("0") + "° até " + ex.TargetAngle.ToString("0") + "°"
                : "";

            BodyCalibration.Clear();
            root.SetActive(true);
            EnterDistance();
        }

        // ------------------------------------------------------------------ passos

        private void EnterDistance()
        {
            phase = Phase.Distance;
            holdTimer = 0f;
            SetStep(0);
            card.SetActive(true);
            countdownGo.SetActive(false);
            figureGo.SetActive(false);
            mainText.text = "Afaste-se da câmara";
            hintText.text = "Até o ecrã mostrar a cabeça, os ombros e os braços.";
            SetProgress(0f, Amber);
        }

        private void EnterCalibrate()
        {
            phase = Phase.Calibrate;
            holdTimer = 0f;
            lostTimer = 0f;
            leftSamples.Clear();
            rightSamples.Clear();
            widthSamples.Clear();
            SetStep(1);
            figureGo.SetActive(true);
            mainText.text = "Abra os braços na horizontal";
            hintText.text = "Braços esticados, à altura dos ombros. Fique parado.";
            SetProgress(0f, Mint);
        }

        private IEnumerator RunCountdown()
        {
            phase = Phase.Countdown;
            SetStep(2);
            card.SetActive(false);
            countdownGo.SetActive(true);

            for (int i = countdownFrom; i > 0; i--)
            {
                countdownText.text = i.ToString();
                yield return new WaitForSeconds(1f);
            }
            countdownText.text = "Comece!";
            yield return new WaitForSeconds(0.6f);

            phase = Phase.Idle;
            root.SetActive(false);
            gsm.GoTo(GameState.Execution);
        }

        // ------------------------------------------------------------------ atualização

        private void Update()
        {
            if (phase == Phase.Distance) UpdateDistance();
            else if (phase == Phase.Calibrate) UpdateCalibrate();
        }

        private void UpdateDistance()
        {
            Fit fit = EvaluateFit(out _);

            switch (fit)
            {
                case Fit.NoPerson:
                    mainText.text = "Coloque-se em frente à câmara";
                    hintText.text = "De pé ou sentado, com a cabeça e os ombros à vista.";
                    break;
                case Fit.TooClose:
                    mainText.text = "Afaste-se um pouco mais";
                    hintText.text = "Com os braços abertos, as mãos têm de caber no ecrã.";
                    break;
                case Fit.TooFar:
                    mainText.text = "Aproxime-se um pouco";
                    hintText.text = "Está demasiado longe para a câmara o ver bem.";
                    break;
                case Fit.PartlyHidden:
                    mainText.text = "Mostre o corpo todo à câmara";
                    hintText.text = NeedsLegs()
                        ? "Este exercício precisa de ver também as ancas e os joelhos."
                        : "A cabeça, os ombros e os cotovelos têm de estar no ecrã.";
                    break;
                case Fit.Ok:
                    mainText.text = "Boa distância, fique assim";
                    hintText.text = "";
                    break;
            }

            holdTimer = fit == Fit.Ok ? holdTimer + Time.deltaTime : 0f;
            float p = Mathf.Clamp01(holdTimer / Mathf.Max(0.01f, distanceHoldSeconds));
            SetProgress(p, fit == Fit.Ok ? Mint : Amber);

            if (p >= 1f) EnterCalibrate();
        }

        private void UpdateCalibrate()
        {
            Fit fit = EvaluateFit(out float shoulderWidth);

            if (fit == Fit.NoPerson)
            {
                lostTimer += Time.deltaTime;
                if (lostTimer >= lostPersonSeconds) { EnterDistance(); return; }
            }
            else lostTimer = 0f;

            float leftRaw = float.NaN, rightRaw = float.NaN;
            bool tPose = fit != Fit.NoPerson && IsTPose(out leftRaw, out rightRaw);

            if (!tPose)
            {
                holdTimer = 0f;
                leftSamples.Clear(); rightSamples.Clear(); widthSamples.Clear();
                mainText.text = fit == Fit.TooClose ? "Afaste-se um pouco mais" : "Abra os braços na horizontal";
                hintText.text = fit == Fit.TooClose
                    ? "As mãos têm de caber no ecrã com os braços abertos."
                    : "Braços esticados, à altura dos ombros. Fique parado.";
                SetProgress(0f, Mint);
                return;
            }

            holdTimer += Time.deltaTime;
            leftSamples.Add(leftRaw);
            rightSamples.Add(rightRaw);
            widthSamples.Add(shoulderWidth);

            int secondsLeft = Mathf.CeilToInt(calibrationSeconds - holdTimer);
            mainText.text = "Fique assim";
            hintText.text = secondsLeft > 0 ? "Mais " + secondsLeft + (secondsLeft == 1 ? " segundo" : " segundos") : "";
            SetProgress(holdTimer / Mathf.Max(0.01f, calibrationSeconds), Mint);

            if (holdTimer >= calibrationSeconds)
            {
                BodyCalibration.Set(Median(leftSamples), Median(rightSamples), Median(widthSamples));
                Debug.Log($"[SessionStartFlow] Calibração em T: cotovelo esq. {BodyCalibration.LeftElbowExtendedRaw:F0}°, " +
                          $"dir. {BodyCalibration.RightElbowExtendedRaw:F0}°, ombros {BodyCalibration.ShoulderWidth:F2}");
                StartCoroutine(RunCountdown());
            }
        }

        // ------------------------------------------------------------------ avaliação da pose

        private bool FrameFresh => (Time.time - lastFrameTime) <= maxFrameAgeSeconds
                                   && lastFrame.HasPose && lastFrame.Image != null && lastFrame.Visibility != null;

        private Fit EvaluateFit(out float shoulderWidth)
        {
            shoulderWidth = float.NaN;
            if (!FrameFresh || !Visible(LShoulder) || !Visible(RShoulder)) return Fit.NoPerson;

            shoulderWidth = Mathf.Abs(P(LShoulder).x - P(RShoulder).x);
            if (shoulderWidth > tooCloseShoulderWidth) return Fit.TooClose;
            if (shoulderWidth < tooFarShoulderWidth) return Fit.TooFar;

            if (!InFrame(Nose) || !InFrame(LShoulder) || !InFrame(RShoulder) || !InFrame(LElbow) || !InFrame(RElbow))
                return Fit.PartlyHidden;

            if (NeedsLegs() && (!InFrame(LHip) || !InFrame(RHip) || !InFrame(LKnee) || !InFrame(RKnee)))
                return Fit.PartlyHidden;

            return Fit.Ok;
        }

        // Braços abertos: pulsos à altura dos ombros, afastados do corpo e cotovelos esticados
        private bool IsTPose(out float leftElbowRaw, out float rightElbowRaw)
        {
            leftElbowRaw = rightElbowRaw = float.NaN;
            if (!FrameFresh || lastFrame.World == null || lastFrame.World.Length <= RWrist) return false;
            if (!InFrame(LWrist) || !InFrame(RWrist) || !InFrame(LElbow) || !InFrame(RElbow)) return false;

            float sw = Mathf.Abs(P(LShoulder).x - P(RShoulder).x);
            if (sw < 0.01f) return false;

            if (!ArmOpen(LShoulder, LWrist, sw) || !ArmOpen(RShoulder, RWrist, sw)) return false;

            Vector3[] w = lastFrame.World;
            leftElbowRaw = AngleCalculator.AngleAt(w[LShoulder], w[LElbow], w[LWrist]);
            rightElbowRaw = AngleCalculator.AngleAt(w[RShoulder], w[RElbow], w[RWrist]);
            return leftElbowRaw >= minElbowAngle && rightElbowRaw >= minElbowAngle;
        }

        private bool ArmOpen(int shoulder, int wrist, float shoulderWidth)
        {
            Vector2 s = P(shoulder), w = P(wrist);
            bool level = Mathf.Abs(w.y - s.y) < 0.7f * shoulderWidth;   // à altura do ombro
            bool reach = Mathf.Abs(w.x - s.x) > 1.2f * shoulderWidth;   // afastado do tronco
            bool outward = Mathf.Sign(w.x - s.x) == Mathf.Sign(s.x - Mid().x); // para fora, não cruzado
            return level && reach && outward;
        }

        private Vector2 Mid() => (P(LShoulder) + P(RShoulder)) * 0.5f;

        private Vector2 P(int i) => new Vector2(lastFrame.Image[i].x, lastFrame.Image[i].y);

        private bool Visible(int i) =>
            i < lastFrame.Visibility.Length && i < lastFrame.Image.Length && lastFrame.Visibility[i] >= minVisibility;

        private bool InFrame(int i)
        {
            if (!Visible(i)) return false;
            Vector2 p = P(i);
            return p.x >= frameMargin && p.x <= 1f - frameMargin && p.y >= frameMargin && p.y <= 1f - frameMargin;
        }

        private bool NeedsLegs()
        {
            ExerciseDefinition ex = gsm != null ? gsm.SelectedExercise : null;
            if (ex == null) return false;
            return ex.Joint == TrackedJoint.LeftKnee || ex.Joint == TrackedJoint.RightKnee
                || ex.Joint == TrackedJoint.LeftHip || ex.Joint == TrackedJoint.RightHip;
        }

        private static float Median(List<float> values)
        {
            var v = new List<float>();
            foreach (float x in values) if (!float.IsNaN(x)) v.Add(x);
            if (v.Count == 0) return float.NaN;
            v.Sort();
            return v[v.Count / 2];
        }

        // ------------------------------------------------------------------ interface

        private void SetStep(int index)
        {
            string[] names = { "Distância", "Calibração", "Contagem" };
            stepText.text = "Passo " + (index + 1) + " de 3: " + names[index];
            for (int i = 0; i < stepDots.Length; i++)
                stepDots[i].color = i < index ? Mint : i == index ? Color.white : Track;
        }

        private void SetProgress(float p, Color color)
        {
            p = Mathf.Clamp01(p);
            progressFill.anchorMax = new Vector2(p, 1f);
            progressImg.enabled = p > 0.01f;
            progressImg.color = color;
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("StartFlowCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 205; // por cima do HUD (200), por baixo do botão da câmara (210)

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            bool portrait = UnityEngine.Screen.height > UnityEngine.Screen.width;
            scaler.referenceResolution = portrait ? new Vector2(1080f, 1920f) : new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            root = Rect("Inicio", canvasGo.transform, Vector2.zero, Vector2.one).gameObject;

            // Faixa superior: exercício escolhido (o paciente vê-se na câmara por baixo)
            Image top = Panel("Exercicio", root.transform, V(0f, 0.88f), V(1f, 1f), Ink, false);
            exerciseTitle = Label("Titulo", top.transform, V(0.03f, 0.45f), V(0.97f, 0.95f), "", 26, 56, TextAlignmentOptions.Left, FontStyles.Bold);
            exerciseGoal = Label("Objetivo", top.transform, V(0.03f, 0.06f), V(0.97f, 0.46f), "", 16, 32, TextAlignmentOptions.Left);
            exerciseGoal.color = Soft;

            // Cartão inferior com o passo atual
            Image c = Panel("Passo", root.transform, V(0.18f, 0.04f), V(0.82f, 0.36f), Ink, true);
            card = c.gameObject;

            figureGo = BuildTFigure(c.transform, V(0.03f, 0.22f), V(0.22f, 0.86f));

            for (int i = 0; i < 3; i++)
            {
                RectTransform dot = Rect("Ponto" + i, c.transform, V(0.27f + i * 0.035f, 0.83f), V(0.29f + i * 0.035f, 0.90f));
                stepDots[i] = dot.gameObject.AddComponent<Image>();
                stepDots[i].sprite = GetCircle();
                stepDots[i].preserveAspect = true;
            }
            stepText = Label("Etapa", c.transform, V(0.38f, 0.78f), V(0.96f, 0.94f), "", 14, 26, TextAlignmentOptions.Left);
            stepText.color = Soft;

            mainText = Label("Instrucao", c.transform, V(0.27f, 0.44f), V(0.96f, 0.78f), "", 26, 64, TextAlignmentOptions.Left, FontStyles.Bold);
            hintText = Label("Dica", c.transform, V(0.27f, 0.24f), V(0.96f, 0.46f), "", 16, 32, TextAlignmentOptions.Left);
            hintText.color = Soft;

            Image track = Panel("Progresso", c.transform, V(0.27f, 0.09f), V(0.96f, 0.17f), Track, false);
            progressFill = Rect("Preenchimento", track.transform, Vector2.zero, Vector2.one);
            progressImg = progressFill.gameObject.AddComponent<Image>();
            progressImg.sprite = GetRounded();
            progressImg.type = Image.Type.Sliced;
            progressImg.raycastTarget = false;

            // Contagem decrescente grande, ao centro
            RectTransform cd = Rect("Contagem", root.transform, V(0.35f, 0.30f), V(0.65f, 0.72f));
            countdownGo = cd.gameObject;
            Image disc = countdownGo.AddComponent<Image>();
            disc.sprite = GetCircle();
            disc.preserveAspect = true;
            disc.color = Ink;
            disc.raycastTarget = false;
            countdownText = Label("Numero", cd, V(0.1f, 0.1f), V(0.9f, 0.9f), "", 60, 300, TextAlignmentOptions.Center, FontStyles.Bold);
            countdownText.color = Mint;

            root.SetActive(false);
        }

        // Boneco em T desenhado com retângulos (sem imagens extra)
        private GameObject BuildTFigure(Transform parent, Vector2 min, Vector2 max)
        {
            RectTransform box = Rect("BonecoT", parent, min, max);
            var fitter = box.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;

            Image head = Panel("Cabeca", box, V(0.42f, 0.74f), V(0.58f, 0.90f), Mint, false);
            head.sprite = GetCircle();
            head.type = Image.Type.Simple;
            head.preserveAspect = true;
            Panel("Tronco", box, V(0.46f, 0.36f), V(0.54f, 0.72f), Color.white, false);
            Panel("Bracos", box, V(0.08f, 0.63f), V(0.92f, 0.70f), Mint, false);
            Panel("PernaE", box, V(0.40f, 0.06f), V(0.47f, 0.38f), Color.white, false);
            Panel("PernaD", box, V(0.53f, 0.06f), V(0.60f, 0.38f), Color.white, false);
            return box.gameObject;
        }

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Image Panel(string name, Transform parent, Vector2 min, Vector2 max, Color color, bool roundedCorners)
        {
            RectTransform rt = Rect(name, parent, min, max);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = GetRounded();
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = roundedCorners ? 1f : 3f;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static TMP_Text Label(string name, Transform parent, Vector2 min, Vector2 max, string text,
            float minSize, float maxSize, TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
        {
            RectTransform rt = Rect(name, parent, min, max);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.enableAutoSizing = true;
            t.fontSizeMin = minSize;
            t.fontSizeMax = maxSize;
            t.alignment = align;
            t.fontStyle = style;
            t.color = Color.white;
            t.raycastTarget = false;
            return t;
        }

        private static Sprite GetRounded()
        {
            if (rounded == null) rounded = MakeSprite(64, 20);
            return rounded;
        }

        private static Sprite GetCircle()
        {
            if (circle == null) circle = MakeSprite(128, 64);
            return circle;
        }

        // Sprite com cantos arredondados (9-slice) gerado por código. radius = size/2 dá um círculo.
        private static Sprite MakeSprite(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            float r = radius - 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Max(r - x, 0f), x - (size - 1 - r));
                    float dy = Mathf.Max(Mathf.Max(r - y, 0f), y - (size - 1 - r));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f));
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            int border = Mathf.Min(radius, size / 2 - 1);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }
    }
}
