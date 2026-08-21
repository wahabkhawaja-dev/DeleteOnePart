using UnityEditor;
using UnityEngine;

namespace DOPLevelGen
{
    // Shared look-and-feel: big touch-friendly buttons and one colour vocabulary used
    // by both the wizard window and the Inspector.
    public static class DOPWizardUI
    {
        public static readonly Color SolverGreen = new Color(0.25f, 0.78f, 0.35f);
        public static readonly Color TrapRed = new Color(0.88f, 0.31f, 0.31f);
        public static readonly Color RevealBlue = new Color(0.35f, 0.62f, 0.92f);
        public static readonly Color NeutralGrey = new Color(0.55f, 0.55f, 0.58f);

        static GUIStyle bigButton;
        static GUIStyle title;
        static GUIStyle subtitle;
        static GUIStyle selectedRow;

        // Highlighted background for the currently selected layer row.
        public static GUIStyle SelectedRow
        {
            get
            {
                if (selectedRow == null)
                {
                    var background = new Texture2D(1, 1);
                    background.SetPixel(0, 0, new Color(0.24f, 0.38f, 0.55f, 0.55f));
                    background.Apply();
                    background.hideFlags = HideFlags.HideAndDontSave;

                    selectedRow = new GUIStyle(EditorStyles.helpBox);
                    selectedRow.normal.background = background;
                }

                return selectedRow;
            }
        }

        public static GUIStyle BigButton
        {
            get
            {
                if (bigButton == null)
                {
                    bigButton = new GUIStyle(GUI.skin.button)
                    {
                        fontSize = 12,
                        fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.MiddleCenter,
                        wordWrap = true
                    };
                }

                return bigButton;
            }
        }

        public static GUIStyle Title
        {
            get
            {
                if (title == null)
                {
                    title = new GUIStyle(EditorStyles.boldLabel)
                    {
                        fontSize = 15,
                        alignment = TextAnchor.MiddleCenter
                    };
                }

                return title;
            }
        }

        public static GUIStyle Subtitle
        {
            get
            {
                if (subtitle == null)
                {
                    subtitle = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { wordWrap = true };
                }

                return subtitle;
            }
        }

        // A chunky toggle-style button. `active` tints it solid so current state is
        // obvious without reading anything.
        public static bool RoleButton(string label, Color color, bool active, float height = 34f)
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = active ? color : Color.Lerp(color, Color.white, 0.72f);
            bool clicked = GUILayout.Button(active ? "* " + label : label, BigButton, GUILayout.Height(height));
            GUI.backgroundColor = previous;
            return clicked;
        }

        public static void Section(string heading)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(heading, EditorStyles.boldLabel);
        }
    }
}
