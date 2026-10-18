using System;
using UnityEngine;

namespace RehabMotion
{
    public class MockPoseSource : MonoBehaviour, IPoseSource
    {
        public event Action<PoseFrame> OnPoseFrame;

        [SerializeField] private float cycleSeconds = 4f;
        [SerializeField] private float minElbowAngle = 40f;
        [SerializeField] private float maxElbowAngle = 170f;
        [SerializeField] private float noiseDegrees = 0f;

        private const int LandmarkCount = 33;

        private void Update()
        {
            // Vai e volta entre min e max
            float t = Mathf.PingPong(Time.time / (cycleSeconds / 2f), 1f);
            float rightElbow = Mathf.Lerp(maxElbowAngle, minElbowAngle, t);

            rightElbow += UnityEngine.Random.Range(-noiseDegrees, noiseDegrees);
            OnPoseFrame?.Invoke(BuildFrame(rightElbow, 170f));
        }

        private static PoseFrame BuildFrame(float rightElbowDeg, float leftElbowDeg)
        {
            var world = new Vector3[LandmarkCount];
            var image = new Vector3[LandmarkCount];
            var vis = new float[LandmarkCount];

            // Tronco (y positivo = para cima, unidades em metros)
            world[11] = new Vector3(-0.20f, 0.00f, 0f);   // ombro esquerdo
            world[12] = new Vector3(0.20f, 0.00f, 0f);   // ombro direito
            world[23] = new Vector3(-0.12f, -0.50f, 0f);  // anca esquerda
            world[24] = new Vector3(0.12f, -0.50f, 0f);  // anca direita

            SetArm(world, 12, 14, 16, rightElbowDeg);
            SetArm(world, 11, 13, 15, leftElbowDeg);

            // Imagem normalizada 0..1 derivada do mundo (só para teste)
            for (int i = 0; i < LandmarkCount; i++)
            {
                image[i] = new Vector3(0.5f + world[i].x, 0.4f - world[i].y * 0.5f, 0f);
                vis[i] = 1f;
            }

            return new PoseFrame
            {
                Time = UnityEngine.Time.time,
                HasPose = true,
                Image = image,
                World = world,
                Visibility = vis
            };
        }

        // Braço pendurado; o antebraço roda no plano XY para dar o ângulo pedido no cotovelo
        private static void SetArm(Vector3[] w, int shoulder, int elbow, int wrist, float elbowDeg)
        {
            const float upperArm = 0.30f;
            const float foreArm = 0.25f;

            w[elbow] = w[shoulder] + new Vector3(0f, -upperArm, 0f);

            float rad = elbowDeg * Mathf.Deg2Rad;
            // direção cotovelo -> pulso: (sin, cos) a partir do eixo "para cima"
            Vector3 dir = new Vector3(Mathf.Sin(rad), Mathf.Cos(rad), 0f);
            w[wrist] = w[elbow] + dir * foreArm;
        }
    }
}