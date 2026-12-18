
using System;
using UnityEngine;

namespace RehabMotion
{
    // Um fotograma do esqueleto (33 pontos, ordem do MediaPipe)
    public struct PoseFrame
    {
        public float Time;
        public bool HasPose;
        public Vector3[] Image;
        public Vector3[] World;
        public float[] Visibility;
    }

    // Ângulos dos membros superiores
    public struct UpperLimbAngles
    {
        public float LeftElbow;
        public float RightElbow;
        public float LeftShoulder;
        public float RightShoulder;
    }

    // Ângulos dos membros inferiores
    public struct LowerLimbAngles
    {
        public float LeftKnee;
        public float RightKnee;
        public float LeftHip;
        public float RightHip;
        public float LeftAnkle;
        public float RightAnkle;
    }

    // Fonte de dados da pose
    public interface IPoseSource
    {
        event Action<PoseFrame> OnPoseFrame;
    }

    // Fonte de ângulos dos membros superiores
    public interface IAngleSource
    {
        event Action<UpperLimbAngles> OnAngles;
    }

    // Fonte de ângulos dos membros inferiores
    public interface ILowerLimbAngleSource
    {
        event Action<LowerLimbAngles> OnAngles;
    }
}
