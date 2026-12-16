using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace RehabMotion
{
    // Grava cada sessão de Execução em JSON Lines (.jsonl) e, no fim, envia-a para a API
    // (analysis/server), que faz a análise com NumPy/SciPy e guarda os resultados na base de dados.
    //
    // Linhas do ficheiro:
    //   {"type":"session", ...}          cabeçalho (ao entrar em Execution)
    //   {"type":"frame","t":..,"cal":0|1,"landmarks":[[x,y,z,vis] x33]}   um por fotograma
    //   {"type":"rep","t":..,"n":..}     cada repetição contada pelo jogo (para comparar com o Python)
    //   {"type":"end", ...}              contexto final: lado, calibração e limiares realmente usados
    //
    // Pastas (em Application.persistentDataPath/sessions):
    //   *.jsonl   por enviar (são reenviadas automaticamente ao arrancar o jogo)
    //   sent/     enviadas com sucesso
    //   failed/   a API recusou (ficheiro com erro) -> ver a Console
    //
    // Colocar num GameObject SEMPRE ativo (ex.: GameManager).
    public class SessionRecorder : MonoBehaviour
    {
        private const int LandmarkCount = 33;

        [Header("Ligações (se vazias, procura na cena)")]
        [SerializeField] private MonoBehaviour poseSourceBehaviour;   // PoseProvider ou MockPoseSource
        [SerializeField] private GameStateManager gameState;
        [SerializeField] private RepetitionCounter counter;

        [Header("Paciente")]
        [Tooltip("Código anónimo do paciente (ex.: P001). Nunca o nome!")]
        [SerializeField] private string patientCode = "P001";

        [Header("Gravação")]
        [SerializeField] private bool recordingEnabled = true;
        [Tooltip("FPS esperado da câmara (o Python reamostra o sinal para este valor).")]
        [SerializeField] private int fpsTarget = 30;
        [Tooltip("Escreve para o disco a cada N fotogramas.")]
        [SerializeField] private int flushEveryNFrames = 30;

        [Header("Envio para a API")]
        [SerializeField] private bool uploadEnabled = true;
        [Tooltip("Endereço da API (uvicorn). Em desenvolvimento: o teu PC.")]
        [SerializeField] private string apiUrl = "http://127.0.0.1:8000";
        [Tooltip("Só se a API tiver a variável RM_API_KEY definida.")]
        [SerializeField] private string apiKey = "";
        [SerializeField] private int timeoutSeconds = 30;

        // Resposta da API (JSON com reps válidas, ROM médio, etc.) -> para o ecrã de resumo
        public event Action<string> OnAnalysisReady;
        // Mensagem de erro (sem rede, API desligada...) -> a sessão fica guardada para reenviar
        public event Action<string> OnUploadFailed;

        public bool IsRecording => _writer != null;
        public bool IsUploading { get; private set; }
        public string CurrentFilePath { get; private set; }
        public string LastAnalysisJson { get; private set; }
        // Com login na app, o paciente é sempre o do login; o campo do Inspector só serve para testes.
        public string PatientCode
        {
            get => !string.IsNullOrEmpty(PatientSession.Code) ? PatientSession.Code : patientCode;
            set => patientCode = value;
        }
        public string ApiUrl => apiUrl;
        public string ApiKey => apiKey;

        public string SessionsFolder => Path.Combine(Application.persistentDataPath, "sessions");
        private string SentFolder => Path.Combine(SessionsFolder, "sent");
        private string FailedFolder => Path.Combine(SessionsFolder, "failed");

        // Ponto decimal SEMPRE "." (o Windows em português usaria ",", o que estraga o JSON)
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly Regex PatientInHeader = new Regex("\"patient\":\"([^\"]*)\"");

        private IPoseSource _source;
        private StreamWriter _writer;
        private readonly StringBuilder _sb = new StringBuilder(4096);
        private float _t0;
        private int _framesSinceFlush;

        private void OnEnable()
        {
            if (poseSourceBehaviour == null)
                poseSourceBehaviour = FindFirstObjectByType<PoseProvider>();
            if (gameState == null)
                gameState = FindFirstObjectByType<GameStateManager>();
            if (counter == null)
                counter = FindFirstObjectByType<RepetitionCounter>(FindObjectsInactive.Include);

            _source = poseSourceBehaviour as IPoseSource;
            if (_source == null)
            {
                Debug.LogError("SessionRecorder: poseSourceBehaviour não implementa IPoseSource", this);
                return;
            }

            _source.OnPoseFrame += HandleFrame;
            if (gameState != null) gameState.OnStateChanged += HandleState;
            if (counter != null) counter.OnRepetition += HandleRepetition;
        }

        private void Start()
        {
            // Sessões que ficaram por enviar (API desligada, app fechada a meio...)
            if (uploadEnabled) StartCoroutine(UploadPending());
        }

        // Chamado depois do login: envia as sessões pendentes deste paciente.
        public void RetryPending()
        {
            if (uploadEnabled && isActiveAndEnabled) StartCoroutine(UploadPending());
        }

        private void OnDisable()
        {
            if (_source != null) _source.OnPoseFrame -= HandleFrame;
            if (gameState != null) gameState.OnStateChanged -= HandleState;
            if (counter != null) counter.OnRepetition -= HandleRepetition;
            CloseFile();   // sem envio: fica pendente e é enviada no próximo arranque
        }

        private void OnApplicationQuit() => CloseFile();

        // ---------------------------------------------------------------- estados do jogo

        private void HandleState(GameState state)
        {
            if (state == GameState.Execution)
                StartSession();
            else
                StopSession();
        }

        public void StartSession()
        {
            if (!recordingEnabled) return;
            CloseFile();

            var ex = gameState != null ? gameState.SelectedExercise : null;
            string exerciseId = ex != null ? Sanitize(ex.name) : "sem_exercicio";
            string id = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", Inv);

            Directory.CreateDirectory(SessionsFolder);
            CurrentFilePath = Path.Combine(SessionsFolder, $"{id}_{exerciseId}.jsonl");
            _writer = new StreamWriter(CurrentFilePath, false, new UTF8Encoding(false));
            _t0 = Time.time;
            _framesSinceFlush = 0;

            _sb.Clear();
            _sb.Append("{\"type\":\"session\"");
            Str("uid", Guid.NewGuid().ToString("N"));
            Str("session_id", id);
            Str("patient", PatientCode);
            Str("exercise", exerciseId);
            if (ex != null)
            {
                Str("exercise_name", ex.DisplayName);
                Str("joint", ex.Joint.ToString());
                Num("start_angle", ex.StartAngle);
                Num("target_angle", ex.TargetAngle);
                Num("low_threshold", ex.LowThreshold);
                Num("high_threshold", ex.HighThreshold);
                _sb.Append(",\"repetitions_goal\":").Append(ex.Repetitions.ToString(Inv));
            }
            _sb.Append(",\"fps_target\":").Append(fpsTarget.ToString(Inv));
            _sb.Append(",\"swap_applied\":").Append(PoseProvider.SwapApplied ? "true" : "false");
            Str("landmark_model", "mediapipe_pose_33_world");
            Str("units", "m");
            Str("started_at", DateTime.UtcNow.ToString("o", Inv));
            _sb.Append('}');
            WriteLine(flush: true);

            Debug.Log($"[SessionRecorder] A gravar em {CurrentFilePath}");
        }

        // Fecha o ficheiro e envia-o para a API
        public void StopSession()
        {
            string path = CloseFile();
            if (path != null && uploadEnabled && isActiveAndEnabled)
                StartCoroutine(UploadAndArchive(path));
        }

        private string CloseFile()
        {
            if (_writer == null) return null;

            // Contexto final: só aqui já se sabe o lado detetado e a calibração feita
            _sb.Clear();
            _sb.Append("{\"type\":\"end\"");
            Num("t", Time.time - _t0);
            if (counter != null)
            {
                Str("joint", counter.Joint.ToString());
                _sb.Append(",\"correctable\":").Append(counter.IsCorrectable ? "true" : "false");
                Num("calib_raw_rest", counter.EffectiveRawRest);
                Num("calib_raw_flex", counter.EffectiveRawFlex);
                Num("corrected_extended", RepetitionCounter.ExtendedElbowAngle);
                Num("corrected_flexed", RepetitionCounter.FlexedElbowAngle);
                Num("rest_threshold", counter.RestThreshold);
                Num("target_threshold", counter.TargetThreshold);
                _sb.Append(",\"reps_game\":").Append(counter.Count.ToString(Inv));
            }
            _sb.Append('}');
            WriteLine(flush: true);

            _writer.Dispose();
            _writer = null;
            Debug.Log($"[SessionRecorder] Sessão guardada: {CurrentFilePath}");
            return CurrentFilePath;
        }

        // ---------------------------------------------------------------- dados

        private void HandleFrame(PoseFrame f)
        {
            if (_writer == null || !f.HasPose || f.World == null || f.World.Length < LandmarkCount)
                return;

            bool calibrating = counter != null && counter.IsCalibrating;

            _sb.Clear();
            _sb.Append("{\"type\":\"frame\",\"t\":").Append((f.Time - _t0).ToString("F4", Inv))
               .Append(",\"cal\":").Append(calibrating ? '1' : '0')
               .Append(",\"landmarks\":[");
            for (int i = 0; i < LandmarkCount; i++)
            {
                if (i > 0) _sb.Append(',');
                Vector3 p = f.World[i];
                float v = f.Visibility != null && i < f.Visibility.Length ? f.Visibility[i] : 1f;
                _sb.Append('[')
                   .Append(p.x.ToString("F5", Inv)).Append(',')
                   .Append(p.y.ToString("F5", Inv)).Append(',')
                   .Append(p.z.ToString("F5", Inv)).Append(',')
                   .Append(v.ToString("F3", Inv)).Append(']');
            }
            _sb.Append("]}");
            WriteLine(flush: ++_framesSinceFlush >= flushEveryNFrames);
        }

        private void HandleRepetition(RepetitionResult r)
        {
            if (_writer == null) return;
            _sb.Clear();
            _sb.Append("{\"type\":\"rep\"");
            Num("t", Time.time - _t0);
            _sb.Append(",\"n\":").Append(r.Number.ToString(Inv));
            Num("peak", r.PeakAngle);
            Num("duration", r.Duration);
            _sb.Append('}');
            WriteLine(flush: true);
        }

        // ---------------------------------------------------------------- envio para a API

        private IEnumerator UploadPending()
        {
            if (!Directory.Exists(SessionsFolder)) yield break;

            foreach (string path in Directory.GetFiles(SessionsFolder, "*.jsonl").OrderBy(p => p))
            {
                if (path == CurrentFilePath && IsRecording) continue;
                yield return UploadAndArchive(path, notify: false);
            }
        }

        private IEnumerator UploadAndArchive(string path, bool notify = true)
        {
            while (IsUploading) yield return null;   // um envio de cada vez
            IsUploading = true;

            byte[] body;
            try { body = File.ReadAllBytes(path); }
            catch (Exception e)
            {
                IsUploading = false;
                Debug.LogWarning($"[SessionRecorder] Não consegui ler {path}: {e.Message}");
                yield break;
            }

            string patient = ReadPatient(path) ?? PatientCode;
            bool loggedIn = PatientSession.IsLoggedIn;   // token válido -> envia-o
            if (!string.IsNullOrEmpty(PatientSession.Code) && patient != PatientSession.Code)
            {
                // Sessão de outro paciente (ficou pendente): com login, a API atribuía-a a quem está
                // com login agora. Fica guardada até esse paciente voltar a entrar.
                IsUploading = false;
                yield break;
            }
            string url = $"{apiUrl.TrimEnd('/')}/sessions?patient={UnityWebRequest.EscapeURL(patient)}";

            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(body) { contentType = "application/x-ndjson" };
                req.downloadHandler = new DownloadHandlerBuffer();
                req.timeout = timeoutSeconds;
                if (!string.IsNullOrEmpty(apiKey)) req.SetRequestHeader("X-API-Key", apiKey);
                if (loggedIn) req.SetRequestHeader("Authorization", "Bearer " + PatientSession.Token);

                Debug.Log($"[SessionRecorder] A enviar {Path.GetFileName(path)} ({body.Length / 1024} KB)...");
                yield return req.SendWebRequest();

                string response = req.downloadHandler.text;
                if (req.result == UnityWebRequest.Result.Success)
                {
                    MoveTo(path, SentFolder);
                    LastAnalysisJson = response;
                    Debug.Log($"[SessionRecorder] Análise concluída: {response}");
                    if (notify) OnAnalysisReady?.Invoke(response);
                }
                else if (req.responseCode == 401)
                {
                    // Sem login ou login expirado: NÃO é culpa do ficheiro -> fica pendente
                    string msg = "Sessão guardada. Será enviada depois de voltar a entrar com o código e o PIN.";
                    Debug.LogWarning($"[SessionRecorder] 401 da API: {response}");
                    if (notify) OnUploadFailed?.Invoke(msg);
                }
                else if (req.result == UnityWebRequest.Result.ProtocolError && req.responseCode >= 400 && req.responseCode < 500)
                {
                    // A API recusou o ficheiro (dados inválidos): não adianta reenviar
                    MoveTo(path, FailedFolder);
                    string msg = $"API recusou a sessão ({req.responseCode}): {response}";
                    Debug.LogError($"[SessionRecorder] {msg}");
                    if (notify) OnUploadFailed?.Invoke(msg);
                }
                else
                {
                    // Sem rede / API desligada: fica pendente e é reenviada no próximo arranque
                    string msg = $"Sem ligação à API ({req.error}). A sessão fica guardada e será enviada mais tarde.";
                    Debug.LogWarning($"[SessionRecorder] {msg}");
                    if (notify) OnUploadFailed?.Invoke(msg);
                }
            }
            IsUploading = false;
        }

        private static string ReadPatient(string path)
        {
            try
            {
                string first = File.ReadLines(path).FirstOrDefault();
                var m = first != null ? PatientInHeader.Match(first) : null;
                return m != null && m.Success ? m.Groups[1].Value : null;
            }
            catch { return null; }
        }

        private static void MoveTo(string path, string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string dest = Path.Combine(folder, Path.GetFileName(path));
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(path, dest);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SessionRecorder] Não consegui mover {path}: {e.Message}");
            }
        }

        // ---------------------------------------------------------------- utilitários

        private void WriteLine(bool flush)
        {
            _writer.WriteLine(_sb.ToString());
            if (flush)
            {
                _writer.Flush();
                _framesSinceFlush = 0;
            }
        }

        private void Str(string key, string value)
        {
            _sb.Append(",\"").Append(key).Append("\":\"")
               .Append((value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " "))
               .Append('"');
        }

        private void Num(string key, float value)
        {
            _sb.Append(",\"").Append(key).Append("\":")
               .Append(float.IsNaN(value) || float.IsInfinity(value) ? "null" : value.ToString("0.###", Inv));
        }

        private static string Sanitize(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
                sb.Append(char.IsLetterOrDigit(c) && c < 128 ? char.ToLowerInvariant(c) : '_');
            return sb.ToString();
        }
    }
}
