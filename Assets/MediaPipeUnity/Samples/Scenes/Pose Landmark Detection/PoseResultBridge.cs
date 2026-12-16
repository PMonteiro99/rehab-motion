using System;
using System.Collections.Generic;
using Mediapipe.Tasks.Vision.PoseLandmarker;
using UnityEngine;

namespace RehabMotion
{
    // Um resultado do MediaPipe, já copiado para arrays do Unity.
    public struct PoseSample
    {
        public long TimestampMs;   // relógio do MediaPipe (o mesmo usado em DetectAsync)
        public bool HasPose;
        public Vector3[] Image;
        public Vector3[] World;
        public float[] Visibility;
    }

    // Ponte entre a thread do MediaPipe e o Update do Unity.
    // FILA: se chegarem 2+ resultados entre dois Update, nenhum se perde
    // (antes guardava só o último e a deteção real parecia mais lenta).
    public static class PoseResultBridge
    {
        private const int LandmarkCount = 33;
        private const int MaxQueued = 64;   // ~2 s a 30 fps; se o Unity parar, descarta os mais antigos
        private static readonly object Lock = new object();
        private static readonly Queue<PoseSample> Queue = new Queue<PoseSample>();

        // Chamado pelo PoseLandmarkerRunner (pode ser noutra thread). Copia os dados já aqui.
        public static void Push(PoseLandmarkerResult result, long timestampMs)
        {
            var sample = new PoseSample { TimestampMs = timestampMs };
            bool has = result.poseLandmarks != null && result.poseLandmarks.Count > 0
                    && result.poseWorldLandmarks != null && result.poseWorldLandmarks.Count > 0;

            if (has)
            {
                var nl = result.poseLandmarks[0].landmarks;
                var wl = result.poseWorldLandmarks[0].landmarks;
                int n = Math.Min(LandmarkCount, Math.Min(nl.Count, wl.Count));

                sample.HasPose = true;
                sample.Image = new Vector3[LandmarkCount];
                sample.World = new Vector3[LandmarkCount];
                sample.Visibility = new float[LandmarkCount];

                for (int i = 0; i < n; i++)
                {
                    sample.Image[i] = new Vector3(nl[i].x, nl[i].y, nl[i].z);
                    sample.World[i] = new Vector3(wl[i].x, wl[i].y, wl[i].z);
                    sample.Visibility[i] = ToFloat(nl[i].visibility, 1f);
                }
            }

            lock (Lock)
            {
                while (Queue.Count >= MaxQueued) Queue.Dequeue();
                Queue.Enqueue(sample);
            }
        }

        // Chamado pelo PoseProvider no Update, em ciclo, até devolver false.
        public static bool TryDequeue(out PoseSample sample)
        {
            lock (Lock)
            {
                if (Queue.Count == 0) { sample = default; return false; }
                sample = Queue.Dequeue();
                return true;
            }
        }

        public static void Clear()
        {
            lock (Lock) Queue.Clear();
        }

        // Funciona quer 'visibility' seja float, quer float? (nullable)
        private static float ToFloat(object v, float fallback)
        {
            return v == null ? fallback : Convert.ToSingle(v);
        }
    }
}
