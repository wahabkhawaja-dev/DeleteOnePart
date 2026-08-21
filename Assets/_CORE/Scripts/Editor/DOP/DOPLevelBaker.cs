using System.Collections.Generic;
using System.IO;
using System.Linq;
using DG.Tweening;
using ScratchCardAsset;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DOPLevelGen
{
    // Refactor of the old LevelGeneratorCore: bakes a live DOPLevelStage scene hierarchy
    // into a playable Level_{N} prefab. No config asset, no string-based parenting, no
    // SerializedObject reflection for ScratchCardAsset components (their fields are
    // public, so the baker just assigns them).
    public static class DOPLevelBaker
    {
        const string LevelsDir = "Assets/Resources/Levels";
        const string CheckPrefabPath = "Assets/_CORE/Prefabs/Small check.prefab";
        const string EmojiPrefabPath = "Assets/_CORE/Particles/Emoji/Prefabs/Hapy_Emoji_Particles.prefab";
        const string BrushTexturePath = "Assets/ScratchCard/Demo/Textures/Brush_Glow2.png";
        const string SplashScenePath = "Assets/_CORE/Scenes/Splash.unity";

        public static List<string> Validate(DOPLevelStage stage)
        {
            var issues = new List<string>();
            if (stage == null)
            {
                return issues;
            }

            if (string.IsNullOrWhiteSpace(stage.taskText))
            {
                issues.Add("[ERROR] Tell the player what to do - fill in the task text at the top.");
            }

            var schemas = stage.GetComponentsInChildren<DOPSchema>(true);
            if (!schemas.Any(schema => schema.role == DOPRole.Solver))
            {
                issues.Add("[ERROR] Pick the item the player must erase (select a sprite, then 'Make this the item to erase').");
            }

            foreach (var schema in schemas.Where(schema => schema.role != DOPRole.None))
            {
                if (schema.GetComponent<SpriteRenderer>() == null && schema.overrideScratchSprite == null)
                {
                    issues.Add($"[ERROR] \"{schema.name}\" is erasable but has no sprite on it.");
                }
            }

            if (!schemas.Any(schema => schema.isHintTarget))
            {
                issues.Add("[WARN] No hint chosen. The level works, but the hint button will not highlight anything.");
            }

            // A group split across solver and trap would be scored two different ways.
            foreach (var group in schemas
                         .Where(schema => !string.IsNullOrEmpty(schema.groupId))
                         .GroupBy(schema => schema.groupId))
            {
                if (group.Select(schema => schema.role).Distinct().Count() > 1)
                {
                    issues.Add($"[ERROR] Group \"{group.Key}\" mixes erase-me and trap parts. Pick one for the whole group.");
                }
            }

            return issues;
        }

        public static bool HasBlockingIssues(DOPLevelStage stage)
        {
            return Validate(stage).Any(message => message.StartsWith("[ERROR]"));
        }

        public static bool Bake(DOPLevelStage stage)
        {
            if (HasBlockingIssues(stage))
            {
                Debug.LogError("[DOPLevelBaker] Cannot bake, validation errors present.");
                return false;
            }

            // Never bake a temporary erase-preview texture into a shipped prefab.
            DOPEraseSimulator.ResetAll();

            EnsureLevelFolder();
            string prefabPath = GetLevelPrefabPath(stage.levelNumber);

            // Bake a disposable clone so the live scene stage is left untouched — the
            // Wizard decides separately (with confirmation) whether to delete it after.
            var clone = Object.Instantiate(stage.gameObject);
            clone.name = $"Level_{stage.levelNumber}";

            try
            {
                var clonedStage = clone.GetComponent<DOPLevelStage>();
                var levelManager = clone.GetComponent<Level_Manager>();
                if (levelManager == null)
                {
                    levelManager = clone.AddComponent<Level_Manager>();
                }

                WireLevel(clone, clonedStage, levelManager);
                StripAuthoringComponents(clone);

                PrefabUtility.SaveAsPrefabAsset(clone, prefabPath);
                Debug.Log($"[DOPLevelBaker] Saved level prefab: {prefabPath}");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }
        }

        static void WireLevel(GameObject clone, DOPLevelStage stage, Level_Manager levelManager)
        {
            var brushTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(BrushTexturePath);
            var maskShader = Shader.Find("ScratchCard/Mask");
            var brushShader = Shader.Find("ScratchCard/Brush");
            var progressShader = Shader.Find("ScratchCard/MaskProgress");
            var cutoffShader = Shader.Find("ScratchCard/MaskProgressCutOff");

            var startObjects = new List<GameObject>();
            var completeObjects = new List<GameObject>();
            var startTweens = new List<DOTweenAnimation>();
            var startAnimators = new List<Animator>();
            var completeTweens = new List<DOTweenAnimation>();
            var completeAnimators = new List<Animator>();
            var levelData = new List<LevelData>();
            SpriteRenderer hintTarget = null;

            foreach (var schema in clone.GetComponentsInChildren<DOPSchema>(true))
            {
                var target = schema.gameObject;

                switch (schema.winBehavior)
                {
                    case DOPWinVisibility.HideOnWin:
                        target.SetActive(true);
                        startObjects.Add(target);
                        CollectAnim(target, startTweens, startAnimators);
                        break;
                    case DOPWinVisibility.ShowOnWin:
                        target.SetActive(false);
                        completeObjects.Add(target);
                        CollectAnim(target, completeTweens, completeAnimators);
                        break;
                    default:
                        target.SetActive(true);
                        break;
                }

                if (schema.isHintTarget)
                {
                    hintTarget = target.GetComponent<SpriteRenderer>();
                }

                if (schema.role == DOPRole.None)
                {
                    continue;
                }

                var manager = BuildScratchCard(clone.transform, target, schema, brushTexture, maskShader, brushShader, progressShader, cutoffShader);
                levelData.Add(new LevelData
                {
                    ScratchCardManager = manager,
                    CardType = schema.role == DOPRole.Solver ? CardType.complete : CardType.fail,
                    // Carried through so Level_Manager can score multi-part items as one.
                    groupId = schema.groupId
                });
            }

            AddWinEffect(stage.spawnCheckmark, CheckPrefabPath, stage.checkmarkPosition, clone.transform, completeObjects, zeroScale: true);
            AddWinEffect(stage.spawnEmojiParticles, EmojiPrefabPath, stage.emojiPosition, clone.transform, completeObjects, zeroScale: false);

            levelManager.levelDescription = stage.taskText;
            levelManager.progressLimit = stage.globalProgressLimit;
            levelManager.levelData = levelData.ToArray();
            levelManager.objs_start = startObjects.ToArray();
            levelManager.objs_complete = completeObjects.ToArray();
            levelManager.s_ainmItems = new AnimationData { tweenAnim = startTweens.ToArray(), animator = startAnimators.ToArray() };
            levelManager.c_ainmItems = new AnimationData { tweenAnim = completeTweens.ToArray(), animator = completeAnimators.ToArray() };
            levelManager.itemForHint = hintTarget;
        }

        static ScratchCardManager BuildScratchCard(Transform parent, GameObject target, DOPSchema schema,
            Texture2D brushTexture, Shader maskShader, Shader brushShader, Shader progressShader, Shader cutoffShader)
        {
            var targetRenderer = target.GetComponent<SpriteRenderer>();
            Sprite scratchSprite = schema.overrideScratchSprite != null ? schema.overrideScratchSprite : targetRenderer.sprite;

            var managerObject = new GameObject($"Scratch_{target.name}");
            managerObject.transform.SetParent(parent, false);
            managerObject.transform.position = target.transform.position;

            var manager = managerObject.AddComponent<ScratchCardManager>();
            var cardObject = new GameObject("Scratch Card");
            cardObject.transform.SetParent(managerObject.transform, false);

            var card = cardObject.AddComponent<ScratchCard>();
            var progress = cardObject.AddComponent<EraseProgress>();

            manager.RenderType = ScratchCardManager.ScratchCardRenderType.SpriteRenderer;
            manager.ScratchSurfaceSprite = scratchSprite;
            manager.ScratchSurfaceSpriteHasAlpha = true;
            manager.MaskProgressCutOffValue = schema.cutoffValue;
            manager.EraseTexture = brushTexture;
            manager.EraseTextureScale = new Vector2(0.5f, 0.5f);
            manager.InputEnabled = true;
            manager.Card = card;
            manager.Mode = ScratchCard.ScratchMode.Erase;
            manager.Progress = progress;
            manager.SpriteCard = target;
            manager.MaskShader = maskShader;
            manager.BrushShader = brushShader;
            manager.MaskProgressShader = progressShader;
            manager.MaskProgressCutOffShader = cutoffShader;

            card.Mode = ScratchCard.ScratchMode.Erase;
            card.BrushScale = new Vector2(0.5f, 0.5f);
            card.InputEnabled = true;

            progress.Card = card;

            return manager;
        }

        static void CollectAnim(GameObject go, List<DOTweenAnimation> tweens, List<Animator> animators)
        {
            var tween = go.GetComponent<DOTweenAnimation>();
            if (tween != null)
            {
                tweens.Add(tween);
            }

            var animator = go.GetComponent<Animator>();
            if (animator != null)
            {
                animators.Add(animator);
            }
        }

        static void AddWinEffect(bool enabled, string prefabPath, Vector3 localPosition, Transform parent,
            List<GameObject> completeObjects, bool zeroScale)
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
            if (zeroScale)
            {
                instance.transform.localScale = Vector3.zero;
            }

            instance.SetActive(false);
            completeObjects.Add(instance);
        }

        static void StripAuthoringComponents(GameObject clone)
        {
            foreach (var schema in clone.GetComponentsInChildren<DOPSchema>(true))
            {
                Object.DestroyImmediate(schema);
            }

            var stage = clone.GetComponent<DOPLevelStage>();
            if (stage != null)
            {
                Object.DestroyImmediate(stage);
            }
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
            Scene splashScene = default;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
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

            Debug.Log($"[DOPLevelBaker] totalLevels synced to {totalLevels}");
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
    }
}
