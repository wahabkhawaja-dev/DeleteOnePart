# Implementation Plan - Automated Level Generator Tool System

This plan details the full design, architecture, and step-by-step implementation of an automated **Level Generator System** (`LevelGeneratorWindow.cs` & `LevelGeneratorCore.cs`) for the **Delete One Part** game. The tool enables creating complete, production-ready, playable level prefabs in `Assets/Resources/Levels/Level_{Index}.prefab` with minimal manual effort.

## User Review Required

> [!IMPORTANT]
> - **ScratchCard Automation**: Scratch cards require a `ScratchCardManager` and a child `ScratchCard` + `EraseProgress`. The generator will construct this nested structure programmatically or clone an asset template, binding the texture mask and assigning its `CardType` (`complete` vs `fail`).
> - **Editor Window Location**: The new editor script will reside in `Assets/_CORE/Scripts/Editor/LevelGeneratorWindow.cs`.

## Open Questions

> [!IMPORTANT]
> **1. Input Format & Interface Preference**
> How would you like to feed level inputs into the generator?
> - **Option A (Recommended)**: Interactive Unity Editor Window (`Tools -> Level Generator`) with GUI fields for dragging & dropping sprites, setting up scratch cards, descriptions, and positions.
> - **Option B**: JSON/ScriptableObject configuration file (allows batch-generating 10+ levels at once from asset folders).
> - **Option C**: Both (GUI Window with an option to Export/Import JSON presets).

> [!QUESTION]
> **2. Default Mask Texture Generation**
> When a custom scratch mask sprite isn't provided for a scratch region, should the generator automatically synthesize a default soft-edge circular mask texture?

> [!QUESTION]
> **3. Total Level Count Sync**
> Should the generator automatically update the total level count in `SaveSystem` so new levels immediately become playable in game progression without manual script tweaks?

## Proposed Changes

### Editor & Tooling System

#### [NEW] [LevelGeneratorWindow.cs](file:///d:/DeleteOnePart-main/Assets/_CORE/Scripts/Editor/LevelGeneratorWindow.cs)
Creates a Unity `EditorWindow` accessible via `Tools -> Level Generator`.
- **Level General Properties**:
  - `levelNumber` (int, auto-calculated to next available level ID e.g. 3).
  - `levelDescription` (string, e.g. "Save the cat", "Clean the face").
  - `progressLimit` (float, default `0.85f`).
  - `itemForHint` (SpriteRenderer reference or hint sprite target).

- **Visual Layer Settings**:
  - `backgroundSprite` (Sprite).
  - `startSprites` (List of initial sprites/objects active at level start).
  - `completeSprites` (List of solution sprites/objects activated on level completion).
  - `enableDefaultEffects` (bool, auto-attaches `Small check.prefab` and `Hapy_Emoji_Particles.prefab` to `objs_complete`).

- **Scratch Cards Configuration**:
  - Reorderable List of Scratch Card Setup Items:
    - `cardType` (`CardType.complete` or `CardType.fail`).
    - `surfaceSprite` (Sprite to erase/scratch).
    - `localPosition` (Vector3) & `localScale` (Vector3).
    - `eraseProgressCutoff` (float).

- **Generation Core Engine (`GenerateLevelPrefab`)**:
  1. Instantiate Root `GameObject` named `Level_{levelNumber}`.
  2. Attach `Level_Manager.cs`.
  3. Construct Background & Graphic Containers (`Top`, `UpperBody`, `LowerBody`, etc.).
  4. Instantiate and configure `ScratchCardManager` objects, setting renderers and bind shaders (`MaskShader`, `BrushShader`, `MaskProgressShader`).
  5. Instantiate `Small check.prefab` and `Hapy_Emoji_Particles.prefab` as child elements.
  6. Connect `objs_start`, `objs_complete`, and `levelData` arrays on `Level_Manager`.
  7. Save asset to `Assets/Resources/Levels/Level_{levelNumber}.prefab` using `PrefabUtility.SaveAsPrefabAsset`.
  8. Unload temporary stage objects cleanly.

## Detailed Workflow Diagram

```mermaid
flowchart TD
    A[Open Tools -> Level Generator] --> B[Configure Level Info & Description]
    B --> C[Assign Start & Complete Sprites]
    C --> D[Add Scratch Card Regions: Complete / Fail]
    D --> E[Click 'Generate Level']
    E --> F[Construct Root & Level_Manager]
    F --> G[Build Graphic Hierarchy & State Arrays]
    G --> H[Instantiate & Bind ScratchCardManager Masks]
    H --> I[Attach Win Effects: Checkmark & Emoji Particles]
    I --> J[Save Prefab to Assets/Resources/Levels/Level_N.prefab]
```

## Verification Plan

### Automated / Unity Verification
1. Compile script using `refresh_unity`.
2. Open window or run test generation via `execute_code` MCP tool to generate `Level_3.prefab`.
3. Inspect `Level_3.prefab` hierarchy using `manage_prefabs` action `get_hierarchy` to ensure structure matches `Level_1.prefab` and `Level_2.prefab`.
4. Enter Play Mode starting from `Splash.unity` and verify seamless transition to `Level_3`.
