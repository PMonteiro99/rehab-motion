
using System;
using System.IO;
using UnityEngine;
using Gree.UnityWebView;

namespace RehabMotion
{
    public class WebViewBridge : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] private GameStateManager gameStateManager;

        private WebViewObject webView;

        private void Start()
        {
            InitializeWebView();
        }

        private void InitializeWebView()
        {
            webView = gameObject.AddComponent<WebViewObject>();

            webView.Init(
                cb: HandleJavaScript,
                err: HandleError,
                ld: HandleLoaded
            );

            // Mostrar o WebView em ecrã inteiro
            webView.SetMargins(0, 0, 0, 0);
            webView.SetVisibility(true);

            // Caminho do ficheiro HTML
            string htmlPath = Path.Combine(
                Application.streamingAssetsPath,
                "WebUI/index.html"
            );

            if (!File.Exists(htmlPath))
            {
                Debug.LogError(
                    "[WebView] Ficheiro HTML não encontrado: " + htmlPath
                );
                return;
            }

            // Converter o caminho para URL
            string url = new Uri(htmlPath).AbsoluteUri;

            // Carregar a página
            webView.LoadURL(url);
        }

        private void HandleJavaScript(string message)
        {
            Debug.Log("[WebView] Mensagem recebida: " + message);

            if (gameStateManager == null)
            {
                Debug.LogError(
                    "[WebView] GameStateManager não atribuído."
                );
                return;
            }

            switch (message)
            {
                case "startExecution":
                    gameStateManager.StartExecution();
                    break;

                case "showSummary":
                    gameStateManager.ShowSummary();
                    break;

                case "restart":
                    gameStateManager.Restart();
                    break;

                default:
                    Debug.LogWarning(
                        "[WebView] Comando desconhecido: " + message
                    );
                    break;
            }
        }

        public void SendToJavaScript(string message)
        {
            if (webView == null)
                return;

            string escapedMessage = JsonUtility.ToJson(message);

            webView.EvaluateJS(
                "if (window.onUnityMessage) " +
                "window.onUnityMessage(" + escapedMessage + ");"
            );
        }

        private void HandleLoaded(string message)
        {
            Debug.Log("[WebView] Página HTML carregada com sucesso.");
        }

        private void HandleError(string message)
        {
            Debug.LogError("[WebView] Erro: " + message);
        }

        private void OnDestroy()
        {
            if (webView != null)
            {
                Destroy(webView);
            }
        }
    }
}
