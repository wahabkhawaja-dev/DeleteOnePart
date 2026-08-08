# Delete One Part (DOP) Project Analysis

## Overview
The **Delete One Part** project is a hyper-casual puzzle game where the core mechanic revolves around the player erasing specific parts of an image to solve a puzzle or reveal a hidden truth. It is heavily inspired by popular mobile games like "DOP 2: Delete One Part".

## Core Mechanics

### 1. The Eraser System
The erasing mechanic is powered by the **ScratchCardAsset** plugin. 
- **`Eraser_Controller.cs`**: Handles player input (mouse/touch). When the player drags their finger on the screen, the virtual eraser sprite follows their input. The input is clamped to screen bounds. The script fires events (`onEraserPicked`, `onEraserReleased`) that other systems listen to.

### 2. Level Management
Each level's logic is encapsulated in **`Level_Manager.cs`**.
- Levels contain a set of `LevelData` items, which categorize erasable regions as either **Complete** or **Fail**.
- **Progress Tracking**: The script monitors the percentage of the "Complete" region that has been erased (`GiveProgress()`). The default threshold for success is **85%** (`progressLimit = 0.85f`).
- **Failure Condition**: If a player starts scratching a "Fail" region (`CardType.fail`), the game flags it.
- **Animations**: It integrates with **DOTween** and standard Unity Animators to play entry and completion animations. 
- **Hint System**: Features a pulsing animation on a designated hint object to guide the player when they are stuck.

### 3. Game & UI State
- **`Game_Manager.cs`**: Acts as the central singleton controlling the game state, level progression, and halting input during transitions.
- **`UI_Manager.cs`**: Manages the flow of UI screens (Main Menu, Gameplay, Win/Lose screens) and blocks game input while UI menus are active.

## Project Structure
- **Assets/_CORE/Scripts/**: Contains the main game logic divided into Gameplay, Audio, ApplicationConfig, Data Saving, and Player Profile.
- **Assets/ScratchCard/**: The third-party asset used for the erasing mask functionality.
- **Assets/_CORE/Scenes/**: Contains the main scenes, typically starting with `Splash.unity` and moving into `Gameplay.unity`.

## Playing Through the Levels
The gameplay loop is simple:
1. **Load Level**: The `Game_Manager` loads the current level prefab into the scene.
2. **Erase**: The player drags the eraser over the screen.
3. **Evaluation**: On releasing the eraser, the `Level_Manager` evaluates the erased percentage. 
   - If the player erased the correct part (e.g., removing a disguise, erasing an obstacle), the `StepCompleted()` function is called, swapping start objects for complete objects and triggering success animations.
   - If the wrong part is erased, the scratched area is cleared and the player must try again.

## Detailed Level Blueprint & Automation Specification

To generate an entire level programmatically, an automated generator must create and assemble components following this exact schema:

### 1. Prefab Asset Location & Naming Scheme
- **Target Directory**: `Assets/Resources/Levels/`
- **Naming Pattern**: `Level_{Index}.prefab` (e.g., `Level_3.prefab`)

### 2. Level Prefab Hierarchy Schema
```
Level_{Index} (GameObject) -> [Component: Level_Manager]
 ├── BG (SpriteRenderer) -> Optional level background
 ├── Character / Environment (Container GameObject)
 │    ├── Static Parts (SpriteRenderer)
 │    ├── objs_start Elements (Active at level start)
 │    │    ├── Initial/Problem Sprites (SpriteRenderer)
 │    │    └── State Animations (DOTweenAnimation / Animator)
 │    └── objs_complete Elements (Disabled initially, activated on success)
 │         ├── Success Sprites (SpriteRenderer, activeSelf = false)
 │         └── Success Animations (DOTweenAnimation / Animator)
 ├── ScratchCard (GameObject) -> [Component: ScratchCardAsset.ScratchCardManager]
 │    └── Scratch Card (GameObject) -> [Components: ScratchCardAsset.ScratchCard, ScratchCardAsset.EraseProgress]
 ├── Small check (Prefab Instance: Assets/_CORE/Prefabs/Small check.prefab)
 └── Hapy_Emoji_Particles (Prefab Instance: Assets/_CORE/Particles/Emoji/Prefabs/Hapy_Emoji_Particles.prefab)
```

### 3. Component Configuration & Serialization Requirements
When generating the prefab programmatically (e.g. via an Editor Script or custom C# builder):

1. **`Level_Manager`**:
   - `levelDescription` (string): UI prompt for the level (e.g., "Fix his hair", "Water the plant").
   - `progressLimit` (float): Erase progress threshold required to solve (default: `0.85f`).
   - `levelData` (Array of `LevelData` structs):
     - `ScratchCardManager`: Reference to child `ScratchCardManager`.
     - `CardType`: Set to `CardType.complete` for victory trigger or `CardType.fail` for fail trigger.
   - `objs_start` (Array of GameObjects): References to all GameObjects active when the level starts.
   - `objs_complete` (Array of GameObjects): References to all GameObjects to activate upon solving (e.g. `Small check`, `Hapy_Emoji_Particles`, victory face).
   - `itemForHint` (SpriteRenderer): Reference to hint visual indicator.

2. **`ScratchCardManager` & `ScratchCard`**:
   - Must reference the surface sprite/texture to be erased.
   - Sets scratch mode to `Erase`.
   - `EraseProgress` tracks pixel percentage erased in real time.

3. **`SaveSystem` Registration**:
   - Increment `totalLevels` in `SaveSystem` or ensure `SaveSystem.Instance.totalLevels` reflects the new count so `Game_Manager` loads `Level_{Index}` seamlessly.

## Automation Pipeline Recommendation
To build an automated level creator:
1. Create a C# Editor Tool (`[MenuItem("Tools/Generate Level")]` or `ScriptableWizard`).
2. Input target sprites (Background, Problem Sprite, Reward Sprite, Erase Mask Sprite).
3. Automatically instantiate the `Level_Manager` root and nested `ScratchCardManager`.
4. Assign references to `objs_start`, `objs_complete`, and `levelData` arrays.
5. Save the generated GameObject as a prefab into `Assets/Resources/Levels/Level_{Index}.prefab`.

## Conclusion
This is a cleanly structured, component-based Unity mobile project. The separation of concerns between `Eraser_Controller` (input), `Level_Manager` (level state and evaluation), and `Game_Manager` (global state) makes it easy to scale by simply creating new level prefabs with their own `Level_Manager` configurations and `ScratchCardManager` components.
