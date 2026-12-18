
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RehabMotion
{
    public class ExerciseHud : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.07f, 0.19f, 0.17f, 0.94f);
        private static readonly Color BarColor = new Color(0.07f, 0.19f, 0.17f, 0.78f);
        private static readonly Color Pine = new Color(0.11f, 0.42f, 0.36f, 1f);
        private static readonly Color Green = new Color(0.54f, 0.85f, 0.75f, 1f);
        private static readonly Color Blue = new Color(0.62f, 0.78f, 0.98f, 1f);
        private static readonly Color Amber = new Color(0.96f, 0.74f, 0.33f, 1f);
        private static readonly Color Grey = new Color(0.27f, 0.36f, 0.34f, 1f);

        private static Sprite roundedSprite;

        private GameStateManager gsm;
        private RepetitionCounter counter;
        private GameObject counterGo;
        private ExerciseDefinition ex;
        private Transform root;
        private readonly List<GameObject> oldPanels = new List<GameObject>();
        private readonly List<RepetitionResult> results = new List<RepetitionResult>();

        private GameObject instructionRoot, executionRoot, summaryRoot, countdownRoot;

        private TMP_Text instTitle, instBody, instGoal;

        private TMP_Text execTitle, execGoal, repValue, angleText, feedbackText, flashText, countdownLabel, countdownNumber;
        private GameObject flashPanel;

        private bool sideKnown;
        private TrackedJoint sideJoint;
        private bool calibrated;
        private TrackedJoint calibratedJoint;
        private float calRawRest, calRawFlex;
        private RectTransform fillRt;
        private Image fillImg;

        private TMP_Text sumStats;

        private bool counting;
        private bool finishing;
        private int targetReps;
        private int lastRepNumber;
        private float flashUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<ExerciseHud>() != null) return;
            if (FindFirstObjectByType<GameStateManager>() == null) return;
            new GameObject("ExerciseHud").AddComponent<ExerciseHud>();
        }

        private void Start()
        {
            gsm = FindFirstObjectByType<GameStateManager>();
            if (gsm == null)
            {
                Debug.LogError("ExerciseHud: não existe GameStateManager na cena.", this);
                return;
            }

            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name == "InstructionPanel" || t.name == "ExecutionPanel" || t.name == "SummaryPanel")
                    oldPanels.Add(t.gameObject);
            }

            counterGo = new GameObject("RepetitionCounter");
            counterGo.transform.SetParent(transform, false);
            counterGo.SetActive(false);

            counter = counterGo.AddComponent<RepetitionCounter>();
            counter.OnRepetition += OnRepetition;

            BuildUi();

            gsm.OnStateChanged += OnState;
            OnState(gsm.CurrentState);
        }

        private void OnDestroy()
        {
            if (gsm != null) gsm.OnStateChanged -= OnState;
            if (counter != null) counter.OnRepetition -= OnRepetition;
        }

        private void Update()
        {
#if UNITY_EDITOR && ENABLE_LEGACY_INPUT_MANAGER
            if (gsm != null)
            {
                if (Input.GetKeyDown(KeyCode.F1)) gsm.GoTo(GameState.Positioning);
                if (Input.GetKeyDown(KeyCode.F2)) gsm.GoTo(GameState.Instruction);
                if (Input.GetKeyDown(KeyCode.F3)) gsm.GoTo(GameState.Execution);
                if (Input.GetKeyDown(KeyCode.F4)) gsm.GoTo(GameState.Summary);
            }
#endif
            if (counting) UpdateLive();
        }

        private void OnState(GameState state)
        {
            StopRun();

            if (state == GameState.Positioning)
            {
                calibrated = false;
                sideKnown = false;
            }

            foreach (GameObject p in oldPanels)
                if (p != null) p.SetActive(false);

            instructionRoot.SetActive(state == GameState.Instruction);
            executionRoot.SetActive(state == GameState.Execution);
            summaryRoot.SetActive(state == GameState.Summary);
            countdownRoot.SetActive(false);

            ex = gsm.SelectedExercise;
            if (ex == null) return;

            switch (state)
            {
                case GameState.Instruction:
                    FillInstruction();
                    break;

                case GameState.Execution:
                    BeginExecution();
                    break;

                case GameState.Summary:
                    FillSummary();
                    break;
            }
        }

        private void StopRun()
        {
            StopAllCoroutines();
            counting = false;
            finishing = false;

            if (counterGo != null) counterGo.SetActive(false);
            if (flashPanel != null) flashPanel.SetActive(false);
        }

        private void FillInstruction()
        {
            instTitle.text = ex.DisplayName;
            instBody.text = ex.Instructions.Replace("\r", "");
            instGoal.text = "Objetivo: " + ex.Repetitions + " repetições";
        }

        private void BeginExecution()
        {
            results.Clear();
            targetReps = ex.Repetitions;
            lastRepNumber = 0;
            flashUntil = 0f;

            execTitle.text = ex.DisplayName;
            execGoal.text = "Mova o " + JointName(ex.Joint) + " de "
                + ex.StartAngle.ToString("0") + "° até "
                + ex.TargetAngle.ToString("0") + "°";

            repValue.text = "0 / " + targetReps;
            angleText.text = JointShort(ex.Joint) + ": --";
            feedbackText.text = "Prepare-se";
            feedbackText.color = Color.white;

            SetFill(0f, false);

            if (gsm.UseGuidedStart)
                StartCoroutine(StartCountingNow());
            else
                StartCoroutine(RunCountdown());
        }

        private IEnumerator StartCountingNow()
        {
            counterGo.SetActive(true);
            counter.StartCalibration();

            if (gsm.AskSideBeforeStart)
            {
                countdownRoot.SetActive(true);
                counter.StartSideDetection();

                yield return StartCoroutine(CalibrationStep(
                    "Mexa o braço que vai usar\n(dobre e estique o cotovelo)", 4));

                counter.FinishSideDetection();
                countdownRoot.SetActive(false);
            }

            RefreshJointTexts();

            if (IsElbow(counter.Joint))
                counter.SetRestOnlyCalibration(BodyCalibration.ExtendedRawFor(counter.Joint));

            counter.FinishCalibration();

            feedbackText.text = "Faça o movimento devagar";
            counting = true;
        }

        private IEnumerator RunCountdown()
        {
            countdownRoot.SetActive(true);

            counterGo.SetActive(true);
            counter.StartCalibration();

            if (sideKnown)
            {
                counter.SetJoint(sideJoint);
            }
            else
            {
                counter.StartSideDetection();

                yield return StartCoroutine(CalibrationStep(
                    "Mexa o braço que vai usar\n(dobre e estique o cotovelo)", 4));

                counter.FinishSideDetection();
                sideJoint = counter.Joint;
                sideKnown = true;
            }

            RefreshJointTexts();

            if (IsElbow(counter.Joint))
            {
                if (calibrated && calibratedJoint == counter.Joint)
                {
                    counter.SetCalibration(calRawRest, calRawFlex);
                }
                else
                {
                    yield return StartCoroutine(CalibrationStep(
                        "Calibração 1/2\nEstique o braço ao longo do corpo", 4));

                    float rawRest = counter.MeasureRaw(1.5f);

                    yield return StartCoroutine(CalibrationStep(
                        "Calibração 2/2\nDobre o cotovelo ao máximo\ne mantenha", 4));

                    float rawFlex = counter.MeasureRaw(1.5f);

                    if (counter.SetCalibration(rawRest, rawFlex))
                    {
                        calibrated = true;
                        calibratedJoint = counter.Joint;
                        calRawRest = rawRest;
                        calRawFlex = rawFlex;
                    }

                    yield return StartCoroutine(CalibrationStep(
                        "Estique o braço\nao longo do corpo", 2));
                }
            }

            counter.FinishCalibration();

            countdownLabel.text = "Prepare-se";

            for (int i = 3; i > 0; i--)
            {
                countdownNumber.text = i.ToString();
                yield return new WaitForSeconds(1f);
            }

            countdownLabel.text = "";
            countdownNumber.text = "Comece!";

            yield return new WaitForSeconds(0.6f);

            countdownRoot.SetActive(false);
            counting = true;
        }

        private void RefreshJointTexts()
        {
            execGoal.text = "Mova o " + JointName(counter.Joint) + " de "
                + ex.StartAngle.ToString("0") + "° até "
                + ex.TargetAngle.ToString("0") + "°";

            angleText.text = JointShort(counter.Joint) + ": --";
        }

        private IEnumerator CalibrationStep(string label, int seconds)
        {
            countdownLabel.text = label;

            for (int i = seconds; i > 0; i--)
            {
                countdownNumber.text = i.ToString();
                yield return new WaitForSeconds(1f);
            }
        }

        private void OnRepetition(RepetitionResult result)
        {
            if (finishing) return;

            results.Add(result);
            lastRepNumber = result.Number;
            flashUntil = Time.time + 1.2f;
        }

        private void UpdateLive()
        {
            float angle = counter.CurrentAngle;
            bool noAngle = float.IsNaN(angle);

            angleText.text = JointShort(counter.Joint) + ": "
                + (noAngle ? "--" : angle.ToString("0") + "°");

            repValue.text = results.Count + " / " + targetReps;

            SetFill(counter.Progress, counter.InTarget);

            if (noAngle)
            {
                feedbackText.text = "Mostre a articulação à câmara";
                feedbackText.color = Amber;
            }
            else if (counter.InTarget)
            {
                feedbackText.text = "Boa! Agora volte devagar à posição inicial";
                feedbackText.color = Green;
            }
            else if (counter.Progress > 0.6f)
            {
                feedbackText.text = "Quase lá, continue!";
                feedbackText.color = Blue;
            }
            else
            {
                feedbackText.text = "Faça o movimento devagar";
                feedbackText.color = Color.white;
            }

            bool flash = Time.time < flashUntil && lastRepNumber > 0;

            flashPanel.SetActive(flash);

            if (flash)
                flashText.text = "Repetição " + lastRepNumber + " concluída!";

            if (!finishing && results.Count >= targetReps)
            {
                finishing = true;
                StartCoroutine(FinishAfterDelay());
            }
        }

        private IEnumerator FinishAfterDelay()
        {
            yield return new WaitForSeconds(1.4f);
            gsm.ShowSummary();
        }

        private void SetFill(float progress, bool inTarget)
        {
            progress = Mathf.Clamp01(progress);
            fillRt.anchorMax = new Vector2(progress, 1f);
            fillImg.enabled = progress > 0.05f;
            fillImg.color = inTarget ? Green : Blue;
        }

        private void FillSummary()
        {
            bool lower = ex.TargetAngle < ex.StartAngle;
            float best = float.NaN;
            float totalTime = 0f;

            foreach (RepetitionResult r in results)
            {
                totalTime += r.Duration;

                if (float.IsNaN(best))
                    best = r.PeakAngle;
                else
                    best = lower ? Mathf.Min(best, r.PeakAngle) : Mathf.Max(best, r.PeakAngle);
            }

            string text = ex.DisplayName + "\n\n"
                + "Repetições feitas: " + results.Count + " de " + ex.Repetitions;

            if (results.Count > 0)
            {
                text += "\nMelhor amplitude: " + best.ToString("0") + "°"
                    + "\nTempo médio por repetição: "
                    + Format1(totalTime / results.Count) + " s";
            }
            else
            {
                text += "\nAinda não foi registada nenhuma repetição.";
            }

            sumStats.text = text;
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("HudCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;

            bool portrait = UnityEngine.Screen.height > UnityEngine.Screen.width;

            scaler.referenceResolution = portrait
                ? new Vector2(1080f, 1920f)
                : new Vector2(1920f, 1080f);

            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            root = canvasGo.transform;

            BuildInstruction();
            BuildExecution();
            BuildCountdown();
            BuildSummary();
        }

        private void BuildInstruction()
        {
            instructionRoot = NewRect("Instrucao", root, Vector2.zero, Vector2.one).gameObject;

            Image card = NewPanel("Cartao", instructionRoot.transform,
                V(0.10f, 0.07f), V(0.90f, 0.93f), PanelColor);

            TMP_Text step = NewLabel("Etapa", card.transform,
                V(0.06f, 0.90f), V(0.94f, 0.97f),
                "PRÓXIMO EXERCÍCIO", 18, 30,
                TextAlignmentOptions.Left, FontStyles.Bold);

            step.color = Blue;

            instTitle = NewLabel("Titulo", card.transform,
                V(0.06f, 0.76f), V(0.94f, 0.90f),
                "", 36, 84, TextAlignmentOptions.Left, FontStyles.Bold);

            instBody = NewLabel("Texto", card.transform,
                V(0.06f, 0.31f), V(0.94f, 0.75f),
                "", 20, 44, TextAlignmentOptions.TopLeft);

            instBody.color = new Color(0.92f, 0.94f, 0.97f, 1f);

            instGoal = NewLabel("Objetivo", card.transform,
                V(0.06f, 0.20f), V(0.94f, 0.30f),
                "", 20, 40, TextAlignmentOptions.Left, FontStyles.Bold);

            instGoal.color = Amber;

            NewButton("Comecar", card.transform,
                V(0.25f, 0.04f), V(0.75f, 0.17f),
                "Começar exercício", Pine, () => gsm.StartExecution());
        }

        private void BuildExecution()
        {
            executionRoot = NewRect("Execucao", root, Vector2.zero, Vector2.one).gameObject;

            Transform r = executionRoot.transform;

            Image top = NewPanel("BarraTopo", r,
                V(0f, 0.87f), V(1f, 1f), BarColor);

            execTitle = NewLabel("Titulo", top.transform,
                V(0.02f, 0.46f), V(0.70f, 0.98f),
                "", 28, 64, TextAlignmentOptions.Left, FontStyles.Bold);

            execGoal = NewLabel("Objetivo", top.transform,
                V(0.02f, 0.04f), V(0.70f, 0.48f),
                "", 18, 36, TextAlignmentOptions.Left);

            execGoal.color = new Color(0.85f, 0.88f, 0.93f, 1f);

            NewButton("Terminar", top.transform,
                V(0.80f, 0.16f), V(0.98f, 0.84f),
                "Terminar", Grey, () => gsm.ShowSummary());

            bool portraitUi = UnityEngine.Screen.height > UnityEngine.Screen.width;

            Image reps = NewPanel("Repeticoes", r,
                V(portraitUi ? 0.56f : 0.70f, 0.64f),
                V(0.98f, 0.85f), BarColor);

            TMP_Text repLabel = NewLabel("Rotulo", reps.transform,
                V(0.05f, 0.66f), V(0.95f, 0.97f),
                "REPETIÇÕES", 16, 34,
                TextAlignmentOptions.Center, FontStyles.Bold);

            repLabel.color = new Color(0.85f, 0.88f, 0.93f, 1f);

            repValue = NewLabel("Valor", reps.transform,
                V(0.05f, 0.03f), V(0.95f, 0.70f),
                "0 / 0", 40, 160,
                TextAlignmentOptions.Center, FontStyles.Bold);

            repValue.textWrappingMode = TextWrappingModes.NoWrap;

            Image flash = NewPanel("Aviso", r,
                V(0.25f, 0.46f), V(0.75f, 0.60f),
                new Color(Green.r, Green.g, Green.b, 0.92f));

            flashPanel = flash.gameObject;

            flashText = NewLabel("Texto", flash.transform,
                V(0.03f, 0.05f), V(0.97f, 0.95f),
                "", 28, 80, TextAlignmentOptions.Center, FontStyles.Bold);

            flashPanel.SetActive(false);

            Image bottom = NewPanel("BarraBase", r,
                V(0f, 0f), V(1f, 0.21f), BarColor);

            feedbackText = NewLabel("Feedback", bottom.transform,
                V(0.02f, 0.50f), V(0.98f, 0.98f),
                "", 26, 64, TextAlignmentOptions.Center, FontStyles.Bold);

            Image track = NewPanel("Progresso", bottom.transform,
                V(0.04f, 0.10f), V(0.68f, 0.40f),
                new Color(1f, 1f, 1f, 0.25f));

            fillRt = NewRect("Preenchimento", track.transform,
                Vector2.zero, Vector2.one);

            fillImg = fillRt.gameObject.AddComponent<Image>();
            fillImg.sprite = GetRounded();
            fillImg.type = Image.Type.Sliced;
            fillImg.raycastTarget = false;

            angleText = NewLabel("Angulo", bottom.transform,
                V(0.70f, 0.06f), V(0.98f, 0.46f),
                "", 22, 56, TextAlignmentOptions.Right, FontStyles.Bold);
        }

        private void BuildCountdown()
        {
            RectTransform rt = NewRect("Contagem", root,
                Vector2.zero, Vector2.one);

            countdownRoot = rt.gameObject;

            Image dim = countdownRoot.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.50f);
            dim.raycastTarget = true;

            countdownLabel = NewLabel("Rotulo", rt,
                V(0.15f, 0.64f), V(0.85f, 0.80f),
                "", 36, 90, TextAlignmentOptions.Center, FontStyles.Bold);

            countdownNumber = NewLabel("Numero", rt,
                V(0.20f, 0.22f), V(0.80f, 0.64f),
                "", 120, 420, TextAlignmentOptions.Center, FontStyles.Bold);

            countdownNumber.color = Amber;
        }

        private void BuildSummary()
        {
            summaryRoot = NewRect("Resumo", root,
                Vector2.zero, Vector2.one).gameObject;

            Image card = NewPanel("Cartao", summaryRoot.transform,
                V(0.12f, 0.08f), V(0.88f, 0.92f), PanelColor);

            TMP_Text title = NewLabel("Titulo", card.transform,
                V(0.06f, 0.80f), V(0.94f, 0.95f),
                "Sessão concluída", 36, 90,
                TextAlignmentOptions.Center, FontStyles.Bold);

            title.color = Green;

            sumStats = NewLabel("Dados", card.transform,
                V(0.08f, 0.26f), V(0.92f, 0.78f),
                "", 24, 60, TextAlignmentOptions.Center);

            sumStats.lineSpacing = 15f;

            NewButton("Repetir", card.transform,
                V(0.06f, 0.06f), V(0.48f, 0.20f),
                "Repetir exercício", Pine,
                () => { if (gsm.UseGuidedStart) gsm.Restart(); else gsm.StartExecution(); });

            NewButton("Inicio", card.transform,
                V(0.52f, 0.06f), V(0.94f, 0.20f),
                "Voltar aos exercícios", Grey, () => gsm.ShowExerciseList());
        }

        private static Vector2 V(float x, float y)
        {
            return new Vector2(x, y);
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 min, Vector2 max)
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

        private static Image NewPanel(string name, Transform parent, Vector2 min, Vector2 max, Color color)
        {
            RectTransform rt = NewRect(name, parent, min, max);

            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = GetRounded();
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;

            return img;
        }

        private static TMP_Text NewLabel(string name, Transform parent, Vector2 min, Vector2 max,
            string text, float minSize, float maxSize,
            TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
        {
            RectTransform rt = NewRect(name, parent, min, max);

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

        private static Button NewButton(string name, Transform parent, Vector2 min, Vector2 max,
            string label, Color color, UnityAction onClick)
        {
            Image img = NewPanel(name, parent, min, max, color);
            img.raycastTarget = true;

            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            NewLabel("Texto", img.transform,
                V(0.04f, 0.10f), V(0.96f, 0.90f),
                label, 18, 56, TextAlignmentOptions.Center, FontStyles.Bold);

            return btn;
        }

        private static Sprite GetRounded()
        {
            if (roundedSprite != null) return roundedSprite;

            const int size = 64;
            const int radius = 20;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Max(radius - x, 0), x - (size - 1 - radius));
                    float dy = Mathf.Max(Mathf.Max(radius - y, 0), y - (size - 1 - radius));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);

                    pixels[y * size + x] = new Color(
                        1f, 1f, 1f, Mathf.Clamp01(radius - d + 0.5f));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            roundedSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));

            return roundedSprite;
        }

        private static bool IsElbow(TrackedJoint joint)
        {
            return joint == TrackedJoint.LeftElbow
                || joint == TrackedJoint.RightElbow;
        }

        private static string Format1(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',');
        }

        private static string JointName(TrackedJoint joint)
        {
            switch (joint)
            {
                case TrackedJoint.LeftElbow: return "cotovelo esquerdo";
                case TrackedJoint.RightElbow: return "cotovelo direito";
                case TrackedJoint.LeftShoulder: return "ombro esquerdo";
                case TrackedJoint.RightShoulder: return "ombro direito";
                case TrackedJoint.LeftKnee: return "joelho esquerdo";
                case TrackedJoint.RightKnee: return "joelho direito";
                case TrackedJoint.LeftHip: return "anca esquerda";
                case TrackedJoint.RightHip: return "anca direita";
                case TrackedJoint.LeftAnkle: return "tornozelo esquerdo";
                case TrackedJoint.RightAnkle: return "tornozelo direito";
                default: return "articulação";
            }
        }

        private static string JointShort(TrackedJoint joint)
        {
            switch (joint)
            {
                case TrackedJoint.LeftElbow: return "Cotovelo E";
                case TrackedJoint.RightElbow: return "Cotovelo D";
                case TrackedJoint.LeftShoulder: return "Ombro E";
                case TrackedJoint.RightShoulder: return "Ombro D";
                case TrackedJoint.LeftKnee: return "Joelho E";
                case TrackedJoint.RightKnee: return "Joelho D";
                case TrackedJoint.LeftHip: return "Anca E";
                case TrackedJoint.RightHip: return "Anca D";
                case TrackedJoint.LeftAnkle: return "Tornozelo E";
                case TrackedJoint.RightAnkle: return "Tornozelo D";
                default: return "Articulação";
            }
        }
    }
}
