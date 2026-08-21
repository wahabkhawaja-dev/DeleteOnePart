using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DOPLevelGen
{
    // Every verb a designer can apply to sprites, in one place so the wizard and the
    // Inspector can never drift apart. Everything works on a SET of objects, because
    // one-at-a-time tagging was the biggest time sink in the old flow.
    public static class DOPAuthoring
    {
        public static DOPSchema EnsureSchema(GameObject go)
        {
            var schema = go.GetComponent<DOPSchema>();
            if (schema == null)
            {
                schema = Undo.AddComponent<DOPSchema>(go);
            }

            return schema;
        }

        // Marking several sprites at once automatically groups them, because that is
        // almost always what selecting two eyebrows and hitting "trap" means.
        public static void MakeSolver(IReadOnlyList<GameObject> objects)
        {
            ApplyRole(objects, DOPRole.Solver, DOPWinVisibility.HideOnWin);
        }

        public static void MakeTrap(IReadOnlyList<GameObject> objects)
        {
            ApplyRole(objects, DOPRole.Trap, DOPWinVisibility.AlwaysVisible);
        }

        static void ApplyRole(IReadOnlyList<GameObject> objects, DOPRole role, DOPWinVisibility visibility)
        {
            if (objects.Count == 0)
            {
                return;
            }

            string groupId = objects.Count > 1 ? NewGroupId(objects) : "";

            foreach (var go in objects)
            {
                var schema = EnsureSchema(go);
                Undo.RecordObject(schema, "Set Role");
                schema.role = role;
                schema.winBehavior = visibility;
                schema.groupId = groupId;
                Touch(schema);
            }
        }

        public static void SetWinVisibility(IReadOnlyList<GameObject> objects, DOPWinVisibility visibility)
        {
            foreach (var go in objects)
            {
                var schema = EnsureSchema(go);
                Undo.RecordObject(schema, "Set Win Visibility");
                schema.winBehavior = visibility;
                Touch(schema);
            }
        }

        // Bind a selection into one logical item without changing what it does.
        public static void GroupSelection(IReadOnlyList<GameObject> objects)
        {
            if (objects.Count < 2)
            {
                return;
            }

            string groupId = NewGroupId(objects);

            // If any member already has a role, the whole group adopts it so the group
            // cannot be half solver and half trap.
            DOPRole role = objects
                .Select(go => go.GetComponent<DOPSchema>())
                .Where(schema => schema != null && schema.role != DOPRole.None)
                .Select(schema => schema.role)
                .DefaultIfEmpty(DOPRole.Solver)
                .First();

            foreach (var go in objects)
            {
                var schema = EnsureSchema(go);
                Undo.RecordObject(schema, "Group Items");
                schema.groupId = groupId;
                schema.role = role;
                if (role == DOPRole.Solver)
                {
                    schema.winBehavior = DOPWinVisibility.HideOnWin;
                }
                Touch(schema);
            }
        }

        public static void UngroupSelection(IReadOnlyList<GameObject> objects)
        {
            foreach (var go in objects)
            {
                var schema = go.GetComponent<DOPSchema>();
                if (schema == null || string.IsNullOrEmpty(schema.groupId))
                {
                    continue;
                }

                Undo.RecordObject(schema, "Ungroup Items");
                schema.groupId = "";
                Touch(schema);
            }
        }

        static string NewGroupId(IReadOnlyList<GameObject> objects)
        {
            // Readable rather than a GUID, so the baked prefab is debuggable by eye.
            return objects[0].name + "_grp" + Random.Range(1000, 9999);
        }

        public static void SetHintTarget(GameObject go)
        {
            var stage = Object.FindObjectOfType<DOPLevelStage>();
            if (stage != null)
            {
                foreach (var other in stage.GetComponentsInChildren<DOPSchema>(true))
                {
                    if (other.isHintTarget && other.gameObject != go)
                    {
                        Undo.RecordObject(other, "Set Hint Target");
                        other.isHintTarget = false;
                        Touch(other);
                    }
                }
            }

            var schema = EnsureSchema(go);
            Undo.RecordObject(schema, "Set Hint Target");
            schema.isHintTarget = !schema.isHintTarget;
            Touch(schema);
        }

        public static void ClearRole(IReadOnlyList<GameObject> objects)
        {
            foreach (var go in objects)
            {
                var schema = go.GetComponent<DOPSchema>();
                if (schema == null)
                {
                    continue;
                }

                Undo.RecordObject(schema, "Clear Role");
                schema.role = DOPRole.None;
                schema.winBehavior = DOPWinVisibility.AlwaysVisible;
                schema.isHintTarget = false;
                schema.groupId = "";
                Touch(schema);
            }
        }

        public static void SetCutoff(IReadOnlyList<GameObject> objects, float cutoff)
        {
            foreach (var go in objects)
            {
                var schema = EnsureSchema(go);
                Undo.RecordObject(schema, "Set Cutoff");
                schema.cutoffValue = cutoff;
                Touch(schema);
            }
        }

        // ------------------------------------------------------------------
        // Layer assembly
        // ------------------------------------------------------------------

        // Every sprite in the level, front-most first. This ordering is what the
        // wizard's layer list shows and reorders.
        public static List<SpriteRenderer> GetLayers(DOPLevelStage stage)
        {
            if (stage == null)
            {
                return new List<SpriteRenderer>();
            }

            return stage.GetComponentsInChildren<SpriteRenderer>(true)
                .OrderByDescending(renderer => renderer.sortingOrder)
                .ToList();
        }

        // Rewrites sortingOrder from list position, so nobody ever types a sort order.
        // Index 0 is the front-most layer.
        public static void ApplyDrawOrder(IReadOnlyList<SpriteRenderer> frontToBack)
        {
            int count = frontToBack.Count;
            for (int i = 0; i < count; i++)
            {
                var renderer = frontToBack[i];
                if (renderer == null)
                {
                    continue;
                }

                int order = count - 1 - i;
                if (renderer.sortingOrder == order)
                {
                    continue;
                }

                Undo.RecordObject(renderer, "Reorder Layers");
                renderer.sortingOrder = order;
                EditorUtility.SetDirty(renderer);
            }

            SceneView.RepaintAll();
        }

        public static void MoveLayer(DOPLevelStage stage, SpriteRenderer target, int direction)
        {
            var layers = GetLayers(stage);
            int index = layers.IndexOf(target);
            int swapWith = index + direction;
            if (index < 0 || swapWith < 0 || swapWith >= layers.Count)
            {
                return;
            }

            (layers[index], layers[swapWith]) = (layers[swapWith], layers[index]);
            ApplyDrawOrder(layers);
        }

        // DOP art is normally exported from one canvas, so "stack everything at the
        // centre" is the correct starting layout almost every time.
        public static void StackAtCentre(DOPLevelStage stage)
        {
            foreach (var renderer in GetLayers(stage))
            {
                Undo.RecordObject(renderer.transform, "Stack Layers");
                renderer.transform.localPosition = Vector3.zero;
                EditorUtility.SetDirty(renderer.transform);
            }

            SceneView.RepaintAll();
        }

        // ------------------------------------------------------------------

        // Plain-English description of what a sprite currently does.
        public static string DescribeState(DOPSchema schema)
        {
            if (schema == null)
            {
                return "Just scenery - nothing happens to it.";
            }

            string roleText;
            switch (schema.role)
            {
                case DOPRole.Solver:
                    roleText = "Erasing this SOLVES the level";
                    break;
                case DOPRole.Trap:
                    roleText = "Erasing this is a MISTAKE (trap)";
                    break;
                default:
                    roleText = "Not erasable";
                    break;
            }

            string winText;
            switch (schema.winBehavior)
            {
                case DOPWinVisibility.HideOnWin:
                    winText = ", disappears on win";
                    break;
                case DOPWinVisibility.ShowOnWin:
                    winText = ", appears on win";
                    break;
                default:
                    winText = "";
                    break;
            }

            string groupText = "";
            if (!string.IsNullOrEmpty(schema.groupId))
            {
                int members = CountGroupMembers(schema.groupId);
                groupText = $", grouped with {Mathf.Max(0, members - 1)} other part(s)";
            }

            return roleText + winText + groupText + (schema.isHintTarget ? ", is the hint" : "") + ".";
        }

        public static int CountGroupMembers(string groupId)
        {
            var stage = Object.FindObjectOfType<DOPLevelStage>();
            if (stage == null || string.IsNullOrEmpty(groupId))
            {
                return 0;
            }

            return stage.GetComponentsInChildren<DOPSchema>(true).Count(schema => schema.groupId == groupId);
        }

        static void Touch(Object target)
        {
            EditorUtility.SetDirty(target);
            SceneView.RepaintAll();
        }
    }
}
