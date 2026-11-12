
using UnityEngine;

namespace RehabMotion
{
    public class AngleDebugLogger : MonoBehaviour
    {
        [Header("Ângulos dos membros superiores")]
        [SerializeField] private MonoBehaviour angleSourceBehaviour;

        [Header("Ângulos dos membros inferiores")]
        [SerializeField] private MonoBehaviour lowerLimbAngleSourceBehaviour;

        private IAngleSource _src;
        private ILowerLimbAngleSource _lowerSrc;

        private void OnEnable()
        {
            _src = angleSourceBehaviour as IAngleSource;

            if (_src != null)
                _src.OnAngles += LogUpper;

            _lowerSrc = lowerLimbAngleSourceBehaviour as ILowerLimbAngleSource;

            if (_lowerSrc != null)
                _lowerSrc.OnAngles += LogLower;
        }

        private void OnDisable()
        {
            if (_src != null)
                _src.OnAngles -= LogUpper;

            if (_lowerSrc != null)
                _lowerSrc.OnAngles -= LogLower;
        }

        private void LogUpper(UpperLimbAngles a)
        {
            Debug.Log(
                $"[BRAÇOS] Cotovelo E: {a.LeftElbow:F0}° | " +
                $"Cotovelo D: {a.RightElbow:F0}° | " +
                $"Ombro E: {a.LeftShoulder:F0}° | " +
                $"Ombro D: {a.RightShoulder:F0}°"
            );
        }

        private void LogLower(LowerLimbAngles a)
        {
            Debug.Log(
                $"[PERNAS] Joelho E: {a.LeftKnee:F0}° | " +
                $"Joelho D: {a.RightKnee:F0}° | " +
                $"Anca E: {a.LeftHip:F0}° | " +
                $"Anca D: {a.RightHip:F0}°"
            );
        }
    }
}
