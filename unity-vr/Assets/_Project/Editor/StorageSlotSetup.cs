using System;
using System.IO;
using System.Linq;
using AudioBugs.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AudioBugs.Editor
{
    // U3 第 6 節：在 CaptureLab 建立儲存槽、凹槽、回收進度與佔位修復並接線。可重複執行。
    public static class StorageSlotSetup
    {
        private const string MaterialFolder = "Assets/_Project/Materials/Station";
        private const string ActionsPath =
            "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/XRI Default Input Actions.inputactions";

        // 玩家從 +X 側走來。頭部須在 StationRoot 水平 1.1 m 內，所以錨點放在正面內側 0.15 m，不放方塊中心，
        // 玩家可站到離正面約 0.95 m。以下都是 StationRoot 底下的公尺座標。
        private const float Face = .15f;
        private static readonly Vector3 BodySize = new Vector3(1.2f, 1.58f, .6f);
        private static readonly Vector3 SocketPosition = new Vector3(Face + .035f, .2f, 0f);

        [MenuItem("Tools/AudioBugs/Configure CaptureLab Storage Slot")]
        public static void ConfigureCaptureLabAndValidate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Stop Play before configuring CaptureLab.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(RightStickLookSetup.CapturePath);
            var lab = Object.FindFirstObjectByType<DesktopLab>();
            Require(lab != null && lab.stationAnchor != null && lab.catcherVisual != null,
                "CaptureLab needs DesktopLab with Station Anchor and Catcher Visual assigned.");

            var body = LitMaterial("Station_Body", new Color(.32f, .37f, .42f), Color.black);
            var dark = LitMaterial("Station_Socket", new Color(.05f, .06f, .08f), Color.black);
            var glow = LitMaterial("Station_Glow", new Color(.2f, .85f, 1f), new Color(.2f, .85f, 1f) * 1.6f);

            var slot = BuildStorageSlot(lab, glow);
            BuildStation(lab, body, dark, glow, out var socket, out var socketZone, out var fill, out var canvasGroup);

            var recycle = GetOrAdd<StorageSlotRecycle>(lab.gameObject);
            recycle.lab = lab;
            recycle.leftHand = FindLeftController();
            recycle.storageSlot = slot;
            recycle.socket = socket;
            recycle.socketZone = socketZone;
            recycle.leftTrigger = new InputActionProperty(FindLeftTrigger());

            var progress = GetOrAdd<RecycleProgress>(lab.gameObject);
            progress.lab = lab;
            progress.progressFill = fill;
            progress.progressCanvas = canvasGroup;
            progress.seconds = 3f;

            BuildRepairDemo(lab, progress);
            EditorUtility.SetDirty(recycle);
            EditorUtility.SetDirty(progress);
            EditorUtility.SetDirty(lab);
            EditorSceneManager.MarkSceneDirty(scene);
            ValidateWiring();
            Require(EditorSceneManager.SaveScene(scene), "CaptureLab could not be saved.");
            AssetDatabase.SaveAssets();
            Debug.Log("STORAGE_SLOT_VALIDATED: storage slot, socket, visit zone, recycle progress and placeholder repair are wired.");
        }

        public static void ValidateWiring()
        {
            var lab = Object.FindFirstObjectByType<DesktopLab>();
            var recycle = lab.GetComponent<StorageSlotRecycle>();
            var progress = lab.GetComponent<RecycleProgress>();
            var repairs = Object.FindObjectsByType<RepairSequence>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Require(lab.stationZone != null && lab.stationZone.isTrigger, "DesktopLab Station Zone must be a trigger.");
            Require(recycle != null && recycle.lab == lab && recycle.leftHand != null && recycle.storageSlot != null
                && recycle.socket != null && recycle.socketZone != null && recycle.socketZone.isTrigger
                && recycle.leftTrigger.action != null, "Every Storage Slot Recycle field must be assigned.");
            Require(Vector3.Distance(recycle.socket.lossyScale, Vector3.one) < .001f
                && Vector3.Distance(recycle.storageSlot.lossyScale, Vector3.one) < .001f,
                "Slot and Socket must use an unscaled hierarchy, otherwise the slot deforms when it is placed.");
            var view = recycle.storageSlot.GetComponent<StorageSlotView>();
            Require(view != null && view.lab == lab && view.filledCells.Length == GameRules.CaptureLimit
                && view.filledCells.All(cell => cell != null && !cell.activeSelf), "Five empty cells must be assigned.");
            Require(progress != null && progress.lab == lab && progress.progressCanvas != null && progress.progressFill != null
                && progress.progressFill.type == Image.Type.Filled && progress.progressFill.sprite != null,
                "Recycle Fill must be a Filled image with a sprite; without one Unity always draws it full.");
            Require(repairs.Length == 1 && repairs[0].lab == lab && repairs[0].recycleProgress == progress,
                "Exactly one Repair Sequence must wait for Recycle Progress.");
        }

        private static Transform BuildStorageSlot(DesktopLab lab, Material glow)
        {
            var visual = lab.catcherVisual.transform;
            var tank = visual.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(item => item.name == "ROOT_EnergyTank" && item.parent.name != "StorageSlot");
            Require(tank != null, "NoiseCatcher must contain ROOT_EnergyTank.");
            var slot = Child(visual, "StorageSlot");
            slot.SetPositionAndRotation(tank.position, visual.rotation);
            if (slot.Find("ROOT_EnergyTank") == null) {
                // 模型 Prefab 內的節點不能在場景改階層，所以複製外觀、關閉原件。
                var copy = Object.Instantiate(tank.gameObject, tank.position, tank.rotation, slot);
                copy.name = tank.name;
                copy.SetActive(true);
            }
            tank.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(tank.gameObject);

            var cells = new GameObject[GameRules.CaptureLimit];
            for (int i = 0; i < cells.Length; i++) {
                var cell = Primitive(slot, "Cell" + (i + 1), PrimitiveType.Cylinder, glow, false);
                cell.localPosition = new Vector3(0f, (i - 2) * .011f, 0f);
                cell.localScale = new Vector3(.021f, .0042f, .021f);
                cell.gameObject.SetActive(false);
                cells[i] = cell.gameObject;
            }
            var view = GetOrAdd<StorageSlotView>(slot.gameObject);
            view.lab = lab;
            view.filledCells = cells;
            return slot;
        }

        private static void BuildStation(DesktopLab lab, Material body, Material dark, Material glow,
            out Transform socket, out BoxCollider socketZone, out Image fill, out CanvasGroup group)
        {
            var station = lab.stationAnchor;
            // 占位方塊移到 Body 子物件，StationRoot 維持比例 1；換正式模型時只換 Body。
            float bodyOffset = Face - BodySize.x * .5f;
            if (station.Find("Body") == null) station.position -= Vector3.right * bodyOffset; // 方塊的世界位置不變。
            foreach (var type in new[] { typeof(MeshRenderer), typeof(MeshFilter), typeof(BoxCollider) }) {
                var old = station.GetComponent(type);
                if (old != null) Object.DestroyImmediate(old);
            }
            station.localScale = Vector3.one;
            var block = Primitive(station, "Body", PrimitiveType.Cube, body, true);
            block.localScale = BodySize;
            block.localPosition = Vector3.right * bodyOffset;

            var visit = Child(station, "VisitZone");
            visit.localPosition = new Vector3(Face + .2f, .05f, 0f);
            var visitCollider = GetOrAdd<BoxCollider>(visit.gameObject);
            visitCollider.isTrigger = true;
            visitCollider.center = Vector3.zero;
            visitCollider.size = new Vector3(.6f, 1f, 1f);
            lab.stationZone = visitCollider;

            socket = Child(station, "Socket");
            socket.localPosition = SocketPosition;
            var zone = Child(station, "SocketZone");
            zone.localPosition = SocketPosition;
            socketZone = GetOrAdd<BoxCollider>(zone.gameObject);
            socketZone.isTrigger = true;
            socketZone.center = Vector3.zero;
            socketZone.size = Vector3.one * .2f;

            // 站上不放文字，用發亮外框圍出空凹槽引導放置。
            var frame = Child(station, "SocketFrame");
            frame.localPosition = new Vector3(Face, SocketPosition.y, 0f);
            Bar(frame, "Back", dark, new Vector3(.005f, 0f, 0f), new Vector3(.01f, .16f, .12f));
            Bar(frame, "Left", glow, new Vector3(.03f, 0f, -.034f), new Vector3(.05f, .1f, .012f));
            Bar(frame, "Right", glow, new Vector3(.03f, 0f, .034f), new Vector3(.05f, .1f, .012f));
            Bar(frame, "Bottom", glow, new Vector3(.03f, -.046f, 0f), new Vector3(.05f, .012f, .08f));

            var canvasObject = Child(station, "RecycleProgressCanvas", typeof(RectTransform)).gameObject;
            var canvas = GetOrAdd<Canvas>(canvasObject);
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)canvasObject.transform;
            rect.sizeDelta = new Vector2(400f, 36f);
            rect.localScale = Vector3.one * .001f;
            rect.localPosition = new Vector3(Face + .01f, .36f, 0f);
            rect.localRotation = Quaternion.Euler(0f, -90f, 0f);
            group = GetOrAdd<CanvasGroup>(canvasObject);
            group.alpha = 0f;
            group.interactable = group.blocksRaycasts = false;
            var track = Stretch(rect, "RecycleTrack", new Color(.03f, .05f, .08f, .85f), 0f);
            track.type = Image.Type.Simple;
            fill = Stretch(rect, "RecycleFill", new Color(.3f, .9f, 1f, 1f), 5f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 0f;
        }

        private static void BuildRepairDemo(DesktopLab lab, RecycleProgress progress)
        {
            var repair = Object.FindFirstObjectByType<RepairSequence>(FindObjectsInactive.Include);
            if (repair == null) {
                var demo = new GameObject("RepairDemo");
                demo.transform.position = lab.stationAnchor.Find("Body").position + Vector3.up * .85f;
                repair = demo.AddComponent<RepairSequence>();
            }
            repair.lab = lab;
            repair.recycleProgress = progress;
            if (repair.repairParticles == null) {
                var sparks = Child(repair.transform, "RepairSparks");
                var particles = GetOrAdd<ParticleSystem>(sparks.gameObject);
                var main = particles.main;
                main.loop = false;
                main.playOnAwake = false;
                main.startLifetime = 1.5f;
                main.startSpeed = 1f;
                main.startSize = .08f;
                main.startColor = new Color(1f, .78f, .25f);
                var emission = particles.emission;
                emission.enabled = false;
                sparks.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                particles.GetComponent<ParticleSystemRenderer>().sharedMaterial =
                    AssetMaterial("Repair_Sparks", "Universal Render Pipeline/Particles/Unlit", Color.white);
                repair.repairParticles = particles;
                repair.particlesPerCapture = 12;
                repair.particleOnlySeconds = 3f;
            }
            EditorUtility.SetDirty(repair);
        }

        private static Transform FindLeftController()
        {
            var hand = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .SingleOrDefault(item => item.name == "Left Controller" && item.parent != null && item.parent.name == "Camera Offset");
            Require(hand != null, "Left Controller was not found under Camera Offset.");
            return hand;
        }

        private static InputActionReference FindLeftTrigger()
        {
            var reference = AssetDatabase.LoadAllAssetsAtPath(ActionsPath).OfType<InputActionReference>()
                .FirstOrDefault(item => item.name == "XRI Left Interaction/UI Press" && (item.hideFlags & HideFlags.HideInHierarchy) == 0);
            Require(reference != null, "XRI Left Interaction/UI Press was not found.");
            return reference;
        }

        private static Material LitMaterial(string name, Color color, Color emission)
        {
            var material = AssetMaterial(name, "Universal Render Pipeline/Lit", color);
            if (emission != Color.black) {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                material.SetColor("_EmissionColor", emission);
                EditorUtility.SetDirty(material);
            }
            return material;
        }

        private static Material AssetMaterial(string name, string shaderName, Color color)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material; // 保留美術或組員調過的材質。
            var shader = Shader.Find(shaderName);
            Require(shader != null, "Missing shader: " + shaderName);
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) {
                Directory.CreateDirectory(MaterialFolder);
                AssetDatabase.Refresh();
            }
            material = new Material(shader);
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Transform Child(Transform parent, string name, params Type[] components)
        {
            var child = parent.Find(name);
            if (child != null) return child;
            child = new GameObject(name, components).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static Transform Primitive(Transform parent, string name, PrimitiveType type, Material material, bool keepCollider)
        {
            var item = parent.Find(name);
            if (item == null) {
                item = GameObject.CreatePrimitive(type).transform;
                item.name = name;
                item.SetParent(parent, false);
                if (!keepCollider) Object.DestroyImmediate(item.GetComponent<Collider>());
            }
            item.GetComponent<Renderer>().sharedMaterial = material;
            return item;
        }

        private static void Bar(Transform parent, string name, Material material, Vector3 position, Vector3 scale)
        {
            var bar = Primitive(parent, name, PrimitiveType.Cube, material, false);
            bar.localPosition = position;
            bar.localScale = scale;
        }

        private static Image Stretch(RectTransform parent, string name, Color color, float inset)
        {
            var rect = (RectTransform)Child(parent, name, typeof(RectTransform));
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
            var image = GetOrAdd<Image>(rect.gameObject);
            if (image.sprite == null) image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            var component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }

        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
