using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AudioBugs.Tutorial
{
    [DefaultExecutionOrder(-250)]
    public sealed class RightStickLook : MonoBehaviour
    {
        public DesktopLab lab;
        public XROrigin xrOrigin;
        public InputActionReference lookAction;
        [Min(0f)] public float yawSpeed = 30f;
        [Range(0.05f, 0.8f)] public float deadzone = .2f;

        public bool InputArmed => inputArmed;
        private bool inputArmed, ownsLookAction;

        private void Awake()
        {
            if (xrOrigin == null) xrOrigin = GetComponent<XROrigin>();
            if (lab != null && xrOrigin != null && xrOrigin.Camera != null) return;
            Debug.LogError("RightStickLook needs DesktopLab and XROrigin with a tracked camera.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            RequireNeutral();
            if (lab == null) return;
            if (lookAction != null && !lookAction.action.enabled) {
                lookAction.action.Enable();
                ownsLookAction = true;
            }
            lab.onCalibrationRequested.AddListener(RequireNeutral);
            lab.onSessionReset.AddListener(RequireNeutral);
        }

        private void Update()
        {
            if (lookAction == null || !lookAction.action.enabled) { RequireNeutral(); return; }
            ProcessInput(lookAction.action.ReadValue<Vector2>(), Time.deltaTime);
        }

        private void ProcessInput(Vector2 input, float deltaTime)
        {
            if (lab == null || xrOrigin == null || !lab.useExternalPose || !lab.isActiveAndEnabled ||
                !lab.CanMove || !isActiveAndEnabled || float.IsNaN(input.x) || float.IsNaN(input.y) ||
                float.IsInfinity(input.x) || float.IsInfinity(input.y)) {
                RequireNeutral();
                return;
            }
            if (input.sqrMagnitude <= deadzone * deadzone) { inputArmed = true; return; }
            float magnitude = Mathf.Abs(input.x);
            if (!inputArmed || magnitude <= deadzone) return;
            float horizontal = Mathf.Sign(input.x) * Mathf.Clamp01((magnitude - deadzone) / (1f - deadzone));
            float yaw = horizontal * Mathf.Max(0f, yawSpeed) * Mathf.Clamp(deltaTime, 0f, .1f);
            xrOrigin.RotateAroundCameraPosition(Vector3.up, yaw);
        }

        public void RequireNeutral() { inputArmed = false; }

        private void OnDisable()
        {
            if (lab != null) {
                lab.onCalibrationRequested.RemoveListener(RequireNeutral);
                lab.onSessionReset.RemoveListener(RequireNeutral);
            }
            if (ownsLookAction && lookAction != null) lookAction.action.Disable();
            ownsLookAction = false;
            RequireNeutral();
        }
    }
}
