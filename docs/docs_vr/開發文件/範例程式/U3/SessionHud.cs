using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AudioBugs.Tutorial
{
    public sealed class SessionHud : MonoBehaviour
    {
        public DesktopLab lab;
        public Image sanFill;
        public TMP_Text sanNumber;
        public TMP_Text status;
        public Color normal = new Color(.84f, .91f, 1f);
        public Color warning = new Color(1f, .75f, .32f);
        public Color danger = new Color(1f, .35f, .35f);

        private void Update()
        {
            if (lab == null) return;
            var rules = lab.Rules;
            sanFill.fillAmount = rules.SanValue / 100f;
            sanFill.color = rules.San <= 25 ? danger : rules.San <= 50 ? warning : normal;
            if (sanNumber != null) sanNumber.text = rules.San.ToString();
            if (status == null) return;
            string message = rules.Phase == GamePhase.Return
                ? (rules.San == 0 ? "緊急保護｜請返回回收站" : "已收集 5 群｜請返回回收站")
                : rules.Phase == GamePhase.AutoReturn ? "即將返回起點"
                : rules.Phase != GamePhase.Active ? ""
                : rules.San <= 10 ? "SAN 即將耗盡"
                : rules.San <= 25 ? "SAN 過低"
                : rules.San <= 50 ? "注意 SAN"
                : "";
            status.text = rules.IsRaining && message.Length > 0 ? "⚠ 下雨　" + message
                : rules.IsRaining ? "⚠ 下雨" : message;
        }
    }
}
