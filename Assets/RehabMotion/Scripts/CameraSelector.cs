using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MpSource = Mediapipe.Unity.ImageSource;
using MpProvider = Mediapipe.Unity.Sample.ImageSourceProvider;
using PoseRunner = Mediapipe.Unity.Sample.PoseLandmarkDetection.PoseLandmarkerRunner;
using PoseModel = Mediapipe.Unity.Sample.PoseLandmarkDetection.ModelType;

namespace RehabMotion
{
    // Botao "Camera: Frontal/Traseira" (so aparece se houver mais do que uma camara) e
    // configuracao leve para telemovel: camara frontal por defeito, resolucao ~640 px
    // e modelo BlazePose Lite. Cria-se sozinho ao iniciar a cena.
    public class CameraSelector : MonoBehaviour
    {
        private const string PrefFront = "RehabCameraFront";

        [Header("Telemovel (Android/iOS)")]
        [SerializeField] private bool lightweightOnMobile = true;
        [SerializeField] private int mobileWidth = 640;
        [SerializeField] private bool useLiteModelOnMobile = true;

        [Header("PC (webcam)")]
        [Tooltip("Pede à webcam ~640x480 a 30 fps: imagens mais pequenas = deteção mais rápida no CPU.")]
        [SerializeField] private bool lightweightOnDesktop = true;
        [SerializeField] private int desktopWidth = 640;
        [SerializeField] private int desktopFps = 30;

        private GameStateManager gsm;
        private GameObject buttonGo;
        private TMP_Text label;
        private bool busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<CameraSelector>() != null) return;
            if (FindFirstObjectByType<GameStateManager>() == null) return;
            new GameObject("CameraSelector").AddComponent<CameraSelector>();
        }

        private void Start()
        {
            gsm = FindFirstObjectByType<GameStateManager>();
            BuildUi();
            if (gsm != null)
            {
                gsm.OnStateChanged += OnState;
                OnState(gsm.CurrentState);
            }
            StartCoroutine(InitialSetup());
        }

        private void OnDestroy()
        {
            if (gsm != null) gsm.OnStateChanged -= OnState;
        }

        private void OnState(GameState state)
        {
            // Só depois do login e de escolher um exercício (antes disso a app React ocupa o ecrã)
            bool show = gsm.Started && (state == GameState.Positioning || state == GameState.Instruction);
            buttonGo.SetActive(show && CameraCount() > 1);
        }

        private static int CameraCount()
        {
            var src = MpProvider.ImageSource;
            if (src == null || src.sourceCandidateNames == null) return 0;
            return src.sourceCandidateNames.Length;
        }

        // ---------------------------------------------------------------- arranque

        private IEnumerator InitialSetup()
        {
            PoseRunner runner = null;
            float t = 0f;
            while (true)
            {
                runner = FindFirstObjectByType<PoseRunner>();
                MpSource src = MpProvider.ImageSource;
                if (runner != null && src != null && src.isPrepared && src.sourceCandidateNames != null) break;
                t += Time.unscaledDeltaTime;
                if (t > 90f) yield break;
                yield return null;
            }

            UpdateLabel();
            if (gsm != null) OnState(gsm.CurrentState);
            Debug.Log("Camara: " + src0Info() + " | grafico: " + SystemInfo.graphicsDeviceType);

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (!lightweightOnMobile) yield break;

            MpSource s = MpProvider.ImageSource;
            bool wantFront = PlayerPrefs.GetInt(PrefFront, 1) == 1;
            int wanted = FindCamera(wantFront);
            bool changeCamera = wanted >= 0 && wanted != CurrentIndex(s);
            bool changeRes = s.textureWidth > mobileWidth * 1.3f;
            bool changeModel = (useLiteModelOnMobile && runner.config.Model != PoseModel.BlazePoseLite)
                               || (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 && runner.config.ImageReadMode != Mediapipe.Unity.ImageReadMode.GPU);

            if (changeCamera || changeRes || changeModel)
                yield return Restart(changeCamera ? wanted : -1);
#else
            if (!lightweightOnDesktop) yield break;

            MpSource d = MpProvider.ImageSource;
            if (d.textureWidth > desktopWidth * 1.3f)
                yield return RestartDesktop(runner, d);
#endif
        }

        // ---------------------------------------------------------------- camaras

        private static string src0Info()
        {
            MpSource s = MpProvider.ImageSource;
            return s.sourceName + " frontal=" + s.isFrontFacing + " rot=" + s.rotation + " tex=" + s.textureWidth + "x" + s.textureHeight;
        }

        private static int CurrentIndex(MpSource src)
        {
            string[] names = src.sourceCandidateNames;
            if (names == null) return -1;
            for (int i = 0; i < names.Length; i++)
                if (names[i] == src.sourceName) return i;
            return -1;
        }

        private static int FindCamera(bool front)
        {
            WebCamDevice[] devices = WebCamTexture.devices;
            for (int i = 0; i < devices.Length; i++)
                if (devices[i].isFrontFacing == front) return i;
            return -1;
        }

        private static bool IsFront(int index)
        {
            WebCamDevice[] devices = WebCamTexture.devices;
            return index >= 0 && index < devices.Length && devices[index].isFrontFacing;
        }

        private void OnClick()
        {
            if (busy) return;
            MpSource src = MpProvider.ImageSource;
            int n = CameraCount();
            if (src == null || !src.isPrepared || n < 2) return;

            int next = (CurrentIndex(src) + 1) % n;
            PlayerPrefs.SetInt(PrefFront, IsFront(next) ? 1 : 0);
            StartCoroutine(Restart(next));
        }

        private IEnumerator Restart(int cameraIndex)
        {
            busy = true;
            label.text = "A mudar de câmara...";

            PoseRunner runner = FindFirstObjectByType<PoseRunner>();
            MpSource src = MpProvider.ImageSource;
            if (runner == null || src == null)
            {
                busy = false;
                yield break;
            }

            if (cameraIndex >= 0) src.SelectSource(cameraIndex);

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (lightweightOnMobile)
            {
                PickResolution(src);
                if (useLiteModelOnMobile) runner.config.Model = PoseModel.BlazePoseLite;
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3)
                    runner.config.ImageReadMode = Mediapipe.Unity.ImageReadMode.GPU;
                Application.targetFrameRate = 60;
                QualitySettings.vSyncCount = 0;
            }
#endif

            runner.Play();

            float t = 0f;
            yield return null;
            while (!src.isPrepared && t < 15f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            busy = false;
            UpdateLabel();
        }

        // PC: escolhe a resolução mais próxima de desktopWidth (e, entre essas, a mais próxima de desktopFps)
        private IEnumerator RestartDesktop(PoseRunner runner, MpSource src)
        {
            busy = true;
            PickResolution(src, desktopWidth, desktopFps);
            runner.Play();

            float t = 0f;
            yield return null;
            while (!src.isPrepared && t < 15f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            busy = false;
            Debug.Log("Camara (PC, modo leve): " + src0Info());
        }

        private static void PickResolution(MpSource src, int width, int fps)
        {
            MpSource.ResolutionStruct[] list = src.availableResolutions;
            if (list == null || list.Length == 0) return;

            int best = -1;
            double bestScore = double.MaxValue;
            for (int i = 0; i < list.Length; i++)
            {
                double score = Mathf.Abs(list[i].width - width) * 1000.0 + System.Math.Abs(list[i].frameRate - fps);
                if (score < bestScore) { bestScore = score; best = i; }
            }
            if (best >= 0) src.SelectResolution(best);
        }

        private void PickResolution(MpSource src)
        {
            MpSource.ResolutionStruct[] list = src.availableResolutions;
            if (list == null || list.Length == 0) return;

            int best = -1;
            int bestDiff = int.MaxValue;
            for (int i = 0; i < list.Length; i++)
            {
                int diff = Mathf.Abs(list[i].width - mobileWidth);
                if (diff < bestDiff) { bestDiff = diff; best = i; }
            }
            if (best >= 0) src.SelectResolution(best);
        }

        private void UpdateLabel()
        {
            MpSource src = MpProvider.ImageSource;
            if (src == null || !src.isPrepared) { label.text = "Câmara"; return; }
            label.text = "Câmara: " + (src.isFrontFacing ? "frontal" : "traseira") + "\n(toca para trocar)";
        }

        // ---------------------------------------------------------------- interface

        private void BuildUi()
        {
            var canvasGo = new GameObject("CameraCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 210;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            bool portrait = UnityEngine.Screen.height > UnityEngine.Screen.width;
            scaler.referenceResolution = portrait ? new Vector2(1080f, 1920f) : new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            buttonGo = new GameObject("BotaoCamera", typeof(RectTransform));
            buttonGo.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)buttonGo.transform;
            rt.anchorMin = new Vector2(0.03f, 0.925f);
            rt.anchorMax = new Vector2(0.55f, 0.995f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = buttonGo.AddComponent<Image>();
            img.color = new Color(0.05f, 0.07f, 0.1f, 0.85f);
            var btn = buttonGo.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(OnClick);

            var textGo = new GameObject("Texto", typeof(RectTransform));
            textGo.transform.SetParent(buttonGo.transform, false);
            var trt = (RectTransform)textGo.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(8f, 4f);
            trt.offsetMax = new Vector2(-8f, -4f);
            label = textGo.AddComponent<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14;
            label.fontSizeMax = 40;
            label.raycastTarget = false;
            label.text = "Câmara";

            buttonGo.SetActive(false);
        }
    }
}
