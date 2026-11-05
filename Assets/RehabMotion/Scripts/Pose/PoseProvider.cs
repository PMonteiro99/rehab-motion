using System;
using UnityEngine;

namespace RehabMotion
{
    // Fonte real de pose (câmara + MediaPipe). Substitui o MockPoseSource.
    public class PoseProvider : MonoBehaviour, IPoseSource
    {
        public event Action<PoseFrame> OnPoseFrame;

        // Ligar se a imagem estiver espelhada (câmara frontal / webcam)
        [SerializeField] private bool swapLeftRight = true;

        // Pares esquerda/direita do MediaPipe Pose (o ponto 0, nariz, não tem par)
        private static readonly int[,] Pairs =
        {
            {1, 4}, {2, 5}, {3, 6}, {7, 8}, {9, 10}, {11, 12}, {13, 14}, {15, 16},
            {17, 18}, {19, 20}, {21, 22}, {23, 24}, {25, 26}, {27, 28}, {29, 30}, {31, 32}
        };

        private void Update()
        {
            if (!PoseResultBridge.TryTake(out bool hasPose, out var image, out var world, out var vis))
                return;

            if (hasPose && ShouldSwap())
            {
                Swap(image);
                Swap(world);
                Swap(vis);
            }

            OnPoseFrame?.Invoke(new PoseFrame
            {
                Time = Time.time,
                HasPose = hasPose,
                Image = image,
                World = world,
                Visibility = vis
            });
        }

        // No telemovel: camara frontal = imagem espelhada (troca esquerda/direita), traseira = nao troca.
        // No portatil/Editor usa o valor de 'Swap Left Right'.
        // true = os dados foram trocados (imagem espelhada): esquerda anatomica fica a esquerda no ecra
        public static bool SwapApplied { get; private set; } = true;

        private bool ShouldSwap()
        {
            SwapApplied = ComputeSwap();
            return SwapApplied;
        }

        private bool ComputeSwap()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            var src = Mediapipe.Unity.Sample.ImageSourceProvider.ImageSource;
            if (src != null && src.isPrepared)
                return src.isFrontFacing ^ src.isHorizontallyFlipped;
#endif
            return swapLeftRight;
        }

        private static void Swap<T>(T[] a)
        {
            for (int i = 0; i < Pairs.GetLength(0); i++)
            {
                int l = Pairs[i, 0], r = Pairs[i, 1];
                (a[l], a[r]) = (a[r], a[l]);
            }
        }
    }
}