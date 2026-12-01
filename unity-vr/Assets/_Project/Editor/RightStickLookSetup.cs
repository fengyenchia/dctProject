using System;
using System.IO;
using System.Linq;
using System.Reflection;
using AudioBugs.Tutorial;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Object = UnityEngine.Object;

namespace AudioBugs.Editor
{
    public static class RightStickLookSetup
    {
        public const string CapturePath = "Assets/_Project/Scenes/CaptureLab.unity";
        public const string InputPath = "Assets/_Project/Data/RightStickLook.inputactions";

        [MenuItem("Tools/AudioBugs/Configure CaptureLab Right Stick Look")]
        public static void ConfigureCaptureLabAndValidate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Stop Play before configuring CaptureLab.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(CapturePath);
            var lab = Object.FindFirstObjectByType<DesktopLab>();
            var origin = Object.FindFirstObjectByType<XROrigin>();
            Require(lab != null && origin != null, "CaptureLab needs DesktopLab and one XR Origin.");
            Require(origin.Camera != null && origin.CameraFloorOffsetObject != null, "Tracked head and Camera Offset must exist.");
            var turn = origin.transform.Find("Locomotion/Turn");
            var teleport = origin.transform.Find("Locomotion/Teleportation");
            if (turn != null) turn.gameObject.SetActive(false);
            if (teleport != null) teleport.gameObject.SetActive(false);
            Require(lab.xrMoveProvider != null, "DesktopLab XR Move Provider must be assigned.");
            var move = new SerializedObject(lab.xrMoveProvider);
            var rightMove = move.FindProperty("m_RightHandMoveInput.m_InputSourceMode");
            Require(rightMove != null, "XRI Move Provider input field was not found.");
            rightMove.intValue = 0; // XRInputValueReader.InputSourceMode.Unused
            move.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(lab.xrMoveProvider);
            ConfigureRightController(origin);
            var look = origin.GetComponent<RightStickLook>() ?? origin.gameObject.AddComponent<RightStickLook>();
            look.lab = lab;
            look.xrOrigin = origin;
            look.lookAction = FindActionReference("Look");
            look.yawSpeed = 30f;
            look.deadzone = .2f;
            EditorUtility.SetDirty(look);
            EditorSceneManager.MarkSceneDirty(lab.gameObject.scene);
            Require(EditorSceneManager.SaveScene(lab.gameObject.scene), "CaptureLab could not be saved.");
            AssetDatabase.SaveAssets();
            ValidateInputBindings();
            ValidateRuntimeMathAndGates();
            ValidateCaptureWiring();
            Debug.Log("RIGHT_STICK_LOOK_VALIDATED: CaptureLab wiring, horizontal turn, head pivot, pause, tracking, UI and neutral rearm.");
        }

        public static InputActionReference FindActionReference(string actionName)
        {
            var reference = AssetDatabase.LoadAllAssetsAtPath(InputPath).OfType<InputActionReference>()
                .FirstOrDefault(item => item.action != null && item.action.name == actionName);
            Require(reference != null, "Missing input action reference: " + actionName);
            return reference;
        }

        public static void ValidateCaptureWiring()
        {
            var look = Object.FindFirstObjectByType<RightStickLook>();
            Require(look != null && look.lab != null && look.xrOrigin != null && look.lookAction != null,
                "Right-stick scene references must all be assigned.");
            Require(look.lookAction.action.bindings.Any(binding => binding.path == "<XRController>{RightHand}/{Primary2DAxis}"),
                "Look must use the right controller's complete Vector2 stick input.");
            Require(look.xrOrigin.transform.Find("Locomotion/Turn")?.gameObject.activeSelf == false, "Built-in Turn must remain disabled.");
            var move = new SerializedObject(look.lab.xrMoveProvider);
            Require(move.FindProperty("m_RightHandMoveInput.m_InputSourceMode").intValue == 0,
                "Right stick cannot simultaneously move and turn.");
            var rightManager = RightControllerManager(look.xrOrigin);
            var rightSettings = new SerializedObject(rightManager);
            foreach (var name in LegacyRightActions) Require(rightSettings.FindProperty(name).objectReferenceValue == null,
                "Legacy right-stick action must not compete with look input: " + name);
        }

        private static readonly string[] LegacyRightActions = {
            "m_TeleportMode", "m_TeleportModeCancel", "m_Turn", "m_SnapTurn", "m_Move", "m_UIScroll", "m_TeleportInteractor"
        };

        private static MonoBehaviour RightControllerManager(XROrigin origin)
        {
            var manager = origin.GetComponentsInChildren<MonoBehaviour>(true).SingleOrDefault(item =>
                item != null && item.GetType().Name == "ControllerInputActionManager" && item.gameObject.name == "Right Controller");
            Require(manager != null, "Right Controller Input Action Manager was not found.");
            return manager;
        }

        private static void ConfigureRightController(XROrigin origin)
        {
            var manager = RightControllerManager(origin);
            var settings = new SerializedObject(manager);
            if (settings.FindProperty("m_TeleportInteractor").objectReferenceValue is Component ray) {
                ray.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(ray.gameObject);
            }
            foreach (var name in LegacyRightActions) settings.FindProperty(name).objectReferenceValue = null;
            settings.FindProperty("m_UIScrollingEnabled").boolValue = false;
            settings.FindProperty("m_NearFarEnableTeleportDuringNearInteraction").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(manager);
        }

        public static void ValidateInputBindings()
        {
            const string layout = "AudioBugsValidationTouch";
            const string editModeInput = "RUN_PLAYER_UPDATES_IN_EDIT_MODE";
            InputDevice device = null;
            var asset = Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath));
            var originalSettings = InputSystem.settings;
            bool playerUpdatesWereEnabled = (bool)typeof(InputSettings)
                .GetMethod("IsFeatureEnabled", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(originalSettings, new object[] { editModeInput });
            try {
                // This feature flag is nonserialized; restore its prior effective value in finally.
                originalSettings.SetInternalFeatureFlag(editModeInput, true);
                // Test the standard XR usages without requiring a live OpenXR session/native device layout.
                // These usages match the installed OculusTouchControllerProfile controls.
                InputSystem.RegisterLayout("{\"name\":\"" + layout + "\",\"extend\":\"XRController\",\"controls\":[" +
                    "{\"name\":\"thumbstick\",\"layout\":\"Stick\",\"usages\":[\"Primary2DAxis\"]}]}");
                device = InputSystem.AddDevice(layout);
                InputSystem.SetDeviceUsage(device, UnityEngine.InputSystem.CommonUsages.RightHand);
                asset.devices = new[] { device };
                asset.Enable();
                using (UnityEngine.InputSystem.LowLevel.StateEvent.From(device, out var inputEvent)) {
                    ((Vector2Control)device["thumbstick"]).WriteValueIntoEvent(new Vector2(.8f, .6f), inputEvent);
                    InputSystem.QueueEvent(inputEvent);
                }
                // EditMode defaults to Editor updates, which do not drive player actions.
                InputSystem.Update();
                var vector = asset.FindAction("View/Look", true).ReadValue<Vector2>();
                Require(vector.x > .2f && vector.y > .2f, "XR Primary2DAxis usage must resolve both look axes.");
            } finally {
                asset.Disable(); Object.DestroyImmediate(asset);
                if (device != null) InputSystem.RemoveDevice(device);
                InputSystem.RemoveLayout(layout);
                originalSettings.SetInternalFeatureFlag(editModeInput, playerUpdatesWereEnabled);
            }
        }

        public static void ValidateRuntimeMathAndGates()
        {
            var testRoot = new GameObject("RightStickLookValidation");
            var labObject = new GameObject("ValidationLab");
            RightStickLook look = null;
            try {
                var offset = new GameObject("Camera Offset").transform;
                offset.SetParent(testRoot.transform, false);
                var head = new GameObject("Tracked Head");
                head.transform.SetParent(offset, false);
                head.transform.localPosition = new Vector3(.2f, 1.65f, .15f);
                head.transform.localRotation = Quaternion.Euler(5f, 12f, 0f);
                var hand = new GameObject("Tracked Hand").transform;
                hand.SetParent(offset, false);
                hand.localPosition = new Vector3(.4f, 1.2f, .5f);
                var camera = head.AddComponent<Camera>();
                var origin = testRoot.AddComponent<XROrigin>();
                origin.Origin = testRoot;
                origin.Camera = camera;
                origin.CameraFloorOffsetObject = offset.gameObject;
                var lab = labObject.AddComponent<DesktopLab>();
                var moveGateProbe = labObject.AddComponent<Light>();
                lab.xrMoveProvider = moveGateProbe;
                lab.useExternalPose = true;
                lab.trackedHead = head.transform;
                lab.trackedAim = hand;
                lab.trackedTip = hand;
                var rules = lab.Rules;
                Require(rules.Begin() && rules.CompleteTutorial(developmentSkip: true) && rules.Phase == GamePhase.Active,
                    "Right-stick validation must start in free exploration.");
                look = testRoot.AddComponent<RightStickLook>();
                look.lab = lab; look.xrOrigin = origin;
                look.lookAction = FindActionReference("Look");
                Invoke(look, "OnEnable");
                var headPosition = head.transform.position;
                var rawRotation = head.transform.localRotation;
                InvokeInput(look, Vector2.zero);
                InvokeInput(look, Vector2.up);
                InvokeInput(look, Vector2.down);
                Require(Quaternion.Angle(testRoot.transform.rotation, Quaternion.identity) < .001f &&
                    Quaternion.Angle(head.transform.localRotation, rawRotation) < .001f, "Vertical stick input must not rotate the view.");
                InvokeInput(look, Vector2.right);
                Require(Mathf.Abs(Mathf.DeltaAngle(testRoot.transform.eulerAngles.y, 3f)) < .001f, "Right input must yaw right at the configured rate.");
                Require(Vector3.Distance(head.transform.position, headPosition) < .001f &&
                    Vector3.Distance(testRoot.transform.up, Vector3.up) < .001f, "Turning must preserve head position and the upright root.");
                var rotation = testRoot.transform.rotation;
                lab.SetPaused(true); InvokeInput(look, Vector2.one);
                Require(!moveGateProbe.enabled, "SetPaused must disable the XRI move provider immediately.");
                Require(Quaternion.Angle(rotation, testRoot.transform.rotation) < .001f, "Pause must stop artificial turning.");
                lab.SetPaused(false); InvokeInput(look, Vector2.one);
                Require(Quaternion.Angle(rotation, testRoot.transform.rotation) < .001f, "Held stick cannot resume turning.");
                InvokeInput(look, Vector2.zero); InvokeInput(look, Vector2.left);
                Require(Mathf.Abs(Mathf.DeltaAngle(testRoot.transform.eulerAngles.y, 0f)) < .001f, "Neutral must rearm turning to the left.");
                CheckGate(look, lab, () => lab.poseValid = false, () => lab.poseValid = true, "tracking loss");
                CheckGate(look, lab, () => lab.uiBusy = true, () => lab.uiBusy = false, "UI interaction");
                CheckGate(look, lab, () => lab.calibrationValid = false, () => lab.calibrationValid = true, "invalid calibration");
                CheckGate(look, lab, () => lab.useExternalPose = false, () => lab.useExternalPose = true, "desktop pose mode");
                InvokeInput(look, Vector2.zero);
                lab.onCalibrationRequested.Invoke();
                Require(!look.InputArmed, "Calibration must require neutral.");
                InvokeInput(look, Vector2.zero);
                lab.AbortSession();
                Require(!look.InputArmed, "Session reset must require neutral.");
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/RightStickLookValidation.txt", "PASS: horizontal turn, vertical input ignored, head pivot, upright root, pause, tracking, UI, neutral rearm, calibration and session reset.\n");
            } finally {
                if (look != null) Invoke(look, "OnDisable");
                Object.DestroyImmediate(testRoot);
                Object.DestroyImmediate(labObject);
            }
        }

        private static void CheckGate(RightStickLook look, DesktopLab lab, Action stop, Action resume, string label)
        {
            var rotation = look.xrOrigin.transform.rotation;
            stop(); InvokeInput(look, Vector2.one); resume(); InvokeInput(look, Vector2.one);
            Require(Quaternion.Angle(rotation, look.xrOrigin.transform.rotation) < .001f,
                label + " must stop movement and require a fresh neutral input.");
        }

        private static void InvokeInput(RightStickLook look, Vector2 input)
        {
            typeof(RightStickLook).GetMethod("ProcessInput", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(look, new object[] { input, .1f });
        }

        private static void Invoke(RightStickLook look, string name)
        {
            typeof(RightStickLook).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(look, null);
        }

        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
