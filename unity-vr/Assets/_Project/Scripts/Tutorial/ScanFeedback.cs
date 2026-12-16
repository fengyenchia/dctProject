using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace AudioBugs.Tutorial
{
    // U1: read the existing per-group scan progress; the ring is visual only.
    public sealed class ScanFeedback : MonoBehaviour
    {
        public DesktopLab lab;
        public Image scanRing;
        public AudioSource radarAudio;
        [Range(0f, 1f)] public float scanCompletePulseStrength = .3f;
        [Min(.01f)] public float scanCompletePulseSeconds = .1f;
        [Range(0f, 1f)] public float capturePulseStrength = .12f;
        [Min(.01f)] public float capturePulseSeconds = .08f;
        [Min(.02f)] public float capturePulseInterval = .07f;

        private readonly HashSet<string> notifiedTargets = new HashSet<string>();
        private float nextCapturePulse;
        private bool wasCapturing;
        private GameRules previousRules;
        private Canvas ringCanvas;

        private void Awake()
        {
            if (scanRing == null) return;
            var canvasObject = new GameObject("ScanRingWorldCanvas", typeof(RectTransform), typeof(Canvas));
            ringCanvas = canvasObject.GetComponent<Canvas>();
            ringCanvas.renderMode = RenderMode.WorldSpace;
            var canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(90f, 90f);
            canvasRect.localScale = Vector3.one * .004f;
            scanRing.rectTransform.SetParent(canvasRect, false);
            scanRing.rectTransform.anchorMin = new Vector2(.5f, .5f);
            scanRing.rectTransform.anchorMax = new Vector2(.5f, .5f);
            scanRing.rectTransform.pivot = new Vector2(.5f, .5f);
            scanRing.rectTransform.sizeDelta = new Vector2(90f, 90f);
            scanRing.rectTransform.anchoredPosition3D = Vector3.zero;
            scanRing.rectTransform.localPosition = Vector3.zero;
        }

        private void Update()
        {
            if (lab == null) return;
            if (!ReferenceEquals(previousRules, lab.Rules)) {
                previousRules = lab.Rules;
                notifiedTargets.Clear();
                StopCaptureHaptics();
            }
            var target = lab.CurrentTarget;
            bool scanning = lab.CanInteract && target != null && !target.ScanComplete;
            if (scanRing != null) {
                scanRing.enabled = lab.CanInteract && target != null;
                scanRing.fillAmount = target?.ScanProgress ?? 0f;
            }
            if (radarAudio != null) {
                if (scanning && radarAudio.clip != null && !radarAudio.isPlaying) radarAudio.Play();
                else if (!scanning && radarAudio.isPlaying) radarAudio.Stop();
            }
            if (target != null && target.ScanComplete && notifiedTargets.Add(target.Id) && lab.CanInteract) {
                Pulse(scanCompletePulseStrength, scanCompletePulseSeconds);
            }
            bool capturing = lab.CaptureInProgress;
            if (capturing && Time.unscaledTime >= nextCapturePulse) {
                Pulse(capturePulseStrength, capturePulseSeconds);
                nextCapturePulse = Time.unscaledTime + capturePulseInterval;
            }
            if (!capturing && wasCapturing) StopCaptureHaptics();
            wasCapturing = capturing;
        }

        private void LateUpdate()
        {
            if (lab == null || scanRing == null || !scanRing.enabled || ringCanvas == null) return;
            if (!lab.TryGetCurrentTargetPosition(out var bugPosition)) {
                scanRing.enabled = false;
                return;
            }
            var camera = Camera.main;
            if (camera == null) return;
            var towardCamera = camera.transform.position - bugPosition;
            if (towardCamera.sqrMagnitude < .001f) return;
            ringCanvas.transform.SetPositionAndRotation(
                bugPosition + towardCamera.normalized * .15f,
                Quaternion.LookRotation(-towardCamera));
        }

        private static InputDevice RightHand => InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        private static void Pulse(float strength, float seconds)
        {
            var device = RightHand;
            if (device.isValid && device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0, strength, seconds);
        }
        private void StopCaptureHaptics()
        {
            var device = RightHand;
            if (device.isValid) device.StopHaptics();
            wasCapturing = false;
        }
        private void OnDisable()
        {
            if (radarAudio != null) radarAudio.Stop();
            StopCaptureHaptics();
        }
    }
}
