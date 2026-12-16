using UnityEngine;
using UnityEngine.InputSystem;

namespace AudioBugs.Tutorial
{
    // U3: left trigger lifts the detachable slot and releases it into a fixed socket.
    public sealed class StorageSlotRecycle : MonoBehaviour
    {
        public DesktopLab lab;
        public Transform leftHand;
        public Transform storageSlot;
        public Transform socket;
        public Collider socketZone;
        public InputActionProperty leftTrigger;
        [Min(.01f)] public float grabDistance = .18f;
        private Transform originalParent;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        private bool holding;
        private bool placed;
        private bool ownsAction;
        private GameRules previousRules;

        private void Start()
        {
            if (storageSlot == null) return;
            originalParent = storageSlot.parent;
            originalPosition = storageSlot.localPosition;
            originalRotation = storageSlot.localRotation;
        }

        private void OnEnable()
        {
            var action = leftTrigger.action;
            if (action != null && !action.enabled) { action.Enable(); ownsAction = true; }
        }
        private void OnDisable()
        {
            if (ownsAction) leftTrigger.action?.Disable();
            ownsAction = false;
        }
        private void Update()
        {
            if (lab == null || leftHand == null || storageSlot == null || socket == null || socketZone == null) return;
            if (!ReferenceEquals(previousRules, lab.Rules)) {
                previousRules = lab.Rules;
                if (placed || holding) RestoreSlot();
                placed = false;
            }
            if (placed || !lab.CanInteract || !lab.Rules.StationVisited || !lab.Rules.CanRecycle) {
                if (holding) RestoreSlot();
                return;
            }
            var action = leftTrigger.action;
            if (action == null) return;
            if (!holding && action.WasPressedThisFrame()
                && Vector3.Distance(leftHand.position, storageSlot.position) <= grabDistance) {
                originalParent = storageSlot.parent;
                originalPosition = storageSlot.localPosition;
                originalRotation = storageSlot.localRotation;
                storageSlot.SetParent(leftHand, true);
                holding = true;
            }
            if (!holding || !action.WasReleasedThisFrame()) return;
            bool inSocket = (socketZone.ClosestPoint(storageSlot.position) - storageSlot.position).sqrMagnitude < .0001f;
            if (!inSocket) { RestoreSlot(); return; }
            storageSlot.SetParent(socket, false);
            storageSlot.localPosition = Vector3.zero;
            storageSlot.localRotation = Quaternion.identity;
            holding = false;
            lab.ConfirmRecycle();
            placed = lab.Rules.Phase == GamePhase.Recycling;
            if (!placed) RestoreSlot();
        }
        private void RestoreSlot()
        {
            storageSlot.SetParent(originalParent, false);
            storageSlot.localPosition = originalPosition;
            storageSlot.localRotation = originalRotation;
            holding = false;
        }
    }
}
