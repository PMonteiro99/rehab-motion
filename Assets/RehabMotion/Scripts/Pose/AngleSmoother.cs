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

        private IAngleSource _source;
        private bool _hasPrev;
        private UpperLimbAngles _prev;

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
                LeftElbow = Smooth(raw.LeftElbow, _prev.LeftElbow),
                RightElbow = Smooth(raw.RightElbow, _prev.RightElbow),
                LeftShoulder = Smooth(raw.LeftShoulder, _prev.LeftShoulder),
                RightShoulder = Smooth(raw.RightShoulder, _prev.RightShoulder),
            };

            _prev = smooth;
            _hasPrev = true;
            OnAngles?.Invoke(smooth);
        }

        // Média móvel exponencial. Se o valor novo for NaN (ponto pouco visível), mantém o anterior.
        private float Smooth(float current, float previous)
        {
            if (float.IsNaN(current)) return _hasPrev ? previous : float.NaN;
            if (!_hasPrev || float.IsNaN(previous)) return current;
            return Mathf.Lerp(previous, current, alpha);
        }
    }
}