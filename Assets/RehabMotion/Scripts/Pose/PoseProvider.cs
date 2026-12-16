using System;
using System.Collections.Generic;
using UnityEngine;

namespace RehabMotion
{
    // Fonte real de pose (câmara + MediaPipe). Substitui o MockPoseSource.
    public class PoseProvider : MonoBehaviour, IPoseSource
    {
        public event Action<PoseFrame> OnPoseFrame;

        // Ligar se a imagem estiver espelhada (câmara frontal / webcam)
        [SerializeField] private bool swapLeftRight = true;

        // Se o relógio do MediaPipe e o do Unity se afastarem mais do que isto
        // (ex.: o jogo bloqueou), volta a alinhar.
        private const float ResyncSeconds = 0.5f;

        // Pares esquerda/direita do MediaPipe Pose (o ponto 0, nariz, não tem par)
        private static readonly int[,] Pairs =
        {
            {1, 4}, {2, 5}, {3, 6}, {7, 8}, {9, 10}, {11, 12}, {13, 14}, {15, 16},
            {17, 18}, {19, 20}, {21, 22}, {23, 24}, {25, 26}, {27, 28}, {29, 30}, {31, 32}
        };

        // Se o relógio do MediaPipe recuar mais do que isto, o runner foi reiniciado
        // (troca de câmara / resolução): o Stopwatch volta a 0.
        private const long RestartBackMs = 1000;

        private bool _hasOffset;
        private double _offset;          // Time.time - tempo MediaPipe (s)
        private long _lastTimestampMs = long.MinValue;
        private double _lastMapped = double.MinValue;
        private readonly List<PoseSample> _batch = new List<PoseSample>(8);

        /// <summary>Fotogramas entregues pelo MediaPipe desde o arranque (para medir fps).</summary>
        public static int FramesDelivered { get; private set; }

        private void OnEnable()
        {
            PoseResultBridge.Clear();
            _hasOffset = false;
            _lastTimestampMs = long.MinValue;
        }

        private void Update()
        {
            // Esvazia a fila: pode haver vários resultados por cada Update.
            _batch.Clear();
            while (PoseResultBridge.TryDequeue(out var q)) _batch.Add(q);
            if (_batch.Count == 0) return;

            // Alinha os relógios UMA vez por Update, pelo resultado mais recente
            // (realinhar a meio do lote fazia o tempo andar para trás).
            long newest = _batch[_batch.Count - 1].TimestampMs;
            if (newest < _lastTimestampMs - RestartBackMs) _lastTimestampMs = long.MinValue;   // runner reiniciado
            double tNewest = newest / 1000.0;
            if (!_hasOffset || Math.Abs(tNewest + _offset - Time.time) > ResyncSeconds)
            {
                _offset = Time.time - tNewest;
                _hasOffset = true;
            }

            foreach (var s in _batch)
            {
                if (s.TimestampMs <= _lastTimestampMs) continue;   // duplicado, fora de ordem ou de antes do reinício
                _lastTimestampMs = s.TimestampMs;
                FramesDelivered++;

                if (s.HasPose && ShouldSwap())
                {
                    Swap(s.Image);
                    Swap(s.World);
                    Swap(s.Visibility);
                }

                OnPoseFrame?.Invoke(new PoseFrame
                {
                    Time = ToUnityTime(s.TimestampMs),   // nunca recua
                    HasPose = s.HasPose,
                    Image = s.Image,
                    World = s.World,
                    Visibility = s.Visibility
                });
            }
        }

        // Instante real da captura (relógio do MediaPipe) convertido para a escala do Time.time.
        // Antes usava-se o Time.time do Update, o que metia o atraso de cada frame no sinal.
        // Garantido crescente (a análise em Python assume tempos sempre a subir).
        private float ToUnityTime(long timestampMs)
        {
            double mapped = timestampMs / 1000.0 + _offset;
            if (mapped <= _lastMapped) mapped = _lastMapped + 0.001;
            _lastMapped = mapped;
            return (float)mapped;
        }

        // No telemóvel: câmara frontal = imagem espelhada (troca esquerda/direita), traseira = não troca.
        // No portátil/Editor usa o valor de 'Swap Left Right'.
        // true = os dados foram trocados (imagem espelhada): esquerda anatómica fica à esquerda no ecrã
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
