using System;
using System.Collections.Generic;

namespace RehabMotion
{
    // Um exercício do plano do paciente (vem de GET /me/plan). Nomes iguais ao JSON da API.
    [Serializable]
    public class PlanItem
    {
        public string exercise;      // = nome do asset ExerciseDefinition (ex.: FlexaoCotovelo)
        public string name;
        public string joint;
        public int reps;
        public float start_angle;    // ponta inicial do movimento (graus)
        public float target_angle;   // ponta final do movimento (graus)
    }

    // Quem está com login na app (só em memória: fechar a app = novo login).
    public static class PatientSession
    {
        public static string Code { get; private set; }
        public static string Token { get; private set; }
        public static DateTime ExpiresAtUtc { get; private set; }
        public static IReadOnlyList<PlanItem> Plan { get; private set; } = Array.Empty<PlanItem>();

        public static bool IsLoggedIn => !string.IsNullOrEmpty(Token) && DateTime.UtcNow < ExpiresAtUtc;

        public static event Action OnChanged;

        public static void SetLogin(string code, string token, int expiresInSeconds)
        {
            Code = code;
            Token = token;
            // margem de 1 minuto para não usar um token mesmo a expirar
            ExpiresAtUtc = DateTime.UtcNow.AddSeconds(Math.Max(0, expiresInSeconds - 60));
            OnChanged?.Invoke();
        }

        public static void SetPlan(IReadOnlyList<PlanItem> plan)
        {
            Plan = plan ?? Array.Empty<PlanItem>();
            OnChanged?.Invoke();
        }

        public static void Logout()
        {
            Code = null;
            Token = null;
            Plan = Array.Empty<PlanItem>();
            OnChanged?.Invoke();
        }
    }
}
