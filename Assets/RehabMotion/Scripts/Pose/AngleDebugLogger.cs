using UnityEngine;

namespace RehabMotion
{
    public class AngleDebugLogger : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour angleSourceBehaviour;
        private IAngleSource _src;

        private void OnEnable()
        {
            _src = angleSourceBehaviour as IAngleSource;
            if (_src != null) _src.OnAngles += Log;
        }

        private void OnDisable()
        {
            if (_src != null) _src.OnAngles -= Log;
        }

        private void Log(UpperLimbAngles a)
        {
            Debug.Log($"Cotovelo D: {a.RightElbow:F0}°  | Ombro D: {a.RightShoulder:F0}°");
        }
    }
}