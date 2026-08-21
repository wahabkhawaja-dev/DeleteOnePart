using UnityEditor;
using UnityEngine;

namespace DOPLevelGen
{
    // Deliberately NOT a raw property list. If a designer ever ends up looking at this
    // component, they get the same plain-English buttons the wizard shows.
    [CustomEditor(typeof(DOPSchema))]
    [CanEditMultipleObjects]
    public class DOPSchemaEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var schema = (DOPSchema)target;
            var selection = new[] { schema.gameObject };

            EditorGUILayout.HelpBox(DOPAuthoring.DescribeState(schema), MessageType.Info);

            if (DOPWizardUI.RoleButton("ERASE ME (Solver)", DOPWizardUI.SolverGreen, schema.role == DOPRole.Solver))
            {
                DOPAuthoring.MakeSolver(selection);
            }

            if (DOPWizardUI.RoleButton("TRAP (don't erase)", DOPWizardUI.TrapRed, schema.role == DOPRole.Trap))
            {
                DOPAuthoring.MakeTrap(selection);
            }

            if (DOPWizardUI.RoleButton("Hide when level is won", DOPWizardUI.NeutralGrey,
                    schema.winBehavior == DOPWinVisibility.HideOnWin))
            {
                DOPAuthoring.SetWinVisibility(selection, DOPWinVisibility.HideOnWin);
            }

            if (DOPWizardUI.RoleButton("Show when level is won", DOPWizardUI.RevealBlue,
                    schema.winBehavior == DOPWinVisibility.ShowOnWin))
            {
                DOPAuthoring.SetWinVisibility(selection, DOPWinVisibility.ShowOnWin);
            }

            EditorGUILayout.Space(6f);
            if (GUILayout.Button("Open DOP Level Wizard"))
            {
                EditorApplication.ExecuteMenuItem("Tools/DOP Level Wizard");
            }

            EditorGUILayout.Space(6f);
            showAdvanced = EditorGUILayout.Foldout(showAdvanced, "Advanced", true);
            if (showAdvanced)
            {
                EditorGUILayout.LabelField("Group", string.IsNullOrEmpty(schema.groupId) ? "(stands alone)" : schema.groupId);

                EditorGUI.BeginChangeCheck();
                float cutoff = EditorGUILayout.Slider(
                    new GUIContent("Surface alpha cutoff",
                        "Which pixels of this sprite count as scratchable surface. This is NOT the win threshold - that is set on the level itself."),
                    schema.cutoffValue, 0.01f, 1f);
                if (EditorGUI.EndChangeCheck())
                {
                    DOPAuthoring.SetCutoff(selection, cutoff);
                }

                EditorGUI.BeginChangeCheck();
                var overrideSprite = (Sprite)EditorGUILayout.ObjectField("Override scratch sprite",
                    schema.overrideScratchSprite, typeof(Sprite), false);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(schema, "Set Override Sprite");
                    schema.overrideScratchSprite = overrideSprite;
                    EditorUtility.SetDirty(schema);
                }
            }
        }

        static bool showAdvanced;
    }

    // Same treatment for the stage root.
    [CustomEditor(typeof(DOPLevelStage))]
    public class DOPLevelStageEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var stage = (DOPLevelStage)target;
            EditorGUILayout.HelpBox(
                $"Level {stage.levelNumber} is being designed.\n\nUse the DOP Level Wizard window to edit this level - you should not need anything in here.",
                MessageType.Info);

            if (GUILayout.Button("Open DOP Level Wizard", GUILayout.Height(30f)))
            {
                EditorApplication.ExecuteMenuItem("Tools/DOP Level Wizard");
            }

            EditorGUILayout.Space(8f);
            showAdvanced = EditorGUILayout.Foldout(showAdvanced, "Advanced (win effect positions)", true);
            if (showAdvanced)
            {
                DrawDefaultInspector();
            }
        }

        static bool showAdvanced;
    }
}
