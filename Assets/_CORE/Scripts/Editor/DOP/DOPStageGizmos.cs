using UnityEditor;
using UnityEngine;

namespace DOPLevelGen
{
    // Always-on Scene View overlay so the whole level reads at a glance without anyone
    // opening the Inspector: green glow = erase me, red glow = trap, plus small labels
    // for win-visibility and the hint target.
    [InitializeOnLoad]
    public static class DOPStageGizmos
    {
        static readonly Color SolverColor = new Color(0.25f, 0.9f, 0.35f);
        static readonly Color TrapColor = new Color(0.95f, 0.25f, 0.25f);
        static readonly Color HintColor = new Color(1f, 0.85f, 0.2f);

        static DOPStageGizmos()
        {
            SceneView.duringSceneGui += OnSceneGUI;
        }

        static void OnSceneGUI(SceneView sceneView)
        {
            var stage = Object.FindObjectOfType<DOPLevelStage>();
            if (stage == null)
            {
                return;
            }

            var schemas = stage.GetComponentsInChildren<DOPSchema>(true);
            foreach (var schema in schemas)
            {
                DrawSchema(schema);
            }

            DrawGroupLinks(schemas);
        }

        // Dotted lines between grouped parts, so it is obvious at a glance that the two
        // eyebrows are one item and not two independent ones.
        static void DrawGroupLinks(DOPSchema[] schemas)
        {
            var groups = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<DOPSchema>>();
            foreach (var schema in schemas)
            {
                if (string.IsNullOrEmpty(schema.groupId))
                {
                    continue;
                }

                if (!groups.TryGetValue(schema.groupId, out var members))
                {
                    members = new System.Collections.Generic.List<DOPSchema>();
                    groups[schema.groupId] = members;
                }

                members.Add(schema);
            }

            foreach (var group in groups)
            {
                var members = group.Value;
                if (members.Count < 2)
                {
                    continue;
                }

                Handles.color = members[0].role == DOPRole.Trap ? TrapColor : SolverColor;
                for (int i = 0; i < members.Count - 1; i++)
                {
                    Handles.DrawDottedLine(CentreOf(members[i]), CentreOf(members[i + 1]), 4f);
                }

                DrawLabel(CentreOf(members[0]) + Vector3.up * 0.05f,
                    $"linked x{members.Count}", Handles.color);
            }
        }

        static Vector3 CentreOf(DOPSchema schema)
        {
            var renderer = schema.GetComponent<SpriteRenderer>();
            return renderer != null ? renderer.bounds.center : schema.transform.position;
        }

        static void DrawSchema(DOPSchema schema)
        {
            var renderer = schema.GetComponent<SpriteRenderer>();
            Bounds bounds = renderer != null
                ? renderer.bounds
                : new Bounds(schema.transform.position, Vector3.one * 0.5f);

            if (schema.role != DOPRole.None)
            {
                Color color = schema.role == DOPRole.Solver ? SolverColor : TrapColor;
                DrawGlow(bounds, color);
                DrawLabel(bounds.center + Vector3.up * (bounds.extents.y + 0.18f),
                    schema.role == DOPRole.Solver ? "ERASE ME" : "TRAP", color);
            }

            if (schema.winBehavior != DOPWinVisibility.AlwaysVisible)
            {
                bool hide = schema.winBehavior == DOPWinVisibility.HideOnWin;
                DrawLabel(bounds.center + Vector3.down * (bounds.extents.y + 0.18f),
                    hide ? "hides on win" : "appears on win",
                    hide ? new Color(0.8f, 0.8f, 0.8f) : new Color(0.5f, 0.8f, 1f));
            }

            if (schema.isHintTarget)
            {
                Handles.color = HintColor;
                Handles.DrawWireDisc(bounds.center, Vector3.forward, 0.18f);
                Handles.DrawWireDisc(bounds.center, Vector3.forward, 0.24f);
            }
        }

        // Translucent fill plus a bright outline reads much better against busy art than
        // a plain wire box.
        static void DrawGlow(Bounds bounds, Color color)
        {
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            var corners = new[]
            {
                new Vector3(min.x, min.y, 0f),
                new Vector3(min.x, max.y, 0f),
                new Vector3(max.x, max.y, 0f),
                new Vector3(max.x, min.y, 0f)
            };

            Handles.color = new Color(color.r, color.g, color.b, 0.12f);
            Handles.DrawAAConvexPolygon(corners);

            Handles.color = color;
            Handles.DrawAAPolyLine(3f, corners[0], corners[1], corners[2], corners[3], corners[0]);
        }

        static void DrawLabel(Vector3 position, string text, Color color)
        {
            var style = new GUIStyle(EditorStyles.miniBoldLabel) { normal = { textColor = color } };
            Handles.Label(position, text, style);
        }
    }
}
