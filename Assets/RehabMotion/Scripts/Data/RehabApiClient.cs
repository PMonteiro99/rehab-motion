using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace RehabMotion
{
    // Pedidos à API Python para o login do paciente e o plano de exercícios.
    // Usar com StartCoroutine(...). O resultado chega no callback (erro = null se correu bem).
    public static class RehabApiClient
    {
        [Serializable] private class LoginRequest { public string code; public string pin; }
        [Serializable] private class LoginResponse { public string token; public string patient; public int expires_in; }
        [Serializable] private class PlanWrapper { public PlanItem[] items; }
        [Serializable] private class MessagesWrapper { public PatientMessage[] items; }
        [Serializable] private class ErrorResponse { public string detail; }

        public static IEnumerator Login(string apiUrl, string apiKey, string code, string pin, Action<string> done)
        {
            string body = JsonUtility.ToJson(new LoginRequest { code = code, pin = pin });
            using (var req = NewRequest(apiUrl, "/auth/patient", UnityWebRequest.kHttpVerbPOST, apiKey))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)) { contentType = "application/json" };
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    done(ErrorMessage(req));
                    yield break;
                }
                var res = JsonUtility.FromJson<LoginResponse>(req.downloadHandler.text);
                PatientSession.SetLogin(res.patient, res.token, res.expires_in);
                done(null);
            }
        }

        public static IEnumerator LoadPlan(string apiUrl, string apiKey, Action<string> done)
        {
            using (var req = NewRequest(apiUrl, "/me/plan", UnityWebRequest.kHttpVerbGET, apiKey))
            {
                req.SetRequestHeader("Authorization", "Bearer " + PatientSession.Token);
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    done(req.responseCode == 401 ? "A sessão expirou. Entre de novo." : ErrorMessage(req));
                    yield break;
                }
                // JsonUtility não lê listas soltas: embrulhar em {"items": [...]}
                var plan = JsonUtility.FromJson<PlanWrapper>("{\"items\":" + req.downloadHandler.text + "}");
                PatientSession.SetPlan(new List<PlanItem>(plan.items ?? Array.Empty<PlanItem>()));
                done(null);
            }
        }

        // Mensagens do especialista ainda por ler. Falhar aqui não impede o login.
        public static IEnumerator LoadMessages(string apiUrl, string apiKey, Action<string> done)
        {
            using (var req = NewRequest(apiUrl, "/me/messages", UnityWebRequest.kHttpVerbGET, apiKey))
            {
                req.SetRequestHeader("Authorization", "Bearer " + PatientSession.Token);
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    done(ErrorMessage(req));
                    yield break;
                }
                var list = JsonUtility.FromJson<MessagesWrapper>("{\"items\":" + req.downloadHandler.text + "}");
                PatientSession.SetMessages(new List<PatientMessage>(list.items ?? Array.Empty<PatientMessage>()));
                done(null);
            }
        }

        // O paciente viu a mensagem: deixa de aparecer na app e o especialista vê "Lida".
        public static IEnumerator MarkMessageRead(string apiUrl, string apiKey, int messageId, Action<string> done)
        {
            using (var req = NewRequest(apiUrl, "/me/messages/" + messageId + "/read", UnityWebRequest.kHttpVerbPOST, apiKey))
            {
                req.SetRequestHeader("Authorization", "Bearer " + PatientSession.Token);
                yield return req.SendWebRequest();
                done(req.result == UnityWebRequest.Result.Success ? null : ErrorMessage(req));
            }
        }

        private static UnityWebRequest NewRequest(string apiUrl, string path, string method, string apiKey)
        {
            var req = new UnityWebRequest(apiUrl.TrimEnd('/') + path, method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 15
            };
            if (!string.IsNullOrEmpty(apiKey)) req.SetRequestHeader("X-API-Key", apiKey);
            return req;
        }

        // Mensagens para o paciente (curtas e sem jargão)
        private static string ErrorMessage(UnityWebRequest req)
        {
            if (req.result == UnityWebRequest.Result.ConnectionError)
                return "Sem ligação ao servidor. Verifique a internet e tente de novo.";
            switch (req.responseCode)
            {
                case 401: return "Código ou PIN errados.";
                case 422: return "O PIN tem 6 algarismos.";
                case 429: return "Demasiadas tentativas. Aguarde 5 minutos.";
            }
            string detail = null;
            try { detail = JsonUtility.FromJson<ErrorResponse>(req.downloadHandler.text)?.detail; } catch { }
            return string.IsNullOrEmpty(detail) ? $"Erro do servidor ({req.responseCode})." : detail;
        }
    }
}
