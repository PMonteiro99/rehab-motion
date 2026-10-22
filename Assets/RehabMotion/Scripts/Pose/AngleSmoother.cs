using System;
using UnityEngine;

namespace RehabMotion
{
    public class AngleSmoother : MonoBehaviour, IAngleSource
    {
        public event Action<UpperLimbAngles> OnAngles;

        [SerializeField] private MonoBehaviour angleSourceBehaviour;

        // 1 = sem suavização (valor cru). Valores menores = mais suave, mais atraso.
        [SerializeField, Range(0.05f, 1f)] private float alpha = 0.3f;

        [Tooltip("Variação máxima (graus) aceite entre dois fotogramas. Saltos maiores costumam ser erros de profundidade do 3D e são ignorados (no máximo 2 fotogramas seguidos).")]
        [SerializeField] private float maxJump = 60f;

        private IAngleSource _source;
        private bool _hasPrev;
        private UpperLimbAngles _prev;
        private readonly int[] _outliers = new int[4];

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

        private void Handle(UpperLimbAngles raw)
        {
            var smooth = new UpperLimbAngles
            {
                LeftElbow = Smooth(raw.LeftElbow, _prev.LeftElbow, 0),
                RightElbow = Smooth(raw.RightElbow, _prev.RightElbow, 1),
                LeftShoulder = Smooth(raw.LeftShoulder, _prev.LeftShoulder, 2),
                RightShoulder = Smooth(raw.RightShoulder, _prev.RightShoulder, 3),
            };

            _prev = smooth;
            _hasPrev = true;
            OnAngles?.Invoke(smooth);
        }

        // Média móvel exponencial. Se o valor novo for NaN (ponto pouco visível), mantém o anterior.
        // Saltos enormes de um fotograma para o seguinte são tratados como erro e ignorados.
        private float Smooth(float current, float previous, int index)
        {
            if (float.IsNaN(current)) return _hasPrev ? previous : float.NaN;
            if (!_hasPrev || float.IsNaN(previous)) return current;

            if (Mathf.Abs(current - previous) > maxJump && _outliers[index] < 2)
            {
                _outliers[index]++;
                return previous;
            }

            _outliers[index] = 0;
            return Mathf.Lerp(previous, current, alpha);
        }
    }
}
