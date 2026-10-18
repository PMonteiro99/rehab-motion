using System;
using UnityEngine;

namespace RehabMotion
{
    // Um fotograma do esqueleto (33 pontos, ordem do MediaPipe: 11 = ombro esq., 13 = cotovelo esq., ...)
    public struct PoseFrame
    {
        public float Time;          // segundos desde o início da sessão
        public bool HasPose;        // false se não detetou ninguém
        public Vector3[] Image;     // x,y normalizados (0–1): para a silhueta
        public Vector3[] World;     // metros, origem nas ancas: para ângulos 3D
        public float[] Visibility;  // 0–1 por ponto
    }

    // Ângulos do membro superior, em graus
    public struct UpperLimbAngles
    {
        public float LeftElbow, RightElbow, LeftShoulder, RightShoulder;
    }

    public interface IPoseSource { event Action<PoseFrame> OnPoseFrame; }
    public interface IAngleSource { event Action<UpperLimbAngles> OnAngles; }
}
