using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RehabMotion
{
    public class SilhouetteView : MonoBehaviour
    {
        [SerializeField] private SilhouetteChecker checker;
        [SerializeField] private Image outline;
        [Tooltip("Opcional: Image com Image Type = Filled")]
        [SerializeField] private Image progressBar;
        [Tooltip("Opcional")]
        [SerializeField] private TMP_Text hintText;

        [SerializeField] private Color notFitColor = new Color(0.9f, 0.2f, 0.2f, 0.8f);
        [SerializeField] private Color fitColor = new Color(0.2f, 0.85f, 0.3f, 0.8f);

        private void OnEnable()
        {
            ApplyFit(false);
            SetProgress(0f);

            if (checker == null) return;
            checker.OnFitChanged += ApplyFit;
            checker.OnHoldProgress += SetProgress;
        }

        private void OnDisable()
        {
            if (checker == null) return;
            checker.OnFitChanged -= ApplyFit;
            checker.OnHoldProgress -= SetProgress;
        }

        private void ApplyFit(bool fit)
        {
            if (outline != null) outline.color = fit ? fitColor : notFitColor;
            if (hintText != null)
                hintText.text = fit ? "Mantém a posição..." : "Coloca-te dentro da silhueta";
        }

        private void SetProgress(float value)
        {
            if (progressBar != null) progressBar.fillAmount = value;
        }
    }
}