using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace AudioBugs.Tutorial
{
    public sealed class EndingSequence : MonoBehaviour
    {
        public DesktopLab lab;
        public CanvasGroup blackout;
        public GameObject exitGuide;
        public GameObject letterPanel;
        public Button openButton;
        public Button finishButton;
        public TMP_Text body;
        public Animator letterAnimator;
        public VideoPlayer endingVideo;
        public GameObject videoPanel;
        public VideoClip endingLow, endingHigh;
        [Min(.1f)] public float fadeSeconds = 1f;
        [TextArea] public string letterLow = "謝謝你走進這座城市，聽見街道上的聲音。";
        [TextArea] public string letterHigh = "這些聲音讓更多街角得以修復。謝謝你一路探索。";

        private GamePhase previousPhase = GamePhase.Ready;
        private bool opening;
        private bool bodyShown;
        private bool preparingVideo, videoFinished;

        private void OnEnable()
        {
            if (lab != null) lab.EndingPresenter = this;
            if (endingVideo != null) {
                endingVideo.loopPointReached += FinishVideo;
                endingVideo.errorReceived += VideoError;
            }
        }

        private void OnDisable()
        {
            if (lab != null && lab.EndingPresenter == this) lab.EndingPresenter = null;
            if (endingVideo != null) {
                endingVideo.loopPointReached -= FinishVideo;
                endingVideo.errorReceived -= VideoError;
                endingVideo.Stop();
            }
        }

        private void Start()
        {
            blackout.alpha = 0f;
            blackout.interactable = false;
            blackout.blocksRaycasts = false;
            letterPanel.SetActive(false);
            if (exitGuide != null) exitGuide.SetActive(false);
            if (letterAnimator != null) letterAnimator.enabled = false;
            if (endingVideo != null) {
                endingVideo.playOnAwake = false;
                endingVideo.isLooping = false;
            }
            if (videoPanel != null) videoPanel.SetActive(false);
        }

        private void Update()
        {
            var phase = lab.Rules.Phase;
            if (phase != previousPhase) {
                previousPhase = phase;
                opening = false;
                bodyShown = false;
                preparingVideo = videoFinished = false;
                if (endingVideo != null) endingVideo.Stop();
                if (videoPanel != null) videoPanel.SetActive(false);
                if (letterAnimator != null) letterAnimator.enabled = false;
                letterPanel.SetActive(phase == GamePhase.ThankYou);
                if (exitGuide != null) exitGuide.SetActive(phase == GamePhase.ExitRoute || phase == GamePhase.AutoReturn);
            }
            if (phase == GamePhase.EndingVideo) {
                UpdateVideo();
                return;
            }
            blackout.alpha = phase == GamePhase.ThankYou || phase == GamePhase.Ending ? 1f : 0f;
            if (phase != GamePhase.ThankYou) return;
            if (lab.Rules.LetterOpened && !opening && !bodyShown) BeginOpening();
            if (letterAnimator != null && opening) letterAnimator.speed = lab.CanInteract ? 1f : 0f;
            openButton.gameObject.SetActive(!lab.Rules.LetterOpened);
            openButton.interactable = lab.CanInteract;
            finishButton.gameObject.SetActive(bodyShown);
            finishButton.interactable = lab.CanInteract;
            body.gameObject.SetActive(bodyShown);
        }

        private void UpdateVideo()
        {
            if (!lab.CanInteract) {
                if (endingVideo != null && endingVideo.isPlaying) endingVideo.Pause();
                return;
            }
            blackout.alpha = Mathf.MoveTowards(blackout.alpha, 1f, Time.deltaTime / fadeSeconds);
            if (blackout.alpha < 1f) return;
            var clip = lab.Rules.LetterTier == 2 && endingHigh != null ? endingHigh : endingLow;
            if (endingVideo == null || clip == null || videoFinished) { lab.CompleteEndingVideo(); return; }
            if (!preparingVideo) {
                preparingVideo = true;
                endingVideo.clip = clip;
                endingVideo.Prepare();
            } else if (endingVideo.isPrepared && !endingVideo.isPlaying) {
                if (videoPanel != null) videoPanel.SetActive(true);
                endingVideo.Play();
            }
        }

        private void FinishVideo(VideoPlayer player) => videoFinished = true;
        private void VideoError(VideoPlayer player, string error)
        {
            Debug.LogError("Ending video: " + error, this);
            videoFinished = true;
        }

        public void OpenLetter()
        {
            if (!lab.CanInteract || lab.Rules.Phase != GamePhase.ThankYou) return;
            lab.OpenThankYou();
        }

        private void BeginOpening()
        {
            if (letterAnimator == null) {
                ShowLetterBody();
                return;
            }
            opening = true;
            letterAnimator.enabled = true;
            letterAnimator.Play("OpenLetter", 0, 0f);
        }

        // 若有美術動畫，加在 OpenLetter 的最後一格。
        public void ShowLetterBody()
        {
            if (lab.Rules.Phase != GamePhase.ThankYou || !lab.Rules.LetterOpened) return;
            opening = false;
            bodyShown = true;
            body.text = lab.Rules.LetterTier == 1 ? letterLow : letterHigh;
        }

        public void FinishLetter()
        {
            if (bodyShown) lab.FinishThankYou();
        }
    }
}
