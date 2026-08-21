using UnityEngine;

namespace DOPLevelGen
{
    public enum DOPRole { None, Solver, Trap }
    public enum DOPWinVisibility { AlwaysVisible, HideOnWin, ShowOnWin }

    // Design-time tag attached to any GameObject that should participate in scratching
    // and/or win-state visibility. Stripped from the baked prefab.
    // Hidden from the Add Component menu on purpose: the wizard's big buttons attach it.
    [AddComponentMenu("")]
    public class DOPSchema : MonoBehaviour
    {
        public DOPRole role = DOPRole.None;
        public DOPWinVisibility winBehavior = DOPWinVisibility.AlwaysVisible;
        public bool isHintTarget;

        // Sprites sharing a groupId are treated as ONE item at runtime: a pair of
        // eyebrows, both lenses of a pair of shades. Empty = stands alone.
        public string groupId = "";

        // Alpha threshold the progress shader uses to decide which pixels of this
        // sprite count as scratchable surface. This is NOT the win threshold - that
        // lives on the stage as globalProgressLimit.
        [Range(0.01f, 1f)] public float cutoffValue = 0.33f;

        // If left null, the baker reuses this object's own SpriteRenderer sprite as the
        // scratch surface.
        public Sprite overrideScratchSprite;
    }
}
