using System;
using UnityEngine;

namespace RehabMotion
{
    public enum TrackedJoint { LeftElbow, RightElbow, LeftShoulder, RightShoulder }

    public struct RepetitionResult
    {
        public int Number;        // número da repetição (1, 2, 3...)
        public float PeakAngle;   // ângulo extremo atingido (mínimo na flexão, máximo na abdução)
        public float Duration;    // segundos desde que saiu do repouso até voltar
    }

    public class RepetitionCounter : MonoBehaviour
    {
        public event Action<RepetitionResult> OnRepetition;

        [Header("Fonte de ângulos (arrastar o AngleSmoother)")]
        [SerializeField] private MonoBehaviour angleSourceBehaviour;

        [Header("Exercício")]
        [SerializeField] private TrackedJoint joint = TrackedJoint.RightElbow;
        [Tooltip("Ângulo na posição de repouso")]
        [SerializeField] private float restAngle = 150f;
        [Tooltip("Ângulo que tem de ser atingido para contar")]
        [SerializeField] private float targetAngle = 60f;

        [Header("Debug")]
        [SerializeField] private bool logToConsole = true;

        public int Count { get; private set; }
        public bool InTarget { get; private set; }
        public float CurrentAngle { get; private set; } = float.NaN;

        // 0 = em repouso, 1 = no alvo. Útil para barras de progresso no jogo.
        public float Progress
        {
            get
            {
                if (float.IsNaN(CurrentAngle)) return 0f;
                return Mathf.Clamp01(Mathf.InverseLerp(restAngle, targetAngle, CurrentAngle));
            }
        }

        private IAngleSource _source;
        private bool _targetIsLower;
        private float _peak;
        private float _repStartTime;

        private void OnEnable()
        {
            _source = angleSourceBehaviour as IAngleSource;
            if (_source == null)
            {
                Debug.LogError("angleSourceBehaviour não implementa IAngleSource");
                return;
            }
            _source.OnAngles += Handle;
        }

        private void OnDisable()
        {
            if (_source != null) _source.OnAngles -= Handle;
        }

        public void ResetCount()
        {
            Count = 0;
            InTarget = false;
        }

        private void Handle(UpperLimbAngles a)
        {
            float angle = Select(a);
            if (float.IsNaN(angle)) return;

            CurrentAngle = angle;
            _targetIsLower = targetAngle < restAngle;

            if (!InTarget)
            {
                bool reachedTarget = _targetIsLower ? angle <= targetAngle : angle >= targetAngle;
                if (reachedTarget)
                {
                    InTarget = true;
                    _peak = angle;
                    _repStartTime = Time.time;
                }
            }
            else
            {
                // Atualiza o extremo atingido
                _peak = _targetIsLower ? Mathf.Min(_peak, angle) : Mathf.Max(_peak, angle);

                bool backToRest = _targetIsLower ? angle >= restAngle : angle <= restAngle;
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
            switch (joint)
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