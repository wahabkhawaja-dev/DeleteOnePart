using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DOPLevelGen
{
    // Tools -> DOP Level Wizard.
    //
    // The single command deck for building a level. Everything here works on the whole
    // selection, and draw order is managed by a layer list rather than by typing
    // sorting-order numbers.
    public class DOPLevelWizardWindow : EditorWindow
    {
        DOPLevelStage stage;
        Vector2 scroll;
        int dropFolderIndex = 2;      // defaults to Scratchable_Items
        bool previewWonState;
        bool showLayers = true;
        int pendingLevelNumber = 1;

        [MenuItem("Tools/DOP Level Wizard")]
        static void Open()
        {
            GetWindow<DOPLevelWizardWindow>("DOP Level Wizard").minSize = new Vector2(380f, 560f);
        }

        void OnEnable()
        {
            FindStage();
            pendingLevelNumber = DOPLevelBaker.GetNextAvailableLevelNumber();
        }

        void OnFocus() => FindStage();
        void OnSelectionChange() => Repaint();

        void OnHierarchyChange()
        {
            FindStage();
            Repaint();
        }

        void OnDestroy()
        {
            DOPEraseSimulator.SetActive(false);
        }

        void FindStage()
        {
            stage = FindObjectOfType<DOPLevelStage>();
        }

        // Only sprites that belong to this level, so stray scene objects are ignored.
        List<GameObject> SelectedSprites()
        {
            if (stage == null)
            {
                return new List<GameObject>();
            }

            return Selection.gameObjects
                .Where(go => go.transform.IsChildOf(stage.transform) && go.GetComponent<SpriteRenderer>() != null)
                .ToList();
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            if (stage == null)
            {
                DrawEmptyState();
            }
            else
            {
                DrawHeader();
                DrawDropZone();
                DrawLayerList();
                DrawSelectionPanel();
                DrawTestDrive();
                DrawValidation();
                DrawSaveBar();
            }

            EditorGUILayout.EndScrollView();
        }

        // ------------------------------------------------------------------
        // Empty state
        // ------------------------------------------------------------------

        void DrawEmptyState()
        {
            GUILayout.Space(40f);
            EditorGUILayout.LabelField("DOP Level Wizard", DOPWizardUI.Title);
            EditorGUILayout.LabelField("Build a Delete One Part level without touching a single component.",
                DOPWizardUI.Subtitle);
            GUILayout.Space(30f);

            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = DOPWizardUI.SolverGreen;
            if (GUILayout.Button("+  CREATE NEW BLANK LEVEL", DOPWizardUI.BigButton, GUILayout.Height(64f)))
            {
                CreateBlankLevel();
            }
            GUI.backgroundColor = previous;

            GUILayout.Space(14f);
            EditorGUILayout.LabelField($"Next free level number: {pendingLevelNumber}", DOPWizardUI.Subtitle);
        }

        void CreateBlankLevel()
        {
            pendingLevelNumber = DOPLevelBaker.GetNextAvailableLevelNumber();

            var stageObject = new GameObject("Level_Stage");
            Undo.RegisterCreatedObjectUndo(stageObject, "Create DOP Level");

            var created = stageObject.AddComponent<DOPLevelStage>();
            created.levelNumber = pendingLevelNumber;
            created.taskText = "";

            foreach (string folderName in DOPLevelStage.FolderNames)
            {
                var folder = new GameObject(folderName);
                folder.transform.SetParent(stageObject.transform, false);
            }

            stage = created;
            Selection.activeGameObject = stageObject;
            FrameStage();
        }

        void FrameStage()
        {
            var sceneView = SceneView.lastActiveSceneView;
            if (sceneView == null)
            {
                return;
            }

            sceneView.in2DMode = true;
            sceneView.LookAt(Vector3.zero, Quaternion.identity, 6f);
            sceneView.Repaint();
        }

        // ------------------------------------------------------------------
        // Header
        // ------------------------------------------------------------------

        void DrawHeader()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField($"Level {stage.levelNumber}", DOPWizardUI.Title);

            EditorGUI.BeginChangeCheck();
            string taskText = EditorGUILayout.TextField("What must the player do?", stage.taskText);
            float limit = EditorGUILayout.Slider("How much to erase to win", stage.globalProgressLimit, 0.1f, 1f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(stage, "Edit Level Settings");
                stage.taskText = taskText;
                stage.globalProgressLimit = limit;
                EditorUtility.SetDirty(stage);
            }

            if (string.IsNullOrWhiteSpace(stage.taskText))
            {
                EditorGUILayout.LabelField("e.g. \"Take off his shades\"", DOPWizardUI.Subtitle);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Focus Scene"))
            {
                FrameStage();
            }

            if (GUILayout.Button("Discard This Level"))
            {
                if (EditorUtility.DisplayDialog("Discard level?",
                        "This deletes the unsaved level stage from the scene. Baked prefabs are not affected.",
                        "Discard", "Keep"))
                {
                    DOPEraseSimulator.SetActive(false);
                    Undo.DestroyObjectImmediate(stage.gameObject);
                    stage = null;
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------
        // 1. Artwork drop zone
        // ------------------------------------------------------------------

        void DrawDropZone()
        {
            if (stage == null)
            {
                return;
            }

            DOPWizardUI.Section("1. Add your artwork");

            dropFolderIndex = EditorGUILayout.Popup("Put sprites in",
                dropFolderIndex,
                DOPLevelStage.FolderNames.Select((name, i) => $"{name}  ({DOPLevelStage.FolderHints[i]})").ToArray());

            Rect dropRect = GUILayoutUtility.GetRect(0f, 60f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(dropRect, new Color(0.22f, 0.22f, 0.24f));

            var boxStyle = new GUIStyle(EditorStyles.helpBox)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                wordWrap = true
            };
            GUI.Box(dropRect, "Drag sprites or a sprite sheet here\n(dropped in order, stacked at centre)", boxStyle);

            var evt = Event.current;
            if (dropRect.Contains(evt.mousePosition))
            {
                if (evt.type == EventType.DragUpdated)
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    evt.Use();
                }
                else if (evt.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    AddSprites(ExtractSprites(DragAndDrop.objectReferences));
                    evt.Use();
                }
            }
        }

        static List<Sprite> ExtractSprites(Object[] dropped)
        {
            var sprites = new List<Sprite>();
            foreach (var item in dropped)
            {
                if (item is Sprite sprite)
                {
                    sprites.Add(sprite);
                    continue;
                }

                if (item is Texture2D texture)
                {
                    string path = AssetDatabase.GetAssetPath(texture);
                    sprites.AddRange(AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>());
                }
            }

            return sprites;
        }

        void AddSprites(List<Sprite> sprites)
        {
            if (sprites.Count == 0 || stage == null)
            {
                return;
            }

            Transform folder = stage.transform.Find(DOPLevelStage.FolderNames[dropFolderIndex]);
            if (folder == null)
            {
                folder = new GameObject(DOPLevelStage.FolderNames[dropFolderIndex]).transform;
                folder.SetParent(stage.transform, false);
            }

            // DOP art is exported from one shared canvas, so sprites belong stacked at
            // the centre. Draw order is fixed up afterwards by the layer list.
            var created = new List<GameObject>();
            foreach (var sprite in sprites)
            {
                var go = new GameObject(sprite.name);
                go.transform.SetParent(folder, false);
                go.transform.localPosition = Vector3.zero;
                go.AddComponent<SpriteRenderer>().sprite = sprite;
                Undo.RegisterCreatedObjectUndo(go, "Add Sprite");
                created.Add(go);
            }

            // New art goes behind nothing in particular: append it to the back of the
            // existing stack, preserving whatever order already existed.
            var layers = DOPAuthoring.GetLayers(stage);
            var newRenderers = created.Select(go => go.GetComponent<SpriteRenderer>()).ToList();
            layers.RemoveAll(renderer => newRenderers.Contains(renderer));
            layers.AddRange(newRenderers);
            DOPAuthoring.ApplyDrawOrder(layers);

            Selection.objects = created.Cast<Object>().ToArray();
            SceneView.RepaintAll();
        }

        // ------------------------------------------------------------------
        // 2. Layer assembly - replaces typing sorting orders by hand
        // ------------------------------------------------------------------

        void DrawLayerList()
        {
            var layers = DOPAuthoring.GetLayers(stage);

            DOPWizardUI.Section($"2. Layer order  ({layers.Count} sprites, front to back)");

            EditorGUILayout.BeginHorizontal();
            showLayers = EditorGUILayout.ToggleLeft(showLayers ? "Hide list" : "Show list", showLayers, GUILayout.Width(90f));
            if (GUILayout.Button("Stack All At Centre"))
            {
                if (EditorUtility.DisplayDialog("Stack all sprites?",
                        "Moves every sprite in this level to the centre. Use this when your art is exported from one shared canvas.",
                        "Stack", "Cancel"))
                {
                    DOPAuthoring.StackAtCentre(stage);
                }
            }

            if (GUILayout.Button("Fix Draw Order"))
            {
                DOPAuthoring.ApplyDrawOrder(layers);
            }
            EditorGUILayout.EndHorizontal();

            if (!showLayers || layers.Count == 0)
            {
                return;
            }

            for (int i = 0; i < layers.Count; i++)
            {
                DrawLayerRow(layers, i);
            }
        }

        void DrawLayerRow(List<SpriteRenderer> layers, int index)
        {
            var renderer = layers[index];
            if (renderer == null)
            {
                return;
            }

            var schema = renderer.GetComponent<DOPSchema>();
            bool selected = Selection.gameObjects.Contains(renderer.gameObject);

            EditorGUILayout.BeginHorizontal(selected ? DOPWizardUI.SelectedRow : EditorStyles.helpBox);

            // Colour chip showing the role at a glance.
            Rect chip = GUILayoutUtility.GetRect(6f, 18f, GUILayout.Width(6f));
            if (schema != null && schema.role != DOPRole.None)
            {
                EditorGUI.DrawRect(chip, schema.role == DOPRole.Solver ? DOPWizardUI.SolverGreen : DOPWizardUI.TrapRed);
            }

            var preview = AssetPreview.GetAssetPreview(renderer.sprite);
            if (preview != null)
            {
                GUILayout.Label(preview, GUILayout.Width(26f), GUILayout.Height(26f));
            }
            else
            {
                GUILayout.Space(30f);
            }

            string suffix = schema != null && !string.IsNullOrEmpty(schema.groupId) ? "  [grouped]" : "";
            if (GUILayout.Button(renderer.gameObject.name + suffix, EditorStyles.label))
            {
                Selection.activeGameObject = renderer.gameObject;
            }

            // Visibility toggle doubles as the win-behaviour indicator.
            if (schema != null && schema.winBehavior == DOPWinVisibility.ShowOnWin)
            {
                GUILayout.Label("on win", EditorStyles.miniLabel, GUILayout.Width(44f));
            }
            else if (schema != null && schema.winBehavior == DOPWinVisibility.HideOnWin)
            {
                GUILayout.Label("hides", EditorStyles.miniLabel, GUILayout.Width(44f));
            }
            else
            {
                GUILayout.Space(48f);
            }

            EditorGUI.BeginDisabledGroup(index == 0);
            if (GUILayout.Button("^", GUILayout.Width(24f)))
            {
                DOPAuthoring.MoveLayer(stage, renderer, -1);
            }
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(index == layers.Count - 1);
            if (GUILayout.Button("v", GUILayout.Width(24f)))
            {
                DOPAuthoring.MoveLayer(stage, renderer, 1);
            }
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------
        // 3. Tagging - works on the whole selection
        // ------------------------------------------------------------------

        void DrawSelectionPanel()
        {
            DOPWizardUI.Section("3. Select sprites, then say what they do");

            var selected = SelectedSprites();
            if (selected.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Click a sprite in the Scene View or the list above. Ctrl+click to pick several - two eyebrows, both lenses - and they will be treated as ONE item.",
                    MessageType.Info);
                return;
            }

            var schemas = selected.Select(go => go.GetComponent<DOPSchema>()).ToList();
            var first = schemas.FirstOrDefault(schema => schema != null);

            EditorGUILayout.LabelField(selected.Count == 1
                ? $"Selected:  {selected[0].name}"
                : $"Selected:  {selected.Count} sprites", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(selected.Count == 1
                ? DOPAuthoring.DescribeState(first)
                : "They will be grouped and scored as one item.", DOPWizardUI.Subtitle);
            EditorGUILayout.Space(4f);

            bool allSolver = schemas.All(schema => schema != null && schema.role == DOPRole.Solver);
            bool allTrap = schemas.All(schema => schema != null && schema.role == DOPRole.Trap);
            bool allHide = schemas.All(schema => schema != null && schema.winBehavior == DOPWinVisibility.HideOnWin);
            bool allShow = schemas.All(schema => schema != null && schema.winBehavior == DOPWinVisibility.ShowOnWin);

            if (DOPWizardUI.RoleButton("MAKE THIS THE ITEM TO ERASE", DOPWizardUI.SolverGreen, allSolver, 38f))
            {
                DOPAuthoring.MakeSolver(selected);
            }

            if (DOPWizardUI.RoleButton("MAKE THIS A TRAP (don't erase this)", DOPWizardUI.TrapRed, allTrap, 38f))
            {
                DOPAuthoring.MakeTrap(selected);
            }

            if (DOPWizardUI.RoleButton("HIDE THIS WHEN LEVEL IS WON", DOPWizardUI.NeutralGrey, allHide, 38f))
            {
                DOPAuthoring.SetWinVisibility(selected, DOPWinVisibility.HideOnWin);
            }

            if (DOPWizardUI.RoleButton("SHOW THIS WHEN LEVEL IS WON", DOPWizardUI.RevealBlue, allShow, 38f))
            {
                DOPAuthoring.SetWinVisibility(selected, DOPWinVisibility.ShowOnWin);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(selected.Count < 2);
            if (GUILayout.Button("Group As One Item"))
            {
                DOPAuthoring.GroupSelection(selected);
            }
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(!schemas.Any(schema => schema != null && !string.IsNullOrEmpty(schema.groupId)));
            if (GUILayout.Button("Ungroup"))
            {
                DOPAuthoring.UngroupSelection(selected);
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(selected.Count != 1);
            if (GUILayout.Button(first != null && first.isHintTarget ? "* Is The Hint" : "Use As Hint"))
            {
                DOPAuthoring.SetHintTarget(selected[0]);
            }
            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("Reset To Plain Scenery"))
            {
                DOPAuthoring.ClearRole(selected);
            }
            EditorGUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------
        // 4. Test drive
        // ------------------------------------------------------------------

        void DrawTestDrive()
        {
            DOPWizardUI.Section("4. Try it out");

            bool active = DOPEraseSimulator.Active;
            if (DOPWizardUI.RoleButton(active ? "TEST ERASE IS ON - click to stop & reset" : "TEST ERASE IN SCENE",
                    DOPWizardUI.RevealBlue, active, 36f))
            {
                DOPEraseSimulator.SetActive(!active);
                if (DOPEraseSimulator.Active)
                {
                    previewWonState = false;
                    ApplyWonPreview(false);
                }
            }

            if (active)
            {
                DOPEraseSimulator.BrushRadius = EditorGUILayout.Slider("Brush size", DOPEraseSimulator.BrushRadius, 0.1f, 1.5f);
                EditorGUILayout.HelpBox("Drag over your erasable items. Grouped parts show a combined score. Nothing is saved.",
                    MessageType.None);
            }

            EditorGUI.BeginChangeCheck();
            bool won = GUILayout.Toggle(previewWonState, "Preview the WON state", DOPWizardUI.BigButton, GUILayout.Height(28f));
            if (EditorGUI.EndChangeCheck())
            {
                previewWonState = won;
                ApplyWonPreview(won);
            }
        }

        void ApplyWonPreview(bool won)
        {
            if (stage == null)
            {
                return;
            }

            foreach (var schema in stage.GetComponentsInChildren<DOPSchema>(true))
            {
                if (schema.winBehavior == DOPWinVisibility.HideOnWin)
                {
                    schema.gameObject.SetActive(!won);
                }
                else if (schema.winBehavior == DOPWinVisibility.ShowOnWin)
                {
                    schema.gameObject.SetActive(won);
                }
            }

            SceneView.RepaintAll();
        }

        // ------------------------------------------------------------------
        // Validation + save
        // ------------------------------------------------------------------

        void DrawValidation()
        {
            var messages = DOPLevelBaker.Validate(stage);
            if (messages.Count == 0)
            {
                return;
            }

            EditorGUILayout.Space(8f);
            foreach (string message in messages)
            {
                bool isError = message.StartsWith("[ERROR]");
                string text = message.Substring(message.IndexOf(']') + 1).Trim();
                EditorGUILayout.HelpBox(text, isError ? MessageType.Error : MessageType.Warning);
            }
        }

        void DrawSaveBar()
        {
            EditorGUILayout.Space(10f);
            bool blocked = DOPLevelBaker.HasBlockingIssues(stage);

            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = blocked ? Color.gray : DOPWizardUI.SolverGreen;
            EditorGUI.BeginDisabledGroup(blocked);
            if (GUILayout.Button("SAVE LEVEL & NEXT", DOPWizardUI.BigButton, GUILayout.Height(48f)))
            {
                SaveAndAdvance();
            }
            EditorGUI.EndDisabledGroup();
            GUI.backgroundColor = previous;
            EditorGUILayout.Space(10f);
        }

        void SaveAndAdvance()
        {
            DOPEraseSimulator.SetActive(false);
            previewWonState = false;
            ApplyWonPreview(false);

            string path = DOPLevelBaker.GetLevelPrefabPath(stage.levelNumber);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null &&
                !EditorUtility.DisplayDialog("Overwrite existing level?",
                    $"A level already exists at:\n{path}\n\nOverwrite it?", "Overwrite", "Cancel"))
            {
                return;
            }

            if (!DOPLevelBaker.Bake(stage))
            {
                return;
            }

            DOPLevelBaker.UpdateTotalLevels();

            Undo.DestroyObjectImmediate(stage.gameObject);
            stage = null;
            CreateBlankLevel();

            ShowNotification(new GUIContent($"Saved! Now building level {stage.levelNumber}"));
        }
    }
}
