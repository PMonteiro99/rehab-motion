using System;
using UnityEngine;

namespace RehabMotion
{
    public class LowerLimbAngleSmoother : MonoBehaviour, ILowerLimbAngleSource
    {
        public event Action<LowerLimbAngles> OnAngles;

        [Header("Fonte de ângulos")]
        [SerializeField] private MonoBehaviour angleSourceBehaviour;

        [Header("Suavização")]
        // 1 = sem suavização. Valores menores = mais suave.
        [SerializeField, Range(0.05f, 1f)] private float alpha = 0.3f;

        [Tooltip("Variação máxima aceite entre dois fotogramas.")]
        [SerializeField] private float maxJump = 60f;

        private ILowerLimbAngleSource _source;

        private bool _hasPrev;
        private LowerLimbAngles _prev;

        // Agora temos 6 ângulos: 2 joelhos, 2 ancas e 2 tornozelos.
        private readonly int[] _outliers = new int[6];

        private void OnEnable()
        {
            _source = angleSourceBehaviour as ILowerLimbAngleSource;

            if (_source == null)
            {
                Debug.LogError(
                    "LowerLimbAngleSmoother: angleSourceBehaviour não implementa ILowerLimbAngleSource.",
                    this
                );
                return;
            }

            _source.OnAngles += Handle;
        }

        private void OnDisable()
        {
            if (_source != null)
            {
                _source.OnAngles -= Handle;
            }
        }

        private void Handle(LowerLimbAngles raw)
        {
            LowerLimbAngles smooth = new LowerLimbAngles
            {
                LeftKnee = Smooth(raw.LeftKnee, _prev.LeftKnee, 0),
                RightKnee = Smooth(raw.RightKnee, _prev.RightKnee, 1),
                LeftHip = Smooth(raw.LeftHip, _prev.LeftHip, 2),
                RightHip = Smooth(raw.RightHip, _prev.RightHip, 3),

                // Suavização dos tornozelos
                LeftAnkle = Smooth(raw.LeftAnkle, _prev.LeftAnkle, 4),
                RightAnkle = Smooth(raw.RightAnkle, _prev.RightAnkle, 5)
            };

            _prev = smooth;
            _hasPrev = true;

            OnAngles?.Invoke(smooth);
        }

        private float Smooth(float current, float previous, int index)
        {
            // Se o ponto não estiver visível, mantém o valor anterior.
            if (float.IsNaN(current))
                return _hasPrev ? previous : float.NaN;

            // Primeiro valor válido.
            if (!_hasPrev || float.IsNaN(previous))
                return current;

            // Ignora saltos demasiado grandes.
            if (Mathf.Abs(current - previous) > maxJump &&
                _outliers[index] < 2)
            {
                _outliers[index]++;
                return previous;
            }

            _outliers[index] = 0;

            // Média móvel exponencial.
            return Mathf.Lerp(previous, current, alpha);
        }
    }
}