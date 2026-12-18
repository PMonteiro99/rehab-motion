using UnityEngine;

namespace RehabMotion
{
    // Resultado da calibração em T (braços abertos) feita no início de cada exercício
    // pelo SessionStartFlow. O ExerciseHud usa-o para corrigir os ângulos do cotovelo.
    // Classe estática (não é MonoBehaviour): não se arrasta para nenhum objeto.
    public static class BodyCalibration
    {
        public static bool HasValue { get; private set; }

        // Ângulo do cotovelo medido pelo MediaPipe com o braço esticado (graus).
        public static float LeftElbowExtendedRaw { get; private set; } = float.NaN;
        public static float RightElbowExtendedRaw { get; private set; } = float.NaN;

        // Largura dos ombros na imagem (0..1): dá uma ideia da distância à câmara.
        public static float ShoulderWidth { get; private set; } = float.NaN;

        public static float MeasuredAt { get; private set; }

        public static void Set(float leftElbowRaw, float rightElbowRaw, float shoulderWidth)
        {
            LeftElbowExtendedRaw = leftElbowRaw;
            RightElbowExtendedRaw = rightElbowRaw;
            ShoulderWidth = shoulderWidth;
            MeasuredAt = Time.time;
            HasValue = true;
        }

        public static void Clear()
        {
            HasValue = false;
            LeftElbowExtendedRaw = RightElbowExtendedRaw = ShoulderWidth = float.NaN;
        }

        // Valor de "braço esticado" para a articulação do exercício (NaN se não se aplica).
        public static float ExtendedRawFor(TrackedJoint joint)
        {
            if (!HasValue) return float.NaN;
            switch (joint)
            {
                case TrackedJoint.LeftElbow: return LeftElbowExtendedRaw;
                case TrackedJoint.RightElbow: return RightElbowExtendedRaw;
                default: return float.NaN;
            }
        }
    }
}
