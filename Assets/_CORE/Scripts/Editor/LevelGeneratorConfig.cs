using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGenerator
{
    public enum WinBehavior
    {
        AlwaysVisible,
        HideOnWin,
        ShowOnWin
    }

    public enum AnimTiming
    {
        None,
        PlayAtStart,
        PlayOnWin
    }

    [Serializable]
    public class SpriteObject
    {
        public string name = "NewLayer";
        public string parentName = "";
        public Sprite sprite;
        public Color tint = Color.white;
        public Vector3 position;
        public Vector3 eulerAngles;
        public Vector3 scale = Vector3.one;
        public int sortingOrder;
        public WinBehavior winBehavior = WinBehavior.AlwaysVisible;
        public bool isHintTarget;
        public RuntimeAnimatorController animController;
        public AnimTiming animControllerTiming = AnimTiming.None;
        public bool hasDOTween;
        public AnimTiming doTweenTiming = AnimTiming.None;
    }

    [Serializable]
    public class ScratchRegion
    {
        public string name = "ScratchCard";
        public bool enabled = true;
        public bool countsTowardWin = true;
        public string targetObjectName = "";
        public bool useTargetSpriteAsScratch = true;
        public Sprite scratchSprite;
        public bool spriteHasAlpha = true;
        public bool followTargetTransform = true;
        public Vector3 position;
        public Vector3 scale = Vector3.one;
        [Range(0f, 1f)]
        public float cutoffValue = 0.33f;
    }

    [CreateAssetMenu(fileName = "LevelConfig", menuName = "Level Generator/Level Config")]
    public class LevelGeneratorConfig : ScriptableObject
    {
        public int levelNumber = 1;
        public string levelDescription = "";
        [Range(0f, 1f)]
        public float progressLimit = 0.85f;
        public List<SpriteObject> spriteObjects = new List<SpriteObject>();
        public List<ScratchRegion> scratchRegions = new List<ScratchRegion>();
        public bool includeCheckmark = true;
        public Vector3 checkmarkPosition = new Vector3(-2.28f, 3.84f, 0f);
        public bool includeEmojiParticles = true;
        public Vector3 emojiPosition = new Vector3(1.15f, 3.66f, -0.14f);
    }
}
