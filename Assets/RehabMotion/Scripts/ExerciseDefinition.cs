
using System;
using UnityEngine;

namespace RehabMotion
{
    public enum TrackedJoint
    {
        // Membros superiores
        LeftElbow,
        RightElbow,
        LeftShoulder,
        RightShoulder,

        // Membros inferiores
        LeftKnee,
        RightKnee,
        LeftHip,
        RightHip
    }

    [Serializable]
    public struct SilhouetteTarget
    {
        [Tooltip("Índice MediaPipe: 11/12 ombros, 13/14 cotovelos, 15/16 pulsos, 23/24 ancas, 25/26 joelhos, 27/28 tornozelos, 31/32 pés")]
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

        [Tooltip("Limiares para contar repetições")]
        [SerializeField] private float lowThreshold = 60f;

        [SerializeField] private float highThreshold = 150f;

        [Header("Silhueta (posicionamento)")]
        [SerializeField]
        private SilhouetteTarget[] silhouetteTargets =
        {
            new SilhouetteTarget(11, new Vector2(0.30f, 0.40f)),
            new SilhouetteTarget(12, new Vector2(0.70f, 0.40f)),
            new SilhouetteTarget(13, new Vector2(0.30f, 0.55f)),
            new SilhouetteTarget(14, new Vector2(0.70f, 0.55f)),
            new SilhouetteTarget(23, new Vector2(0.38f, 0.65f)),
            new SilhouetteTarget(24, new Vector2(0.62f, 0.65f)),
        };

        [Tooltip("Distância máxima entre o ponto e o alvo")]
        [SerializeField] private float silhouetteTolerance = 0.06f;

        [SerializeField] private float silhouetteHoldSeconds = 1.5f;

        [Header("Sessao")]
        [SerializeField, Min(1)] private int repetitions = 10;

        // Propriedades públicas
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

        // ---------------------------------------------------------------- plano do paciente

        // Margens para contar uma repeticao, em fracao da amplitude (inicial -> alvo).
        // Repouso: sair 20% da amplitude a partir do angulo inicial. Alvo: chegar a 10% do angulo alvo.
        // (valores provisorios, a validar com a Carla Fernandes / ESS)
        public const float RestMarginFraction = 0.20f;
        public const float TargetMarginFraction = 0.10f;

        /// <summary>
        /// Copia deste exercicio com os valores definidos pelo especialista para o paciente.
        /// O asset original NAO e alterado (alterar um ScriptableObject em runtime no Editor grava no disco).
        /// </summary>
        public ExerciseDefinition CreateRuntimeCopy(int reps, float start, float target)
        {
            var copy = Instantiate(this);
            copy.name = name;                       // o SessionRecorder usa o nome como id do exercicio
            copy.repetitions = Mathf.Max(1, reps);
            copy.startAngle = start;
            copy.targetAngle = target;
            ComputeThresholds(start, target, out copy.lowThreshold, out copy.highThreshold);
            return copy;
        }

        public static void ComputeThresholds(float start, float target, out float low, out float high)
        {
            float range = target - start;
            float restThr = start + RestMarginFraction * range;
            float targetThr = target - TargetMarginFraction * range;
            low = Mathf.Min(restThr, targetThr);
            high = Mathf.Max(restThr, targetThr);
        }

        // Ler ângulos dos membros superiores
        public float ReadAngle(UpperLimbAngles angles)
        {
            switch (joint)
            {
                case TrackedJoint.LeftElbow:
                    return angles.LeftElbow;

                case TrackedJoint.RightElbow:
                    return angles.RightElbow;

                case TrackedJoint.LeftShoulder:
                    return angles.LeftShoulder;

                case TrackedJoint.RightShoulder:
                    return angles.RightShoulder;

                default:
                    return float.NaN;
            }
        }

        // Ler ângulos dos membros inferiores
        public float ReadAngle(LowerLimbAngles angles)
        {
            switch (joint)
            {
                case TrackedJoint.LeftKnee:
                    return angles.LeftKnee;

                case TrackedJoint.RightKnee:
                    return angles.RightKnee;

                case TrackedJoint.LeftHip:
                    return angles.LeftHip;

                case TrackedJoint.RightHip:
                    return angles.RightHip;

                default:
                    return float.NaN;
            }
        }
    }
}
