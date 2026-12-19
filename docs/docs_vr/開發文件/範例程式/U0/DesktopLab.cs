using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEngine.InputSystem;
using UnityEngine.Events;

namespace AudioBugs.Tutorial
{

    // 桌面教學入口；OnGUI、V 鍵及樣本音色不作為正式觀眾介面。
    [DefaultExecutionOrder(-300)]
    public sealed class DesktopLab : MonoBehaviour
    {
        private const int LabRoomPoint = 2;
        public Shader revealShader;
        public AudioClip[] sourceClips = new AudioClip[GameRules.VariantSlotCount];
        public BugView groupPrefab;
        public BugView[] variantPrefabs = new BugView[0];
        public Transform[] spawnPoints = new Transform[0];
        public string[] spawnVariantCodes = new string[0];
        public BoxCollider[] spawnRooms = new BoxCollider[0];
        public bool createLabGeometry = true;
        public Transform stationAnchor;
        public Collider stationZone;
        public Transform exitAnchor;
        public Transform trackingOrigin;
        public Transform xrLocomotionRoot;
        public Behaviour xrMoveProvider;
        public GameObject rainEffects;
        public UnityEvent onRainStarted = new UnityEvent();
        public bool showDeveloperPanel = true;
        public bool automaticDemos = true;
        public bool useExternalPose;
        public Transform trackedHead;
        public Transform trackedAim;
        public Transform trackedTip;
        public InputActionProperty captureTrigger;
        public Transform tutorialPoint;
        public Transform[] outdoorAngelPath = new Transform[0];
        public Transform[] rayPath = new Transform[0];
        [Min(.1f)] public float outdoorAngelSpeed = .65f;
        [Min(.1f)] public float raySpeed = .7f;
        [Min(.1f)] public float autoReturnSpeed = .6f;
        public GameObject catcherVisual;
        public bool uiBusy;
        public bool poseValid = true;
        public bool calibrationValid = true;
        public bool audioReady;
        public VariantCatalog catalog;
        public UnityEvent onCalibrationRequested = new UnityEvent();
        public UnityEvent onResetRequested = new UnityEvent();
        public UnityEvent onSessionReset = new UnityEvent();
        public bool ticketHandoffReady;
        public UnityEvent onCaptured = new UnityEvent();
        [Min(.02f)] public float maskDiameter = .25f;
        [Min(0f)] public float capturePreviewSeconds = .35f;

        private GameRules rules = new GameRules();
        private Camera labCamera;
        private Vector3 physicalCentre;
        private Vector3[] points = new Vector3[GameRules.DefaultSpawnPointCount];
        private int[] fixedPointVariants;
        private readonly Dictionary<string, GameObject> views = new Dictionary<string, GameObject>();
        private readonly Dictionary<Collider, BugState> targets = new Dictionary<Collider, BugState>();
        private readonly List<AudioClip> generatedClips = new List<AudioClip>();
        private GameObject mask;
        private GameObject exitMarker;
        private Material exitMarkerMaterial;
        private BoxCollider labRoom;
        private GameObject capturePreview;
        private float capturePreviewRemaining;
        private string lastProgressTargetId;
        private float yaw, pitch;
        private bool desktopCursorCaptured;
        private Vector3[] returnCorners;
        private int nextCorner;
        private Vector3 returnPosition;
        private float returnRetryDelay;
        private bool ownsCaptureAction;
        private static readonly Vector3[] LabAngelPath = { new(-1f, 1.3f, 2.5f), new(-1f, 1.3f, 10f) };
        private static readonly Vector3[] LabRayPath = {
            new(0f, 3f, 10f), new(1.6f, 3.2f, 11f), new(0f, 3.1f, 12.5f), new(-1.4f, 3f, 11f)
        };
        [Header("Entrance and tutorial adjustment")]
        public float entranceYawOffset;
        public Vector3 tutorialLocalOffset = new Vector3(0f, 0f, 2f);
        private Vector3 tutorialSpawnPosition;
        private Vector3 TutorialPosition => tutorialPoint == null ? tutorialSpawnPosition : tutorialPoint.position;
        [Header("Default recycle station (world position)")]
        public Vector3 defaultStationPosition = new Vector3(0f, 2.16f, 14f);
        public GameRules Rules => rules;
        public string CurrentTargetId { get; private set; }
        public BugState CurrentTarget => rules.Groups.FirstOrDefault(g => g.Id == CurrentTargetId);
        public bool TryGetCurrentAimPose(out Vector3 position, out Quaternion rotation)
        {
            if (CurrentTargetId != null && mask != null && mask.activeSelf) {
                // The mask is placed at the actual ray hit point, which is the
                // same point shown by the aiming dot.
                position = mask.transform.position;
                rotation = mask.transform.rotation;
                return true;
            }
            position = default;
            rotation = default;
            return false;
        }
        public bool TryGetCurrentTargetPosition(out Vector3 position)
        {
            if (CurrentTargetId != null && views.TryGetValue(CurrentTargetId, out var view) && view != null) {
                var bugView = view.GetComponent<BugView>();
                var renderers = bugView != null && bugView.visual != null
                    ? bugView.visual.GetComponentsInChildren<Renderer>() : view.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0) {
                    var bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                    position = bounds.center;
                } else position = view.transform.position;
                return true;
            }
            position = default;
            return false;
        }
        public bool CaptureInProgress => CanInteract && CurrentTarget?.ScanComplete == true && CaptureHeld
            && (rules.Phase == GamePhase.Tutorial || rules.Phase == GamePhase.Active);
        public BugState ProgressTarget => rules.Phase == GamePhase.Tutorial || rules.Phase == GamePhase.Active
            ? CurrentTarget ?? rules.Groups.FirstOrDefault(g => g.Id == lastProgressTargetId && !g.Suspended && g.ScanComplete)
            : null;
        public Vector3 PlayerHeadPosition => Head.position;
        public bool CanInteract => !rules.Paused && poseValid && calibrationValid && Inside;
        internal Behaviour EndingPresenter { get; set; }
        private Vector3 StationPosition => stationAnchor == null ? defaultStationPosition : stationAnchor.position;
        private Vector3 ExitPosition => exitAnchor == null
            ? Vector3.zero : exitAnchor.position;

        private void Start()
        {
            StartCoroutine(PlacePlayerAtEntrance());
            if (revealShader == null) { Debug.LogError("Assign PrototypeReveal shader first."); enabled = false; return; }
            if (useExternalPose && (trackedHead == null || trackedAim == null)) {
                Debug.LogError("Assign Tracked Head and Tracked Aim for external pose mode."); enabled = false; return;
            }
            labCamera = Camera.main;
            if (!useExternalPose && labCamera == null) {
                var go = new GameObject("LabCamera");
                labCamera = go.AddComponent<Camera>();
                go.tag = "MainCamera";
            }
            if (!useExternalPose) {
                labCamera.transform.SetPositionAndRotation(ExitPosition + Vector3.up * 1.6f, Quaternion.identity);
                if (FindFirstObjectByType<AudioListener>() == null) labCamera.gameObject.AddComponent<AudioListener>();
            }
            if (spawnPoints.Length != 0 && (spawnPoints.Length < GameRules.ConcurrentGroupLimit || spawnPoints.Any(p => p == null)
                || spawnPoints.Select(p => p.position).Distinct().Count() != spawnPoints.Length)) {
                Debug.LogError("Spawn Points must be empty or contain assigned transforms at distinct positions."); enabled = false; return;
            }
            if (spawnRooms.Length != 0 && spawnRooms.Length != spawnPoints.Length) {
                Debug.LogError("Spawn Rooms must be empty or match the number of custom Spawn Points."); enabled = false; return;
            }
            if (spawnVariantCodes.Length != 0) {
                fixedPointVariants = spawnVariantCodes.Select(GameRules.VariantIndex).ToArray();
                if (fixedPointVariants.Length != spawnPoints.Length
                    || fixedPointVariants.Any(index => !GameRules.IsCurrentVariant(index))
                    || fixedPointVariants.Distinct().Count() != GameRules.CurrentVariantCount) {
                    Debug.LogError("Spawn Variant Codes must match Spawn Points and include A1–A4, B1–B4 and C1.");
                    enabled = false; return;
                }
            }
            if (createLabGeometry) MakeSolid("LabFloor", new Vector3(0, -.1f, 7f), new Vector3(10, .2f, 19));
            for (int i = 0; i < points.Length; i++) {
                float side = i % 2 == 0 ? -1f : 1f;
                float depth = i == 7 ? 1f : 2.5f + i * 1.7f;
                points[i] = new Vector3(side * 3.2f, 1.3f, depth);
                if (createLabGeometry) {
                    MakeSolid("LabWall_" + i, new Vector3(side * 4.6f, 1.5f, depth), new Vector3(.2f, 3, 2.8f));
                }
            }
            if (spawnPoints.Length != 0) points = spawnPoints.Select(p => p.position).ToArray();
            else {
                fixedPointVariants = new[] { GameRules.WalkingVariant, 9, 0, 1, 3, 2, 4, 5, GameRules.RainVariant };
                points[0] = LabAngelPath[0];
                points[8] = LabRayPath[0];
            }
            if (createLabGeometry && spawnPoints.Length == 0) labRoom = CreateLabRoom();
            if (stationAnchor == null) MakeSolid("LabStation", StationPosition, new Vector3(1.2f, .8f, .6f));
            if (createLabGeometry && FindFirstObjectByType<NavMeshSurface>() == null) {
                var surface = gameObject.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.Volume;
                surface.center = transform.InverseTransformPoint(new Vector3(0, .5f, 7f));
                surface.size = new Vector3(11f, 7f, 21f);
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                Physics.SyncTransforms();
                surface.BuildNavMesh();
            }
            if (createLabGeometry) {
                exitMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                exitMarker.name = "LabExit";
                exitMarker.transform.SetPositionAndRotation(ExitPosition + Vector3.up * .05f, Quaternion.identity);
                exitMarker.transform.localScale = new Vector3(1.5f, .025f, 1.5f);
                exitMarker.GetComponent<Collider>().enabled = false;
                exitMarkerMaterial = new Material(revealShader);
                exitMarkerMaterial.SetColor("_BaseColor", new Color(.15f, .9f, 1f, 1f));
                exitMarker.GetComponent<Renderer>().sharedMaterial = exitMarkerMaterial;
                exitMarker.SetActive(false);
            }
            mask = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mask.name = "LabMask";
            mask.GetComponent<Collider>().enabled = false;
            var material = new Material(revealShader);
            material.SetColor("_BaseColor", new Color(.4f, .85f, 1f, .25f));
            material.SetFloat("_Visibility", 1f);
            material.SetFloat("_RoundMask", 1f);
            mask.GetComponent<Renderer>().material = material;
            mask.transform.localScale = Vector3.one * maskDiameter;
            mask.SetActive(false);
            if (rainEffects != null) rainEffects.SetActive(false);
        }

        private void OnEnable()
        {
            var action = captureTrigger.action;
            if (action != null && !action.enabled) {
                action.Enable();
                ownsCaptureAction = true;
            }
        }

        private Transform Head => useExternalPose ? trackedHead : labCamera == null ? null : labCamera.transform;
        // 桌面射線與畫面中心一致；虛擬到站前端使用另一個位置，不能混作瞄準原點。
        private Vector3 AimPosition => useExternalPose ? trackedAim.position : Head.position;
        private Vector3 AimForward {
            get {
                var forward = useExternalPose ? trackedAim.forward : Head.forward;
                return forward;
            }
        }
        private bool Inside {
            get {
                if (Head == null) return false;
                if (!useExternalPose || trackingOrigin == null) return true;
                var local = trackingOrigin.InverseTransformPoint(Head.position) - physicalCentre;
                return new Vector2(local.x, local.z).magnitude <= 1.5f;
            }
        }

        public void SetPhysicalTrackingCentre(Transform origin, Vector3 centre)
        {
            trackingOrigin = origin;
            physicalCentre = centre;
        }

        public bool CanMove => CanInteract && calibrationValid && !uiBusy && (rules.Phase == GamePhase.Tutorial ||
            rules.Phase == GamePhase.Active ||
            rules.Phase == GamePhase.Return || rules.Phase == GamePhase.Recycling || rules.Phase == GamePhase.ExitRoute);

        private bool CaptureHeld => useExternalPose
            ? captureTrigger.action?.IsPressed() == true
            : desktopCursorCaptured && Mouse.current != null && Mouse.current.leftButton.isPressed;

        private void Update()
        {
            try {
                if (useExternalPose && (trackedHead == null || trackedAim == null)) return;
                if (!useExternalPose) UpdateDesktopLook();
                UpdateDeveloperControls(Keyboard.current);
                if (!CanInteract) { CurrentTargetId = null; mask.SetActive(false); SyncViews(); return; }
                if (capturePreview != null) {
                    capturePreviewRemaining -= Time.deltaTime;
                    if (capturePreviewRemaining <= 0f) ClearCapturePreview();
                }
                if (!useExternalPose && CanMove && Keyboard.current != null) MoveDesktop(Keyboard.current);
                foreach (var group in rules.Groups) {
                    if (!group.Suspended && rules.Phase == GamePhase.Active) group.MotionSeconds += Time.deltaTime;
                }
                SyncViews();
                if (rules.Phase == GamePhase.Active || rules.Phase == GamePhase.Tutorial) {
                    bool tutorial = rules.Phase == GamePhase.Tutorial;
                    CurrentTargetId = FindTargetAndMoveMask();
                    if (CurrentTargetId != null) lastProgressTargetId = CurrentTargetId;
                    bool wasRaining = rules.IsRaining;
                    bool captureHeld = CaptureHeld;
                    string captured = tutorial
                        ? rules.TickTutorial(Time.deltaTime, CurrentTargetId, captureHeld)
                        : rules.Tick(Time.deltaTime, CurrentTargetId, captureHeld);
                    if (wasRaining != rules.IsRaining) {
                        if (rainEffects != null) rainEffects.SetActive(rules.IsRaining);
                        if (rules.IsRaining) onRainStarted.Invoke();
                    }
                    if (!rules.Groups.Any(group => group.Id == CurrentTargetId && !group.Suspended)) CurrentTargetId = null;
                    if (captured != null) {
                        ShowCapturePreview(captured);
                        CurrentTargetId = null;
                        lastProgressTargetId = null;
                        if (tutorial) {
                            if (automaticDemos) CompleteTutorial();
                        } else {
                            Debug.Log("CAPTURE_RESULT " + captured + " SAN=" + rules.San);
                            onCaptured.Invoke();
                        }
                    }
                    SyncViews();
                } else { CurrentTargetId = null; lastProgressTargetId = null; mask.SetActive(false); }
                if (rules.CanRecycle) {
                    float headDistance = Vector2.Distance(new Vector2(Head.position.x, Head.position.z), new Vector2(StationPosition.x, StationPosition.z));
                    var tip = useExternalPose && trackedTip != null ? trackedTip.position : useExternalPose
                        ? AimPosition + AimForward * .55f : Head.position + Vector3.down * .55f + Head.forward * .55f;
                    bool tipInside = stationZone == null ? Vector3.Distance(tip, StationPosition) <= .4f
                        : Vector3.Distance(stationZone.ClosestPoint(tip), tip) <= .001f;
                    rules.AuthorizeStation(poseValid, Inside, headDistance <= 1.1f, tipInside);
                }
                if (rules.Phase == GamePhase.ExitRoute) rules.TickExitRoute(Time.deltaTime, AtExit());
                else if (rules.Phase == GamePhase.AutoReturn) AdvanceAutoReturn();
                if (rules.Phase == GamePhase.EndingVideo) {
                    ReleaseDesktopCursor();
                    if (!useExternalPose && EndingPresenter == null) CompleteEndingVideo();
                }
                if (exitMarker != null) exitMarker.SetActive(rules.Phase == GamePhase.ExitRoute || rules.Phase == GamePhase.AutoReturn);
            } finally { UpdateXrMovementGate(); }
        }

        private void UpdateXrMovementGate()
        {
            if (xrMoveProvider != null) xrMoveProvider.enabled = isActiveAndEnabled && useExternalPose && CanMove;
        }

        private bool AtExit()
        {
            var offset = Head.position - ExitPosition;
            float floorY = useExternalPose && xrLocomotionRoot != null ? xrLocomotionRoot.position.y : Head.position.y - 1.6f;
            return new Vector2(offset.x, offset.z).magnitude <= .75f
                && Mathf.Abs(floorY - ExitPosition.y) <= .6f;
        }

        private void AdvanceAutoReturn()
        {
            if (!calibrationValid || uiBusy || (useExternalPose && xrLocomotionRoot == null)) return;
            if (AtExit()) { rules.ArriveAtExit(true); return; }
            var floor = Head.position;
            floor.y = useExternalPose ? xrLocomotionRoot.position.y : floor.y - 1.6f;
            if (returnCorners != null && (floor - returnPosition).sqrMagnitude > .25f) returnCorners = null;
            if (returnCorners == null || nextCorner >= returnCorners.Length) {
                returnRetryDelay -= Time.deltaTime;
                if (returnRetryDelay > 0f) return;
                returnRetryDelay = 1f;
                var path = new NavMeshPath();
                if (!NavMesh.SamplePosition(floor, out var start, 1f, NavMesh.AllAreas)
                    || !NavMesh.SamplePosition(ExitPosition, out var end, 1f, NavMesh.AllAreas)
                    || !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete) return;
                returnPosition = floor;
                returnCorners = path.corners;
                nextCorner = 0;
            }
            if (nextCorner == returnCorners.Length) return;
            var nextPosition = Vector3.MoveTowards(returnPosition, returnCorners[nextCorner], autoReturnSpeed * Time.deltaTime);
            var movement = nextPosition - returnPosition;
            if (useExternalPose) xrLocomotionRoot.position += movement;
            else Head.position += movement;
            returnPosition = nextPosition;
            if ((returnPosition - returnCorners[nextCorner]).sqrMagnitude < .0001f) nextCorner++;
            if (AtExit()) rules.ArriveAtExit(true);
        }

        private void OnDisable()
        {
            if (xrMoveProvider != null) xrMoveProvider.enabled = false;
            if (ownsCaptureAction) captureTrigger.action?.Disable();
            ownsCaptureAction = false;
            ReleaseDesktopCursor();
        }

        private void UpdateDeveloperControls(Keyboard keyboard)
        {
            if (!showDeveloperPanel || keyboard == null) return;
            if (keyboard.pKey.wasPressedThisFrame) {
                SetPaused(!rules.Paused);
                if (rules.Paused) ReleaseDesktopCursor();
                else LockDesktopCursor();
                return;
            }
            if (!CanInteract) return;
            if (keyboard.tabKey.wasPressedThisFrame && !desktopCursorCaptured) LockDesktopCursor();
            if (!keyboard.enterKey.wasPressedThisFrame && !keyboard.numpadEnterKey.wasPressedThisFrame) return;

            switch (rules.Phase) {
                case GamePhase.Ready: BeginSession(); break;
                case GamePhase.Intro:
                    rules.CompleteIntro();
                    break;
                case GamePhase.Tutorial:
                    CompleteTutorial(true);
                    break;
                case GamePhase.EndingVideo: CompleteEndingVideo(); break;
                case GamePhase.ThankYou:
                    if (rules.LetterOpened) FinishThankYou();
                    else OpenThankYou();
                    break;
                case GamePhase.Ending: SaveLabResult(); break;
            }
        }

        private void UpdateDesktopLook()
        {
            if (!desktopCursorCaptured) return;
            if (!CanMove || Cursor.lockState != CursorLockMode.Locked ||
                (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)) {
                ReleaseDesktopCursor();
                return;
            }
            if (Mouse.current == null) return;
            var delta = Mouse.current.delta.ReadValue();
            yaw += delta.x * .15f;
            pitch = Mathf.Clamp(pitch - delta.y * .15f, -75f, 75f);
            Head.rotation = Quaternion.Euler(pitch, yaw, 0);
        }

        private void LockDesktopCursor()
        {
            if (useExternalPose || !CanMove || Mouse.current == null) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            desktopCursorCaptured = true;
        }

        private void ReleaseDesktopCursor()
        {
            if (!desktopCursorCaptured) return;
            desktopCursorCaptured = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseDesktopCursor();
        }

        private void MoveDesktop(Keyboard keyboard)
        {
            var input = new Vector3((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0), 0,
                (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            if (input.sqrMagnitude == 0) return;
            var step = Quaternion.Euler(0, yaw, 0) * input.normalized * (2f * Time.deltaTime);
            if (Physics.CapsuleCast(Head.position - Vector3.up * 1.25f, Head.position - Vector3.up * .2f, .2f,
                step.normalized, step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            var next = Head.position + step;
            if (createLabGeometry) { next.x = Mathf.Clamp(next.x, -4.2f, 4.2f); next.z = Mathf.Clamp(next.z, -.6f, 15f); }
            Head.position = next;
        }

        private string FindTargetAndMoveMask()
        {
            if (uiBusy || (!useExternalPose && !desktopCursorCaptured)) {
                mask.SetActive(false);
                return null;
            }
            var ray = new Ray(AimPosition, AimForward);
            const float normalRange = 3f, rayRange = 5f;
            bool hitSurface = Physics.Raycast(ray, out var surface, rayRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = hitSurface ? surface.distance : rayRange;
            string selected = null;
            Vector3 targetPoint = default;
            foreach (var hit in Physics.RaycastAll(ray, rayRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)) {
                if (hit.distance > nearest || !targets.TryGetValue(hit.collider, out var group) || group.Suspended) continue;
                if (hit.distance > (group.Variant == GameRules.RainVariant ? rayRange : normalRange)) continue;
                var room = RoomAt(group.Point);
                if (room != null && !RoomContains(room, Head.position)) continue;
                selected = group.Id;
                nearest = hit.distance;
                targetPoint = hit.point;
            }
            hitSurface &= surface.distance <= normalRange;
            mask.SetActive(selected != null || hitSurface);
            if (selected != null) {
                var facing = -ray.direction;
                mask.transform.SetPositionAndRotation(targetPoint + facing * .01f, Quaternion.LookRotation(facing));
            } else if (hitSurface) {
                mask.transform.SetPositionAndRotation(surface.point + surface.normal * .01f,
                    Quaternion.LookRotation(surface.normal));
            }
            return selected;
        }

        private BoxCollider RoomAt(int point)
        {
            if (point < 0) return null;
            if (spawnRooms.Length != 0) return spawnRooms[point];
            return point == LabRoomPoint ? labRoom : null;
        }

        private static bool RoomContains(BoxCollider room, Vector3 position)
        {
            var local = room.transform.InverseTransformPoint(position);
            return new Bounds(room.center, room.size).Contains(local);
        }

        private void SyncViews()
        {
            var activeIds = new HashSet<string>(rules.Groups.Select(g => g.Id));
            foreach (var id in views.Keys.Where(id => !activeIds.Contains(id)).ToArray()) {
                var go = views[id];
                targets.Remove(go.GetComponent<Collider>());
                go.SetActive(false);
                Destroy(go);
                views.Remove(id);
            }
            foreach (var group in rules.Groups) {
                if (!views.TryGetValue(group.Id, out var go)) {
                    var selectedPrefab = group.Variant < variantPrefabs.Length && variantPrefabs[group.Variant] != null
                        ? variantPrefabs[group.Variant] : group.Variant == GameRules.RainVariant ? null : groupPrefab;
                    if (selectedPrefab != null) go = Instantiate(selectedPrefab).gameObject;
                    else {
                        go = new GameObject("BugGroup");
                        var visual = new GameObject("Visual").transform;
                        visual.SetParent(go.transform, false);
                        AddLabBug(visual, Vector3.zero);
                        if (group.Variant != GameRules.RainVariant) {
                            AddLabBug(visual, new Vector3(-.24f, .10f, .02f));
                            AddLabBug(visual, new Vector3(.24f, -.06f, .12f));
                            AddLabBug(visual, new Vector3(-.07f, -.21f, -.18f));
                            AddLabBug(visual, new Vector3(.10f, .22f, -.17f));
                        }
                        go.AddComponent<BugView>().visual = visual;
                    }
                    go.name = "Bug_" + group.Variant;
                    go.transform.position = TargetPosition(group);
                    var clip = group.Variant < sourceClips.Length ? sourceClips[group.Variant] : null;
                    go.GetComponent<BugView>().Initialize(revealShader, clip == null ? MakeTestTone(group.Variant) : clip,
                        new Color(.55f, .55f, .55f));
                    views[group.Id] = go;
                    targets[go.GetComponent<Collider>()] = group;
                }
                if (CanInteract && !group.Suspended) go.transform.position = TargetPosition(group);
                var room = RoomAt(group.Point);
                bool outsideRoom = room != null && !RoomContains(room, Head.position);
                bool wallBetween = outsideRoom && Physics.Linecast(Head.position, go.transform.position,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var view = go.GetComponent<BugView>();
                view.Present(group, !CanInteract, outsideRoom, wallBetween);
                if (CaptureInProgress && group.Id == CurrentTargetId)
                    view.UpdateCaptureSuction(group.CaptureProgress, AimPosition + AimForward * .3f);
            }
            Physics.SyncTransforms();
        }

        private Vector3 TargetPosition(BugState group)
        {
            if (group.Point < 0) return TutorialPosition;
            if (group.Variant == GameRules.WalkingVariant)
                return PositionAlongPath(outdoorAngelPath, LabAngelPath, points[group.Point], group.MotionSeconds * outdoorAngelSpeed, false);
            if (group.Variant == GameRules.RainVariant)
                return PositionAlongPath(rayPath, LabRayPath, points[group.Point], group.MotionSeconds * raySpeed, true);
            return points[group.Point];
        }

        private Vector3 PositionAlongPath(Transform[] path, Vector3[] defaults, Vector3 anchor, float distance, bool loop)
        {
            bool configured = path.Length >= 2 && path.All(point => point != null);
            if (!configured && !createLabGeometry) return anchor;
            int count = configured ? path.Length : defaults.Length;
            Vector3 At(int i) => configured ? path[i].position : defaults[i] + anchor - defaults[0];
            int segments = loop ? count : count - 1;
            float length = 0;
            for (int i = 0; i < segments; i++) length += Vector3.Distance(At(i), At((i + 1) % count));
            if (length <= .001f) return At(0);
            float remaining = loop ? Mathf.Repeat(distance, length) : Mathf.PingPong(distance, length);
            for (int i = 0; i < segments; i++) {
                var from = At(i);
                var to = At((i + 1) % count);
                float segment = Vector3.Distance(from, to);
                if (segment > 0f && remaining <= segment) return Vector3.Lerp(from, to, remaining / segment);
                remaining -= segment;
            }
            return At(loop ? 0 : count - 1);
        }

        private void ShowCapturePreview(string id)
        {
            if (capturePreviewSeconds <= 0f || !views.TryGetValue(id, out var go)) return;
            ClearCapturePreview();
            views.Remove(id);
            targets.Remove(go.GetComponent<Collider>());
            go.GetComponent<BugView>().ShowCaptured();
            capturePreview = go;
            capturePreviewRemaining = capturePreviewSeconds;
        }

        private void ClearCapturePreview()
        {
            if (capturePreview == null) return;
            capturePreview.SetActive(false);
            Destroy(capturePreview);
            capturePreview = null;
        }

        private static void AddLabBug(Transform visual, Vector3 offset)
        {
            var bug = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bug.transform.SetParent(visual, false);
            bug.transform.localPosition = offset;
            bug.transform.localScale = Vector3.one * .27f;
            bug.GetComponent<Collider>().enabled = false;
        }

        private AudioClip MakeTestTone(int variant)
        {
            const int rate = 24000;
            var samples = new float[rate];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Mathf.Sin(2f * Mathf.PI * (220f + variant * 55f) * i / rate) * .15f;
            var clip = AudioClip.Create("TEST_TONE_" + variant, rate, 1, rate, false);
            clip.SetData(samples, 0);
            generatedClips.Add(clip);
            return clip;
        }

        private static GameObject MakeSolid(string name, Vector3 position, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = position;
            go.transform.localScale = scale;
            return go;
        }

        private static BoxCollider CreateLabRoom()
        {
            var house = new GameObject("LabHouse").transform;
            void AddWall(string name, Vector3 position, Vector3 size) =>
                MakeSolid(name, position, size).transform.SetParent(house, true);

            AddWall("Back", new Vector3(-4.1f, 1.5f, 5.9f), new Vector3(.2f, 3f, 2.4f));
            AddWall("SideA", new Vector3(-2.9f, 1.5f, 4.7f), new Vector3(2.4f, 3f, .2f));
            AddWall("SideB", new Vector3(-2.9f, 1.5f, 7.1f), new Vector3(2.4f, 3f, .2f));
            AddWall("DoorSideA", new Vector3(-1.7f, 1.5f, 5f), new Vector3(.2f, 3f, .6f));
            AddWall("DoorSideB", new Vector3(-1.7f, 1.5f, 6.8f), new Vector3(.2f, 3f, .6f));
            var zone = new GameObject("RoomZone").AddComponent<BoxCollider>();
            zone.transform.SetParent(house, false);
            zone.transform.localPosition = new Vector3(-2.95f, 1.5f, 5.9f);
            zone.size = new Vector3(2.5f, 3f, 2.4f);
            zone.isTrigger = true;
            return zone;
        }

        public void BeginSession() {
            if (!CanInteract || !calibrationValid || !rules.Begin()) return;
            if (!useExternalPose) {
                yaw = pitch = 0f;
                Head.SetPositionAndRotation(ExitPosition + Vector3.up * 1.6f, Quaternion.identity);
            }
            if (catcherVisual != null) catcherVisual.SetActive(true);
            if (automaticDemos) SpawnTutorialTarget();
            LockDesktopCursor();
        }
        public void SpawnTutorialTarget()
        {
            var forward = Vector3.ProjectOnPlane(Head.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            var rotation = Quaternion.LookRotation(forward, Vector3.up);
            var offset = rotation * tutorialLocalOffset;
            var distance = offset.magnitude;
            if (distance > .01f && Physics.Raycast(Head.position, offset / distance, out var obstacle,
                distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                offset *= Mathf.Clamp01((obstacle.distance - .35f) / distance);
            tutorialSpawnPosition = Head.position + offset;
            rules.SpawnTutorialTarget(0);
        }

        private System.Collections.IEnumerator PlacePlayerAtEntrance()
        {
            // Wait for the simulator / XR tracking pose before aligning the rig.
            yield return null;
            if (!useExternalPose || xrLocomotionRoot == null || trackedHead == null || exitAnchor == null)
                yield break;
            var direction = Vector3.ProjectOnPlane(StationPosition - ExitPosition, Vector3.up);
            if (direction.sqrMagnitude > .01f)
                xrLocomotionRoot.RotateAround(trackedHead.position, Vector3.up,
                    Vector3.SignedAngle(Vector3.ProjectOnPlane(trackedHead.forward, Vector3.up), direction, Vector3.up) + entranceYawOffset);
            var offset = ExitPosition - trackedHead.position;
            offset.y = ExitPosition.y - xrLocomotionRoot.position.y;
            xrLocomotionRoot.position += offset;
        }

        public bool CompleteTutorial() => CompleteTutorial(false);

        private bool CompleteTutorial(bool developmentSkip)
        {
            int? firstPoint = null;
            if (labRoom != null) firstPoint = LabRoomPoint;
            else if (spawnPoints.Length != 0) {
                // Start the first regular group near the entrance so the player can hear it.
                var tutorialVariant = rules.Groups.FirstOrDefault()?.Variant ?? -1;
                firstPoint = Enumerable.Range(0, points.Length)
                    .Where(i => fixedPointVariants == null || fixedPointVariants[i] != tutorialVariant)
                    .OrderBy(i => Vector3.Distance(points[i], Head.position))
                    .Select(i => (int?)i).FirstOrDefault();
            }
            if (!rules.CompleteTutorial(firstPoint, points.Length, fixedPointVariants, developmentSkip)) return false;
            LockDesktopCursor();
            return true;
        }

        public void ConfirmRecycle()
        {
            if (!rules.ConfirmRecycle(poseValid, Inside)) return;
            if (rainEffects != null) rainEffects.SetActive(false);
            if (catcherVisual != null) catcherVisual.SetActive(false);
            ClearCapturePreview();
        }
        public void CompleteRepair() { rules.CompleteRepair(); }
        public void UpdateRepairProgress(float progress) { if (CanInteract) rules.UpdateRepairProgress(progress); }
        public void CompleteEndingVideo() { if (CanInteract) rules.CompleteEndingVideo(); }
        public void OpenThankYou() { if (CanInteract) rules.OpenThankYou(); }
        public void FinishThankYou() { if (CanInteract) rules.FinishThankYou(); }
        public void SetPaused(bool paused) { if (!paused && (!poseValid || !Inside || !calibrationValid)) return; rules.SetPaused(paused); UpdateXrMovementGate(); if (mask != null) SyncViews(); }
        public bool RestoreEnding(int[] variants) {
            if (rules.Phase != GamePhase.Ready || !rules.RestoreCompleted(variants)) return false;
            SyncViews(); return true;
        }
        public void AbortSession() {
            if (rules.Phase == GamePhase.Ending) return;
            ClearCapturePreview();
            rules = new GameRules(); CurrentTargetId = null; lastProgressTargetId = null; uiBusy = false;
            ResetSceneState();
            if (rainEffects != null) rainEffects.SetActive(false);
            if (exitMarker != null) exitMarker.SetActive(false);
            if (mask != null) mask.SetActive(false); SyncViews();
            onSessionReset.Invoke();
            UpdateXrMovementGate();
        }
        // 僅由 I2 在「本機保存＋結尾＋交票」全部確認後呼叫。
        public bool ResetForNextSession()
        {
            if (rules.Phase != GamePhase.Ending) return false;
            ClearCapturePreview();
            foreach (var go in views.Values) go.GetComponent<AudioSource>()?.Stop();
            rules = new GameRules();
            ResetSceneState();
            if (rainEffects != null) rainEffects.SetActive(false);
            if (exitMarker != null) exitMarker.SetActive(false);
            CurrentTargetId = null; lastProgressTargetId = null; uiBusy = false;
            if (mask != null) mask.SetActive(false);
            SyncViews();
            foreach (var clip in generatedClips) Destroy(clip);
            generatedClips.Clear();
            onSessionReset.Invoke();
            UpdateXrMovementGate();
            return true;
        }

        private void ResetSceneState()
        {
            returnCorners = null;
            nextCorner = 0;
            returnRetryDelay = 0f;
            if (catcherVisual != null) catcherVisual.SetActive(true);
        }
        public void SaveLabResult()
        {
            if (rules.Phase != GamePhase.Ending) return;
            var data = new LabResult { variants = rules.Collected.ToArray(), san = rules.San };
            var path = Path.Combine(Application.persistentDataPath, "lab-result.json");
            File.WriteAllText(path, JsonUtility.ToJson(data, true));
            Debug.Log("Lab JSON only; not RESULT_SAVED: " + path);
        }

        private void OnGUI()
        {
            if (!showDeveloperPanel) return;
            GUILayout.BeginArea(new Rect(12, 12, 560, 350), GUI.skin.box);
            GUILayout.Label("DEVELOPMENT TEST | P: pause / resume");
            if (!useExternalPose)
                GUILayout.Label("WASD: move | Mouse: look | Aim: scan | Hold LMB: capture | Esc / Tab: cursor");
            else if (InputSystem.devices.Any(device => device.layout == "XRSimulatedController"))
                GUILayout.Label("XR SIM | ] select right hand | Aim: scan | Hold T after scanning");
            GUILayout.Label($"Phase: {rules.Phase} | SAN: {rules.San} | Collected: {rules.Collected.Count}");
            if (rules.Phase == GamePhase.Active) GUILayout.Label($"Weather: {(rules.IsRaining ? "rain" : "dry")} | Active: {rules.ExplorationSeconds:F0}s");
            if (rules.Phase == GamePhase.Tutorial) GUILayout.Label("Listen and approach. Aim for 3s to scan, then hold for 3s to capture.");
            var progressTarget = ProgressTarget;
            if (progressTarget != null && progressTarget.ScanComplete)
                GUILayout.Label($"掃描完成 100% | Capture {progressTarget.CaptureProgress:P0}");
            foreach (var group in rules.Groups.Where(g => !g.Suspended))
                GUILayout.Label($"Variant {GameRules.VariantCode(group.Variant)}: Scan {group.ScanProgress:P0} | Capture {group.CaptureProgress:P0} | gain {group.Gain:F2}");
            if (rules.CanRecycle && !rules.StationVisited)
                GUILayout.Label("Reach the far end of the street and bring the tip into the station.");
            if (rules.Phase == GamePhase.ExitRoute)
            {
                GUILayout.Label(exitMarker != null && exitAnchor == null
                    ? "Return to the cyan disk at the starting point."
                    : "Return to the ending marker at the starting point.");
                GUILayout.Label($"Return within: {Mathf.CeilToInt(GameRules.ExitRouteSecondsLimit - rules.ExitRouteSeconds)}s");
            }
            if (rules.Phase == GamePhase.AutoReturn)
                GUILayout.Label(returnCorners == null ? "Auto-return: waiting for a walkable NavMesh path." : "Auto-return: moving to the starting point.");
            if (rules.Phase == GamePhase.ThankYou && !rules.LetterOpened && EndingPresenter == null)
                GUILayout.Label("You reached the ending.");
            if (rules.Phase == GamePhase.ThankYou && rules.LetterOpened)
                GUILayout.Label($"Thank-you letter version: {rules.LetterTier} | Collected: {rules.Collected.Count}");
            if (rules.Paused) GUILayout.Label("Paused. Press P to resume.");
            else {
                var action = rules.Phase switch {
                    GamePhase.Ready => "Start tutorial",
                    GamePhase.Intro or GamePhase.Tutorial => "Skip tutorial (development)",
                    GamePhase.EndingVideo => "Complete placeholder ending",
                    GamePhase.ThankYou => rules.LetterOpened ? "Finish experience" : "Open thank-you letter",
                    GamePhase.Ending => "Write lab result JSON",
                    _ => null
                };
                if (action != null) GUILayout.Label($"Enter: {action}");
            }
            GUILayout.EndArea();
        }

        [Serializable] private sealed class LabResult { public int[] variants; public int san; }

        private void OnDestroy()
        {
            if (exitMarkerMaterial != null) Destroy(exitMarkerMaterial);
            foreach (var clip in generatedClips) Destroy(clip);
        }
    }
}
