using System;
using UnityEngine;

namespace RehabMotion
{
    public class UpperLimbAnglesProvider : MonoBehaviour, IAngleSource
    {
        public event Action<UpperLimbAngles> OnAngles;

        [SerializeField] private MonoBehaviour poseSourceBehaviour;
        [SerializeField] private float minVisibility = 0.5f;

        private IPoseSource _source;

        private void OnEnable()
        {
            _source = poseSourceBehaviour as IPoseSource;
            if (_source == null)
            {
                Debug.LogError("poseSourceBehaviour não implementa IPoseSource");
                return;
            }
            _source.OnPoseFrame += HandleFrame;
        }

        private void OnDisable()
        {
            if (_source != null) _source.OnPoseFrame -= HandleFrame;
        }

        private void HandleFrame(PoseFrame f)
        {
            if (!f.HasPose || f.World == null || f.World.Length < 25) return;

            var angles = new UpperLimbAngles
            {
                LeftElbow = Angle(f, 11, 13, 15),
                RightElbow = Angle(f, 12, 14, 16),
                LeftShoulder = Angle(f, 23, 11, 13),
                RightShoulder = Angle(f, 24, 12, 14),
            };
            OnAngles?.Invoke(angles);
        }

        private float Angle(PoseFrame f, int a, int b, int c)
        {
            if (f.Visibility != null &&
                (f.Visibility[a] < minVisibility || f.Visibility[b] < minVisibility || f.Visibility[c] < minVisibility))
                return float.NaN;

            return AngleCalculator.AngleAt(f.World[a], f.World[b], f.World[c]);
        }
    }
}