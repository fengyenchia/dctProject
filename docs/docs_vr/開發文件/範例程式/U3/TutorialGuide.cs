using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AudioBugs.Tutorial
{
    public sealed class TutorialGuide : MonoBehaviour
    {
        public DesktopLab lab;
        public GameObject dialoguePanel;
        public TMP_Text dialogue;
        public Button continueButton;
        public AudioSource narration;
        public AudioClip listenClip, captureClip, readUiClip;
        public Transform lessonPoint;
        [Min(.5f)] public float approachDistance = 2.5f;
        [TextArea] public string listenLine = "聽聽前方的聲音，走到聲源附近。";
        [TextArea] public string captureLine = "對準音虫，等牠完全顯形，再按住右手扳機直到捕捉進度條滿格。移開或放手後，重新對準就能接續。";
        [TextArea] public string readUiLine = "進度在捕捉器上，左上是 SAN。按右手 A 開關圖鑑，用左手扳機點選。按開始探索出發。";
        private int step = -1;

        private void Update()
        {
            if (lab.Rules.Phase != GamePhase.Tutorial) {
                if (step != -1) {
                    step = -1;
                    if (narration != null) narration.Stop();
                }
                dialoguePanel.SetActive(false);
                return;
            }
            if (!lab.CanInteract) {
                if (narration != null) narration.Pause();
                return;
            }
            if (narration != null) narration.UnPause();
            if (step == -1) {
                lab.SpawnTutorialTarget();
                Show(0, listenLine, listenClip);
            }
            if (lab.Rules.TutorialCaptured && step < 2) {
                Show(2, readUiLine, readUiClip);
            } else if (step == 0 && Vector3.Distance(lab.PlayerHeadPosition, lessonPoint.position) <= approachDistance) {
                Show(1, captureLine, captureClip);
            }
            continueButton.gameObject.SetActive(step == 2 && (narration == null || !narration.isPlaying));
        }

        private void Show(int next, string line, AudioClip clip)
        {
            step = next;
            dialoguePanel.SetActive(true);
            dialogue.text = line;
            if (narration != null) {
                narration.Stop();
                narration.clip = clip;
                if (clip != null) narration.Play();
            }
        }

        public void ContinueToExploration()
        {
            if (step == 2 && lab.CanInteract && (narration == null || !narration.isPlaying)) lab.CompleteTutorial();
        }
    }
}
