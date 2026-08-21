using UnityEngine;

namespace DOPLevelGen
{
    // Design-time root for a level under construction directly in the Scene View.
    // Stripped from the baked prefab; only ever lives on a temporary scene object.
    // Hidden from the Add Component menu on purpose: the DOP Level Wizard owns it.
    [AddComponentMenu("")]
    public class DOPLevelStage : MonoBehaviour
    {
        // The pre-built organizational folders every new stage is created with, so a
        // designer never has to invent a hierarchy. Order here is the order created.
        public static readonly string[] FolderNames =
        {
            "Background_Sprites",
            "Character_Body",
            "Scratchable_Items",
            "Win_Reveals"
        };

        public static readonly string[] FolderHints =
        {
            "Ambient / background art",
            "Body, head, arms",
            "Shades, clothes, the erasable bits",
            "Things that appear only on win"
        };

        public int levelNumber = 1;
        [TextArea] public string taskText = "";
        public float globalProgressLimit = 0.85f;
        public bool spawnCheckmark = true;
        public Vector3 checkmarkPosition = new Vector3(-2.28f, 3.84f, 0f);
        public bool spawnEmojiParticles = true;
        public Vector3 emojiPosition = new Vector3(1.15f, 3.66f, -0.14f);
    }
}
