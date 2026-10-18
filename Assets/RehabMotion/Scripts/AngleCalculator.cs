using UnityEngine;

namespace RehabMotion
{
    public static class AngleCalculator
    {
        // Ângulo em graus no ponto b, entre os segmentos b→a e b→c
        public static float AngleAt(Vector3 a, Vector3 b, Vector3 c)
        {
            return Vector3.Angle(a - b, c - b);
        }
    }
}