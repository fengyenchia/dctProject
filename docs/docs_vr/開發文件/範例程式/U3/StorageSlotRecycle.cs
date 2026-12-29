using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace AudioBugs.Tutorial
{
    // U3: left trigger lifts the detachable slot and releases it into a fixed socket.
    // Without a headset, F near the station moves the slot into the socket automatically.
    public sealed class StorageSlotRecycle : MonoBehaviour
    {
        public DesktopLab lab;
        public Transform leftHand;
        public Transform storageSlot;
        public Transform socket;
        public Collider socketZone;
        public InputActionProperty leftTrigger;
        [Min(.01f)] public float grabDistance = .18f;
        public bool keyboardRecycle = true;
        [Min(.1f)] public float keyboardDistance = 2f;
        [Min(.01f)] public float keyboardMoveSeconds = .8f;
        private Transform originalParent;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        private Vector3 moveFrom;
        private Quaternion moveRotation;
        private float moveElapsed;
        private bool holding;
        private bool moving;
        private bool placed;
        private bool ownsAction;
        private GameRules previousRules;

        private void Start()
        {
            if (storageSlot != null) RememberSlot();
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
                if (placed || holding || moving) RestoreSlot();
                placed = false;
            }
            if (placed || !lab.CanInteract || !lab.Rules.CanRecycle) {
                if (holding || moving) RestoreSlot();
                return;
            }
            if (moving) { MoveToSocket(); return; }
            if (!holding && KeyboardReady && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) {
                RememberSlot();
                moveFrom = storageSlot.position;
                moveRotation = storageSlot.rotation;
                moveElapsed = 0f;
                storageSlot.SetParent(null, true);
                moving = true;
                return;
            }
            if (!lab.Rules.StationVisited) {
                if (holding) RestoreSlot();
                return;
            }
            var action = leftTrigger.action;
            if (action == null) return;
            if (!holding && action.WasPressedThisFrame()
                && Vector3.Distance(leftHand.position, storageSlot.position) <= grabDistance) {
                RememberSlot();
                storageSlot.SetParent(leftHand, true);
                holding = true;
            }
            if (!holding || !action.WasReleasedThisFrame()) return;
            bool inSocket = (socketZone.ClosestPoint(storageSlot.position) - storageSlot.position).sqrMagnitude < .0001f;
            if (!inSocket) { RestoreSlot(); return; }
            Dock();
        }

        // 桌面測試沒有雙手，走到站前就視為到站；戴頭戴時停用。
        private bool KeyboardReady => keyboardRecycle && !XRSettings.isDeviceActive && lab.trackedHead != null
            && Vector3.ProjectOnPlane(lab.trackedHead.position - socket.position, Vector3.up).magnitude <= keyboardDistance;

        private void MoveToSocket()
        {
            moveElapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, moveElapsed / keyboardMoveSeconds);
            storageSlot.SetPositionAndRotation(Vector3.Lerp(moveFrom, socket.position, t),
                Quaternion.Slerp(moveRotation, socket.rotation, t));
            if (moveElapsed < keyboardMoveSeconds) return;
            // 追蹤與活動區仍由 ConfirmRecycle 檢查。
            lab.Rules.AuthorizeStation(true, true, true, true);
            Dock();
        }

        private void Dock()
        {
            storageSlot.SetParent(socket, false);
            storageSlot.localPosition = Vector3.zero;
            storageSlot.localRotation = Quaternion.identity;
            holding = moving = false;
            lab.ConfirmRecycle();
            placed = lab.Rules.Phase == GamePhase.Recycling;
            if (!placed) RestoreSlot();
        }

        private void RememberSlot()
        {
            originalParent = storageSlot.parent;
            originalPosition = storageSlot.localPosition;
            originalRotation = storageSlot.localRotation;
        }

        private void RestoreSlot()
        {
            storageSlot.SetParent(originalParent, false);
            storageSlot.localPosition = originalPosition;
            storageSlot.localRotation = originalRotation;
            holding = moving = false;
        }

        // 桌面占位提示；正式 HUD 接好後移到 HUD。
        private void OnGUI()
        {
            if (lab == null || socket == null || placed || holding || moving
                || !lab.CanInteract || !lab.Rules.CanRecycle || !KeyboardReady) return;
            var style = new GUIStyle(GUI.skin.box) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(Screen.width * .5f - 160f, Screen.height * .75f, 320f, 56f), "按 F 回收音虫", style);
        }
    }
}
