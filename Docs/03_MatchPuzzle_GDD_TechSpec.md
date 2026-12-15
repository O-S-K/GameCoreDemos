# Demo 3: Match-3 Saga Puzzle — Game Design Document (GDD) & Technical Architecture Specification (Tech Spec)

**English** · [Tiếng Việt](03_MatchPuzzle_GDD_TechSpec.vi.md)

> **Project:** `GameCoreDemos` — Demo 3: Match-3 Saga Puzzle (100-Level Match-3 Puzzle)  
> **Framework Foundation:** `GameCoreFramework` (Unity 2022.3 LTS+, UniTask, Newtonsoft.Json, Optional Addressables / DOTween)  
> **Genre:** Casual Match-3 Saga Puzzle (Portrait `1080×1920`, 60 FPS Mobile & Desktop)  
> **Document Status:** v1.0 — Studio-Grade Production Specification  
> **Main Assembly:** `GameCore.Demo.MatchPuzzle` (depends only on `GameCore.Kernel`, `GameCore.Abstractions`, `UniTask`)

---

## Table of Contents

1. [Executive Overview & Pillar Goals](#1-executive-overview--pillar-goals)
2. [Core Architecture & GameCoreFramework Module Mapping](#2-core-architecture--gamecoreframework-module-mapping)
3. [Art Direction, Gems, Board Layout & Animation Spec](#3-art-direction-gems-board-layout--animation-spec)
4. [Pure-C# Board Engine, Special Tiles & Special×Special Combo Matrix](#4-pure-c-board-engine-special-tiles--specialspecial-combo-matrix)
5. [Blockers, Level Objectives, Boosters, Deadlock & Hint System](#5-blockers-level-objectives-boosters-deadlock--hint-system)
6. [Turn-Based Async State Machine](#6-turn-based-async-state-machine)
7. [100-Level Saga Progression & VirtualScrollView Map](#7-100-level-saga-progression--virtualscrollview-map)
8. [Multi-Canvas MVP UI & HUD Spec](#8-multi-canvas-mvp-ui--hud-spec)
9. [Rising-Pitch Audio Pipeline & Juice VFX](#9-rising-pitch-audio-pipeline--juice-vfx)
10. [Multi-Format & Multi-Location Persistence](#10-multi-format--multi-location-persistence)
11. [Edge-Case Handling Matrix & Performance Engineering](#11-edge-case-handling-matrix--performance-engineering)
12. [Scene Tree, Prefab Blueprints & Verification Test Plan](#12-scene-tree-prefab-blueprints--verification-test-plan)

---

## 1. Executive Overview & Pillar Goals

### 1.1 Product Summary
**Match-3 Saga Puzzle** is a studio-grade upgrade of the `Samples~/Demo_MatchPuzzle` reference sample in `GameCoreFramework`. The game combines the classic Match-3 puzzle experience with modern tactical depth across **100 Saga levels** designed along a carefully tuned difficulty curve, a system of **4 Special Tile types** with **6 Special×Special combinations**, a **2-layer Ice Blocker**, **3 active Booster types**, **automatic Deadlock detection & Shuffle**, and an in-game **XML level Export/Import tool**.

### 1.2 Four Design & Engineering Pillars
| Pillar | Core Description | Measurable Success Criteria |
| :--- | :--- | :--- |
| **1. Tactile Cascade Feel** | Every swap, ice crack and cascade combo gives instant visual and audio feedback, with the audio pitch rising along with the combo. | Input latency < 16 ms; steady Cascade rhythm of 180–240 ms/step; stable 60 FPS when the whole board explodes (`Rainbow + Rainbow`). |
| **2. Pure-C# Headless Determinism** | All board rules, match detection, Special creation, chain explosions, Deadlock checks and Hint generation live in the pure C# `PuzzleBoardEngine`, 100% decoupled from `UnityEngine`. | Simulates 10,000 board turns in an EditMode Test in under 1.5 seconds; 100% deterministic with a fixed seed. |
| **3. Zero-Alloc Scalable UI** | The 100-level map uses a 4-column `VirtualScrollView<LevelEntryModel, LevelGridItemView>` grid bound directly to `ReactiveList<LevelEntryModel>`, without any `LayoutGroup`. | At most ~24–28 item cells exist in RAM even if the list has 100 (or 10,000) levels; 0 B GC Alloc per frame while scrolling. |
| **4. Bulletproof Multi-Format Storage** | Makes full use of the 3 orthogonal axes of `GameCore.Storage`: Encrypted+GZip JSON for progress Saves (`.tmp`/`.bak`), PlayerPrefs for Settings, and XML at a CustomPath for the Level Editor. | No data loss when the app is closed abruptly; automatic recovery from `.bak` when the main file is corrupted; automatic V1→V2 schema migration. |

### 1.3 Expanded Scope Compared to the Baseline Prototype
The `Samples~/Demo_MatchPuzzle` baseline only has a basic `int[,]` grid, 3 FSM states (`PuzzleInputState`, `PuzzleResolveState`, `PuzzleEndState`) and a single score objective. The Studio-Grade version in this document expands all of it into:
- A `TileCell[,]` struct grid supporting **6 Gem colors + 4 SpecialTypes + Ice Blocker (HP 0/1/2) + an animation tracking ID**.
- A 5-state state machine (`PuzzleIdleInputState`, `PuzzleSwapState`, `PuzzleResolveCascadeState`, `PuzzleDeadlockShuffleState`, `PuzzleWinLoseState`).
- A varied objective system (Target Score, Collect Color, Clear Ice), 3 Boosters (`Hammer`, `Shuffle`, `+5 Moves`), a Milestone Chest every 10 levels, a Hint after 4 seconds of inactivity, and two-way XML Import/Export with schema validation.

---

## 2. Core Architecture & GameCoreFramework Module Mapping

### 2.1 Mandatory Architecture Principles
Strictly follow the 7 rules of `GameCoreFramework`:
1. **Dependency Direction**: The `GameCore.Demo.MatchPuzzle` assembly references **only** `GameCore.Kernel`, `GameCore.Abstractions`, `UniTask` (and `GameCore.UI` only for the `UIViewBase`/`UIPresenterBase`/`VirtualScrollView` base classes in the Presentation layer). Direct references to `GameCore.Storage`, `GameCore.Audio`, `GameCore.Pooling`, `GameCore.Assets`, `GameCore.Scene` are **forbidden** outside the Composition Root (`PuzzleDemoBootstrapper` / `PuzzleSceneScopeBootstrapper`).
2. **Zero Static God Class**: No static Singletons (`Main.UI`, `GameManager.Instance`). All services are injected through Constructors in `PuzzleModuleInstaller : IModuleInstaller`.
3. **Pure C# First**: `PuzzleBoardEngine`, `PuzzleGameController`, `PuzzleBoosterService`, `PuzzleHintService`, every `IState` and every `UIPresenterBase` are pure C# classes driven by `ITickable` / `IUnscaledTickable`.
4. **Zero Reflection & Zero Odin**: No Odin Inspector and no Reflection-based data binding. Shared state uses `ReactiveValue<T>` and `ReactiveList<T>`.
5. **Async-First**: All animation, cascade, popup and I/O flows use `UniTask` + `CancellationToken`. Coroutines are strictly forbidden.
6. **MVP + Reactive UI**: Views inherit from `UIViewBase` and are completely "dumb" (they only receive `Render(...)` commands and raise C# `event Action`); logic lives in `UIPresenterBase<TView, TModel>`.
7. **Leak-Free Lifecycles**: Every `IEventBus`, `ReactiveValue` and `ITimeService.ScheduleAfter` registration goes into a `SubscriptionBag`; every dynamic asset is loaded through an `IAssetScope`.

### 2.2 Overall Architecture Diagram
```mermaid
flowchart TB
    subgraph CompositionRoot["Composition Root (Scene / Boot)"]
        Boot["PuzzleDemoBootstrapper : AppBootstrapper"]
        Installer["PuzzleModuleInstaller : IModuleInstaller"]
        Boot --> Installer
    end

    subgraph Presentation["Presentation Layer (MonoBehaviour Dumb Views + MVP Presenters)"]
        BoardView["PuzzleBoardView : UIViewBase"]
        BoardPres["PuzzleBoardPresenter : UIPresenterBase"]
        MapView["PuzzleLevelSelectPopupView : UIViewBase"]
        MapGrid["PuzzleLevelVirtualGrid : VirtualScrollView"]
        MapPres["PuzzleLevelSelectPresenter : UIPresenterBase"]
        ResPres["PuzzleResultPopupPresenter / ChestPresenter / SettingsPresenter"]
        BoardView <--> BoardPres
        MapView --> MapGrid
        MapView <--> MapPres
    end

    subgraph Domain["Pure-C# Domain & Orchestration Layer"]
        Ctrl["PuzzleGameController"]
        FSM["AsyncStateMachine (5 States)"]
        Engine["PuzzleBoardEngine (Headless Grid, Match, Special, Deadlock)"]
        State["PuzzleSessionState (ReactiveValue / ReactiveList)"]
        Booster["PuzzleBoosterService"]
        Hint["PuzzleHintService (ITickable 4s Timer)"]
        Repo["PuzzleLevelRepository : IConfigRepository (100 Levels)"]
        Ctrl --> FSM
        FSM --> Engine
        FSM --> State
        Ctrl --> Booster
        Ctrl --> Hint
        Ctrl --> Repo
    end

    subgraph Framework["GameCore.Abstractions & GameCore.Kernel"]
        Bus["IEventBus (Struct Events)"]
        UI["IUIService (Multi-Canvas + Priority Queue)"]
        Audio["IAudioService (Rising Pitch + Cooldown)"]
        Pool["IPrefabPoolService (RecycleOldest VFX/Popups)"]
        Store["IStorageService + IAutoSaveService"]
        Time["ITimeService (Pause-Aware Timers)"]
    end

    BoardPres --> Bus
    BoardPres --> State
    MapPres --> State
    Ctrl --> Bus
    Ctrl --> UI
    Ctrl --> Store
    FSM --> Audio
    FSM --> Pool
    Hint --> Time
```

### 2.3 Detailed Mapping to `GameCoreFramework` Modules
| Demo 3 Component | Framework Module | Exact API / Contract Used | Technical Role |
| :--- | :--- | :--- | :--- |
| Dependency Injection & Lifecycle | `GameCore.Kernel` | `ServiceContainer`, `AppBootstrapper`, `SceneScopeBootstrapper`, `IModuleInstaller`, `container.Validate()` | Creates all services, checks for dependency cycles at Boot, and automatically calls `Dispose()` in LIFO order on scene unload. |
| Turn-Based Cascade FSM | `GameCore.Kernel` | `AsyncStateMachine`, `IStateMachine`, `IState`, `IState<TPayload>`, `StateChangedEvent` | Orchestrates the async Swap → Cascade → Deadlock → Win/Lose flow; the `_pendingQueue` prevents recursion. |
| Event & Reactive HUD | `GameCore.Kernel` | `IEventBus`, `IEvent` (`readonly struct`), `SubscriptionBag`, `ReactiveValue<T>`, `IReadOnlyReactiveValue<T>`, `ReactiveList<T>` | Updates the HUD, objectives, boosters and 100-level map without garbage allocation (0 GC). |
| Pause & Hint Timers | `GameCore.Kernel` | `ITimeService`, `ITickable`, `IUnscaledTickable` | The 4-second Hint countdown stops on Pause (`ITickable`); AutoSave debounce & UI Fade keep running during Pause (`IUnscaledTickable`). |
| 100-Level MasterData | `GameCore.Abstractions` | `IConfigRecord<int>`, `IConfigRepository<int, PuzzleLevelConfig>` | Strictly separates static (read-only) level data from mutable SaveData. |
| Multi-Canvas MVP & Map | `GameCore.UI` | `IUIService`, `UIViewBase`, `UIPresenterBase<TView, TModel>`, `UILayer`, `ViewClosePolicy`, `UIRootConfig.PortraitOverlay`, `EnqueueAsync`, `GoBackAsync`, `IBackHandler`, `VirtualScrollView<TModel, TItemView>`, `IVirtualScrollItem<TModel>` | Manages Screen/Popup/Toast/Blocker, queues the Win Popup + Milestone Chest by priority, and virtualizes the 100 levels. |
| Multi-Format Persistence | `GameCore.Storage` | `IStorageService`, `IAutoSaveService`, `StorageOptions.Secure`, `StorageOptions.Prefs`, `StorageOptions.Custom`, `StorageFormat.Json`, `StorageFormat.Xml`, `StorageLocation.CustomPath`, `IVersionedData`, `ISaveMigrator` | Saves progress with AES-256 + GZip + `.bak`, saves Settings to PlayerPrefs, Exports/Imports XML levels to an external folder. |
| Audio Rising Pitch & SFX | `GameCore.Audio` | `IAudioService`, `AudioLibrarySO`, `AudioClipEntry`, `AudioChannel`, `AudioPlayOptions` | Chime pitch rises with the combo, polyphony & cooldown limits prevent distortion during chain explosions, BGM crossfade. |
| VFX & Floating Popups | `GameCore.Pooling` | `IPrefabPoolService`, `IPoolable`, `PoolLimitMode.RecycleOldest`, `PrewarmAsync`, `DespawnAfter`, `RegisterSceneBoundGroup` | Pools gem burst particles, ice shards and floating score text (`+350`, `COMBO x4!`), cleaned up automatically when `SceneUnloadingEvent` fires. |
| Scoped Asset Loading | `GameCore.Assets` | `IAssetProvider`, `IAssetScope`, `AssetHandle<T>` | Loads gem/icon Sprites through the `IAssetScope` of the Scene or Presenter, preventing VRAM/RAM leaks. |
| Scene Transitions | `GameCore.Scene` | `ISceneLoader`, `SceneLoadRequest`, `SceneUnloadingEvent`, `SceneLoadedEvent` | Smooth transition from Boot to Gameplay with `WithMinDuration` and `WithActivationGate`. |

---

## 3. Art Direction, Gems, Board Layout & Animation Spec

### 3.1 The 6-Gem Set (Color-Blind Accessible Silhouettes)
Each Gem type has its own **geometric shape (silhouette)**, **high-contrast color** and **inner symbol**, so color-blind players can still tell them apart with 100% accuracy at high speed:

| `GemColor` ID | Gem Name | Silhouette Shape | Main Color (Hex) | Highlight Color | Fallback Glyph |
| :---: | :--- | :--- | :---: | :---: | :---: |
| `0` | **Ruby Flame** | Pointed diamond (Diamond) | `#EB4747` | `#FF9E9E` | `◆` |
| `1` | **Sapphire Drop** | Water drop / upright hexagon (Hexagon) | `#3DB8F0` | `#A8E4FF` | `⬡` |
| `2` | **Emerald Leaf** | Rounded square (Rounded Square) | `#52D66B` | `#B2F5BE` | `■` |
| `3` | **Topaz Sun** | Equilateral triangle, apex up (Triangle) | `#F5C733` | `#FFF099` | `▲` |
| `4` | **Amethyst Star** | 5-pointed star / pentagon (Pentagon) | `#BD5CEB` | `#E6B8FF` | `★` |
| `5` | **Amber Orb** | Crystal circle (Circle) | `#F5802E` | `#FFC494` | `●` |

### 3.2 Special Tile & Ice Blocker Overlays
1. **Special Tile Overlays** (drawn over the Gem sprite of the same color; only Rainbow uses its own multi-color sprite):
   - `SpecialType.StripedH` (horizontal stripes): 2 glowing arrows pointing left–right + a horizontal energy band oscillating to `sin(t * 6)`.
   - `SpecialType.StripedV` (vertical stripes): 2 glowing arrows pointing up–down + an oscillating vertical energy band.
   - `SpecialType.Bomb` (3×3 bomb): A wrapping energy border (Wrapped Candy glow) + a pulsing scale effect `1.00 → 1.08` with a `0.7s` period.
   - `SpecialType.Rainbow` (Rainbow / Color Bomb): A 6-color crystal orb rotating slowly at `90°/s`, independent of `GemColor` (`ColorId = -1`), with a continuously sparkling particle border.
2. **Ice Blocker Layers** (drawn on the **Cell Underlay + Overlay** layer, independent of the Gem; the Gem inside can still be swapped unless it is hard-frozen — in the standard Saga design, a cell with an **Ice Blocker** is a base ice layer/shell: the Gem above can still be swapped normally, and the ice breaks when the Gem in that cell takes part in a match or is hit by a Special explosion; the optional `IsFrostLock` setting can block swapping):
   - **Ice HP = 2 (Thick Ice):** A thick, frosted blue-white ice block (`#CFEFFF`, alpha `0.82`) with a distinct raised snow border and a light diagonal reflection.
   - **Ice HP = 1 (Cracked Ice):** Switches immediately to the cracked ice sprite (`#A6E0FF`, alpha `0.55`) with 4 sharp white cracks + 6 small ice shards bursting from the Pool.
   - **Ice HP = 0 (Cleared):** Disappears with an ice crystal shatter effect + reduces `IceRemaining` on the HUD by 1.

### 3.3 Board Layout & Responsive Coordinates (`1080×1920` Portrait)
- `UIRootConfig.PortraitOverlay`: `ReferenceResolution = (1080, 1920)`, `MatchWidthOrHeight = 0.5f`.
- **Top HUD Area:** `Y ∈ [1540, 1920]` (height `380 px`) — Shows the level number, Star progress bar, Objectives (Score / Color / Ice), remaining moves (`MovesLeft`), and the Pause & Map buttons.
- **Board Container Area:** Screen center `Y ∈ [440, 1480]` (square frame up to `960 × 960 px`, padding `24 px`).
  - The grid `Size` is flexible, `7×7` or `8×8`, depending on `PuzzleLevelConfig.GridSize`.
  - Dynamic cell size formula:
    $$\text{CellSize} = \left\lfloor \frac{\text{BoardInnerWidth} - (\text{Size} - 1) \times \text{Gap}}{\text{Size}} \right\rfloor, \quad \text{Gap} = 8\text{ px}$$
  - 2D array coordinate convention: `Row = 0` is the **top row**, `Row = Size - 1` is the **bottom row**; `Col = 0` is the **leftmost column**. Local UI coordinates of cell `(r, c)`:
    $$x(c) = \left(c - \frac{\text{Size} - 1}{2}\right) \times (\text{CellSize} + \text{Gap}), \quad y(r) = \left(\frac{\text{Size} - 1}{2} - r\right) \times (\text{CellSize} + \text{Gap})$$
- **Bottom Booster & Tool Bar Area:** `Y ∈ [80, 380]` (height `300 px`) — 3 Booster buttons (`Hammer`, `Shuffle`, `+5 Moves`), the Combo/Hint status bar, and quick-open buttons for `100 Levels` / `XML Tool`.

### 3.4 Async Animation Spec with UniTask (Zero Coroutine)
All Gem motion uses a `UniTask.Yield(PlayerLoopTiming.Update, ct)` loop reading `ITimeService.DeltaTime` (freezes automatically on Pause) or optional `DOTween` (`GAMECORE_DOTWEEN`), with instant clean cancellation through `CancellationToken`:

| Animation Phase | Duration | Easing Curve | Detailed Behavior |
| :--- | :---: | :--- | :--- |
| **Select Pulse** | Loops every `0.5s` | `SineInOut` | The selected Gem's scale oscillates `1.0 → 1.12` + a bright highlight ring. |
| **Valid Swap** | `150 ms` | `OutCubic` | The 2 cells swap places smoothly; the cell the player selected/dragged gets a higher `sortingOrder`. |
| **Invalid Swap Bounce** | `120 ms` + `120 ms` | `OutQuad` → `InBack` | Moves to the target position in `120 ms`; with no match → shakes horizontally by `±6 px` and bounces back to its old position in `120 ms`. |
| **Pop & Clear Scale** | `140 ms` | `InBack(1.7)` | The Gem swells slightly `1.0 → 1.18` over `45 ms`, then shrinks `1.18 → 0.0` + fades alpha `1 → 0` over `95 ms` and spawns a Burst VFX. |
| **Special Spawn Morph** | `180 ms` | `OutBack(2.0)` | The Gems in the 4/L/T/5 group are pulled to the Anchor coordinate over `90 ms`, then the new Special pops in `0.4 → 1.2 → 1.0`. |
| **Special Blast Wave** | `160–240 ms` | `OutExpo` | Horizontal/vertical laser beams for `Striped`, a circular shockwave for `Bomb`, and multi-color lightning bolts from `Rainbow` to each target (stagger `18 ms`/bolt). |
| **Collapse & Gravity Fall** | `95 ms` + `38 ms × ΔRow` | `InQuad` + Landing Bounce `OutBack(1.3)` | Gems fall from above according to the `ΔRow` distance; new Gems spawn from `Row = -1, -2...` (outside the Board's `RectMask2D`) and fall with a `12 ms` stagger between columns. |
| **Deadlock Shuffle** | `420 ms` | `InOutCubic` | All normal Gems gather at the board center (`180 ms`), change color in memory, then spread out to their new positions (`240 ms`). |
| **Idle Hint Pulse** | Loops every `1.1s` | `SineInOut` | After `4.0s` without input, the hinted pair pulses with a yellow border and leans slightly toward each other (`±5 px`). |

---

## 4. Pure-C# Board Engine, Special Tiles & Special×Special Combo Matrix

### 4.1 Core Data Model (`TileCell` & `BoardResolutionStep`)
`PuzzleBoardEngine` has no dependency on `UnityEngine`. Every board change returns a list of immutable **Diff/Command Structs** so the Presentation layer can play the exact animations without guessing state:

```csharp
public enum SpecialType : byte
{
    None = 0,
    StripedH = 1,   // Clears the whole row
    StripedV = 2,   // Clears the whole column
    Bomb = 3,       // 3x3 explosion
    Rainbow = 4     // Clears every gem of one color
}

public struct TileCell
{
    public int TileId;          // Unique ID so the View can track fall/swap animations
    public int ColorId;         // 0..5 for normal Gems; -1 for Empty or Rainbow
    public SpecialType Special; // Special Tile type
    public byte IceHp;          // 0 = no ice, 1 = cracked ice, 2 = thick ice
    public bool IsEmpty => ColorId < 0 && Special != SpecialType.Rainbow;
    public bool IsSpecial => Special != SpecialType.None;
}

public readonly struct GridPos : IEquatable<GridPos>
{
    public readonly int Row, Col;
    public GridPos(int row, int col) { Row = row; Col = col; }
    public bool Equals(GridPos other) => Row == other.Row && Col == other.Col;
    public override int GetHashCode() => (Row << 8) | Col;
}

public sealed class CascadeStepResult
{
    public int ComboIndex;
    public List<GridPos> ClearedCells;
    public List<(GridPos Pos, int ColorId, SpecialType Special)> SpawnedSpecials;
    public List<(GridPos Pos, byte NewIceHp)> DamagedIceCells;
    public List<(GridPos Origin, SpecialType TriggeredType)> TriggeredSpecials;
    public List<(int TileId, GridPos From, GridPos To, bool IsNewSpawn, int ColorId)> FallMovements;
    public int ScoreGained;
    public int[] ClearedByColor; // length 6
}
```

### 4.2 Match Detection Algorithm & Special Tile Creation Rules
Instead of just marking a `bool[,]` array like the prototype, `PuzzleBoardEngine` runs a standard 3-step process:
1. **Horizontal & Vertical Run-Length Scan**: Finds every run of $\ge 3$ consecutive cells with the same `ColorId >= 0` (note that `Rainbow` has `ColorId = -1`, so it never matches by color).
2. **Connected Match Groups**: Uses BFS/Union-Find to merge horizontal and vertical runs of the same `ColorId` that share at least 1 cell into one `MatchGroup` (accurately detecting **L**, **T** and **+** shapes and runs of **4** and **5+**).
3. **Classification & Choosing the Special Spawn Anchor**:
   - **Anchor priority**: If the player has just swapped `(A, B)` and one of the two cells is in the `MatchGroup`, the new Special is preferably placed in the cell just swapped into that group; if it comes from an automatic Cascade, it is placed at the intersection of the L/T shape or the center cell of the straight run.

| `MatchGroup` Shape | Geometric Condition | Special Created | Orientation Notes |
| :--- | :--- | :--- | :--- |
| **Basic Match-3** | Straight run of exactly 3 (`maxH == 3, maxV <= 1` or vice versa) | `SpecialType.None` | Clears 3 cells normally. |
| **Straight Match-4** | Straight run of exactly 4 | `StripedH` or `StripedV` | **Horizontal** swap (or vertical match) → `StripedV`; **vertical** swap (or horizontal match) → `StripedH` (creating a tactically rich perpendicular blast direction). |
| **L / T / + Shape** | Intersection of 1 horizontal run $\ge 3$ and 1 vertical run $\ge 3$ (total $\ge 5$ cells) | `SpecialType.Bomb` | Keeps the `ColorId` of the match group. |
| **Straight Match-5+** | A single continuous straight run of $\ge 5$ cells | `SpecialType.Rainbow` | Sets `ColorId = -1`; highest priority when a run is both straight $\ge 5$ and crosses a T shape. |

### 4.3 The 6 Special×Special Combinations (When the Player Directly Swaps 2 Cells)
When the player swaps 2 adjacent cells `(A, B)`, if **both are Specials**, OR **one is a `Rainbow` and the other is a normal Gem**, the move is **always valid** (the usual Match-3 requirement is skipped) and the combo triggers right at the target coordinate `B`:

| Swap Combination | Combo Name | Blast Footprint | Base Score | Special Effect |
| :--- | :--- | :--- | :---: | :--- |
| `Striped` + `Striped` | **Cross Blast** | The whole row `B.Row` + the whole column `B.Col` (regardless of H or V). | `250` + `45/cell` | 2 perpendicular laser beams radiating from center `B`. |
| `Striped` + `Bomb` | **Giant Cross (3×Row + 3×Col)** | 3 rows `[B.Row-1 .. B.Row+1]` + 3 columns `[B.Col-1 .. B.Col+1]`. | `450` + `50/cell` | The Gem swells to a giant size before firing 6 parallel laser beams. |
| `Bomb` + `Bomb` | **5×5 Mega Blast** | The whole `5×5` square around `B`: `|r - B.Row| ≤ 2` and `|c - B.Col| ≤ 2`. | `500` + `55/cell` | Double shockwave + strong screen shake. |
| `Rainbow` + `Normal Gem(C)` | **Color Clear** | Every cell on the board with `ColorId == C` + the `Rainbow` cell itself. | `350` + `50/cell` | Fires rainbow lightning bolts at every gem of color `C`. |
| `Rainbow` + `Striped/Bomb(C)` | **Convert All & Trigger** | Finds every normal Gem of color `C`, **converts them all into copies of that Special** (for `Striped`, randomly assigned 50% H / 50% V), then detonates them all in sequence through the chain queue! | `600` + chain explosions | The biggest "wow" moment; extremely effective against 2-layer Ice. |
| `Rainbow` + `Rainbow` | **Full Board Wipe** | Wipes **100% of the cells on the whole board**, deals 1 damage to every Ice Blocker cell and triggers all other Specials. | `1000` + `60/cell` | A rainbow light wave sweeps from the center to the edges; automatically clears every Gem objective. |

### 4.4 Chain Reaction Algorithm (BFS) & Scoring Formula
- When a cell is destroyed by a normal Match or by another Special, if it holds a `Special` that has not exploded yet and is **not in the `triggeredSet`**:
  - Push `(Pos, Special)` into `Queue<GridPos> chainQueue` and mark it in `HashSet<GridPos> triggeredSet` (completely preventing infinite loops when 2 bombs explode over each other).
  - If a `Rainbow` cell is detonated indirectly by `Striped`/`Bomb` (not by a direct player swap), `Rainbow` automatically picks the `ColorId` **with the highest count on the board** (preferring a color in the `CollectColor` Objective) and performs a **Color Clear**.
- **Score formula for each Cascade step $k$ ($k = 1, 2, 3, \dots$):**
  $$\text{StepScore}(k) = \left(\text{NormalCleared} \times 35 + \text{SpecialCleared} \times 60 + \text{IceDamaged} \times 80 + \text{ComboBaseBonus}\right) \times M(k)$$
  with the Cascade multiplier: $M(k) = 1.0 + 0.5 \times (k - 1)$ (for example: Cascade 1 = `×1.0`, Cascade 2 = `×1.5`, Cascade 3 = `×2.0`, capped at `×5.0` to avoid score inflation on 8×8 boards).
- **End-of-Level Remaining Moves Bonus**: When the player completes all objectives with $R > 0$ moves left, each remaining move adds to a bonus of `150 × R` points (and up to `min(R, 4)` random cells turn into celebratory exploding `Striped` tiles if the "Sugar Crush" bonus mode is enabled), making 2–3 stars easier to reach.

---

## 5. Blockers, Level Objectives, Boosters, Deadlock & Hint System

### 5.1 Ice Blocker Rules
- Each cell `(r, c)` has an `IceHp ∈ {0, 1, 2}` property that is independent of the Gem on that cell.
- **How ice takes damage:**
  1. **Overlapping Match / Special Blast**: Any cell with `IceHp > 0` in the `ClearedCells` list of a Match step or inside a Special blast area loses `1` ice HP per Cascade step (never 2 HP in a single explosion, unless it takes 2 separate blasts in the chain or the `Hammer` hits it twice).
  2. **Adjacent Splash (Optional for hard levels with Frost Wall)**: For normal Ice cells, damage applies directly when the Gem on that cell breaks; only **Locked Ice** cells (introduced in Chapters 4–5) can also be damaged by Matches **adjacent in the 4 directions** (`|Δr| + |Δc| == 1`).
- When `IceHp` drops from `2 → 1` or `1 → 0`, `PuzzleBoardEngine` records it in `DamagedIceCells`, plays the `puz_ice_crack` SFX and decreases `ReactiveValue<int> IceRemaining` when it reaches `0`.

### 5.2 Level Objectives
A level (`PuzzleLevelConfig`) can combine **1 to 3 objective types** at the same time:
1. **Target Score (`TargetScore > 0`)**: Reach a total score $\ge \text{TargetScore}$.
2. **Collect Color (`CollectColorId >= 0, CollectTargetCount > 0`)**: Collect the required number of Gems of 1–2 specified colors.
3. **Clear Ice (`InitialIceCells.Count > 0`)**: Break 100% of the ice layers on the board (`IceRemaining == 0`).

The win condition `Score >= TargetScore && CollectRemaining == 0 && IceRemaining == 0` is checked **after the current Cascade chain has finished** (see the Edge Cases in section 11).

### 5.3 Three Active Booster Types (`PuzzleBoosterService`)
Each Booster's count is stored in `PuzzleProgressSaveData.BoosterInventory` (given for free by Milestone Chests or bought with the coins earned from completing levels):

| Booster | `BoosterType` | How It Works | Costs a Move? | Usage Conditions |
| :--- | :--- | :--- | :---: | :--- |
| **Hammer** | `BoosterType.Hammer` | Tap to enter aiming mode (a light dim Overlay over the board), then click **any 1 cell**: destroys the Gem in that cell and removes `1` ice HP (if any); if it hits a Special Tile, it **triggers that Special immediately** → enters `PuzzleResolveCascadeState` to handle falling & cascades. | **No** | Only in `PuzzleIdleInputState`, count > 0. Tap the Hammer button again or outside the board to cancel aiming (the hammer is not consumed). |
| **Shuffle** | `BoosterType.Shuffle` | Shuffles all normal Gems on the board (keeping the positions of `IceHp` and `Special` cells), guaranteeing that nothing explodes immediately and that there is **at least 1 valid move**. | **No** | Only in `PuzzleIdleInputState`, count > 0. |
| **+5 Moves** | `BoosterType.ExtraMoves` | Adds `+5` directly to `MovesLeft`, with a flying green number effect and an energy recharge SFX. Can be used during play or from the quick rescue button when moves are running out. | **No** | In `PuzzleIdleInputState` or the Out-of-Moves Popup (max 3 times/level). |

### 5.4 Automatic Deadlock Detection & Auto-Shuffle Algorithm
- The **`FindAllValidMoves()` algorithm** runs at the end of every Resolve turn before returning to `PuzzleIdleInputState`:
  - Scans every horizontally adjacent pair `(r, c) ↔ (r, c+1)` and vertically adjacent pair `(r, c) ↔ (r+1, c)` — only $2 \times \text{Size} \times (\text{Size} - 1)$ pairs in total (just **84 pairs** for `7×7`, executed in under **0.08 ms**).
  - A pair `(A, B)` is a **valid move** if:
    1. Neither is hard-locked, AND
    2. At least one cell is a `Rainbow`, OR both are `Special`, OR after a temporary swap there is a match run of $\ge 3$ passing through `A` or `B` (a local $O(1)$ check along the rows/columns of `A` and `B`, with no full-board scan!).
- **The `AutoShuffle()` mechanism** (when `FindAllValidMoves().Count == 0`):
  - Moves the FSM to `PuzzleDeadlockShuffleState`.
  - Collects the current colors of the normal cells and runs a Fisher-Yates shuffle (up to `20` attempts) to satisfy 2 invariants: **(a) No existing Match-3**, **(b) At least 1 valid move**.
  - **Fallback that guarantees 100% convergence**: If all 20 shuffles still fail (for example, the board has too few cells of the same color because of an extreme distribution), pick 3 random cells forming an L shape 1 swap away and synchronize their `ColorId` so that they create exactly 1 valid move without exploding on their own.

### 5.5 Hint System After 4 Seconds (`PuzzleHintService : ITickable`)
- `PuzzleHintService` implements `ITickable` (so it pauses automatically on `ITimeService.SetPaused(true)`).
- The `_idleSeconds` variable only accumulates while `FSM.CurrentState is PuzzleIdleInputState` and no modal Popup is open.
- When `_idleSeconds >= 4.0f` and no Hint is being shown:
  - Calls `_board.FindBestHintMove()` to pick the `(A, B)` pair with the **highest weight**:
    - Priority 1: `Special × Special` combo (weight `+100`).
    - Priority 2: A move that creates `Rainbow` (`+80`) / `Bomb` (`+65`) / `Striped` (`+50`).
    - Priority 3: A move that breaks a cell with `IceHp > 0` (`+40`) or matches the `CollectColorId` color (`+30`).
    - Priority 4: A move that creates a normal Match-3 (`+10`).
  - Publishes the `PuzzleHintShownEvent(r1, c1, r2, c2)` struct event on `IEventBus` so `PuzzleBoardView` starts the pulse on exactly those 2 cells.
- As soon as the player touches any cell, activates a Booster, or leaves `PuzzleIdleInputState`, `_idleSeconds = 0f` and `PuzzleHintClearedEvent` is published.

---

## 6. Turn-Based Async State Machine

### 6.1 Five-State Design on `AsyncStateMachine`
Uses `GameCore.Kernel.AsyncStateMachine` directly with 5 `IState` / `IState<TPayload>` classes registered explicitly with `fsm.AddState(...)` (no Reflection):

1. **`PuzzleIdleInputState : IState`**
   - `EnterAsync`: Unlocks interaction (`_state.InputLocked = false`) and restarts the Hint timer (`_hint.ResetAndEnable()`).
   - `ExitAsync`: Locks interaction immediately (`_state.InputLocked = true`) and turns off the Hint pulse.
2. **`PuzzleSwapState : IState<SwapRequestPayload>`**
   - Receives the coordinates `(R1, C1, R2, C2)` from clicking 2 adjacent cells or from a swipe (drag-swipe > `28 px`).
   - Plays the `150 ms` Swap animation + the `puz_swap` SFX.
   - Validity check: if it is `Special×Special`, `Rainbow+Gem`, or `_board.HasMatchesAfterSwap(...)` → subtract `1` from `MovesLeft` and move to `PuzzleResolveCascadeState` with `ResolvePayload(swap, isBooster: false)`.
   - If invalid → play the `puz_invalid` SFX + the `120 ms` bounce-back animation, revert the data on `_board`, then return to `PuzzleIdleInputState`.
3. **`PuzzleResolveCascadeState : IState<ResolvePayload>`**
   - Runs an async `while` loop until all matches & chain reactions are done:
     1. If the opening turn is a `Special×Special` Combo or the `Hammer` Booster, execute the corresponding blast at step `combo = 1`.
     2. Wait for the Pop & Special Blast animation (`160–220 ms`), update score, objectives and broken ice, play the rising-pitch SFX `1.0f + 0.12f * (combo - 1)`, and publish `PuzzleMatchClearedEvent`.
     3. Call `_board.CollapseAndRefill()`, which returns the `FallMovements` list, and wait for the gravity fall animation (`180–260 ms`).
     4. Scan the next `_board.FindMatchGroups()`; if matches remain, increment `combo++` and repeat.
   - After the Cascade loop has fully settled:
     - Check for a **Win** (`AreAllObjectivesMet()`) → move to `PuzzleWinLoseState` with `LevelResultPayload(won: true, ...)`.
     - Check for a **Loss** (`MovesLeft <= 0`) → move to `PuzzleWinLoseState` with `LevelResultPayload(won: false, ...)`.
     - Check for a **Deadlock** (`!_board.HasAnyValidMove()`) → move to `PuzzleDeadlockShuffleState`.
     - Otherwise → return to `PuzzleIdleInputState`.
4. **`PuzzleDeadlockShuffleState : IState`**
   - Shows the Toast/Banner `"No moves left — Shuffling!"`, plays the `puz_shuffle` SFX, waits for the `420 ms` gather-and-spread animation, calls `_board.AutoShuffleGuaranteed()`, updates the View, then returns to `PuzzleIdleInputState`.
5. **`PuzzleWinLoseState : IState<LevelResultPayload>`**
   - On a **Win**: runs the remaining-Move bonus sequence (if `MovesLeft > 0`), calculates the Stars (1–3), saves progress through `IAutoSaveService.MarkDirty(...)`, plays `puz_win`, and pushes `PuzzleResultPopupView` to the Priority Queue (`priority: 100`). When a level divisible by 10 is passed for the first time, it also pushes `MilestoneChestPopupView` (`priority: 90`) to open right after the Result Popup is closed!
   - On a **Loss**: plays `puz_lose` and pushes `PuzzleResultPopupView` (`won: false`, with the option to use the `+5 Moves` Booster or `RETRY`).

### 6.2 State Transition Diagram (Mermaid State Diagram)
```mermaid
stateDiagram-v2
    [*] --> PuzzleIdleInputState : StartLevelAsync()

    PuzzleIdleInputState --> PuzzleSwapState : Valid Adjacent Click / Swipe
    PuzzleIdleInputState --> PuzzleResolveCascadeState : Booster Hammer Used
    PuzzleIdleInputState --> PuzzleDeadlockShuffleState : Booster Shuffle Used

    PuzzleSwapState --> PuzzleIdleInputState : Invalid Swap (Bounce Back)
    PuzzleSwapState --> PuzzleResolveCascadeState : Match / Special Combo Found

    state PuzzleResolveCascadeState {
        [*] --> ResolveBlastAndMatch
        ResolveBlastAndMatch --> AnimatePopAndVFX : Rising Pitch Audio
        AnimatePopAndVFX --> CollapseAndRefill
        CollapseAndRefill --> CheckNextMatches
        CheckNextMatches --> ResolveBlastAndMatch : More Matches (combo++)
        CheckNextMatches --> [*] : Board Settled
    }

    PuzzleResolveCascadeState --> PuzzleWinLoseState : Objectives Met (Win) OR Moves == 0 (Lose)
    PuzzleResolveCascadeState --> PuzzleDeadlockShuffleState : Zero Valid Moves
    PuzzleResolveCascadeState --> PuzzleIdleInputState : Valid Moves Exist

    PuzzleDeadlockShuffleState --> PuzzleIdleInputState : Shuffle Complete

    PuzzleWinLoseState --> PuzzleIdleInputState : Next Level / Retry / +5 Moves Rescue
```

### 6.3 Input Locking & Re-Entrant State Transition Queue
- **Preventing re-entrancy with `AsyncStateMachine._pendingQueue`**: In `GameCore.Kernel.AsyncStateMachine`, when `PuzzleResolveCascadeState.EnterAsync(...)` calls `_fsm.ChangeStateAsync<PuzzleIdleInputState>(ct)` before `EnterAsync` returns, the `IsTransitioning == true` flag puts the request into `_pendingQueue` instead of making a stacked recursive call. The `RunTransitionLoopAsync` loop finishes the current `EnterAsync` before dequeuing the next item and running `ExitAsync → EnterAsync` in order.
- **Two-layer input lock**:
  1. Logic layer: `PuzzleGameController.HandleTileSelected` checks `if (_state.InputLocked || _fsm.IsTransitioning) return;`.
  2. UI layer: When changing levels or opening an important Popup, `IUIService.SetInputBlocked(true)` enables the `UILayer.Blocker` layer, which blocks all raycasts.
- **Safe cancellation**: Each level allocates a `CancellationTokenSource _levelCts` linked to `SceneCancellationToken`. When the player taps Restart, picks another level from the 100-level map, or the scene unloads, `_levelCts.Cancel()` stops every pending `UniTask.Delay` / animation in `PuzzleResolveCascadeState` without leaving ghost coroutines or `NullReferenceException` errors.

---

## 7. 100-Level Saga Progression & VirtualScrollView Map

### 7.1 `PuzzleLevelRepository` Architecture & 5 Saga Chapters (100 Levels)
`PuzzleLevelRepository` implements `IConfigRepository<int, PuzzleLevelConfig>` and provides 100 immutable levels (Read-Only MasterData), combining **15 signature handcrafted levels** (the tutorial & boss levels of each chapter: 1, 2, 3, 5, 10, 20, 21, 30, 40, 50, 60, 70, 80, 90, 100) with **per-Chapter balancing formulas** for the other 85 levels:

| Chapter | Level Range | Theme & New Mechanics | `GridSize` | `ColorCount` | Main Objective Types | Ice Cells | `TargetScore` & `MaxMoves` Formulas |
| :---: | :---: | :--- | :---: | :---: | :--- | :---: | :--- |
| **Ch.1: Crystal Meadow** | `1 – 20` | Introduction to Match-3, Striped, Bomb, Rainbow | `7×7` | `4` (Lv1–3) → `5` | Target Score + Collect Color (from Lv6) | `0` (Lv1–10) → `4–8` (HP1) | `Score = 500 + Lv × 130`; `Moves = 18 - (Lv % 4)` |
| **Ch.2: Frost Cavern** | `21 – 40` | Introduces Ice HP 1 & HP 2, ice-breaking combos | `7×7` | `5` → `6` (from Lv30) | Clear Ice + Target Score | `8–16` (30% HP2) | `Score = 1200 + Lv × 140`; `Moves = 20 - (Lv % 5)` |
| **Ch.3: Prism Ruins** | `41 – 60` | `8×8` board, 2-color collection + thick ice | `8×8` | `6` | Collect Color + Clear Ice | `14–22` (50% HP2) | `Score = 2000 + Lv × 160`; `Moves = 22 - (Lv % 5)` |
| **Ch.4: Astral Spire** | `61 – 80` | Tactical challenge with few moves, long combo chains | `8×8` | `6` | All 3 Objectives combined | `18–26` (70% HP2) | `Score = 3000 + Lv × 180`; `Moves = 20 - (Lv % 4)` |
| **Ch.5: Zenith Crown** | `81 – 100` | Peak levels, Level 100 Saga Boss (32 HP2 ice cells) | `8×8` | `6` | All 3 Objectives + Boss Ice | `22–32` (85% HP2) | `Score = 4500 + Lv × 210`; `Moves = 24 - (Lv % 5)` |

### 7.2 Star Rating Formula (1 / 2 / 3 Stars) & Milestone Chest
- **Star thresholds** (based on `FinalScore`, including the Remaining Moves Bonus):
  - **1 Star**: All objectives completed and `FinalScore >= TargetScore`.
  - **2 Stars**: `FinalScore >= TargetScore × 1.45` (or `MovesLeft >= 4` on completion).
  - **3 Stars**: `FinalScore >= TargetScore × 2.00` (or `MovesLeft >= 7` on completion).
- **Coin Economy & Milestone Chest**:
  - First completion of a level: `+50 Coins` (`+20 Coins` for each additional star earned when replaying to beat the star record).
  - Every **10 levels** (`Lv 10, 20, ..., 100`): Unlocks a **Milestone Chest** granting `+200 Coins`, `+1 Hammer`, `+1 Shuffle`, `+1 ExtraMoves` (recorded in `ClaimedMilestones` so it can only be claimed once).

### 7.3 4-Column `VirtualScrollView` Spec for the 100-Level Map
Uses `GameCore.UI.VirtualScrollView<LevelEntryModel, LevelGridItemView>` directly, inherited as `PuzzleLevelVirtualGrid`:
- **Mandatory rule**: **NEVER** attach a `GridLayoutGroup`, `VerticalLayoutGroup` or `ContentSizeFitter` to the `Content` of the `ScrollRect` (this avoids a Canvas `LayoutRebuild` every frame).
- **4-column grid configuration** (`ConfigureRuntime` or serialized in the Inspector):
  - `ScrollAxis.Vertical`, `_crossAxisCount = 4`, `_itemSize = (180, 140)`, `_spacing = (20, 20)`, `_paddingStart = (24, 24)`, `_paddingEnd = (24, 32)`, `_bufferLines = 2`.
  - Total virtual rows: $\lceil 100 / 4 \rceil = 25$ rows. The viewport shows ~5 rows + 2 buffer rows above/below = at most **28–32 GameObjects** in the pool for all 100 levels.
- **Reactive Binding**:
  - `PuzzleLevelSelectPresenter.OnOpenAsync` calls `Subscriptions.Add(View.Grid.Bind(_state.LevelCatalogItems, resetPosition: false));`
  - When a new level is won, `PuzzleGameController` updates `LevelCatalogItems.ReplaceAll(list)` → raising a single `CollectionChangeOp.Reset` event (0 GC) that refreshes the visible cells.
- **Display states of `LevelGridItemView : IVirtualScrollItem<LevelEntryModel>`**:
  - **Locked**: Dark gray background, lock icon, `Button.interactable = false`.
  - **Current Unlocked (the highest unlocked level)**: Glowing, pulsing gold border, `"PLAY"` badge, `Button.interactable = true`.
  - **Completed**: Background in the Chapter color (Green / Ice blue / Purple / Orange / Gold), showing the 1–3 gold stars actually earned.
  - **Milestone Badge**: Levels that are multiples of 10 (`10, 20, ..., 100`) show an extra small chest icon in the top-right corner (closed if unclaimed, open/ticked if claimed).
- **Jump to Current Level**: As soon as the Map Popup opens (and when the `"Jump to Current"` button is tapped), the Presenter calls:
  ```csharp
  int currentIndex = Mathf.Clamp(_state.SaveData.HighestUnlockedLevel - 1, 0, 99);
  await View.Grid.JumpToIndexAsync(currentIndex, duration: 0.35f, alignment: ScrollAlignment.Center, useUnscaledTime: true, ct: ViewToken);
  ```

---

## 8. Multi-Canvas MVP UI & HUD Spec

### 8.1 Canvas Layers (`UILayer`) & Close Policies (`ViewClosePolicy`)
All UI is managed through `IUIService` with `UIRootConfig.PortraitOverlay` and `UICatalogSO` (or `DictionaryUIViewCatalog` when running procedurally):

| View Class | Presenter Class | `UILayer` | `ViewClosePolicy` | `IsSceneBound` | Behavior Notes |
| :--- | :--- | :---: | :---: | :---: | :--- |
| `PuzzleBoardView` | `PuzzleBoardPresenter` | `Screen` | `CanvasToggle` | `true` | The main gameplay screen; `CanvasToggle` keeps the UI tree intact with no rebuild cost. |
| `PuzzleLevelSelectPopupView` | `PuzzleLevelSelectPresenter` | `Popup` | `HideAndCache` | `true` | The `VirtualScrollView` 100-level map; the pooled items stay cached so reopening takes < 1 ms. |
| `PuzzleResultPopupView` | `PuzzleResultPopupPresenter` | `Popup` | `HideAndCache` | `true` | Opened through `EnqueueAsync(..., priority: 100)` after a Win/Loss. |
| `MilestoneChestPopupView` | `MilestoneChestPopupPresenter` | `Popup` | `DestroyAndRelease` | `true` | Opened through `EnqueueAsync(..., priority: 90)` right after the Result Popup on levels 10/20/.../100; frees RAM after claiming. |
| `PuzzlePauseSettingsView` | `PuzzlePauseSettingsPresenter` | `Popup` | `HideAndCache` | `true` | Contains the BGM/SFX Audio sliders, Hint Toggle, Resume, Restart and the XML Tool button; implements `IBackHandler`. |
| `PuzzleXmlToolPopupView` | `PuzzleXmlToolPresenter` | `Popup` | `DestroyAndRelease` | `true` | Tool to Export the current level to XML & Import an XML file into the board to test/share custom levels. |
| `PuzzleComboToastView` | *(Simple `UIViewBase<ToastModel>`)* | `Toast` | `CanvasToggle` | `true` | Notification banner for `"DEADLOCK — SHUFFLING!"`, `"EXPORTED XML!"`; does not block board input. |
| `TransitionFadeOverlay` | *(Simple `UIViewBase`)* | `Overlay` | `CanvasToggle` | `false` | Used as the `ActivationGate` during scene transitions. |
| *(Built-in Input Blocker)* | *(Managed by `UIService`)* | `Blocker` | — | `false` | Enabled automatically by `UIOpenOptions.BlockInputDuringTransition` or `_ui.SetInputBlocked(true)`. |

### 8.2 HUD & Popup Component Details
1. **Top HUD (in `PuzzleBoardView`)**:
   - **Level Badge**: `"LEVEL 24"` + the Chapter name.
   - **Star Progress Bar**: A smooth fill bar with 3 Star marks (`1.0×`, `1.45×`, `2.0×` of `TargetScore`); each star lights up + bounces with `OutBack` as soon as its threshold is reached during play.
   - **Objective Chips (1–3 chips)**: Objective icon + remaining count (`Score: 1,240/1,500`, `Ruby: 12`, `Ice: 6`), turning into a green tick when completed.
   - **Moves Counter**: A large, prominent number; turns red-orange with a warning pulse when `MovesLeft <= 3`.
2. **Interactive Grid Board + Booster Bar**:
   - The grid supports **both control styles**: (a) Click cell 1 → Click an adjacent cell 2, and (b) **PointerDown + Drag beyond `28 px`** in one of 4 directions for an instant one-finger swap.
   - **Booster Bar**: 3 buttons (`Hammer`, `Shuffle`, `+5 Moves`) with a reactive count badge (`ReactiveValue<int>`) and a glowing border while `Hammer` aiming mode is active.
3. **Floating Combo & Score Popups**:
   - Managed by `IPrefabPoolService` (group `"PuzzleUI_FX"`, `maxSize: 24`, `PoolLimitMode.RecycleOldest`), spawned at the center of the Match group with the text `"+240"`, `"CASCADE x3!"`, `"MEGA BLAST!"`, floating up `60 px` and fading out over `650 ms` (`DespawnAfter(go, 0.65f)`).
4. **Priority Popup Queue & Back Navigation (`GoBackAsync`)**:
   - When level 10 is completed: `PuzzleWinLoseState` calls `EnqueueAsync<PuzzleResultPopupView>(model, priority: 100)` and `EnqueueAsync<MilestoneChestPopupView>(chestModel, priority: 90)`. `UIService` shows the Result first; as soon as the player taps close/continue, the Milestone Chest opens automatically in sequence without overlapping.
   - Pressing the `Escape` key (Desktop) or the Back button (Android) calls `_ui.GoBackAsync(ct)`: it checks the `IBackHandler` of the topmost View (if aiming the Hammer → cancel aiming; if Pause/Map/XML is open → close the Popup; if on the main gameplay screen → open the Pause Modal).
5. **In-Game XML Level Export / Import Tool (`PuzzleXmlToolPopupView`)**:
   - **Export Current Level**: Calls `IStorageService.Save($"level_{id}", currentConfig, StorageOptions.Custom(exportDir, StorageFormat.Xml))` → shows the actual path + a Copy Path button.
   - **Import XML Level**: Lists the available `.xml` keys through `_storage.ListKeys(xmlOpt)` or accepts a file name → `_storage.Load<PuzzleLevelConfig>(key, null, xmlOpt)` → validates the bounds (`GridSize ∈ [5, 8]`, `ColorCount ∈ [3, 6]`, `MaxMoves ∈ [5, 50]`, `TargetScore >= 100`) → loads it for immediate playtesting without overwriting the original MasterData.

---

## 9. Rising-Pitch Audio Pipeline & Juice VFX

### 9.1 Procedural Audio Catalog & `AudioLibrarySO`
All SFX and BGM can be synthesized procedurally into 22.05 kHz/44.1 kHz PCM `AudioClip` assets at boot (no separate files needed to run right away) and are easy to replace with `.wav`/`.ogg` files through Addressables keys in `AudioLibrarySO`:

| Clip ID | `AudioChannel` | Procedural Waveform Spec / Sound Design | `DefaultVolume` | `CooldownSeconds` | `MaxPolyphony` |
| :--- | :---: | :--- | :---: | :---: | :---: |
| `bgm_saga_loop` | `Music` | Warm pentatonic marimba/pad chords, seamless loop (`Loop = true`), crossfade `0.8s`. | `0.35` | `0.0` | `1` |
| `puz_select` | `Ui` | Short crystal tap at `880 Hz`, `55 ms`, fast-decay envelope. | `0.40` | `0.03` | `3` |
| `puz_swap` | `Sfx` | Whoosh (filtered noise + sine sweep `300→620 Hz`), `110 ms`. | `0.45` | `0.04` | `3` |
| `puz_invalid` | `Sfx` | Low thud (double thud `180→110 Hz`), `140 ms`, conveying a bounce-back feel. | `0.55` | `0.08` | `2` |
| `puz_match` | `Sfx` | Clear chime (sine + 2nd harmonic `520→780 Hz`), `150 ms`. | `0.50` | `0.03` | `5` |
| `puz_special_create` | `Sfx` | Bright rising 3-note arpeggio (`C5-E5-G5`), `220 ms`. | `0.60` | `0.05` | `3` |
| `puz_striped_zap` | `Sfx` | High-frequency laser sweep `1200→320 Hz`, `200 ms`. | `0.62` | `0.04` | `4` |
| `puz_bomb_boom` | `Sfx` | Punchy low explosion (`140→42 Hz` + white noise burst), `280 ms`. | `0.70` | `0.05` | `4` |
| `puz_rainbow_beam` | `Sfx` | Long sparkling chord sweep (`660→1760 Hz` shimmer), `380 ms`. | `0.72` | `0.06` | `3` |
| `puz_ice_crack` | `Sfx` | Sharp, tight ice crack (high-pass burst `2800 Hz` + click), `120 ms`. | `0.55` | `0.03` | `5` |
| `puz_shuffle` | `Ui` | Fast 4-beat card shuffle sequence, `360 ms`. | `0.50` | `0.15` | `2` |
| `puz_win` | `Ui` | 4-note major victory fanfare (`C5-E5-G5-C6`), `550 ms`. | `0.65` | `0.20` | `1` |
| `puz_lose` | `Ui` | Gentle falling 3-note sequence (`G4-Eb4-C4`), `480 ms`. | `0.55` | `0.20` | `1` |

### 9.2 Rising-Pitch Formula by Cascade Combo
Each consecutive Cascade step raises the pitch of `puz_match` to build excitement (Dopamine escalation), with a cap to keep it from becoming shrill:
$$\text{Pitch}(\text{combo}) = \min\Big(2.0,\; 1.0 + 0.12 \times (\text{combo} - 1)\Big)$$
*(Note: With `combo` starting at `1`, step 1 = `1.00`, step 2 = `1.12`, step 3 = `1.24`, ..., reaching the `2.00` cap at combo $\ge 9$; applying the formula `1.0 + 0.12 * combo` with a 0-based index gives exactly equivalent results.)*

Playback configuration in `PuzzleResolveCascadeState`:
```csharp
var opt = AudioPlayOptions.DefaultSfx;
opt.Pitch = Mathf.Min(2.0f, 1.0f + 0.12f * (step.ComboIndex - 1));
opt.PitchVariance = 0.015f; // Very slight variation to avoid comb filtering
_audio.PlayAsync("puz_match", opt, ct).Forget();
```

### 9.3 Juice VFX Pipeline & Safe Pooling
- **Smooth prewarm without frame hitches**: On entering the Scene, call `await _pool.PrewarmAsync(...)` or the synchronous `Prewarm` for the 4 VFX groups registered with `_pool.RegisterSceneBoundGroup("PuzzleVFX")`:
  1. `vfx_gem_burst` (`maxSize: 48`, `PoolLimitMode.RecycleOldest`): Burst particles recolored by `GemColor` right in `IPoolable.OnSpawned()`.
  2. `vfx_ice_shatter` (`maxSize: 24`, `PoolLimitMode.RecycleOldest`): 6 spinning ice crystal shards affected by gravity.
  3. `vfx_line_beam` (`maxSize: 16`, `PoolLimitMode.RecycleOldest`): Horizontal/vertical laser beams for `Striped` & `Giant Cross`.
  4. `vfx_shockwave` (`maxSize: 8`, `PoolLimitMode.RecycleOldest`): Shockwave ring for `Bomb` & `Rainbow`.
- **Micro Screen-Shake**: Shakes the board container (not the HUD) with an amplitude of `4 px` (`100 ms`) when a `Bomb` explodes and `9 px` (`180 ms`) when `Bomb+Bomb`, `Striped+Bomb` or `Rainbow+Rainbow` triggers.
- All VFX return to the pool automatically with `_pool.DespawnAfter(go, duration)`, which uses `ITimeService` (stopping exactly when the player Pauses).

---

## 10. Multi-Format & Multi-Location Persistence

### 10.1 Three Parallel Storage Channels on `IStorageService`
Demo 3 showcases the power of the 3 orthogonal axes (`Format × Location × Pipeline`) of `GameCore.Storage`:

| Data | Key | `StorageOptions` | Format & Security | Write Frequency |
| :--- | :--- | :--- | :--- | :--- |
| **Saga Progress, Stars, Coins, Boosters** | `"puzzle_progress"` | `StorageOptions.Secure("Puzzle_Slot1", compress: true)` | `Json` → `GZipCompressor` → `AES-256` → `PersistentData/Puzzle_Slot1/` + atomic `.tmp` + `.bak` | Debounced via `IAutoSaveService.MarkDirty(..., debounceSeconds: 1.0f)` + automatic synchronous flush on Pause/Quit. |
| **Audio Settings & Options** | `"puzzle_settings"` | `StorageOptions.Prefs(encrypt: false)` | `Json` → `PlayerPrefs` (instant fast read/write, no `.bak` kept). | Saved directly when Settings closes, or debounced by `0.4s` while dragging a slider. |
| **Custom Level Export / Import** | `$"level_{id}"` | `StorageOptions.Custom(exportDir, StorageFormat.Xml, encrypt: false)` | `Xml` (`XmlDataSerializer`) → `CustomPath` (`<persistentDataPath>/PuzzleExports/`), readable in a text editor so designers can edit it by hand. | When the player taps the Export / Import buttons. |

### 10.2 Data Schema & Version Migration (`IVersionedData` + `ISaveMigrator`)
```csharp
[Serializable]
public sealed class PuzzleProgressSaveData : IVersionedData
{
    public int SchemaVersion { get; set; } = 2; // V1: only had HighestUnlockedLevel + StarsByLevel
    public int HighestUnlockedLevel = 1;
    public Dictionary<int, int> StarsByLevel = new();
    public int Coins = 150;
    public Dictionary<BoosterType, int> BoosterInventory = new()
    {
        { BoosterType.Hammer, 3 },
        { BoosterType.Shuffle, 3 },
        { BoosterType.ExtraMoves, 2 }
    };
    public HashSet<int> ClaimedMilestones = new();
}

[Serializable]
public sealed class PuzzleSettingsData
{
    public float MusicVolume = 0.7f;
    public float SfxVolume = 0.85f;
    public bool MusicMuted = false;
    public bool SfxMuted = false;
    public bool EnableHints = true;
    public bool EnableScreenShake = true;
}
```
- **V1 → V2 Migration (`PuzzleProgressV1ToV2Migrator : ISaveMigrator`)**: Registered through `container.RegisterCollectionItem<ISaveMigrator>(...)`. When reading a save file from the V1 prototype (`SchemaVersion == 1`), the migrator automatically initializes `Coins = 150`, fills in the default `BoosterInventory`, creates an empty `ClaimedMilestones` and raises `SchemaVersion = 2`.

### 10.3 Atomic Write Flow & `.bak` Recovery
```mermaid
flowchart LR
    Dirty["Gameplay Change (Win / Spend Booster)"] --> AutoSave["IAutoSaveService.MarkDirty (debounce 1.0s)"]
    AutoSave --> Encode["NewtonsoftJsonSerializer → GZip → AES-256"]
    Encode --> WriteTmp["LocalFileBackend: Write puzzle_progress.json.tmp"]
    WriteTmp --> AtomicSwap["File.Replace(.tmp → .json, backup: .bak)"]
    AppPause["OnApplicationPause / Quit"] --> FlushSync["IAutoSaveService.FlushAllImmediate()"]
    FlushSync --> Encode

    Load["LoadAsync('puzzle_progress')"] --> ReadMain{"Read .json & decrypt OK?"}
    ReadMain -- Yes --> Migrate["ISaveMigrator (V1→V2)"] --> Ready["PuzzleSessionState.SaveData"]
    ReadMain -- Error/Corrupted --> Preserve["Rename corrupted file → .corrupt"]
    Preserve --> ReadBak{".bak file exists & is valid?"}
    ReadBak -- Yes --> Migrate
    ReadBak -- No --> DefaultData["Return new PuzzleProgressSaveData()"]
```

---

## 11. Edge-Case Handling Matrix & Performance Engineering

### 11.1 Matrix of 22 Critical Edge Cases to Control
| # | Edge-Case Scenario | Risk If Unhandled | Required Technical Solution |
| :-: | :--- | :--- | :--- |
| 1 | **Very fast repeated clicks during a Cascade** | Triggers 2 overlapping Swaps and corrupts the board data. | Check `_state.InputLocked || _fsm.IsTransitioning` in `HandleTileSelected`; input only reopens in `PuzzleIdleInputState.EnterAsync`. |
| 2 | **Click and Drag-Swipe conflict on the same cell** | The player starts swiping from cell A to B, but releasing the pointer also fires `OnClick` selecting B. | `PuzzleTileInputHandler` sets the `_dragTriggered = true` flag when the `28 px` threshold is passed and ignores `OnPointerClick` in the same touch cycle. |
| 3 | **A chain triggers 2 Specials at the same time** | The effect of 1 of the 2 Specials is lost, or the score is calculated incorrectly. | Push both into `chainQueue` in BFS order; play the explosions in the same wave but accumulate the full score. |
| 4 | **Infinite loop when 2 Bombs are within each other's blast range** | The game hangs (`StackOverflow` / infinite loop). | Every Special cell pushed into `chainQueue` is immediately recorded in `HashSet<GridPos> triggeredSet`; it is never queued a second time. |
| 5 | **Swapping a `Rainbow` with a cell that has an Ice Blocker (HP 1/2)** | The target color is unclear or the ice takes no damage. | If the other cell holds a normal Gem of color `C` (even with Ice underneath), `Rainbow` clears every gem of color `C` **and** removes `1` ice HP from both Swap cells and from the ice cells holding color `C`. |
| 6 | **Swapping `Rainbow + Rainbow` on a board with Ice HP 2** | The player expects everything to be cleared, but Ice HP 2 drops to HP 1. | By the rules: `Rainbow + Rainbow` deals exactly **1 damage** to every ice cell (HP2 → HP1, HP1 → 0) and clears all Gems; clear, fair and consistent. |
| 7 | **A new Special created by a Match-4 explodes in the same step** | The newly created Striped/Bomb is destroyed by the very match that created it. | Keep the `NewlySpawnedSpecials` set separate from the current step's `ClearedCells`; a new Special is immune to destruction until the next Cascade step. |
| 8 | **0 valid moves right after a Refill** | The player is completely stuck and cannot continue. | At the end of `PuzzleResolveCascadeState`, call `!_board.HasAnyValidMove()` → move automatically to `PuzzleDeadlockShuffleState`. |
| 9 | **20 random Shuffles still produce no valid move** | Infinite loop in `AutoShuffle`. | Use the 100% guaranteed Fallback branch: force the same `ColorId` onto 3 cells in an L configuration 1 swap away and confirm there is no existing match. |
| 10 | **Winning on the last move (`MovesLeft == 0`) thanks to a Cascade** | Checking `MovesLeft <= 0` before the win condition makes the player Lose unfairly! | **Always check `AreAllObjectivesMet()` BEFORE `MovesLeft <= 0`**, and only after the Cascade loop has fully settled. |
| 11 | **Winning early while a Cascade is still in progress** | Cutting off an exploding combo ruins the satisfying feel and costs Star points. | Do not break out of the `while (matches.Count > 0)` loop. Let the whole Cascade chain finish and accumulate its score/stars before moving to `PuzzleWinLoseState`. |
| 12 | **Using the `Hammer` on a cell with a `Rainbow` or `Bomb`** | The hammer wastes the Special instead of detonating it. | `Hammer` on a Special Tile **triggers that Special's effect** (`Rainbow` automatically picks the most common/objective color), then the Cascade runs normally. |
| 13 | **Using the `Hammer` on an Ice HP 2 cell without a Gem (if extended) or on Gem+Ice** | Only the Gem is destroyed and the ice HP is not reduced. | `Hammer` always applies both: destroy/trigger the Gem + remove `1` Ice HP at the target coordinate. |
| 14 | **Tapping a Booster button during a Cascade animation** | State conflict between the Booster and the Cascade. | All Booster buttons are disabled (`interactable = false`) and additionally blocked in the Service layer when `FSM.CurrentState is not PuzzleIdleInputState`. |
| 15 | **Pausing while Gems are falling or a Cascade is in a delay** | Animations keep running behind the Pause Popup. | Every animation loop uses `ITimeService.DeltaTime` and `UniTask.Delay(..., DelayType.DeltaTime)`, stopping as soon as `_time.SetPaused(true)`; only UI Fades use unscaled time. |
| 16 | **Fast scrolling through 100 levels in the `VirtualScrollView` causes a GC Spike** | FPS drops on mid-range mobile devices due to string/closure allocation. | `LevelGridItemView` is reused without allocating new closures in `Bind()`; the strings `"LV 1".."LV 100"` are cached in a static array; no `LayoutGroup` is attached. |
| 17 | **A `Rainbow + Rainbow` explosion on an `8×8` board (64 cells) overflows the VFX Pool** | A burst of 64+ particle systems drops FPS to < 30. | Cap at `maxSize: 48` + `PoolLimitMode.RecycleOldest` on `IPrefabPoolService`, and stagger particle spawning in waves from the center (`3–4` cells/frame) to hold a stable 60 FPS. |
| 18 | **Quick double tap on the Map / Settings Popup button** | Opens 2 overlapping Popup copies or breaks the history stack. | `IUIService.OpenAsync<TView>` has a built-in in-flight lock (`_inFlightOpens`) that completely blocks duplicate opens. |
| 19 | **The `.json` save file is corrupted by a sudden power loss** | Crash on deserialize, or all 100 levels of progress are lost. | `LocalFileBackend` writes atomically `.tmp → .json` and creates `.bak`; when `LoadAsync` fails, it keeps the corrupted copy as `.corrupt` and recovers automatically from `.bak`. |
| 20 | **Importing a hand-edited XML file with a broken structure or negative/out-of-range values (`GridSize = 99`)** | `IndexOutOfRangeException` or memory overflow when building the board. | `PuzzleXmlImportValidator` checks for `null`, catches `XmlException`, clamps & rejects every out-of-range field (`GridSize ∈ [5..8]`, `ColorCount ∈ [3..6]`, `MaxMoves ∈ [5..50]`) and shows a clear error Toast. |
| 21 | **Unloading the Scene or Restarting the level while `ResolveCascadeState` is awaiting `UniTask.Delay`** | Task leaks, the new board's data gets overwritten, or `MissingReferenceException`. | Every `await` receives the `ct` linked from `_levelCts` & `SceneCancellationToken`; `OperationCanceledException` is caught cleanly; `SubscriptionBag` and `IAssetScope` call `Dispose()` automatically. |
| 22 | **Running a WebGL build without local file system support** | Writing `PersistentData` files fails in the browser. | `StorageService.NormalizeOptionsForPlatform` automatically routes `StorageLocation.PersistentData` to `PlayerPrefs`/IndexedDB on `UNITY_WEBGL`; XML Export on WebGL instead copies the XML string to the Clipboard/RawText preview. |

### 11.2 Performance Budget (60 FPS Target)
| Item | Target Budget | Technical Measures Applied |
| :--- | :---: | :--- |
| **Frame Time (Normal Gameplay)** | `< 8.0 ms` (CPU) | The pure C# `PuzzleBoardEngine` uses no per-cell `MonoBehaviour.Update` (49–64 cells are coordinated centrally by 1 `PuzzleBoardView`). |
| **Frame Time (Peak Rainbow+Rainbow)** | `< 14.0 ms` (CPU) | VFX Pool `RecycleOldest` (`maxSize: 48`), Audio `MaxPolyphony` & `CooldownSeconds`, no new `List`/`HashSet` allocations in the Cascade loop (internal buffers are reused). |
| **GC Allocation (Idle / Scrolling 100 Levels)** | `0 B / frame` | `readonly struct` EventBus, `ReactiveList` struct notifications, `VirtualScrollView` without `LayoutGroup`, cached HUD strings. |
| **Draw Calls (Board + HUD)** | `< 25` Batches | Pack all Gem + Special + Ice + UI Icon Sprites into 1 `SpriteAtlas`; separate the `Screen` Canvas from the `Popup` Canvas so board animation does not dirty the static Canvas. |
| **RAM Footprint (UI + Audio + VFX)** | `< 65 MB` | `ViewClosePolicy.DestroyAndRelease` for rarely used Popups (`MilestoneChest`, `XmlTool`); `IAssetScope` releases assets as soon as the View/Scene closes. |

---

## 12. Scene Tree, Prefab Blueprints & Verification Test Plan

### 12.1 Assembly Architecture (`.asmdef`) & Scene Tree
```text
Assets/Game/Features/MatchPuzzle/
├── GameCore.Demo.MatchPuzzle.Domain.asmdef       # References: GameCore.Kernel, GameCore.Abstractions, UniTask (Pure C# — 0 Unity UI)
├── GameCore.Demo.MatchPuzzle.Presentation.asmdef # References: Domain, GameCore.Kernel, GameCore.Abstractions, GameCore.UI, UniTask
├── GameCore.Demo.MatchPuzzle.Bootstrap.asmdef    # References: All GameCore.* Concrete Installers + Domain + Presentation (Composition Root ONLY)
└── Tests/
    ├── EditMode/GameCore.Demo.MatchPuzzle.Tests.EditMode.asmdef
    └── PlayMode/GameCore.Demo.MatchPuzzle.Tests.PlayMode.asmdef
```

**Scene Hierarchy Structure (`MatchPuzzle.unity` — 100% Clean Composition Root):**
```text
MatchPuzzle.unity
├── [Bootstrapper] PuzzleDemoBootstrapper   (Or PuzzleSceneScopeBootstrapper when booting from Boot.unity)
├── Main Camera                             (Orthographic, Solid Color #141926)
├── EventSystem                             (StandaloneInputModule / InputSystemUIInputModule)
└── [Runtime Auto-Created by GameCore]
    ├── [GameCore_TickRunner]               (DontDestroyOnLoad — drives ITickable / IUnscaledTickable)
    ├── [GameCore_UIRoot]                   (6 Sub-Canvas: Background, Screen, Popup, Toast, Overlay, Blocker)
    │   ├── Layer_Screen/PuzzleBoardView
    │   ├── Layer_Popup/PuzzleLevelSelectPopupView (contains PuzzleLevelVirtualGrid + ~28 pooled LevelGridItemView)
    │   ├── Layer_Popup/PuzzleResultPopupView
    │   └── Layer_Toast/PuzzleComboToastView
    ├── [GameCore_AudioRoot]                (Pooled AudioSources + 2 BGM Crossfade Sources)
    └── [GameCore_PoolRoot]                 (Groups: "PuzzleVFX", "PuzzleUI_FX" — Scene-Bound)
```

### 12.2 Prefab & ScriptableObject Blueprints
| Asset | Standard Path / Key | Core Components |
| :--- | :--- | :--- |
| `PuzzleUICatalog.asset` | `Assets/Game/Configs/PuzzleUICatalog.asset` | `UICatalogSO` mapping 6 View Types → Prefab or Addressables key. |
| `PuzzleAudioLibrary.asset` | `Assets/Game/Configs/PuzzleAudioLibrary.asset` | `AudioLibrarySO` declaring 13 `AudioClipEntry` items + `ChannelMixers` (`Music`, `Sfx`, `Ui`). |
| `PuzzlePoolCatalog.asset` | `Assets/Game/Configs/PuzzlePoolCatalog.asset` | `PoolCatalogSO` configuring Prewarm & `PoolLimitMode.RecycleOldest` for 4 VFX + Floating Score Text. |
| `PF_PuzzleBoardView.prefab` | `Assets/Game/Prefabs/UI/PF_PuzzleBoardView.prefab` | Top HUD (Level, StarsBar, Objectives, Moves), `BoardContainer` (`RectMask2D`), Bottom Booster Bar. |
| `PF_PuzzleTileCell.prefab` | `Assets/Game/Prefabs/UI/PF_PuzzleTileCell.prefab` | `Image` (CellBg), `Image` (GemSprite), `Image` (SpecialOverlay), `Image` (IceLayer), `Image` (SelectHighlight), `PuzzleTileInputHandler`. |
| `PF_LevelSelectPopup.prefab` | `Assets/Game/Prefabs/UI/PF_LevelSelectPopup.prefab` | Header with total stars (`X / 300 ★`), `Jump To Current` button, `ScrollRect` + `PuzzleLevelVirtualGrid` (no `LayoutGroup`). |
| `PF_LevelGridItem.prefab` | `Assets/Game/Prefabs/UI/PF_LevelGridItem.prefab` | `LevelGridItemView : IVirtualScrollItem<LevelEntryModel>` (Background, LevelText, 3 Star Icons, Lock/Chest Badge). |

### 12.3 Verification Test Plan

#### A. EditMode Unit Tests (Pure C# Headless — Runs in < 2 seconds on CI)
1. **Board Generation & Invariants (`BoardEngineTests`)**:
   - `GenerateBoard_HasZeroInitialMatches_AndAtLeastOneValidMove`: Run with 500 random seeds for both `7×7` (5 colors) and `8×8` (6 colors).
   - `AreAdjacent_RejectsDiagonalsAndSameCell`: Confirm that only Manhattan distance = `1` is accepted.
2. **Match Classification & Special Spawning (`SpecialCreationTests`)**:
   - Verify that `StripedH` / `StripedV` are created correctly for a Match-4 according to the swap direction.
   - Verify that a `Bomb` is created for **L**, **T** and **+** shapes in every 90° rotation.
   - Verify that a `Rainbow` is created for a straight Match-5 and that `Rainbow` takes priority when a run of 5 crosses a T shape.
3. **The 6 Special×Special Combinations & Chain Reaction (`SpecialComboTests`)**:
   - 6 independent tests for: `Striped+Striped`, `Striped+Bomb` (exactly 3 rows + 3 columns), `Bomb+Bomb` (exactly 25 cells, `5×5`, at the center; clamped to the edges in corners), `Rainbow+Gem`, `Rainbow+Special` (converts every gem of the target color, then detonates them all), `Rainbow+Rainbow` (wipes 100% of the board).
   - `ChainBlast_TwoAdjacentBombs_TerminatesWithoutInfiniteLoop`: Confirm that `triggeredSet` prevents infinite loops.
4. **Blocker, Booster, Deadlock & Hint (`MechanicsTests`)**:
   - `IceBlocker_HP2_TakesTwoSeparateHitsToClear`: Confirm HP 2 → 1 → 0 and that `IceRemaining` decreases.
   - `HammerBooster_OnSpecialTile_TriggersSpecialEffect`: Confirm that the Hammer detonates Bomb/Striped.
   - `DeadlockDetector_DetectsZeroMoves_AndAutoShuffleGuaranteesValidMove`: Build a deadlocked board by hand → confirm `HasAnyValidMove() == false` → call `AutoShuffle()` → confirm `HasAnyValidMove() == true` with no existing match.
   - `HintService_PrioritizesSpecialComboOverNormalMatch3`: Confirm that the hint weights are correct.
5. **100-Level Balance, Storage Migration & XML Validation (`ProgressionAndStorageTests`)**:
   - `LevelRepository_All100Levels_ValidBoundsAndIncreasingChallenge`: Check all 100 levels without exception, `TargetScore > 0`, `MaxMoves >= 10`.
   - `MonteCarlo_10000Swaps_NoExceptionOrNaN`: Simulate 10,000 random swaps on the board to ensure no empty cells remain after a Refill.
   - `SaveMigrator_V1ToV2_PreservesStarsAndAddsDefaultBoosters`: Test the save data upgrade.
   - `XmlLevelImport_RejectsMalformedOrOutOfRangeConfig`: Test rejection of malformed XML / `GridSize = 99`.

#### B. PlayMode End-to-End Tests (Unity Runtime Integration)
1. **`PlayMode_FullSwapAndCascadeLoop_UpdatesScoreAndAudioPitch`**: Start `PuzzleDemoBootstrapper`, inject a fixed seed containing a move that creates a x2 Cascade, simulate 2 valid clicks → confirm that the FSM goes through `PuzzleIdleInputState → PuzzleSwapState → PuzzleResolveCascadeState → PuzzleIdleInputState`, the score increases according to the formula, and input stays locked throughout the animation phase.
2. **`PlayMode_InvalidSwap_BouncesBackWithoutConsumingMove`**: Simulate a swap that creates no match → confirm that `MovesLeft` is unchanged and both cells return to their original positions.
3. **`PlayMode_VirtualScrollView_100Levels_MaintainsLowInstanceCountAndJumps`**: Open `PuzzleLevelSelectPopupView`, confirm that the number of active children of `Content` is $\le 32$ even though `LevelCatalogItems.Count == 100`, call `JumpToIndexAsync(74)` → confirm that the `LV 75` cell is in view and that clicking it opens level 75.
4. **`PlayMode_WinMilestoneLevel10_ShowsResultThenChestInPriorityOrder`**: Simulate completing level 10 → confirm that `PuzzleResultPopupView` (priority 100) opens first; after the Result closes, `MilestoneChestPopupView` (priority 90) opens next automatically and correctly grants `+200 Coins` and the Boosters.
5. **`PlayMode_EncryptedSaveBackupRecovery_AndXmlExportImport`**: Save progress through `StorageOptions.Secure("Puzzle_Slot1")`, deliberately overwrite the main `.json` file with garbage (keeping `.bak`), reload → confirm full recovery from `.bak`; Export the current level to XML → read it back through XML Import → confirm that all parameters match 100%.
6. **`PlayMode_SceneUnloadMidCascade_CancelsCleanlyWithZeroLeaks`**: Trigger a Cascade, then immediately cancel the `CancellationToken` / unload the scene → confirm that there are no exception logs, that `PrefabPoolService` has cleaned up the `"PuzzleVFX"` group, and that every `SubscriptionBag` / `IAssetScope` has been released.
