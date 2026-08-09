# Delete One Part Project Analysis

## Overview

This is a Unity-based **Delete One Part** style puzzle game where the player erases the correct visual element to solve a scene. The project now includes both:

- the runtime gameplay systems for scratch-based puzzle evaluation
- a custom editor tool for building new levels quickly

## Core Gameplay Systems

### 1. Eraser Input

The erasing interaction is driven by the `ScratchCardAsset` package.

- `Eraser_Controller.cs` handles mouse/touch input.
- The eraser object follows player input.
- `onEraserPicked` and `onEraserReleased` events are used by gameplay systems to start and stop scratch evaluation.

### 2. Level Evaluation

Each level prefab contains a `Level_Manager`.

Important runtime rules:

- A level contains one or more scratch regions.
- Scratch regions are classified as:
  - `CardType.complete`
  - `CardType.fail`
- A level succeeds when a complete region passes the configured progress threshold and no fail region has been scratched.
- On success, the manager:
  - hides `objs_start`
  - enables `objs_complete`
  - stops start animations
  - starts completion animations

### 3. Hint System

Each level can assign one sprite renderer as `itemForHint`.

When the player uses the hint button:

- the selected object begins a pulsing fade animation
- hint playback stops automatically once the player starts scratching again

### 4. Level Progression

`Game_Manager.cs` has been updated to use the actual prefabs inside `Resources/Levels`.

Current progression behavior:

- scans all `Level_{N}` prefabs from `Resources/Levels`
- sorts them numerically
- loads the saved level only if it exists
- advances to the next real level number after completion
- loops back to the first available level after the last one

This is more reliable than the earlier manual assumption that levels would always be sequentially authored and never moved.

## Current Tooling Architecture

### Level Generator

The project now contains a full editor-based level generator:

- `Assets/_CORE/Scripts/Editor/LevelGeneratorWindow.cs`
- `Assets/_CORE/Scripts/Editor/LevelGeneratorConfig.cs`

This tool is the main authoring workflow for new levels.

### What The Tool Can Do

- create and edit `LevelGeneratorConfig` assets
- import an existing level prefab back into a config
- define sprite layers and parent-child hierarchy
- define start-state and solved-state visuals
- assign a hint target
- add any number of scratch cards
- mark scratch cards as:
  - solving scratch card
  - fail/trap scratch card
- preview the level in-editor before generating
- generate a fully wired `Level_{N}.prefab`
- sync total playable level count back to `SaveSystem`

### Authoring Model

The tool now uses a simple authoring model:

1. Build the visual scene from sprite layers.
2. Choose which layer each scratch card targets.
3. Leave a scratch card checked if it should solve the level.
4. Uncheck it if it should be a fail area.
5. Preview.
6. Generate the final prefab.

This makes the tool suitable for non-programmer designers.

## Level Prefab Structure

Generated levels follow this practical structure:

```text
Level_{N}
|- sprite layers and containers
|- ScratchCardManager objects
|  |- Scratch Card
|- Small check (optional)
|- Hapy_Emoji_Particles (optional)
```

Each generated level wires these `Level_Manager` fields:

- `levelDescription`
- `progressLimit`
- `levelData`
- `objs_start`
- `objs_complete`
- `itemForHint`
- `s_ainmItems`
- `c_ainmItems`

## Current Campaign Layout

The project now contains **7 playable levels**:

1. `Take off his shades`
2. `Remove the hat`
3. `Wipe off the mustache`
4. `Pull off the tie`
5. `Pop the balloon`
6. `Make the flower happy`
7. `Shave me!`

### Notes About Renumbering

- The older flower level was moved from Level 2 to Level 6.
- The older shaving level was moved from Level 3 to Level 7.
- New generated levels were added for Levels 2 through 5.

## Asset Organization

Important project locations:

- `Assets/Resources/Levels/`
  Generated and playable level prefabs
- `Assets/_CORE/LevelConfigs/`
  Generator config assets
- `Assets/_CORE/Sprites/Levels/`
  Sprite packs used by generated and legacy levels
- `Assets/_CORE/Scripts/Editor/`
  Level generator tooling
- `Assets/_CORE/Scripts/Gameplay/`
  Runtime systems

## What Was Recently Changed

Recent implementation work completed:

- built a reusable editor level generator
- made scratch-card setup more general-purpose
- added in-editor preview support
- fixed progression logic so it uses the actual level prefabs
- created a new Level 1 campaign opener
- expanded the campaign to seven levels
- moved the legacy levels forward to preserve them

## Recommended Validation

Even though the repository-side implementation is in place, Unity validation is still important:

1. Let Unity fully reimport the project.
2. Open the level generator window.
3. Open several `LevelGeneratorConfig` assets and confirm preview behavior.
4. Open several generated prefabs and confirm references are intact.
5. Run the game from `Splash.unity`.
6. Play from Level 1 through Level 7.

## Conclusion

The project has evolved from a manually-authored puzzle set into a small level-authoring pipeline. The important architecture now is not only the runtime scratch-card gameplay, but also the editor tooling and config-driven workflow used to create and maintain the level campaign.
