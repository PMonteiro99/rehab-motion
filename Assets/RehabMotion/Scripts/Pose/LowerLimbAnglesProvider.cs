using System;
using UnityEngine;

namespace RehabMotion
{
    public class LowerLimbAnglesProvider : MonoBehaviour, ILowerLimbAngleSource
    {
        public event Action<LowerLimbAngles> OnAngles;

        [Header("Fonte de Pose")]
        [SerializeField] private MonoBehaviour poseSourceBehaviour;

        [Header("Configuração")]
        [SerializeField] private float minVisibility = 0.5f;

        private IPoseSource _source;

        private void OnEnable()
        {
            _source = poseSourceBehaviour as IPoseSource;

            if (_source == null)
            {
                Debug.LogError(
                    "LowerLimbAnglesProvider: poseSourceBehaviour não implementa IPoseSource.",
                    this
                );
                return;
            }

            _source.OnPoseFrame += HandleFrame;
        }

        private void OnDisable()
        {
            if (_source != null)
            {
                _source.OnPoseFrame -= HandleFrame;
            }
        }

        private void HandleFrame(PoseFrame f)
        {
            if (!f.HasPose || f.World == null || f.World.Length < 33)
                return;

            if (f.Visibility != null && f.Visibility.Length < 33)
                return;

            LowerLimbAngles angles = new LowerLimbAngles
            {
                // Ângulos dos joelhos
                LeftKnee = Angle(f, 23, 25, 27),
                RightKnee = Angle(f, 24, 26, 28),

                // Ângulos das ancas
                LeftHip = Angle(f, 11, 23, 25),
                RightHip = Angle(f, 12, 24, 26),

                // Ângulos dos tornozelos
                LeftAnkle = Angle(f, 25, 27, 31),
                RightAnkle = Angle(f, 26, 28, 32)
            };

            OnAngles?.Invoke(angles);
        }

        private float Angle(PoseFrame f, int a, int b, int c)
        {
            if (f.Visibility != null &&
                (f.Visibility[a] < minVisibility ||
                 f.Visibility[b] < minVisibility ||
                 f.Visibility[c] < minVisibility))
            {
                return float.NaN;
            }

            return AngleCalculator.AngleAt(
                f.World[a],
                f.World[b],
                f.World[c]
            );
        }
    }
}