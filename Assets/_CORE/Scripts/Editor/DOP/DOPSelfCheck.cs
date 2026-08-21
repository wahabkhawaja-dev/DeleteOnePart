using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DOPLevelGen
{
    // Tools -> DOP Level Wizard Self Check.
    //
    // Guards the one piece of non-obvious logic in this system: how a multi-part item
    // (two eyebrows, both lenses of a pair of shades) is scored as ONE thing. Erasing
    // half of a group must not win the level, and single-card levels must behave
    // exactly as they did before grouping existed.
    //
    // No test framework on purpose - it is a menu item so anyone can run it in a
    // couple of seconds after touching Level_Manager.
    public static class DOPSelfCheck
    {
        [MenuItem("Tools/DOP Level Wizard Self Check")]
        public static void Run()
        {
            int passed = 0;
            var failures = new List<string>();

            void Check(string name, string actual, string expected)
            {
                if (actual == expected)
                {
                    passed++;
                }
                else
                {
                    failures.Add($"{name}\n    got '{actual ?? "null"}', expected '{expected ?? "null"}'");
                }
            }

            string Pick(string[] keys, float[] progress, float limit)
            {
                return Level_Manager.PickSolvedGroup(keys, progress, limit);
            }

            // The bug this grouping work exists to fix.
            Check("one of two grouped parts erased must NOT win",
                Pick(new[] { "brows", "brows" }, new[] { 1.00f, 0.00f }, 0.85f), null);
            Check("both grouped parts erased wins",
                Pick(new[] { "brows", "brows" }, new[] { 0.95f, 0.95f }, 0.85f), "brows");
            Check("group average just under the limit must NOT win",
                Pick(new[] { "brows", "brows" }, new[] { 0.90f, 0.78f }, 0.85f), null);
            Check("group average just over the limit wins",
                Pick(new[] { "brows", "brows" }, new[] { 0.90f, 0.82f }, 0.85f), "brows");
            Check("two of three parts erased must NOT win",
                Pick(new[] { "g", "g", "g" }, new[] { 1f, 1f, 0f }, 0.85f), null);

            // Regression guard: ungrouped cards keep the original behaviour exactly.
            Check("single card above the limit wins",
                Pick(new[] { "#1" }, new[] { 0.90f }, 0.85f), "#1");
            Check("single card below the limit must NOT win",
                Pick(new[] { "#1" }, new[] { 0.50f }, 0.85f), null);
            Check("single card exactly at the limit must NOT win",
                Pick(new[] { "#1" }, new[] { 0.85f }, 0.85f), null);
            Check("independent solvers do not pool together",
                Pick(new[] { "#1", "#2" }, new[] { 0.00f, 0.95f }, 0.85f), "#2");
            Check("a finished lone solver wins next to a half-done group",
                Pick(new[] { "brows", "brows", "#9" }, new[] { 1.00f, 0.00f, 0.99f }, 0.85f), "#9");
            Check("no solver cards means no winner",
                Pick(new string[0], new float[0], 0.85f), null);

            if (failures.Count == 0)
            {
                Debug.Log($"[DOP Self Check] All {passed} checks passed.");
                EditorUtility.DisplayDialog("DOP Self Check", $"All {passed} checks passed.", "OK");
                return;
            }

            Debug.LogError($"[DOP Self Check] {failures.Count} FAILED:\n- " + string.Join("\n- ", failures));
            EditorUtility.DisplayDialog("DOP Self Check",
                $"{passed} passed, {failures.Count} FAILED.\nSee the Console for details.", "OK");
        }
    }
}
