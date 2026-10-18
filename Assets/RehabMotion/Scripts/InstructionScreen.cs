using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabMotion
{
    public class InstructionScreen : MonoBehaviour
    {
        [SerializeField] private GameStateManager gameState;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text instructionsText;
        [SerializeField] private Image instructionImage;
        [SerializeField] private Button startButton;

        private void Awake()
        {
            if (startButton != null)
                startButton.onClick.AddListener(OnStartClicked);
        }

        private void OnDestroy()
        {
            if (startButton != null)
                startButton.onClick.RemoveListener(OnStartClicked);
        }

        private void OnEnable()
        {
            ExerciseDefinition exercise = gameState != null ? gameState.SelectedExercise : null;
            if (exercise == null) return;

            if (titleText != null) titleText.text = exercise.DisplayName;
            if (instructionsText != null) instructionsText.text = exercise.Instructions;

            if (instructionImage != null)
            {
                instructionImage.sprite = exercise.InstructionImage;
                instructionImage.enabled = exercise.InstructionImage != null;
            }
        }

        private void OnStartClicked()
        {
            gameState.GoTo(GameState.Execution);
        }
    }
}