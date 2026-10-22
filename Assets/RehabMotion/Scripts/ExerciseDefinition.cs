using System;
using UnityEngine;

namespace RehabMotion
{
    public enum TrackedJoint
    {
        LeftElbow,
        RightElbow,
        LeftShoulder,
        RightShoulder
    }

    [Serializable]
    public struct SilhouetteTarget
    {
        [Tooltip("Índice do ponto MediaPipe: 11/12 = ombros, 13/14 = cotovelos, 15/16 = pulsos, 23/24 = ancas")]
        public int landmarkIndex;

        [Tooltip("Posição alvo na imagem, normalizada 0-1 (x para a direita, y para baixo)")]
        public Vector2 position;

        public SilhouetteTarget(int landmarkIndex, Vector2 position)
        {
            this.landmarkIndex = landmarkIndex;
            this.position = position;
        }
    }

    [CreateAssetMenu(fileName = "NovoExercicio", menuName = "RehabMotion/Exercise Definition")]
    public class ExerciseDefinition : ScriptableObject
    {
        [Header("Apresentação (ecrã de instrução)")]
        [SerializeField] private string displayName = "Novo exercício";
        [SerializeField, TextArea(3, 8)] private string instructions = "Descreve aqui como fazer o exercício.";
        [SerializeField] private Sprite instructionImage;

        [Header("Movimento")]
        [SerializeField] private TrackedJoint joint = TrackedJoint.RightElbow;
        [Tooltip("Ângulo na posição de repouso (graus)")]
        [SerializeField] private float startAngle = 170f;
        [Tooltip("Ângulo no fim do movimento (graus)")]
        [SerializeField] private float targetAngle = 40f;
        [Tooltip("Limiares para contar repetições (usados no B5/B6)")]
        [SerializeField] private float lowThreshold = 60f;
        [SerializeField] private float highThreshold = 150f;

        [Header("Silhueta (posicionamento)")]
        [SerializeField]
        private SilhouetteTarget[] silhouetteTargets =
        {
            new SilhouetteTarget(11, new Vector2(0.30f, 0.40f)), // ombro esq.
            new SilhouetteTarget(12, new Vector2(0.70f, 0.40f)), // ombro dir.
            new SilhouetteTarget(13, new Vector2(0.30f, 0.55f)), // cotovelo esq.
            new SilhouetteTarget(14, new Vector2(0.70f, 0.55f)), // cotovelo dir.
            new SilhouetteTarget(23, new Vector2(0.38f, 0.65f)), // anca esq.
            new SilhouetteTarget(24, new Vector2(0.62f, 0.65f)), // anca dir.
        };
        [Tooltip("Distância máxima (em coordenadas normalizadas) entre o ponto e o alvo")]
        [SerializeField] private float silhouetteTolerance = 0.06f;
        [SerializeField] private float silhouetteHoldSeconds = 1.5f;

        [Header("Sessao")]
        [SerializeField, Min(1)] private int repetitions = 10;

        public string DisplayName => displayName;
        public string Instructions => instructions;
        public Sprite InstructionImage => instructionImage;
        public TrackedJoint Joint => joint;
        public float StartAngle => startAngle;
        public float TargetAngle => targetAngle;
        public float LowThreshold => lowThreshold;
        public float HighThreshold => highThreshold;
        public SilhouetteTarget[] SilhouetteTargets => silhouetteTargets;
        public float SilhouetteTolerance => silhouetteTolerance;
        public float SilhouetteHoldSeconds => silhouetteHoldSeconds;
        public int Repetitions => Mathf.Max(1, repetitions);

        // Devolve o ângulo da articulação deste exercício (útil para o B5/B6)
        public float ReadAngle(UpperLimbAngles angles)
        {
            switch (joint)
            {
                case TrackedJoint.LeftElbow: return angles.LeftElbow;
                case TrackedJoint.RightElbow: return angles.RightElbow;
                case TrackedJoint.LeftShoulder: return angles.LeftShoulder;
                default: return angles.RightShoulder;
            }
        }
    }
}