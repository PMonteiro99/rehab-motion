using System;
using Mediapipe.Tasks.Vision.PoseLandmarker;
using UnityEngine;

namespace RehabMotion
{
    // Ponte entre a thread do MediaPipe e o Update do Unity.
    public static class PoseResultBridge
    {
        private const int LandmarkCount = 33;
        private static readonly object Lock = new object();

        private static bool _dirty;
        private static bool _hasPose;
        private static Vector3[] _image;
        private static Vector3[] _world;
        private static float[] _vis;

        // Chamado pelo PoseLandmarkerRunner (pode ser noutra thread). Copia os dados já aqui.
        public static void Push(PoseLandmarkerResult result)
        {
            bool has = result.poseLandmarks != null && result.poseLandmarks.Count > 0
                    && result.poseWorldLandmarks != null && result.poseWorldLandmarks.Count > 0;

            Vector3[] image = null, world = null;
            float[] vis = null;

            if (has)
            {
                var nl = result.poseLandmarks[0].landmarks;
                var wl = result.poseWorldLandmarks[0].landmarks;
                int n = Math.Min(LandmarkCount, Math.Min(nl.Count, wl.Count));

                image = new Vector3[LandmarkCount];
                world = new Vector3[LandmarkCount];
                vis = new float[LandmarkCount];

                for (int i = 0; i < n; i++)
                {
                    image[i] = new Vector3(nl[i].x, nl[i].y, nl[i].z);
                    world[i] = new Vector3(wl[i].x, wl[i].y, wl[i].z);
                    vis[i] = ToFloat(nl[i].visibility, 1f);
                }
            }

            lock (Lock)
            {
                _hasPose = has;
                _image = image;
                _world = world;
                _vis = vis;
                _dirty = true;
            }
        }

        // Chamado pelo PoseProvider no Update. Devolve true só se houver resultado novo.
        public static bool TryTake(out bool hasPose, out Vector3[] image, out Vector3[] world, out float[] vis)
        {
            lock (Lock)
            {
                hasPose = _hasPose;
                image = _image;
                world = _world;
                vis = _vis;

                if (!_dirty) return false;
                _dirty = false;
                return true;
            }
        }

        // Funciona quer 'visibility' seja float, quer float? (nullable)
        private static float ToFloat(object v, float fallback)
        {
            return v == null ? fallback : Convert.ToSingle(v);
        }
    }
}