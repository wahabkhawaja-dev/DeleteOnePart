using System.Collections.Generic;
using System.IO;
using System.Linq;
using DG.Tweening;
using ScratchCardAsset;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LevelGenerator
{
    public static class LevelGeneratorCore
    {
        const string LevelsDir = "Assets/Resources/Levels";
        const string CheckPrefabPath = "Assets/_CORE/Prefabs/Small check.prefab";
        const string EmojiPrefabPath = "Assets/_CORE/Particles/Emoji/Prefabs/Hapy_Emoji_Particles.prefab";
        const string BrushTexturePath = "Assets/ScratchCard/Demo/Textures/Brush_Glow2.png";
        const string SplashScenePath = "Assets/_CORE/Scenes/Splash.unity";

        public static bool GenerateLevel(LevelGeneratorConfig config)
        {
            EnsureLevelFolder();

            string prefabPath = GetLevelPrefabPath(config.levelNumber);
            var root = new GameObject($"Level_{config.levelNumber}");

            try
            {
                var levelManager = root.AddComponent<Level_Manager>();
                var createdObjects = new Dictionary<string, GameObject>();
                var orderedObjects = new List<GameObject>();

                foreach (var spriteObject in config.spriteObjects)
                {
                    if (string.IsNullOrWhiteSpace(spriteObject.name))
                    {
                        Debug.LogError("[LevelGen] A sprite layer is missing its name.");
                        return false;
                    }

                    if (createdObjects.ContainsKey(spriteObject.name))
                    {
                        Debug.LogError($"[LevelGen] Duplicate sprite layer name: {spriteObject.name}");
                        return false;
                    }

                    var go = new GameObject(spriteObject.name);
                    go.transform.SetParent(ResolveParent(root.transform, spriteObject.parentName, createdObjects));
                    go.transform.localPosition = spriteObject.position;
                    go.transform.localEulerAngles = spriteObject.eulerAngles;
                    go.transform.localScale = spriteObject.scale;
                    go.SetActive(spriteObject.winBehavior != WinBehavior.ShowOnWin);

                    if (spriteObject.sprite != null)
                    {
                        var renderer = go.AddComponent<SpriteRenderer>();
                        renderer.sprite = spriteObject.sprite;
                        renderer.color = spriteObject.tint;
                        renderer.sortingOrder = spriteObject.sortingOrder;
                    }

                    if (spriteObject.animController != null)
                    {
                        var animator = go.AddComponent<Animator>();
                        animator.runtimeAnimatorController = spriteObject.animController;
                        animator.enabled = spriteObject.animControllerTiming != AnimTiming.PlayOnWin;
                    }

                    if (spriteObject.hasDOTween)
                    {
                        go.AddComponent<DOTweenAnimation>();
                    }

                    createdObjects[spriteObject.name] = go;
                    orderedObjects.Add(go);
                }

                var brushTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(BrushTexturePath);
                var maskShader = Shader.Find("ScratchCard/Mask");
                var brushShader = Shader.Find("ScratchCard/Brush");
                var progressShader = Shader.Find("ScratchCard/MaskProgress");
                var cutoffShader = Shader.Find("ScratchCard/MaskProgressCutOff");

                var scratchManagers = new List<ScratchCardManager>();
                var scratchTypes = new List<CardType>();

                foreach (var region in config.scratchRegions.Where(region => region.enabled))
                {
                    if (string.IsNullOrWhiteSpace(region.targetObjectName) ||
                        !createdObjects.TryGetValue(region.targetObjectName, out var targetObject))
                    {
                        Debug.LogError($"[LevelGen] Scratch card \"{region.name}\" is missing a valid target layer.");
                        return false;
                    }

                    var targetRenderer = targetObject.GetComponent<SpriteRenderer>();
                    Sprite scratchSprite = region.useTargetSpriteAsScratch && targetRenderer != null
                        ? targetRenderer.sprite
                        : region.scratchSprite;

                    if (scratchSprite == null)
                    {
                        Debug.LogError($"[LevelGen] Scratch card \"{region.name}\" has no scratch sprite.");
                        return false;
                    }

                    Vector3 scratchPosition = region.followTargetTransform
                        ? targetObject.transform.localPosition
                        : region.position;
                    Vector3 scratchScale = region.followTargetTransform
                        ? targetObject.transform.localScale
                        : region.scale;

                    var managerObject = new GameObject(string.IsNullOrWhiteSpace(region.name)
                        ? $"Scratch_{targetObject.name}"
                        : region.name);
                    managerObject.transform.SetParent(root.transform);
                    managerObject.transform.localPosition = scratchPosition;
                    managerObject.transform.localScale = scratchScale;

                    var manager = managerObject.AddComponent<ScratchCardManager>();

                    var cardObject = new GameObject("Scratch Card");
                    cardObject.transform.SetParent(managerObject.transform);
                    cardObject.transform.localPosition = Vector3.zero;
                    cardObject.transform.localScale = Vector3.one;

                    var card = cardObject.AddComponent<ScratchCard>();
                    var progress = cardObject.AddComponent<EraseProgress>();

                    var managerSerialized = new SerializedObject(manager);
                    managerSerialized.FindProperty("ScratchSurfaceSprite").objectReferenceValue = scratchSprite;
                    managerSerialized.FindProperty("ScratchSurfaceSpriteHasAlpha").boolValue = region.spriteHasAlpha;
                    managerSerialized.FindProperty("MaskProgressCutOffValue").floatValue = region.cutoffValue;
                    managerSerialized.FindProperty("EraseTexture").objectReferenceValue = brushTexture;
                    managerSerialized.FindProperty("EraseTextureScale").vector2Value = new Vector2(0.5f, 0.5f);
                    managerSerialized.FindProperty("InputEnabled").boolValue = true;
                    managerSerialized.FindProperty("Card").objectReferenceValue = card;
                    managerSerialized.FindProperty("Progress").objectReferenceValue = progress;
                    managerSerialized.FindProperty("SpriteCard").objectReferenceValue = targetObject;
                    managerSerialized.FindProperty("MaskShader").objectReferenceValue = maskShader;
                    managerSerialized.FindProperty("BrushShader").objectReferenceValue = brushShader;
                    managerSerialized.FindProperty("MaskProgressShader").objectReferenceValue = progressShader;
                    managerSerialized.FindProperty("MaskProgressCutOffShader").objectReferenceValue = cutoffShader;
                    SetEnum(managerSerialized.FindProperty("RenderType"), "SpriteRenderer");
                    SetEnum(managerSerialized.FindProperty("Mode"), "Erase");
                    managerSerialized.ApplyModifiedPropertiesWithoutUndo();

                    var cardSerialized = new SerializedObject(card);
                    SetEnum(cardSerialized.FindProperty("_mode"), "Erase");
                    cardSerialized.FindProperty("BrushScale").vector2Value = new Vector2(0.5f, 0.5f);
                    cardSerialized.FindProperty("InputEnabled").boolValue = true;
                    cardSerialized.ApplyModifiedPropertiesWithoutUndo();

                    var progressSerialized = new SerializedObject(progress);
                    progressSerialized.FindProperty("Card").objectReferenceValue = card;
                    progressSerialized.ApplyModifiedPropertiesWithoutUndo();

                    scratchManagers.Add(manager);
                    scratchTypes.Add(region.countsTowardWin ? CardType.complete : CardType.fail);
                }

                var startObjects = new List<GameObject>();
                var completeObjects = new List<GameObject>();
                var startTweens = new List<DOTweenAnimation>();
                var startAnimators = new List<Animator>();
                var completeTweens = new List<DOTweenAnimation>();
                var completeAnimators = new List<Animator>();
                SpriteRenderer hintTarget = null;

                foreach (var spriteObject in config.spriteObjects)
                {
                    if (!createdObjects.TryGetValue(spriteObject.name, out var go))
                    {
                        continue;
                    }

                    switch (spriteObject.winBehavior)
                    {
                        case WinBehavior.HideOnWin:
                            startObjects.Add(go);
                            break;
                        case WinBehavior.ShowOnWin:
                            completeObjects.Add(go);
                            break;
                    }

                    if (spriteObject.isHintTarget)
                    {
                        hintTarget = go.GetComponent<SpriteRenderer>();
                    }

                    if (spriteObject.hasDOTween)
                    {
                        var tween = go.GetComponent<DOTweenAnimation>();
                        if (tween != null)
                        {
                            if (spriteObject.doTweenTiming == AnimTiming.PlayAtStart)
                            {
                                startTweens.Add(tween);
                            }
                            else if (spriteObject.doTweenTiming == AnimTiming.PlayOnWin)
                            {
                                completeTweens.Add(tween);
                            }
                        }
                    }

                    if (spriteObject.animController != null)
                    {
                        var animator = go.GetComponent<Animator>();
                        if (animator != null)
                        {
                            if (spriteObject.animControllerTiming == AnimTiming.PlayAtStart)
                            {
                                startAnimators.Add(animator);
                            }
                            else if (spriteObject.animControllerTiming == AnimTiming.PlayOnWin)
                            {
                                completeAnimators.Add(animator);
                            }
                        }
                    }
                }

                AddWinEffect(config.includeCheckmark, CheckPrefabPath, config.checkmarkPosition, root.transform, completeObjects);
                AddWinEffect(config.includeEmojiParticles, EmojiPrefabPath, config.emojiPosition, root.transform, completeObjects);

                var managerSerializedObject = new SerializedObject(levelManager);
                managerSerializedObject.FindProperty("levelDescription").stringValue = config.levelDescription;
                managerSerializedObject.FindProperty("progressLimit").floatValue = config.progressLimit;

                var levelDataProperty = managerSerializedObject.FindProperty("levelData");
                levelDataProperty.arraySize = scratchManagers.Count;
                for (int i = 0; i < scratchManagers.Count; i++)
                {
                    var entry = levelDataProperty.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("ScratchCardManager").objectReferenceValue = scratchManagers[i];
                    entry.FindPropertyRelative("CardType").enumValueIndex = (int)scratchTypes[i];
                }

                FillArray(managerSerializedObject.FindProperty("objs_start"), startObjects);
                FillArray(managerSerializedObject.FindProperty("objs_complete"), completeObjects);
                FillArray(managerSerializedObject.FindProperty("s_ainmItems.tweenAnim"), startTweens);
                FillArray(managerSerializedObject.FindProperty("s_ainmItems.animator"), startAnimators);
                FillArray(managerSerializedObject.FindProperty("c_ainmItems.tweenAnim"), completeTweens);
                FillArray(managerSerializedObject.FindProperty("c_ainmItems.animator"), completeAnimators);
                managerSerializedObject.FindProperty("itemForHint").objectReferenceValue = hintTarget;
                managerSerializedObject.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log($"[LevelGen] Saved level prefab: {prefabPath}");
                return true;
            }
            catch (System.Exception exception)
            {
                Debug.LogError($"[LevelGen] {exception.Message}\n{exception.StackTrace}");
                return false;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        public static LevelGeneratorConfig ImportFromPrefab(string prefabPath, string savePath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError("[LevelGen] Prefab not found: " + prefabPath);
                return null;
            }

            var levelManager = prefab.GetComponent<Level_Manager>();
            if (levelManager == null)
            {
                Debug.LogError("[LevelGen] Prefab is missing Level_Manager.");
                return null;
            }

            var config = ScriptableObject.CreateInstance<LevelGeneratorConfig>();
            var levelManagerSerialized = new SerializedObject(levelManager);
            config.levelDescription = levelManagerSerialized.FindProperty("levelDescription").stringValue;
            config.progressLimit = levelManagerSerialized.FindProperty("progressLimit").floatValue;

            if (prefab.name.StartsWith("Level_") && int.TryParse(prefab.name.Substring(6), out int levelNumber))
            {
                config.levelNumber = levelNumber;
            }

            var objectMap = new Dictionary<int, int>();
            var usedNames = new HashSet<string>();
            WalkHierarchy(prefab.transform, "", config, objectMap, usedNames);

            var levelDataProperty = levelManagerSerialized.FindProperty("levelData");
            for (int i = 0; i < levelDataProperty.arraySize; i++)
            {
                var entry = levelDataProperty.GetArrayElementAtIndex(i);
                var manager = entry.FindPropertyRelative("ScratchCardManager").objectReferenceValue as ScratchCardManager;
                if (manager == null)
                {
                    continue;
                }

                var managerSerialized = new SerializedObject(manager);
                var targetObject = managerSerialized.FindProperty("SpriteCard").objectReferenceValue as GameObject;
                var region = new ScratchRegion
                {
                    name = manager.gameObject.name,
                    enabled = true,
                    countsTowardWin = (CardType)entry.FindPropertyRelative("CardType").enumValueIndex == CardType.complete,
                    scratchSprite = managerSerialized.FindProperty("ScratchSurfaceSprite").objectReferenceValue as Sprite,
                    spriteHasAlpha = managerSerialized.FindProperty("ScratchSurfaceSpriteHasAlpha").boolValue,
                    position = manager.transform.localPosition,
                    scale = manager.transform.localScale,
                    cutoffValue = managerSerialized.FindProperty("MaskProgressCutOffValue").floatValue,
                };

                if (targetObject != null && objectMap.TryGetValue(targetObject.GetInstanceID(), out int targetIndex))
                {
                    region.targetObjectName = config.spriteObjects[targetIndex].name;
                    var targetSprite = targetObject.GetComponent<SpriteRenderer>();
                    region.useTargetSpriteAsScratch = targetSprite != null && targetSprite.sprite == region.scratchSprite;
                    region.followTargetTransform =
                        manager.transform.localPosition == targetObject.transform.localPosition &&
                        manager.transform.localScale == targetObject.transform.localScale;
                }

                config.scratchRegions.Add(region);
            }

            ApplyWinBehavior(levelManagerSerialized.FindProperty("objs_start"), WinBehavior.HideOnWin, config, objectMap);
            ApplyWinBehavior(levelManagerSerialized.FindProperty("objs_complete"), WinBehavior.ShowOnWin, config, objectMap);
            ApplyAnimationTiming(levelManagerSerialized.FindProperty("s_ainmItems.tweenAnim"), AnimTiming.PlayAtStart, true, config, objectMap);
            ApplyAnimationTiming(levelManagerSerialized.FindProperty("s_ainmItems.animator"), AnimTiming.PlayAtStart, false, config, objectMap);
            ApplyAnimationTiming(levelManagerSerialized.FindProperty("c_ainmItems.tweenAnim"), AnimTiming.PlayOnWin, true, config, objectMap);
            ApplyAnimationTiming(levelManagerSerialized.FindProperty("c_ainmItems.animator"), AnimTiming.PlayOnWin, false, config, objectMap);

            var hintRenderer = levelManagerSerialized.FindProperty("itemForHint").objectReferenceValue as SpriteRenderer;
            if (hintRenderer != null && objectMap.TryGetValue(hintRenderer.gameObject.GetInstanceID(), out int hintIndex))
            {
                config.spriteObjects[hintIndex].isHintTarget = true;
            }

            AssetDatabase.CreateAsset(config, savePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[LevelGen] Imported config from prefab: " + savePath);
            return config;
        }

        public static int UpdateTotalLevels()
        {
            EnsureLevelFolder();
            var prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { LevelsDir });
            int totalLevels = prefabGuids.Count(guid =>
            {
                string name = Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid));
                return name.StartsWith("Level_") && int.TryParse(name.Substring(6), out _);
            });

            bool splashWasLoaded = false;
            UnityEngine.SceneManagement.Scene splashScene = default;
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (scene.path == SplashScenePath)
                {
                    splashScene = scene;
                    splashWasLoaded = true;
                    break;
                }
            }

            if (!splashWasLoaded)
            {
                splashScene = EditorSceneManager.OpenScene(SplashScenePath, OpenSceneMode.Additive);
            }

            foreach (var rootObject in splashScene.GetRootGameObjects())
            {
                var saveSystem = rootObject.GetComponentInChildren<SaveSystem>();
                if (saveSystem == null)
                {
                    continue;
                }

                saveSystem.totalLevels = totalLevels;
                EditorUtility.SetDirty(saveSystem);
                break;
            }

            EditorSceneManager.SaveScene(splashScene);
            if (!splashWasLoaded)
            {
                EditorSceneManager.CloseScene(splashScene, true);
            }

            Debug.Log($"[LevelGen] totalLevels synced to {totalLevels}");
            return totalLevels;
        }

        public static int GetNextAvailableLevelNumber()
        {
            EnsureLevelFolder();
            int levelNumber = 1;
            while (AssetDatabase.LoadAssetAtPath<GameObject>(GetLevelPrefabPath(levelNumber)) != null)
            {
                levelNumber++;
            }

            return levelNumber;
        }

        public static string GetLevelPrefabPath(int levelNumber)
        {
            return $"{LevelsDir}/Level_{levelNumber}.prefab";
        }

        static void EnsureLevelFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }

            if (!AssetDatabase.IsValidFolder(LevelsDir))
            {
                AssetDatabase.CreateFolder("Assets/Resources", "Levels");
            }
        }

        static Transform ResolveParent(Transform root, string parentName, IReadOnlyDictionary<string, GameObject> createdObjects)
        {
            if (!string.IsNullOrWhiteSpace(parentName) && createdObjects.TryGetValue(parentName, out var parentObject))
            {
                return parentObject.transform;
            }

            return root;
        }

        static void AddWinEffect(bool enabled, string prefabPath, Vector3 localPosition, Transform parent, ICollection<GameObject> completeObjects)
        {
            if (!enabled)
            {
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.localPosition = localPosition;
            if (prefabPath == CheckPrefabPath)
            {
                instance.transform.localScale = Vector3.zero;
            }

            instance.SetActive(false);
            completeObjects.Add(instance);
        }

        static void WalkHierarchy(Transform parent, string parentLayerName, LevelGeneratorConfig config,
            IDictionary<int, int> objectMap, ISet<string> usedNames)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child.GetComponent<ScratchCardManager>() != null)
                {
                    continue;
                }

                if (PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject))
                {
                    string prefabAssetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(child.gameObject);
                    if (!string.IsNullOrEmpty(prefabAssetPath))
                    {
                        if (prefabAssetPath.Contains("Small check"))
                        {
                            config.checkmarkPosition = child.localPosition;
                            continue;
                        }

                        if (prefabAssetPath.Contains("Hapy_Emoji_Particles"))
                        {
                            config.emojiPosition = child.localPosition;
                            continue;
                        }
                    }
                }

                string uniqueName = GetUniqueName(child.name, usedNames);
                var spriteRenderer = child.GetComponent<SpriteRenderer>();
                var animator = child.GetComponent<Animator>();
                var spriteObject = new SpriteObject
                {
                    name = uniqueName,
                    parentName = parentLayerName,
                    sprite = spriteRenderer != null ? spriteRenderer.sprite : null,
                    tint = spriteRenderer != null ? spriteRenderer.color : Color.white,
                    position = child.localPosition,
                    eulerAngles = child.localEulerAngles,
                    scale = child.localScale,
                    sortingOrder = spriteRenderer != null ? spriteRenderer.sortingOrder : 0,
                    winBehavior = child.gameObject.activeSelf ? WinBehavior.AlwaysVisible : WinBehavior.ShowOnWin,
                    animController = animator != null ? animator.runtimeAnimatorController : null,
                    hasDOTween = child.GetComponent<DOTweenAnimation>() != null,
                };

                objectMap[child.gameObject.GetInstanceID()] = config.spriteObjects.Count;
                config.spriteObjects.Add(spriteObject);
                WalkHierarchy(child, uniqueName, config, objectMap, usedNames);
            }
        }

        static void ApplyWinBehavior(SerializedProperty arrayProperty, WinBehavior winBehavior, LevelGeneratorConfig config,
            IReadOnlyDictionary<int, int> objectMap)
        {
            for (int i = 0; i < arrayProperty.arraySize; i++)
            {
                var go = arrayProperty.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                if (go != null && objectMap.TryGetValue(go.GetInstanceID(), out int index))
                {
                    config.spriteObjects[index].winBehavior = winBehavior;
                }
            }
        }

        static void ApplyAnimationTiming(SerializedProperty arrayProperty, AnimTiming timing, bool isTween,
            LevelGeneratorConfig config, IReadOnlyDictionary<int, int> objectMap)
        {
            for (int i = 0; i < arrayProperty.arraySize; i++)
            {
                var component = arrayProperty.GetArrayElementAtIndex(i).objectReferenceValue as Component;
                if (component == null || !objectMap.TryGetValue(component.gameObject.GetInstanceID(), out int index))
                {
                    continue;
                }

                if (isTween)
                {
                    config.spriteObjects[index].hasDOTween = true;
                    config.spriteObjects[index].doTweenTiming = timing;
                }
                else
                {
                    config.spriteObjects[index].animControllerTiming = timing;
                }
            }
        }

        static string GetUniqueName(string baseName, ISet<string> usedNames)
        {
            if (usedNames.Add(baseName))
            {
                return baseName;
            }

            int suffix = 2;
            while (!usedNames.Add($"{baseName}_{suffix}"))
            {
                suffix++;
            }

            return $"{baseName}_{suffix}";
        }

        static void FillArray<T>(SerializedProperty property, IList<T> values) where T : Object
        {
            property.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        static void SetEnum(SerializedProperty property, string enumName)
        {
            if (property == null || property.enumNames == null)
            {
                return;
            }

            int enumIndex = System.Array.IndexOf(property.enumNames, enumName);
            if (enumIndex >= 0)
            {
                property.enumValueIndex = enumIndex;
            }
        }
    }

    public class LevelGeneratorWindow : EditorWindow
    {
        enum PreviewMode
        {
            Start,
            Solved,
            ScratchMap
        }

        struct PreviewTransform
        {
            public Vector2 position;
            public Vector2 scale;
        }

        sealed class PreviewSprite
        {
            public SpriteObject source;
            public Sprite sprite;
            public Rect bounds;
            public Vector2 center;
        }

        LevelGeneratorConfig config;
        SerializedObject serializedConfig;
        Vector2 scroll;
        PreviewMode previewMode;
        bool foldGuide = true;
        bool foldInfo = true;
        bool foldPreview = true;
        bool foldSprites = true;
        bool foldScratch = true;
        bool foldEffects = true;
        readonly Dictionary<int, bool> spriteFoldouts = new Dictionary<int, bool>();
        readonly Dictionary<int, bool> scratchFoldouts = new Dictionary<int, bool>();

        [MenuItem("Tools/Level Generator")]
        static void Open()
        {
            GetWindow<LevelGeneratorWindow>("Level Generator").minSize = new Vector2(560f, 700f);
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Level Generator", HeaderStyle, GUILayout.Height(28f));
            GUILayout.Label("Build, preview, and generate a full Delete One Part level from one beginner-friendly setup.", EditorStyles.centeredGreyMiniLabel);
            EditorGUILayout.Space(6f);

            DrawConfigBar();
            if (config != null)
            {
                EnsureSerializedConfig();
                serializedConfig.Update();

                DrawGuide();
                DrawLevelInfo();
                DrawPreview();
                DrawSpriteLayers();
                DrawScratchCards();
                DrawWinEffects();
                DrawValidation();
                DrawGenerate();

                serializedConfig.ApplyModifiedProperties();
            }

            EditorGUILayout.EndScrollView();
        }

        static GUIStyle _headerStyle;
        static GUIStyle _sectionStyle;

        static GUIStyle HeaderStyle
        {
            get
            {
                if (_headerStyle == null)
                {
                    _headerStyle = new GUIStyle(EditorStyles.boldLabel);
                    _headerStyle.fontSize = 16;
                    _headerStyle.alignment = TextAnchor.MiddleCenter;
                }

                return _headerStyle;
            }
        }

        static GUIStyle SectionStyle
        {
            get
            {
                if (_sectionStyle == null)
                {
                    _sectionStyle = new GUIStyle("HelpBox");
                    _sectionStyle.padding = new RectOffset(10, 10, 8, 8);
                }

                return _sectionStyle;
            }
        }

        void DrawConfigBar()
        {
            EditorGUILayout.BeginVertical(SectionStyle);
            EditorGUI.BeginChangeCheck();
            config = (LevelGeneratorConfig)EditorGUILayout.ObjectField("Level Config", config, typeof(LevelGeneratorConfig), false);
            if (EditorGUI.EndChangeCheck())
            {
                serializedConfig = config != null ? new SerializedObject(config) : null;
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("New Config"))
            {
                CreateConfig();
            }

            if (GUILayout.Button("Import Existing Level"))
            {
                ImportConfig();
            }

            if (config != null && GUILayout.Button("Ping Config"))
            {
                EditorGUIUtility.PingObject(config);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        void DrawGuide()
        {
            foldGuide = DrawSectionHeader("HOW TO USE", foldGuide);
            if (!foldGuide)
            {
                return;
            }

            EditorGUILayout.BeginVertical(SectionStyle);
            EditorGUILayout.HelpBox(
                "1. Add sprite layers for every visual piece in the level.\n" +
                "2. Add a scratch card for each thing the player is allowed to erase.\n" +
                "3. Leave a scratch card checked if erasing it should solve the puzzle. Uncheck it if it should be a trap.\n" +
                "4. Use Preview to see the level before generating the prefab.\n" +
                "5. Click Generate Level when the warnings are clear.",
                MessageType.Info);
            EditorGUILayout.EndVertical();
        }

        void DrawLevelInfo()
        {
            foldInfo = DrawSectionHeader("LEVEL BASICS", foldInfo);
            if (!foldInfo)
            {
                return;
            }

            EditorGUILayout.BeginVertical(SectionStyle);
            EditorGUILayout.PropertyField(serializedConfig.FindProperty("levelNumber"), new GUIContent("Level Number"));
            EditorGUILayout.PropertyField(serializedConfig.FindProperty("levelDescription"), new GUIContent("Task Text", "This appears in the gameplay UI."));
            EditorGUILayout.Slider(serializedConfig.FindProperty("progressLimit"), 0f, 1f, new GUIContent("Scratch Needed To Win"));

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Use Next Free Number"))
            {
                serializedConfig.FindProperty("levelNumber").intValue = LevelGeneratorCore.GetNextAvailableLevelNumber();
            }

            if (GUILayout.Button("Open Levels Folder"))
            {
                EditorUtility.RevealInFinder(Path.GetFullPath("Assets/Resources/Levels"));
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        void DrawPreview()
        {
            foldPreview = DrawSectionHeader("PREVIEW", foldPreview);
            if (!foldPreview)
            {
                return;
            }

            EditorGUILayout.BeginVertical(SectionStyle);
            EditorGUILayout.BeginHorizontal();
            previewMode = (PreviewMode)GUILayout.Toolbar((int)previewMode, new[] { "Start", "Solved", "Scratch Cards" });
            GUILayout.FlexibleSpace();
            GUILayout.Label($"{config.spriteObjects.Count} layers, {config.scratchRegions.Count(region => region.enabled)} scratch cards", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            Rect previewRect = GUILayoutUtility.GetRect(10f, 320f, GUILayout.ExpandWidth(true));
            DrawPreviewCanvas(previewRect);
            EditorGUILayout.EndVertical();
        }

        void DrawPreviewCanvas(Rect rect)
        {
            EditorGUI.DrawRect(rect, new Color(0.12f, 0.12f, 0.12f));
            Handles.BeginGUI();
            DrawPreviewGrid(rect);

            var previewSprites = BuildPreviewSprites();
            if (previewSprites.Count == 0)
            {
                DrawCenteredLabel(rect, "Add sprite layers to see a preview.");
                Handles.EndGUI();
                return;
            }

            Rect bounds = CalculateBounds(previewSprites);
            float padding = 18f;
            float widthScale = (rect.width - (padding * 2f)) / Mathf.Max(0.01f, bounds.width);
            float heightScale = (rect.height - (padding * 2f)) / Mathf.Max(0.01f, bounds.height);
            float scale = Mathf.Min(widthScale, heightScale);
            Vector2 offset = new Vector2(
                rect.x + padding + ((rect.width - (padding * 2f)) - bounds.width * scale) * 0.5f,
                rect.y + padding + ((rect.height - (padding * 2f)) - bounds.height * scale) * 0.5f);

            foreach (var sprite in previewSprites.OrderBy(sprite => sprite.source.sortingOrder))
            {
                if (sprite.sprite == null)
                {
                    continue;
                }

                Rect drawRect = new Rect(
                    offset.x + (sprite.bounds.xMin - bounds.xMin) * scale,
                    offset.y + (bounds.yMax - sprite.bounds.yMax) * scale,
                    sprite.bounds.width * scale,
                    sprite.bounds.height * scale);

                DrawSprite(drawRect, sprite.sprite, sprite.source.tint);
            }

            if (previewMode == PreviewMode.ScratchMap)
            {
                DrawScratchPreview(rect, bounds, scale, offset);
            }

            Handles.EndGUI();
        }

        void DrawSpriteLayers()
        {
            foldSprites = DrawSectionHeader("SPRITE LAYERS", foldSprites);
            if (!foldSprites)
            {
                return;
            }

            EditorGUILayout.HelpBox(
                "These are the visible pieces of the level. Layers listed earlier can be used as parents for layers below them.",
                MessageType.None);

            var list = serializedConfig.FindProperty("spriteObjects");
            for (int i = 0; i < list.arraySize; i++)
            {
                if (DrawSpriteLayer(list, i))
                {
                    i--;
                }
            }

            EditorGUILayout.Space(4f);
            if (GUILayout.Button("+ Add Sprite Layer", GUILayout.Height(28f)))
            {
                AddSpriteLayer(list);
            }
        }

        bool DrawSpriteLayer(SerializedProperty list, int index)
        {
            var element = list.GetArrayElementAtIndex(index);
            if (!spriteFoldouts.ContainsKey(index))
            {
                spriteFoldouts[index] = false;
            }

            string name = element.FindPropertyRelative("name").stringValue;
            var sprite = element.FindPropertyRelative("sprite").objectReferenceValue as Sprite;
            var winBehavior = (WinBehavior)element.FindPropertyRelative("winBehavior").enumValueIndex;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            spriteFoldouts[index] = EditorGUILayout.Foldout(spriteFoldouts[index], string.IsNullOrWhiteSpace(name) ? "Unnamed Layer" : name, true, EditorStyles.foldoutHeader);
            GUILayout.Label(GetWinLabel(winBehavior), EditorStyles.miniLabel, GUILayout.Width(82f));
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Add Scratch Card", GUILayout.Width(110f)))
            {
                CreateScratchCardFromLayer(name, element);
            }

            DrawMoveButtons(list, index);
            if (SmallButton("X"))
            {
                list.DeleteArrayElementAtIndex(index);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                return true;
            }

            EditorGUILayout.EndHorizontal();

            if (spriteFoldouts[index])
            {
                EditorGUI.indentLevel++;
                if (sprite != null)
                {
                    var thumb = AssetPreview.GetAssetPreview(sprite) ?? AssetPreview.GetMiniThumbnail(sprite);
                    if (thumb != null)
                    {
                        GUILayout.Label(thumb, GUILayout.Width(80f), GUILayout.Height(80f));
                    }
                }

                EditorGUILayout.PropertyField(element.FindPropertyRelative("name"), new GUIContent("Layer Name"));
                DrawParentDropdown(element.FindPropertyRelative("parentName"), index);
                EditorGUILayout.PropertyField(element.FindPropertyRelative("sprite"), new GUIContent("Sprite"));
                EditorGUILayout.PropertyField(element.FindPropertyRelative("tint"), new GUIContent("Tint"));
                EditorGUILayout.PropertyField(element.FindPropertyRelative("position"));
                EditorGUILayout.PropertyField(element.FindPropertyRelative("eulerAngles"), new GUIContent("Rotation"));
                EditorGUILayout.PropertyField(element.FindPropertyRelative("scale"));
                EditorGUILayout.PropertyField(element.FindPropertyRelative("sortingOrder"), new GUIContent("Draw Order"));
                EditorGUILayout.PropertyField(element.FindPropertyRelative("winBehavior"), new GUIContent("What Happens On Win"));
                EditorGUILayout.PropertyField(element.FindPropertyRelative("isHintTarget"), new GUIContent("Use As Hint Target"));

                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField("Optional Animation", EditorStyles.miniBoldLabel);
                EditorGUILayout.PropertyField(element.FindPropertyRelative("animController"), new GUIContent("Animator Controller"));
                if (element.FindPropertyRelative("animController").objectReferenceValue != null)
                {
                    EditorGUILayout.PropertyField(element.FindPropertyRelative("animControllerTiming"), new GUIContent("When Animator Plays"));
                }

                EditorGUILayout.PropertyField(element.FindPropertyRelative("hasDOTween"), new GUIContent("Has DOTween Animation"));
                if (element.FindPropertyRelative("hasDOTween").boolValue)
                {
                    EditorGUILayout.PropertyField(element.FindPropertyRelative("doTweenTiming"), new GUIContent("When DOTween Plays"));
                }

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
            return false;
        }

        void DrawScratchCards()
        {
            foldScratch = DrawSectionHeader("SCRATCH CARDS", foldScratch);
            if (!foldScratch)
            {
                return;
            }

            EditorGUILayout.HelpBox(
                "Checked scratch cards solve the level. Unchecked scratch cards act as traps and force a retry if the player scratches them.",
                MessageType.None);

            var list = serializedConfig.FindProperty("scratchRegions");
            for (int i = 0; i < list.arraySize; i++)
            {
                if (DrawScratchCard(list, i))
                {
                    i--;
                }
            }

            EditorGUILayout.Space(4f);
            if (GUILayout.Button("+ Add Scratch Card", GUILayout.Height(28f)))
            {
                AddScratchCard(list);
            }
        }

        bool DrawScratchCard(SerializedProperty list, int index)
        {
            var element = list.GetArrayElementAtIndex(index);
            if (!scratchFoldouts.ContainsKey(index))
            {
                scratchFoldouts[index] = true;
            }

            bool enabled = element.FindPropertyRelative("enabled").boolValue;
            bool countsTowardWin = element.FindPropertyRelative("countsTowardWin").boolValue;
            string targetName = element.FindPropertyRelative("targetObjectName").stringValue;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            Rect barRect = GUILayoutUtility.GetRect(0f, 4f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(barRect, countsTowardWin ? new Color(0.2f, 0.7f, 0.2f) : new Color(0.82f, 0.3f, 0.3f));

            EditorGUILayout.BeginHorizontal();
            scratchFoldouts[index] = EditorGUILayout.Foldout(scratchFoldouts[index],
                string.IsNullOrWhiteSpace(targetName) ? $"Scratch Card {index + 1}" : $"Scratch {targetName}",
                true, EditorStyles.foldoutHeader);

            GUILayout.Label(countsTowardWin ? "SOLVES LEVEL" : "TRAP", EditorStyles.miniLabel, GUILayout.Width(86f));
            GUILayout.FlexibleSpace();

            if (SmallButton("X"))
            {
                list.DeleteArrayElementAtIndex(index);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                return true;
            }

            EditorGUILayout.EndHorizontal();

            if (scratchFoldouts[index])
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(element.FindPropertyRelative("enabled"), new GUIContent("Use This Scratch Card"));
                EditorGUILayout.PropertyField(element.FindPropertyRelative("countsTowardWin"), new GUIContent("Checked Means This Solves The Level"));
                EditorGUILayout.PropertyField(element.FindPropertyRelative("name"), new GUIContent("Card Name"));
                DrawTargetDropdown(element.FindPropertyRelative("targetObjectName"));
                EditorGUILayout.PropertyField(element.FindPropertyRelative("useTargetSpriteAsScratch"), new GUIContent("Use Target Layer Sprite As Scratch Surface"));
                if (!element.FindPropertyRelative("useTargetSpriteAsScratch").boolValue)
                {
                    EditorGUILayout.PropertyField(element.FindPropertyRelative("scratchSprite"), new GUIContent("Scratch Surface Sprite"));
                }

                EditorGUILayout.PropertyField(element.FindPropertyRelative("followTargetTransform"), new GUIContent("Follow Target Layer Position And Size"));
                if (!element.FindPropertyRelative("followTargetTransform").boolValue)
                {
                    EditorGUILayout.PropertyField(element.FindPropertyRelative("position"));
                    EditorGUILayout.PropertyField(element.FindPropertyRelative("scale"));
                }

                EditorGUILayout.PropertyField(element.FindPropertyRelative("spriteHasAlpha"), new GUIContent("Scratch Sprite Uses Alpha"));
                EditorGUILayout.Slider(element.FindPropertyRelative("cutoffValue"), 0f, 1f, new GUIContent("Scratch Progress Cutoff"));
                EditorGUI.indentLevel--;
            }

            GUI.enabled = enabled;
            EditorGUILayout.EndVertical();
            GUI.enabled = true;
            return false;
        }

        void DrawWinEffects()
        {
            foldEffects = DrawSectionHeader("WIN EFFECTS", foldEffects);
            if (!foldEffects)
            {
                return;
            }

            EditorGUILayout.BeginVertical(SectionStyle);
            EditorGUILayout.PropertyField(serializedConfig.FindProperty("includeCheckmark"), new GUIContent("Spawn Checkmark"));
            if (serializedConfig.FindProperty("includeCheckmark").boolValue)
            {
                EditorGUILayout.PropertyField(serializedConfig.FindProperty("checkmarkPosition"), new GUIContent("Checkmark Position"));
            }

            EditorGUILayout.PropertyField(serializedConfig.FindProperty("includeEmojiParticles"), new GUIContent("Spawn Emoji Particles"));
            if (serializedConfig.FindProperty("includeEmojiParticles").boolValue)
            {
                EditorGUILayout.PropertyField(serializedConfig.FindProperty("emojiPosition"), new GUIContent("Emoji Position"));
            }
            EditorGUILayout.EndVertical();
        }

        void DrawValidation()
        {
            var messages = ValidateConfig();
            if (messages.Count == 0)
            {
                return;
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.HelpBox(string.Join("\n", messages), MessageType.Warning);
        }

        void DrawGenerate()
        {
            EditorGUILayout.Space(10f);
            bool hasBlockingIssues = ValidateConfig().Any(message => message.StartsWith("[ERROR]"));
            GUI.backgroundColor = new Color(0.23f, 0.72f, 0.28f);
            EditorGUI.BeginDisabledGroup(hasBlockingIssues);
            if (GUILayout.Button("GENERATE LEVEL", GUILayout.Height(42f)))
            {
                string path = LevelGeneratorCore.GetLevelPrefabPath(serializedConfig.FindProperty("levelNumber").intValue);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null &&
                    !EditorUtility.DisplayDialog("Overwrite existing level?",
                        $"A prefab already exists at:\n{path}\n\nDo you want to overwrite it?",
                        "Overwrite", "Cancel"))
                {
                    EditorGUI.EndDisabledGroup();
                    GUI.backgroundColor = Color.white;
                    return;
                }

                if (LevelGeneratorCore.GenerateLevel(config))
                {
                    int totalLevels = LevelGeneratorCore.UpdateTotalLevels();
                    EditorUtility.DisplayDialog("Level generated",
                        $"Level {config.levelNumber} is ready.\nTotal playable levels synced to {totalLevels}.", "OK");
                }
            }
            EditorGUI.EndDisabledGroup();
            GUI.backgroundColor = Color.white;
        }

        List<string> ValidateConfig()
        {
            var issues = new List<string>();
            if (config == null)
            {
                return issues;
            }

            if (string.IsNullOrWhiteSpace(config.levelDescription))
            {
                issues.Add("[ERROR] Add the task text players should see.");
            }

            if (config.spriteObjects.Count == 0)
            {
                issues.Add("[ERROR] Add at least one sprite layer.");
            }

            var names = new HashSet<string>();
            foreach (var spriteObject in config.spriteObjects)
            {
                if (string.IsNullOrWhiteSpace(spriteObject.name))
                {
                    issues.Add("[ERROR] Every sprite layer needs a name.");
                    continue;
                }

                if (!names.Add(spriteObject.name))
                {
                    issues.Add($"[ERROR] Sprite layer name is duplicated: {spriteObject.name}");
                }

                if (!string.IsNullOrWhiteSpace(spriteObject.parentName) &&
                    config.spriteObjects.All(item => item.name != spriteObject.parentName))
                {
                    issues.Add($"[ERROR] Layer \"{spriteObject.name}\" points to a missing parent.");
                }
            }

            var enabledScratchCards = config.scratchRegions.Where(region => region.enabled).ToList();
            if (enabledScratchCards.Count == 0)
            {
                issues.Add("[ERROR] Add at least one enabled scratch card.");
            }

            if (enabledScratchCards.All(region => !region.countsTowardWin))
            {
                issues.Add("[ERROR] At least one enabled scratch card must solve the level.");
            }

            foreach (var region in enabledScratchCards)
            {
                if (string.IsNullOrWhiteSpace(region.targetObjectName) || !names.Contains(region.targetObjectName))
                {
                    issues.Add($"[ERROR] Scratch card \"{region.name}\" needs a valid target layer.");
                }

                if (!region.useTargetSpriteAsScratch && region.scratchSprite == null)
                {
                    issues.Add($"[ERROR] Scratch card \"{region.name}\" needs a scratch surface sprite.");
                }
            }

            if (!config.spriteObjects.Any(item => item.isHintTarget))
            {
                issues.Add("Hint target not selected. The level still works, but the hint button will not highlight anything.");
            }

            if (config.spriteObjects.Any(item => item.winBehavior == WinBehavior.ShowOnWin) &&
                config.spriteObjects.All(item => item.winBehavior != WinBehavior.HideOnWin))
            {
                issues.Add("You have win-only layers but nothing that hides on win. This is okay if the solved state only adds visuals.");
            }

            return issues;
        }

        bool DrawSectionHeader(string title, bool expanded)
        {
            EditorGUILayout.Space(6f);
            Rect rect = EditorGUILayout.GetControlRect(false, 24f);
            EditorGUI.DrawRect(rect, new Color(0.2f, 0.2f, 0.2f, 0.6f));
            rect.x += 6f;
            rect.width -= 6f;
            return EditorGUI.Foldout(rect, expanded, "  " + title, true, new GUIStyle(EditorStyles.foldout)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12
            });
        }

        void EnsureSerializedConfig()
        {
            if (serializedConfig == null || serializedConfig.targetObject != config)
            {
                serializedConfig = new SerializedObject(config);
            }
        }

        void AddSpriteLayer(SerializedProperty list)
        {
            list.InsertArrayElementAtIndex(list.arraySize);
            var element = list.GetArrayElementAtIndex(list.arraySize - 1);
            element.FindPropertyRelative("name").stringValue = $"Layer_{list.arraySize}";
            element.FindPropertyRelative("parentName").stringValue = "";
            element.FindPropertyRelative("tint").colorValue = Color.white;
            element.FindPropertyRelative("position").vector3Value = Vector3.zero;
            element.FindPropertyRelative("eulerAngles").vector3Value = Vector3.zero;
            element.FindPropertyRelative("scale").vector3Value = Vector3.one;
            element.FindPropertyRelative("sortingOrder").intValue = 0;
            element.FindPropertyRelative("winBehavior").enumValueIndex = (int)WinBehavior.AlwaysVisible;
            element.FindPropertyRelative("isHintTarget").boolValue = false;
            element.FindPropertyRelative("animController").objectReferenceValue = null;
            element.FindPropertyRelative("animControllerTiming").enumValueIndex = (int)AnimTiming.None;
            element.FindPropertyRelative("hasDOTween").boolValue = false;
            element.FindPropertyRelative("doTweenTiming").enumValueIndex = (int)AnimTiming.None;
        }

        void AddScratchCard(SerializedProperty list)
        {
            list.InsertArrayElementAtIndex(list.arraySize);
            var element = list.GetArrayElementAtIndex(list.arraySize - 1);
            element.FindPropertyRelative("name").stringValue = $"ScratchCard{list.arraySize}";
            element.FindPropertyRelative("enabled").boolValue = true;
            element.FindPropertyRelative("countsTowardWin").boolValue = true;
            element.FindPropertyRelative("targetObjectName").stringValue = "";
            element.FindPropertyRelative("useTargetSpriteAsScratch").boolValue = true;
            element.FindPropertyRelative("scratchSprite").objectReferenceValue = null;
            element.FindPropertyRelative("spriteHasAlpha").boolValue = true;
            element.FindPropertyRelative("followTargetTransform").boolValue = true;
            element.FindPropertyRelative("position").vector3Value = Vector3.zero;
            element.FindPropertyRelative("scale").vector3Value = Vector3.one;
            element.FindPropertyRelative("cutoffValue").floatValue = 0.33f;
        }

        void CreateScratchCardFromLayer(string layerName, SerializedProperty layerElement)
        {
            var scratchList = serializedConfig.FindProperty("scratchRegions");
            AddScratchCard(scratchList);
            var element = scratchList.GetArrayElementAtIndex(scratchList.arraySize - 1);
            element.FindPropertyRelative("name").stringValue = $"Scratch_{layerName}";
            element.FindPropertyRelative("targetObjectName").stringValue = layerName;
            element.FindPropertyRelative("useTargetSpriteAsScratch").boolValue = true;
            element.FindPropertyRelative("followTargetTransform").boolValue = true;
            element.FindPropertyRelative("countsTowardWin").boolValue = true;
            element.FindPropertyRelative("position").vector3Value = layerElement.FindPropertyRelative("position").vector3Value;
            element.FindPropertyRelative("scale").vector3Value = layerElement.FindPropertyRelative("scale").vector3Value;
        }

        void DrawParentDropdown(SerializedProperty property, int currentIndex)
        {
            var options = new List<string> { "(Level Root)" };
            var layers = serializedConfig.FindProperty("spriteObjects");
            for (int i = 0; i < currentIndex; i++)
            {
                options.Add(layers.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue);
            }

            int selectedIndex = Mathf.Max(0, options.IndexOf(property.stringValue));
            int newIndex = EditorGUILayout.Popup(new GUIContent("Parent Layer"), selectedIndex, options.Select(option => new GUIContent(option)).ToArray());
            property.stringValue = newIndex == 0 ? "" : options[newIndex];
        }

        void DrawTargetDropdown(SerializedProperty property)
        {
            var options = new List<string> { "(Choose A Layer)" };
            foreach (var spriteObject in config.spriteObjects)
            {
                options.Add(spriteObject.name);
            }

            int selectedIndex = Mathf.Max(0, options.IndexOf(property.stringValue));
            int newIndex = EditorGUILayout.Popup(new GUIContent("Scratchable Layer"), selectedIndex, options.Select(option => new GUIContent(option)).ToArray());
            property.stringValue = newIndex == 0 ? "" : options[newIndex];
        }

        void DrawMoveButtons(SerializedProperty list, int index)
        {
            if (index > 0 && SmallButton("Up"))
            {
                list.MoveArrayElement(index, index - 1);
            }

            if (index < list.arraySize - 1 && SmallButton("Dn"))
            {
                list.MoveArrayElement(index, index + 1);
            }
        }

        static bool SmallButton(string label)
        {
            return GUILayout.Button(label, GUILayout.Width(28f));
        }

        void CreateConfig()
        {
            string path = EditorUtility.SaveFilePanelInProject("Save Level Config", "LevelConfig", "asset", "");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var newConfig = ScriptableObject.CreateInstance<LevelGeneratorConfig>();
            newConfig.levelNumber = LevelGeneratorCore.GetNextAvailableLevelNumber();
            AssetDatabase.CreateAsset(newConfig, path);
            AssetDatabase.SaveAssets();
            config = newConfig;
            serializedConfig = new SerializedObject(config);
        }

        void ImportConfig()
        {
            string prefabPath = EditorUtility.OpenFilePanel("Select Level Prefab", "Assets/Resources/Levels", "prefab");
            if (string.IsNullOrEmpty(prefabPath))
            {
                return;
            }

            prefabPath = "Assets" + prefabPath.Substring(Application.dataPath.Length);
            string savePath = EditorUtility.SaveFilePanelInProject("Save Imported Config", "ImportedLevelConfig", "asset", "");
            if (string.IsNullOrEmpty(savePath))
            {
                return;
            }

            config = LevelGeneratorCore.ImportFromPrefab(prefabPath, savePath);
            serializedConfig = config != null ? new SerializedObject(config) : null;
        }

        void DrawPreviewGrid(Rect rect)
        {
            Handles.color = new Color(1f, 1f, 1f, 0.08f);
            const float step = 24f;
            for (float x = rect.x; x < rect.xMax; x += step)
            {
                Handles.DrawLine(new Vector3(x, rect.y), new Vector3(x, rect.yMax));
            }

            for (float y = rect.y; y < rect.yMax; y += step)
            {
                Handles.DrawLine(new Vector3(rect.x, y), new Vector3(rect.xMax, y));
            }
        }

        void DrawScratchPreview(Rect canvasRect, Rect contentBounds, float scale, Vector2 offset)
        {
            var transforms = BuildTransforms();
            foreach (var region in config.scratchRegions.Where(region => region.enabled))
            {
                Vector2 position = Vector2.zero;
                Vector2 size = Vector2.one;
                Color color = region.countsTowardWin ? new Color(0.25f, 0.9f, 0.35f, 0.18f) : new Color(0.95f, 0.25f, 0.25f, 0.18f);
                Color outline = region.countsTowardWin ? new Color(0.25f, 1f, 0.4f) : new Color(1f, 0.35f, 0.35f);

                PreviewTransform transform;
                SpriteObject spriteObject = config.spriteObjects.FirstOrDefault(item => item.name == region.targetObjectName);
                if (!string.IsNullOrWhiteSpace(region.targetObjectName) &&
                    transforms.TryGetValue(region.targetObjectName, out transform) &&
                    spriteObject != null)
                {
                    position = region.followTargetTransform ? transform.position : new Vector2(region.position.x, region.position.y);
                    size = ResolveSpriteSize(spriteObject.sprite, region.followTargetTransform ? transform.scale : new Vector2(region.scale.x, region.scale.y));
                }
                else if (!region.followTargetTransform)
                {
                    position = new Vector2(region.position.x, region.position.y);
                    size = new Vector2(region.scale.x, region.scale.y);
                }

                Rect worldRect = new Rect(
                    position.x - size.x * 0.5f,
                    position.y - size.y * 0.5f,
                    Mathf.Max(0.1f, size.x),
                    Mathf.Max(0.1f, size.y));

                Rect drawRect = new Rect(
                    offset.x + (worldRect.xMin - contentBounds.xMin) * scale,
                    offset.y + (contentBounds.yMax - worldRect.yMax) * scale,
                    worldRect.width * scale,
                    worldRect.height * scale);

                Handles.DrawSolidRectangleWithOutline(drawRect, color, outline);
                GUI.Label(new Rect(drawRect.x + 4f, drawRect.y + 4f, drawRect.width - 8f, 18f),
                    region.countsTowardWin ? "Correct" : "Trap",
                    EditorStyles.whiteMiniLabel);
            }
        }

        List<PreviewSprite> BuildPreviewSprites()
        {
            var transforms = BuildTransforms();
            var previewSprites = new List<PreviewSprite>();

            foreach (var spriteObject in config.spriteObjects)
            {
                bool show;
                if (previewMode == PreviewMode.Solved)
                {
                    show = spriteObject.winBehavior != WinBehavior.HideOnWin;
                }
                else
                {
                    show = spriteObject.winBehavior != WinBehavior.ShowOnWin;
                }

                if (!show)
                {
                    continue;
                }

                if (!transforms.TryGetValue(spriteObject.name, out var transform))
                {
                    continue;
                }

                Vector2 size = ResolveSpriteSize(spriteObject.sprite, transform.scale);
                previewSprites.Add(new PreviewSprite
                {
                    source = spriteObject,
                    sprite = spriteObject.sprite,
                    center = transform.position,
                    bounds = new Rect(
                        transform.position.x - size.x * 0.5f,
                        transform.position.y - size.y * 0.5f,
                        Mathf.Max(0.1f, size.x),
                        Mathf.Max(0.1f, size.y))
                });
            }

            return previewSprites;
        }

        Dictionary<string, PreviewTransform> BuildTransforms()
        {
            var transforms = new Dictionary<string, PreviewTransform>();
            foreach (var spriteObject in config.spriteObjects)
            {
                ResolveTransform(spriteObject, transforms, new HashSet<string>());
            }

            return transforms;
        }

        PreviewTransform ResolveTransform(SpriteObject spriteObject, IDictionary<string, PreviewTransform> cache, ISet<string> stack)
        {
            if (cache.TryGetValue(spriteObject.name, out var cached))
            {
                return cached;
            }

            if (!stack.Add(spriteObject.name))
            {
                return new PreviewTransform { position = Vector2.zero, scale = Vector2.one };
            }

            Vector2 localPosition = new Vector2(spriteObject.position.x, spriteObject.position.y);
            Vector2 localScale = new Vector2(spriteObject.scale.x, spriteObject.scale.y);
            PreviewTransform resolved = new PreviewTransform
            {
                position = localPosition,
                scale = localScale
            };

            if (!string.IsNullOrWhiteSpace(spriteObject.parentName))
            {
                var parent = config.spriteObjects.FirstOrDefault(item => item.name == spriteObject.parentName);
                if (parent != null)
                {
                    var parentTransform = ResolveTransform(parent, cache, stack);
                    resolved.position = parentTransform.position + Vector2.Scale(localPosition, parentTransform.scale);
                    resolved.scale = Vector2.Scale(localScale, parentTransform.scale);
                }
            }

            cache[spriteObject.name] = resolved;
            stack.Remove(spriteObject.name);
            return resolved;
        }

        static Rect CalculateBounds(IReadOnlyList<PreviewSprite> previewSprites)
        {
            float minX = previewSprites.Min(item => item.bounds.xMin);
            float minY = previewSprites.Min(item => item.bounds.yMin);
            float maxX = previewSprites.Max(item => item.bounds.xMax);
            float maxY = previewSprites.Max(item => item.bounds.yMax);

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        static Vector2 ResolveSpriteSize(Sprite sprite, Vector2 scale)
        {
            if (sprite == null)
            {
                return new Vector2(Mathf.Max(0.5f, scale.x), Mathf.Max(0.5f, scale.y));
            }

            float width = sprite.rect.width / sprite.pixelsPerUnit;
            float height = sprite.rect.height / sprite.pixelsPerUnit;
            return new Vector2(Mathf.Abs(width * scale.x), Mathf.Abs(height * scale.y));
        }

        static void DrawSprite(Rect rect, Sprite sprite, Color tint)
        {
            if (sprite == null)
            {
                return;
            }

            Texture2D texture = sprite.texture;
            Rect uv = new Rect(
                sprite.textureRect.x / texture.width,
                sprite.textureRect.y / texture.height,
                sprite.textureRect.width / texture.width,
                sprite.textureRect.height / texture.height);

            Color previousColor = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(rect, texture, uv, true);
            GUI.color = previousColor;
        }

        static void DrawCenteredLabel(Rect rect, string text)
        {
            GUI.Label(rect, text, new GUIStyle(EditorStyles.centeredGreyMiniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12
            });
        }

        static string GetWinLabel(WinBehavior behavior)
        {
            if (behavior == WinBehavior.HideOnWin)
            {
                return "HIDE ON WIN";
            }

            if (behavior == WinBehavior.ShowOnWin)
            {
                return "SHOW ON WIN";
            }

            return "ALWAYS ON";
        }
    }
}
