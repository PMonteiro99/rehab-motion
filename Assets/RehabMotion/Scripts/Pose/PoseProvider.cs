using System;
using UnityEngine;

namespace RehabMotion
{
    // Fonte real de pose (câmara + MediaPipe). Substitui o MockPoseSource.
    public class PoseProvider : MonoBehaviour, IPoseSource
    {
        public event Action<PoseFrame> OnPoseFrame;

        private void Update()
        {
            if (!PoseResultBridge.TryTake(out bool hasPose, out var image, out var world, out var vis))
                return;

            OnPoseFrame?.Invoke(new PoseFrame
            {
                Time = Time.time,
                HasPose = hasPose,
                Image = image,
                World = world,
                Visibility = vis
            });
        }
    }
}