using UnityEngine;
using UnityEngine.UI;

namespace AudioBugs.Tutorial
{
    // U3: the city RepairSequence waits for this station animation to finish.
    public sealed class RecycleProgress : MonoBehaviour
    {
        public DesktopLab lab;
        public Image progressFill;
        public CanvasGroup progressCanvas;
        [Min(.1f)] public float seconds = 3f;
        private float elapsed;
        private GameRules previousRules;
        public bool Complete { get; private set; }
        private void Update()
        {
            if (lab == null) return;
            if (!ReferenceEquals(previousRules, lab.Rules)) {
                previousRules = lab.Rules;
                elapsed = 0f;
                Complete = false;
            }
            if (lab.Rules.Phase != GamePhase.Recycling) {
                if (progressCanvas != null) progressCanvas.alpha = 0f;
                if (lab.Rules.Phase == GamePhase.Ready) { elapsed = 0f; Complete = false; }
                if (progressFill != null) progressFill.fillAmount = 0f;
                return;
            }
            if (progressCanvas != null) progressCanvas.alpha = Complete ? 0f : 1f;
            if (!Complete && lab.CanInteract) elapsed = Mathf.Min(seconds, elapsed + Time.deltaTime);
            if (progressFill != null) progressFill.fillAmount = Mathf.Clamp01(elapsed / seconds);
            Complete = elapsed >= seconds;
        }
    }
}
