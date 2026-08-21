using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DOPLevelGen
{
    // Live "test drive" erasing inside the Scene View, without entering Play Mode.
    //
    // How it works: the first time you drag over a scratchable sprite we swap its
    // SpriteRenderer to a throwaway readable copy of its texture, then punch alpha
    // holes into that copy as the mouse moves. Turning the toggle off (or baking)
    // restores every original sprite and throws the copies away.
    //
    // ponytail: this is an alpha-punch approximation, NOT the real ScratchCard
    // render-texture + shader pipeline. It is here to let a designer feel the brush
    // size and tune cutoffValue. If the simulation ever needs to match runtime
    // pixel-for-pixel, drive an actual ScratchCard in a preview scene instead.
    [InitializeOnLoad]
    public static class DOPEraseSimulator
    {
        // Per-sprite state captured when we first erase into it, so we can undo cleanly.
        class EraseTarget
        {
            public SpriteRenderer renderer;
            public Sprite originalSprite;
            public Sprite workingSprite;
            public Texture2D workingTexture;
            public Color32[] pixels;
            public RectInt spriteRect;   // the sprite's region inside the texture
            public int erasablePixels;   // opaque pixels at the start
            public int erasedPixels;
        }

        static readonly Dictionary<SpriteRenderer, EraseTarget> targets = new Dictionary<SpriteRenderer, EraseTarget>();

        public static bool Active { get; private set; }

        // World-space brush radius, matched roughly to the in-game eraser footprint.
        public static float BrushRadius = 0.35f;

        static DOPEraseSimulator()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            AssemblyReloadEvents.beforeAssemblyReload += ResetAll;
            EditorApplication.playModeStateChanged += _ => ResetAll();
        }

        public static void SetActive(bool active)
        {
            if (Active == active)
            {
                return;
            }

            Active = active;
            if (!active)
            {
                ResetAll();
            }

            SceneView.RepaintAll();
        }

        // Restores every sprite we touched. Safe to call at any time, and always called
        // before baking so temporary textures can never end up inside a prefab.
        public static void ResetAll()
        {
            foreach (var target in targets.Values)
            {
                if (target.renderer != null)
                {
                    target.renderer.sprite = target.originalSprite;
                }

                if (target.workingSprite != null)
                {
                    Object.DestroyImmediate(target.workingSprite);
                }

                if (target.workingTexture != null)
                {
                    Object.DestroyImmediate(target.workingTexture);
                }
            }

            targets.Clear();
            SceneView.RepaintAll();
        }

        static void OnSceneGUI(SceneView sceneView)
        {
            if (!Active)
            {
                return;
            }

            var evt = Event.current;

            // Take over the default control so dragging erases instead of box-selecting.
            int controlId = GUIUtility.GetControlID(FocusType.Passive);
            if (evt.type == EventType.Layout)
            {
                HandleUtility.AddDefaultControl(controlId);
            }

            DrawOverlay(sceneView);

            if (evt.type == EventType.MouseDown && evt.button == 0)
            {
                GUIUtility.hotControl = controlId;
                EraseAt(WorldPoint(evt.mousePosition));
                evt.Use();
            }
            else if (evt.type == EventType.MouseDrag && evt.button == 0 && GUIUtility.hotControl == controlId)
            {
                EraseAt(WorldPoint(evt.mousePosition));
                evt.Use();
            }
            else if (evt.type == EventType.MouseUp && evt.button == 0 && GUIUtility.hotControl == controlId)
            {
                GUIUtility.hotControl = 0;
                evt.Use();
            }
            else if (evt.type == EventType.MouseMove)
            {
                sceneView.Repaint();
            }
        }

        static void DrawOverlay(SceneView sceneView)
        {
            // Brush cursor.
            Vector3 cursor = WorldPoint(Event.current.mousePosition);
            Handles.color = new Color(1f, 1f, 1f, 0.7f);
            Handles.DrawWireDisc(cursor, Vector3.forward, BrushRadius);

            // Progress readout. Grouped parts are averaged exactly the way
            // Level_Manager scores them at runtime, so the test drive cannot disagree
            // with the real game.
            var stage = Object.FindObjectOfType<DOPLevelStage>();
            float winLimit = stage != null ? stage.globalProgressLimit : 0.85f;

            var groupProgress = new Dictionary<string, float>();
            var groupCounts = new Dictionary<string, int>();
            foreach (var target in targets.Values)
            {
                if (target.renderer == null || target.erasablePixels == 0)
                {
                    continue;
                }

                var schema = target.renderer.GetComponent<DOPSchema>();
                if (schema == null || string.IsNullOrEmpty(schema.groupId))
                {
                    continue;
                }

                groupProgress.TryGetValue(schema.groupId, out float total);
                groupCounts.TryGetValue(schema.groupId, out int count);
                groupProgress[schema.groupId] = total + (float)target.erasedPixels / target.erasablePixels;
                groupCounts[schema.groupId] = count + 1;
            }

            foreach (var target in targets.Values)
            {
                if (target.renderer == null || target.erasablePixels == 0)
                {
                    continue;
                }

                var schema = target.renderer.GetComponent<DOPSchema>();
                if (schema == null)
                {
                    continue;
                }

                float progress = (float)target.erasedPixels / target.erasablePixels;
                string groupNote = "";

                // A grouped part is judged on the whole group's average, and every
                // untouched sibling drags that average down - which is the point.
                if (!string.IsNullOrEmpty(schema.groupId))
                {
                    int members = DOPAuthoring.CountGroupMembers(schema.groupId);
                    int touched = groupCounts.TryGetValue(schema.groupId, out int c) ? c : 0;
                    float sum = groupProgress.TryGetValue(schema.groupId, out float s) ? s : 0f;
                    progress = members > 0 ? sum / members : 0f;
                    groupNote = $"  [group {touched}/{members} parts]";
                }

                bool passed = schema.role == DOPRole.Solver && progress > winLimit;
                var style = new GUIStyle(EditorStyles.boldLabel)
                {
                    normal = { textColor = passed ? Color.green : Color.white }
                };

                Vector3 labelPos = target.renderer.bounds.center + Vector3.up * (target.renderer.bounds.extents.y + 0.2f);
                string verdict = schema.role == DOPRole.Trap
                    ? (progress > 0.01f ? "  TRAP TRIGGERED" : "")
                    : (passed ? "  SOLVED" : "");
                Handles.Label(labelPos, $"{progress:P0} of {winLimit:P0} needed{groupNote}{verdict}", style);
            }

            Handles.BeginGUI();
            GUILayout.BeginArea(new Rect(10f, 10f, 260f, 46f), GUI.skin.box);
            GUILayout.Label("TEST ERASE ACTIVE", EditorStyles.boldLabel);
            GUILayout.Label("Drag over scratchable items. Toggle off to reset.", EditorStyles.miniLabel);
            GUILayout.EndArea();
            Handles.EndGUI();
        }

        static Vector3 WorldPoint(Vector2 guiPosition)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(guiPosition);
            // Everything in a DOP level sits on the z=0 plane.
            var plane = new Plane(Vector3.forward, Vector3.zero);
            return plane.Raycast(ray, out float enter) ? ray.GetPoint(enter) : ray.origin;
        }

        static void EraseAt(Vector3 worldPoint)
        {
            var stage = Object.FindObjectOfType<DOPLevelStage>();
            if (stage == null)
            {
                return;
            }

            // Only scratchable items react, exactly like the real game.
            foreach (var schema in stage.GetComponentsInChildren<DOPSchema>(false))
            {
                if (schema.role == DOPRole.None)
                {
                    continue;
                }

                var renderer = schema.GetComponent<SpriteRenderer>();
                if (renderer == null || renderer.sprite == null)
                {
                    continue;
                }

                Bounds bounds = renderer.bounds;
                bounds.Expand(BrushRadius * 2f);
                if (!bounds.Contains(new Vector3(worldPoint.x, worldPoint.y, bounds.center.z)))
                {
                    continue;
                }

                var target = GetOrCreateTarget(renderer);
                if (target != null)
                {
                    PaintHole(target, worldPoint);
                }
            }

            SceneView.RepaintAll();
        }

        static EraseTarget GetOrCreateTarget(SpriteRenderer renderer)
        {
            if (targets.TryGetValue(renderer, out var existing))
            {
                return existing;
            }

            Sprite original = renderer.sprite;
            Texture2D readable = MakeReadableCopy(original.texture);
            if (readable == null)
            {
                return null;
            }

            Rect textureRect = original.textureRect;
            var spriteRect = new RectInt(
                Mathf.RoundToInt(textureRect.x),
                Mathf.RoundToInt(textureRect.y),
                Mathf.RoundToInt(textureRect.width),
                Mathf.RoundToInt(textureRect.height));

            var workingSprite = Sprite.Create(
                readable,
                textureRect,
                new Vector2(original.pivot.x / textureRect.width, original.pivot.y / textureRect.height),
                original.pixelsPerUnit);
            workingSprite.name = original.name + " (erase preview)";

            var pixels = readable.GetPixels32();
            int erasable = 0;
            for (int y = spriteRect.yMin; y < spriteRect.yMax; y++)
            {
                for (int x = spriteRect.xMin; x < spriteRect.xMax; x++)
                {
                    if (pixels[y * readable.width + x].a > 10)
                    {
                        erasable++;
                    }
                }
            }

            var target = new EraseTarget
            {
                renderer = renderer,
                originalSprite = original,
                workingSprite = workingSprite,
                workingTexture = readable,
                pixels = pixels,
                spriteRect = spriteRect,
                erasablePixels = erasable
            };

            renderer.sprite = workingSprite;
            targets[renderer] = target;
            return target;
        }

        // Blit-through-a-RenderTexture copy, so this works even when the source texture
        // has Read/Write disabled (which is the normal import setting for sprites).
        static Texture2D MakeReadableCopy(Texture2D source)
        {
            if (source == null)
            {
                return null;
            }

            var temporary = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(source, temporary);

            var previous = RenderTexture.active;
            RenderTexture.active = temporary;

            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0);
            copy.Apply();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(temporary);
            return copy;
        }

        static void PaintHole(EraseTarget target, Vector3 worldPoint)
        {
            Transform transform = target.renderer.transform;
            Vector3 local = transform.InverseTransformPoint(worldPoint);

            float pixelsPerUnit = target.originalSprite.pixelsPerUnit;
            Vector2 pivotPixels = target.originalSprite.pivot;

            // Local units -> pixels inside the sprite's own rect -> absolute texture pixel.
            float centerX = target.spriteRect.xMin + pivotPixels.x + local.x * pixelsPerUnit;
            float centerY = target.spriteRect.yMin + pivotPixels.y + local.y * pixelsPerUnit;

            // Compensate for object scale so the brush stays a constant world size.
            Vector3 lossyScale = transform.lossyScale;
            float scale = Mathf.Max(0.0001f, (Mathf.Abs(lossyScale.x) + Mathf.Abs(lossyScale.y)) * 0.5f);
            float radius = BrushRadius * pixelsPerUnit / scale;
            float radiusSquared = radius * radius;

            int minX = Mathf.Max(target.spriteRect.xMin, Mathf.FloorToInt(centerX - radius));
            int maxX = Mathf.Min(target.spriteRect.xMax - 1, Mathf.CeilToInt(centerX + radius));
            int minY = Mathf.Max(target.spriteRect.yMin, Mathf.FloorToInt(centerY - radius));
            int maxY = Mathf.Min(target.spriteRect.yMax - 1, Mathf.CeilToInt(centerY + radius));

            if (minX > maxX || minY > maxY)
            {
                return;
            }

            bool changed = false;
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - centerX;
                    float dy = y - centerY;
                    if (dx * dx + dy * dy > radiusSquared)
                    {
                        continue;
                    }

                    int index = y * target.workingTexture.width + x;
                    if (target.pixels[index].a <= 10)
                    {
                        continue;
                    }

                    target.pixels[index].a = 0;
                    target.erasedPixels++;
                    changed = true;
                }
            }

            if (changed)
            {
                target.workingTexture.SetPixels32(target.pixels);
                target.workingTexture.Apply(false);
            }
        }
    }
}
