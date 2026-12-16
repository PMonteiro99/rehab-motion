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
        [Tooltip("Se ligado, o jogo so comeca depois do login (PatientLoginScreen chama BeginWithExercises).")]
        [SerializeField] private bool requirePatientLogin = true;

        [Header("Painéis (um por estado)")]
        [SerializeField] private GameObject positioningPanel;
        [SerializeField] private GameObject instructionPanel;
        [SerializeField] private GameObject executionPanel;
        [SerializeField] private GameObject summaryPanel;

        private ExerciseDefinition selectedExercise;

        public GameState CurrentState { get; private set; }
        public event Action<GameState> OnStateChanged;

        public bool RequirePatientLogin => requirePatientLogin;
        public ExerciseDefinition[] AvailableExercises => availableExercises;
        public bool Started { get; private set; }

        // Getter "preguiçoso": outros scripts podem pedir o exercício no OnEnable,
        // antes de o Awake/Start deste manager ter corrido.
        public ExerciseDefinition SelectedExercise
        {
            get
            {
                if (selectedExercise == null && availableExercises != null && availableExercises.Length > 0)
                {
                    int i = Mathf.Clamp(startingExerciseIndex, 0, availableExercises.Length - 1);
                    selectedExercise = availableExercises[i];
                }
                return selectedExercise;
            }
        }

        private void Start()
        {
            if (SelectedExercise == null)
                Debug.LogError("GameStateManager: nenhum ExerciseDefinition atribuído em 'Available Exercises'.", this);

            if (requirePatientLogin)
            {
                // Esconde tudo ate o PatientLoginScreen chamar BeginWithExercises
                SetPanel(positioningPanel, false);
                SetPanel(instructionPanel, false);
                SetPanel(executionPanel, false);
                SetPanel(summaryPanel, false);

                // Garante o ecra de login mesmo se esta cena nao for a primeira a carregar
                if (FindFirstObjectByType<PatientLoginScreen>() == null)
                    new GameObject("PatientLoginScreen").AddComponent<PatientLoginScreen>();
                return;
            }

            Begin();
        }

        // Chamado depois do login: so os exercicios do plano do paciente, ja com os valores dele.
        public void BeginWithExercises(ExerciseDefinition[] exercises, ExerciseDefinition selected)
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

        // Chamar antes de GoTo(Positioning) / Restart() para mudar de exercício
        public void SelectExercise(ExerciseDefinition exercise)
        {
            selectedExercise = exercise;
        }

        public void GoTo(GameState state)
        {
            CurrentState = state;

            SetPanel(positioningPanel, state == GameState.Positioning);
            SetPanel(instructionPanel, state == GameState.Instruction);
            SetPanel(executionPanel, state == GameState.Execution);
            SetPanel(summaryPanel, state == GameState.Summary);

            OnStateChanged?.Invoke(state);
        }

        // Atalhos para ligar a botões no Inspector (UnityEvent não aceita enums)
        public void StartExecution() => GoTo(GameState.Execution);
        public void ShowSummary() => GoTo(GameState.Summary);
        public void Restart() => GoTo(GameState.Positioning);

        private static void SetPanel(GameObject panel, bool active)
        {
            if (panel == null) return;

            // Se já está ativo e deve continuar, desliga e liga para repetir o OnEnable
            // (assim cada ecrã reinicia limpo quando voltamos a entrar no estado).
            if (active && panel.activeSelf)
                panel.SetActive(false);

            panel.SetActive(active);
        }
    }
}