using System;
using UnityEngine;

namespace RehabMotion
{
    public class SilhouetteChecker : MonoBehaviour
    {
        [Header("Ligações")]
        [Tooltip("Arrastar o cabeçalho do MockPoseSource (ou do PoseProvider real)")]
        [SerializeField] private MonoBehaviour poseSourceBehaviour;
        [SerializeField] private GameStateManager gameState;

        [Header("Parâmetros")]
        [SerializeField] private float minVisibility = 0.5f;
        [Tooltip("Ativar se a imagem da câmara for mostrada em espelho")]
        [SerializeField] private bool mirrorX = false;
        [Tooltip("Se não chegarem fotogramas durante este tempo, deixa de contar como encaixado")]
        [SerializeField] private float maxFrameAgeSeconds = 0.5f;

        public event Action<bool> OnFitChanged;     // encaixou / deixou de encaixar
        public event Action<float> OnHoldProgress;  // 0..1 do tempo a manter a posição
        public event Action OnCompleted;            // manteve o tempo necessário

        public bool IsFitting { get; private set; }

        private IPoseSource poseSource;
        private ExerciseDefinition exercise;
        private PoseFrame lastFrame;
        private float lastFrameTime;
        private bool hasFrame;
        private float holdTimer;
        private bool completed;
        private readonly SilhouetteMapper mapper = new SilhouetteMapper();
        // fracao da altura da silhueta = tolerancia do exercicio x este fator
        [SerializeField] private float toleranceScale = 1.3f;

        private void OnEnable()
        {
            poseSource = poseSourceBehaviour as IPoseSource;
            if (poseSource == null)
            {
                Debug.LogError("SilhouetteChecker: 'Pose Source Behaviour' tem de ser um script que implemente IPoseSource.", this);
                return;
            }

            exercise = gameState != null ? gameState.SelectedExercise : null;

            hasFrame = false;
            completed = false;
            holdTimer = 0f;
            IsFitting = false;

            poseSource.OnPoseFrame += HandlePoseFrame;
        }

        private void OnDisable()
        {
            if (poseSource != null)
                poseSource.OnPoseFrame -= HandlePoseFrame;
        }

        private void HandlePoseFrame(PoseFrame frame)
        {
            lastFrame = frame;
            lastFrameTime = Time.time;
            hasFrame = true;
        }

        private void Update()
        {
            if (completed || exercise == null) return;
            // Inicio guiado (SessionStartFlow) ligado: este verificador antigo nao avanca o jogo
            if (gameState != null && gameState.UseGuidedStart) return;

            bool fit = hasFrame
                       && (Time.time - lastFrameTime) <= maxFrameAgeSeconds
                       && Evaluate(lastFrame);

            if (fit != IsFitting)
            {
                IsFitting = fit;
                OnFitChanged?.Invoke(fit);
            }

            holdTimer = fit ? holdTimer + Time.deltaTime : 0f;

            float progress = Mathf.Clamp01(holdTimer / Mathf.Max(0.01f, exercise.SilhouetteHoldSeconds));
            OnHoldProgress?.Invoke(progress);

            if (progress >= 1f)
            {
                completed = true;
                OnCompleted?.Invoke();
                if (gameState != null)
                    gameState.GoTo(GameState.Instruction);
            }
        }

        private bool Evaluate(PoseFrame frame)
        {
            if (!frame.HasPose || frame.Image == null || frame.Visibility == null)
                return false;

            foreach (SilhouetteTarget target in exercise.SilhouetteTargets)
            {
                int i = target.landmarkIndex;
                if (i < 0 || i >= frame.Image.Length || i >= frame.Visibility.Length)
                    return false;

                if (frame.Visibility[i] < minVisibility)
                    return false;

                Vector2 p = new Vector2(frame.Image[i].x, frame.Image[i].y);
                if (mirrorX) p.x = 1f - p.x;

                if (mapper.TryDistance(i, p, out float frac))
                {
                    if (frac > exercise.SilhouetteTolerance * toleranceScale)
                        return false;
                }
                else if (Vector2.Distance(p, target.position) > exercise.SilhouetteTolerance)
                    return false;
            }

            return true;
        }
    }
}