using System;
using UnityEngine;

namespace RehabMotion
{
    public struct RepetitionResult
    {
        public int Number;        // número da repetição (1, 2, 3...)
        public float PeakAngle;   // ângulo extremo atingido
        public float Duration;    // segundos desde que saiu do repouso até voltar
    }

    // Colocar num objeto DENTRO do painel de Execução: ao entrar no estado,
    // o OnEnable volta a carregar o exercício e a pôr a contagem a zero.
    public class RepetitionCounter : MonoBehaviour
    {
        public event Action<RepetitionResult> OnRepetition;

        [Header("Fonte de ângulos (arrastar o AngleSmoother)")]
        [SerializeField] private MonoBehaviour angleSourceBehaviour;

        [Header("Exercício (se preenchido, ignora os valores manuais)")]
        [SerializeField] private GameStateManager gameState;

        [Header("Valores manuais (só se o Game State estiver vazio)")]
        [SerializeField] private TrackedJoint manualJoint = TrackedJoint.RightElbow;
        [SerializeField] private float manualRestAngle = 150f;
        [SerializeField] private float manualTargetAngle = 60f;

        [Header("Debug")]
        [SerializeField] private bool logToConsole = true;

        public int Count { get; private set; }
        public bool InTarget { get; private set; }
        public float CurrentAngle { get; private set; } = float.NaN;

        // 0 = em repouso, 1 = no alvo
        public float Progress
        {
            get
            {
                if (float.IsNaN(CurrentAngle)) return 0f;
                return Mathf.Clamp01(Mathf.InverseLerp(_rest, _target, CurrentAngle));
            }
        }

        private IAngleSource _source;
        private TrackedJoint _joint;
        private float _rest;
        private float _target;
        private bool _targetIsLower;
        private float _peak;
        private float _repStartTime;

        private void OnEnable()
        {
            if (angleSourceBehaviour == null)
                angleSourceBehaviour = FindFirstObjectByType<AngleSmoother>();
            _source = angleSourceBehaviour as IAngleSource;
            if (_source == null)
            {
                Debug.LogError("RepetitionCounter: angleSourceBehaviour não implementa IAngleSource", this);
                return;
            }

            LoadExercise();
            ResetCount();
            _source.OnAngles += Handle;
        }

        private void OnDisable()
        {
            if (_source != null) _source.OnAngles -= Handle;
        }

        private void LoadExercise()
        {
            var ex = gameState != null ? gameState.SelectedExercise : null;

            if (ex != null)
            {
                _joint = ex.Joint;
                // Se o movimento começa em ângulo alto (flexão), o repouso é o limiar alto.
                bool startsHigh = ex.StartAngle > ex.TargetAngle;
                _rest = startsHigh ? ex.HighThreshold : ex.LowThreshold;
                _target = startsHigh ? ex.LowThreshold : ex.HighThreshold;
            }
            else
            {
                _joint = manualJoint;
                _rest = manualRestAngle;
                _target = manualTargetAngle;
            }

            _targetIsLower = _target < _rest;
        }

        public void ResetCount()
        {
            Count = 0;
            InTarget = false;
            CurrentAngle = float.NaN;
        }

        private void Handle(UpperLimbAngles a)
        {
            float angle = Select(a);
            if (float.IsNaN(angle)) return;

            CurrentAngle = angle;

            if (!InTarget)
            {
                bool reached = _targetIsLower ? angle <= _target : angle >= _target;
                if (reached)
                {
                    InTarget = true;
                    _peak = angle;
                    _repStartTime = Time.time;
                }
            }
            else
            {
                _peak = _targetIsLower ? Mathf.Min(_peak, angle) : Mathf.Max(_peak, angle);

                bool backToRest = _targetIsLower ? angle >= _rest : angle <= _rest;
                if (backToRest)
                {
                    InTarget = false;
                    Count++;

                    var result = new RepetitionResult
                    {
                        Number = Count,
                        PeakAngle = _peak,
                        Duration = Time.time - _repStartTime
                    };

                    if (logToConsole)
                        Debug.Log($"Repetição {result.Number} | pico {result.PeakAngle:F0}° | {result.Duration:F1}s");

                    OnRepetition?.Invoke(result);
                }
            }
        }

        private float Select(UpperLimbAngles a)
        {
            switch (_joint)
            {
                case TrackedJoint.LeftElbow: return a.LeftElbow;
                case TrackedJoint.RightElbow: return a.RightElbow;
                case TrackedJoint.LeftShoulder: return a.LeftShoulder;
                case TrackedJoint.RightShoulder: return a.RightShoulder;
                default: return float.NaN;
            }
        }
    }
}