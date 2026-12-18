
using System;
using UnityEngine;

namespace RehabMotion
{
    public class GameStateManager : MonoBehaviour
    {
        [Header("Exercícios")]
        [SerializeField] private ExerciseDefinition[] availableExercises;
        [SerializeField] private int startingExerciseIndex = 0;

        [Header("Login do paciente")]
        [SerializeField] private bool requirePatientLogin = true;

        [Tooltip("Usar a interface React através do WebView.")]
        [SerializeField] private bool useWebViewPatientUI = true;

        [Header("Início do exercício")]
        [Tooltip("Início universal sem cliques (SessionStartFlow): distância -> braços em T -> 3, 2, 1. " +
                 "Desligado = silhueta antiga + ecrã de instruções com botão.")]
        [SerializeField] private bool useGuidedStart = true;

        [Tooltip("Pedir ao paciente que mexa o braço que vai usar antes de contar (deteção do lado). " +
                 "Desligado = usa o lado definido no plano pelo especialista.")]
        [SerializeField] private bool askSideBeforeStart = false;

        [Header("Painéis (um por estado)")]
        [SerializeField] private GameObject positioningPanel;
        [SerializeField] private GameObject instructionPanel;
        [SerializeField] private GameObject executionPanel;
        [SerializeField] private GameObject summaryPanel;

        private ExerciseDefinition selectedExercise;

        public GameState CurrentState { get; private set; }
        public event Action<GameState> OnStateChanged;

        // O resumo pediu para voltar à lista de exercícios (a PatientWebView mostra a app React).
        public event Action OnExerciseListRequested;

        public bool RequirePatientLogin => requirePatientLogin;
        public bool UseWebViewPatientUI => useWebViewPatientUI;
        public bool UseGuidedStart => useGuidedStart;
        public bool AskSideBeforeStart => askSideBeforeStart;
        public ExerciseDefinition[] AvailableExercises => availableExercises;
        public bool Started { get; private set; }

        public ExerciseDefinition SelectedExercise
        {
            get
            {
                if (selectedExercise == null &&
                    availableExercises != null &&
                    availableExercises.Length > 0)
                {
                    int i = Mathf.Clamp(
                        startingExerciseIndex,
                        0,
                        availableExercises.Length - 1
                    );

                    selectedExercise = availableExercises[i];
                }

                return selectedExercise;
            }
        }

        private void Start()
        {
            if (SelectedExercise == null)
            {
                Debug.LogError(
                    "GameStateManager: nenhum ExerciseDefinition atribuído."
                );
            }

            if (requirePatientLogin)
            {
                SetPanel(positioningPanel, false);
                SetPanel(instructionPanel, false);
                SetPanel(executionPanel, false);
                SetPanel(summaryPanel, false);

                // Só cria o login antigo quando o React não está a ser utilizado.
                if (!useWebViewPatientUI &&
                    FindFirstObjectByType<PatientLoginScreen>() == null)
                {
                    new GameObject("PatientLoginScreen")
                        .AddComponent<PatientLoginScreen>();
                }

                return;
            }

            Begin();
        }

        public void BeginWithExercises(
            ExerciseDefinition[] exercises,
            ExerciseDefinition selected)
        {
            availableExercises = exercises;
            selectedExercise = selected;
            Begin();
        }

        private void Begin()
        {
            Started = true;
            GoTo(GameState.Positioning);
        }

        public void SelectExercise(ExerciseDefinition exercise)
        {
            selectedExercise = exercise;
        }

        public void GoTo(GameState state)
        {
            CurrentState = state;

            // Com o início guiado, o painel antigo da silhueta fica sempre desligado
            SetPanel(positioningPanel, state == GameState.Positioning && !useGuidedStart);
            SetPanel(instructionPanel, state == GameState.Instruction);
            SetPanel(executionPanel, state == GameState.Execution);
            SetPanel(summaryPanel, state == GameState.Summary);

            OnStateChanged?.Invoke(state);
        }

        public void StartExecution() => GoTo(GameState.Execution);
        public void ShowSummary() => GoTo(GameState.Summary);
        public void Restart() => GoTo(GameState.Positioning);

        // Volta à lista de exercícios da app. Sem WebView (login antigo), recomeça o exercício.
        public void ShowExerciseList()
        {
            if (OnExerciseListRequested == null)
            {
                Restart();
                return;
            }

            GoTo(GameState.Menu);
            OnExerciseListRequested.Invoke();
        }

        private static void SetPanel(GameObject panel, bool active)
        {
            if (panel == null) return;

            if (active && panel.activeSelf)
                panel.SetActive(false);

            panel.SetActive(active);
        }
    }
}
