using UnityEngine;

namespace RehabMotion
{
    // Mostra no canto do ecrã quantos fotogramas por segundo o MediaPipe está realmente a entregar
    // (deteção) e a que ritmo o Unity desenha (jogo). Serve para medir antes/depois das otimizações.
    // Cria-se sozinho. Tecla F2 mostra/esconde. Nas builds finais pode desligar-se em 'showOnStart'.
    public class DetectionFpsOverlay : MonoBehaviour
    {
        [SerializeField] private bool showOnStart = true;
        [SerializeField] private KeyCode toggleKey = KeyCode.F2;

        private bool _visible;
        private int _lastDelivered;
        private int _renderFrames;
        private float _windowStart;
        private float _detectionFps;
        private float _renderFps;
        private GUIStyle _style;

        /// <summary>Últimos fps de deteção medidos (janela de 1 s).</summary>
        public static float DetectionFps { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<DetectionFpsOverlay>() != null) return;
            if (FindFirstObjectByType<PoseProvider>() == null) return;
            new GameObject("DetectionFpsOverlay").AddComponent<DetectionFpsOverlay>();
        }

        private void Start()
        {
            _visible = showOnStart;
            _windowStart = Time.unscaledTime;
            _lastDelivered = PoseProvider.FramesDelivered;
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey)) _visible = !_visible;

            _renderFrames++;
            float dt = Time.unscaledTime - _windowStart;
            if (dt < 1f) return;

            int delivered = PoseProvider.FramesDelivered;
            _detectionFps = (delivered - _lastDelivered) / dt;
            _renderFps = _renderFrames / dt;
            DetectionFps = _detectionFps;

            _lastDelivered = delivered;
            _renderFrames = 0;
            _windowStart = Time.unscaledTime;
        }

        private void OnGUI()
        {
            if (!_visible) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.Max(14, Screen.height / 45), alignment = TextAnchor.MiddleLeft };
                _style.normal.textColor = Color.white;
            }

            string text = $" Deteção: {_detectionFps:0} fps   Jogo: {_renderFps:0} fps ";
            Vector2 size = _style.CalcSize(new GUIContent(text));
            var rect = new Rect(Screen.width - size.x - 10, 10, size.x, size.y + 6);
            Color old = GUI.color;
            GUI.color = _detectionFps >= 25f ? new Color(0.6f, 1f, 0.6f) : (_detectionFps >= 15f ? new Color(1f, 0.9f, 0.5f) : new Color(1f, 0.6f, 0.6f));
            GUI.Box(rect, text, _style);
            GUI.color = old;
        }
    }
}
