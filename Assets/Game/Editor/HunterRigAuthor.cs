using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Podz.EditorTools
{
    /// <summary>The editor creates the starter prefab once, not a runtime export or a second player.</summary>
    public static class HunterRigAuthor
    {
        public const string RigPath = "Assets/Game/Resources/Hunter/PlayableHunter.prefab";
        const string AvatarPath = "Assets/Game/Resources/Hunter/HunterAvatar.prefab";
        const string MainPath = "Assets/Game/Scenes/Main.unity";
        const string Menu = "Podz/Редактирование игры/";

        [MenuItem(Menu + "01 Игрок — префаб")]
        static void OpenRig() { Build(); Open(AssetDatabase.LoadAssetAtPath<GameObject>(RigPath)); }

        [MenuItem(Menu + "02 Модель охотника и одежда")]
        static void OpenAvatar() => Open(AssetDatabase.LoadAssetAtPath<GameObject>(AvatarPath));

        [MenuItem(Menu + "Инструменты/01 Лопатка")]
        static void OpenSpatula() => OpenTool(ToolType.Spatula);
        [MenuItem(Menu + "Инструменты/02 Сачок")]
        static void OpenNet() => OpenTool(ToolType.Net);
        [MenuItem(Menu + "Инструменты/03 Тесак")]
        static void OpenCleaver() => OpenTool(ToolType.Cleaver);
        [MenuItem(Menu + "Инструменты/04 Молоток")]
        static void OpenHammer() => OpenTool(ToolType.Hammer);
        [MenuItem(Menu + "Инструменты/05 Котёл-щит")]
        static void OpenShield() => OpenTool(ToolType.Shield);

        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Выйди из Play Mode перед созданием префаба.");
            if (AssetDatabase.LoadMainAssetAtPath(RigPath) != null) return;
            if (System.IO.File.Exists(RigPath))
                throw new InvalidOperationException("Префаб игрока существует, но ещё не импортирован. Файл не перезаписан.");

            var avatar = AssetDatabase.LoadAssetAtPath<GameObject>(AvatarPath);
            if (avatar == null || !avatar.TryGetComponent<HunterAvatar>(out var avatarSource) || !avatarSource.HasPoseBindings)
                throw new InvalidOperationException("Не найден пригодный HunterAvatar.prefab. Префаб игрока не создан.");

            var preview = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = new GameObject("PlayerRig");
                SceneManager.MoveGameObjectToScene(root, preview);
                var rig = root.AddComponent<PlayerRig>();
                var player = root.transform;

                var capsule = Node("PlayerCollisionBody", player).gameObject.AddComponent<CharacterController>();
                capsule.radius = .25f;
                capsule.height = 1.70f;
                capsule.center = Vector3.up * .85f;
                capsule.stepOffset = .30f;
                capsule.skinWidth = .02f;

                var offset = Node("CameraOffset", player);
                var camera = Node("Main Camera", offset, Vector3.up * 1.60f).gameObject.AddComponent<Camera>();
                camera.tag = "MainCamera";
                camera.nearClipPlane = .03f;
                camera.farClipPlane = 80f;
                camera.gameObject.AddComponent<AudioListener>();
                var left = Node("LeftHand", offset).gameObject.AddComponent<HandController>();
                var right = Node("RightHand", offset).gameObject.AddComponent<HandController>();

                var body = Node("Body", player);
                var mounts = new Transform[Podz.Tools.DungeonOrder.Length];
                for (int i = 0; i < mounts.Length; i++)
                {
                    var type = Podz.Tools.DungeonOrder[i];
                    var mount = Node("Holster_" + type, body, PlayerRig.DefaultToolHome(type));
                    mount.localRotation = Quaternion.Euler(90, 0, 0);
                    mounts[i] = mount;
                }

                var shoulder = Node("BackpackShoulder", body, new Vector3(.3f, 1.4f, -.28f));
                var pack = Node("Рюкзак", shoulder).gameObject.AddComponent<BackpackView>();
                var trigger = pack.gameObject.AddComponent<BoxCollider>();
                trigger.size = new Vector3(.30f, .33f, .20f);
                trigger.isTrigger = true;
                var rb = pack.gameObject.AddComponent<Rigidbody>();
                rb.mass = .30f;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var contents = Node("BagContents", pack.transform, new Vector3(0, .35f, -.12f));
                var packed = new SerializedObject(pack);
                Set(packed, "_view", contents);
                packed.ApplyModifiedPropertiesWithoutUndo();

                var outfit = (GameObject)PrefabUtility.InstantiatePrefab(avatar, preview);
                outfit.transform.SetParent(player, false);

                var properties = new SerializedObject(rig);
                Set(properties, "_cc", capsule);
                Set(properties, "<Cam>k__BackingField", camera);
                Set(properties, "<Offset>k__BackingField", offset);
                Set(properties, "<Body>k__BackingField", body);
                Set(properties, "<Left>k__BackingField", left);
                Set(properties, "<Right>k__BackingField", right);
                Set(properties, "<Avatar>k__BackingField", outfit.GetComponent<HunterAvatar>());
                Set(properties, "_backpack", pack);
                var homeList = properties.FindProperty("_toolHomes");
                if (homeList == null) throw new InvalidOperationException("В PlayerRig нет списка креплений.");
                homeList.arraySize = mounts.Length;
                for (int i = 0; i < mounts.Length; i++) homeList.GetArrayElementAtIndex(i).objectReferenceValue = mounts[i];
                properties.ApplyModifiedPropertiesWithoutUndo();
                if (!rig.HasAuthoredRig) throw new InvalidOperationException("Не назначены ссылки на обязательные части игрока.");
                if (PrefabUtility.SaveAsPrefabAsset(root, RigPath) == null)
                    throw new InvalidOperationException("Unity не сохранила префаб игрока: " + RigPath);
            }
            finally
            {
                if (root != null) Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        static Transform Node(string title, Transform parent, Vector3 position = default)
        {
            var child = new GameObject(title).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        static void Set(SerializedObject owner, string name, Object reference)
        {
            var prop = owner.FindProperty(name);
            if (prop == null) throw new InvalidOperationException(owner.targetObject.name + ": " + name);
            prop.objectReferenceValue = reference;
        }

        static SavedDungeonAssets MainCatalog()
        {
            foreach (var asset in AssetDatabase.GetDependencies(MainPath, false))
            {
                var entry = AssetDatabase.LoadAssetAtPath<SavedDungeonAssets>(asset);
                if (entry != null) return entry;
            }
            throw new InvalidOperationException("Не найдена ссылка Main.unity на SavedDungeonAssets.");
        }

        static void OpenTool(ToolType type)
        {
            var tool = MainCatalog().FindTool(type);
            Open(tool != null ? tool.gameObject : null);
        }

        static void Open(GameObject asset)
        {
            if (asset == null) throw new InvalidOperationException("Префаб не найден.");
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            AssetDatabase.OpenAsset(asset);
        }

        public static string Validate()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
            if (asset == null || !asset.TryGetComponent<PlayerRig>(out var rig) || !rig.HasAuthoredRig ||
                rig.Avatar == null || !rig.Avatar.HasPoseBindings)
                throw new InvalidOperationException("Отсутствует игрок или обязательные ссылки его префаба.");
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(rig.Avatar.gameObject) != AvatarPath)
                throw new InvalidOperationException("Модель в игроке не связана с HunterAvatar.prefab.");
            var packed = rig.GetComponentInChildren<BackpackView>(true);
            if (packed == null || !packed.TryGetComponent<BoxCollider>(out var c) || !c.isTrigger ||
                !packed.TryGetComponent<Rigidbody>(out var body) || !body.isKinematic)
                throw new InvalidOperationException("Проверь коллайдер и физическое тело рюкзака.");
            var homes = new SerializedObject(rig).FindProperty("_toolHomes");
            var catalog = MainCatalog();
            foreach (var type in Podz.Tools.DungeonOrder)
            {
                int i = (int)type;
                var tool = catalog.FindTool(type);
                if (homes == null || i >= homes.arraySize || homes.GetArrayElementAtIndex(i).objectReferenceValue == null ||
                    tool == null || tool.Tip == null || !tool.TryGetComponent<BoxCollider>(out _))
                    throw new InvalidOperationException("Неполные настройки инструмента: " + type);
            }
            return $"Prefab {RigPath}: камера, капсула, обе руки, рюкзак, модель ({rig.Avatar.GetComponentsInChildren<MeshRenderer>(true).Length} элементов), 5 привязанных охотничьих инструментов из Main.";
        }
    }
}
