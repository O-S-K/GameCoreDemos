# GAME DESIGN DOCUMENT & TECHNICAL ARCHITECTURE SPECIFICATION
## DEMO 1: TACTICAL FPS ARENA — *VANGUARD PROTOCOL* (COMPETITIVE FPS SHOOTER)

**English** · [Tiếng Việt](01_FPSArena_GDD_TechSpec.vi.md)

| Document Attribute | Details |
| :--- | :--- |
| **Project Code** | `GC-DEMO-01-FPS` |
| **Framework Foundation** | `GameCoreFramework` (Unity 2022.3 LTS+, URP, UniTask, Addressables, Newtonsoft.Json) |
| **Target Assembly** | `GameCore.Demo.FPSArena` (`Assets/Samples/Demo_FPSArena/`) |
| **Target Scene** | `Assets/Scenes/Demo1_FPSArena.unity` (supports booting standalone or through `AppBootstrapper`) |
| **Spec Version** | `v2.0 — Studio Production Specification` |
| **Intended Audience** | Gameplay Programmer, AI Engineer, Technical Artist, UI/UX Engineer, QA Automation |

---

## TABLE OF CONTENTS
1. [Executive Overview & Pillar Goals](#1-executive-overview--pillar-goals)
2. [Core Architecture & Module Mapping](#2-core-architecture--module-mapping)
3. [Arena Level Design, Lighting, Materials & Visual Asset Spec](#3-arena-level-design-lighting-materials--visual-asset-spec)
4. [Player Controller, Camera, Recoil & Ballistics Spec](#4-player-controller-camera-recoil--ballistics-spec)
5. [Weapon MasterData & Loadout Economy](#5-weapon-masterdata--loadout-economy)
6. [Tactical AI Bot Architecture](#6-tactical-ai-bot-architecture)
7. [Match & Round Flow](#7-match--round-flow)
8. [Multi-Canvas MVP UI & HUD Spec](#8-multi-canvas-mvp-ui--hud-spec)
9. [3D Spatial Audio & VFX Pipeline](#9-3d-spatial-audio--vfx-pipeline)
10. [Persistence, Career Stats & Settings](#10-persistence-career-stats--settings)
11. [Edge-Case & Performance Engineering Matrix](#11-edge-case--performance-engineering-matrix)
12. [Scene Hierarchy, Prefab Blueprint & Verification Test Plan](#12-scene-hierarchy-prefab-blueprint--verification-test-plan)

---

## 1. Executive Overview & Pillar Goals

### 1.1. Product Vision
**Tactical FPS Arena (*Vanguard Protocol*)** is a commercial-grade reference demo showing how to build a round-based tactical first-person shooter (Round-based Tactical Arena Shooter) entirely on `GameCoreFramework`. The player (1 Player) fights alongside or single-handedly against a squad of tactical AI bots (1v4 Tactical Squad or 3v3 Mixed Bot Squad) in a fast-paced enclosed arena that demands recoil control, angle holding, loadout economy management, and 3D spatial audio positioning.

### 1.2. Four Design Pillars
1. **Crisp Tactical Gunplay**: Minimal input latency (instant hitscan combined with a pooled tracer visual), patterned recoil with spring recovery, and multi-sensory feedback (Dynamic Crosshair, Hitmarker, Headshot Ding 2.0x, Muzzle Flash, Camera Kick).
2. **Readable Tactical Space**: A 3-lane map (3-lane Arena) with high silhouette contrast between characters/AI and the environment, and engagement distances calculated for each weapon class (CQB, Mid-range, Long sightline).
3. **Intelligent Pure-C# AI Squad**: Bots do not run scattered `MonoBehaviour.Update()` calls; they are coordinated centrally in `FpsBotBrainSystem : ITickable`, with raycast vision, reaction delay, and the ability to find cover (TakeCover), dodge sideways (Strafe), and reload safely.
4. **Zero-GC, Leak-Free Production Architecture**: Makes full use of the 8 modules of `GameCoreFramework` under strict dependency rules, with 0 bytes of GC allocation per frame in the firing/AI loops and automatic resource cleanup on scene changes.

### 1.3. Core Gameplay Loop
- **Micro Loop (2–15 seconds)**: Watch the radar & listen to 3D audio → Hold an angle/Move tactically → Open fire & control Recoil/Spread → Eliminate (Hitmarker/Killfeed) → Reload/Reposition.
- **Meso Loop (60–90 seconds/Round)**: `BuyPhase` (buy weapons & armor with Credits) → `CombatRound` (eliminate the whole AI team or run out the clock) → `SlowMoKillcam` (deciding kill at `TimeScale = 0.25x`) → `RoundEnd` (win/loss & streak rewards).
- **Macro Loop (5–8 minutes/Match)**: Best-of-7 match (first to 4 round wins, Overtime at 3-3) → `MatchSummary` → Save the Career Profile (K/D, Headshot %, Win Rate, Rank XP) through `IAutoSaveService` with AES-256 encryption + GZip.

### 1.4. Technical KPIs
| Item | Target | Warning Threshold (Fail) |
| :--- | :--- | :--- |
| **Frame Rate (PC Standalone / Editor)** | ≥ 120 FPS (8.33 ms/frame) | < 60 FPS (16.67 ms/frame) |
| **GC Allocation (Combat Hot Path)** | `0 B/frame` during automatic fire + 6 bots in combat | > 128 B/frame |
| **Cold Boot to Warmup** | ≤ 1.8 seconds (with `ParallelBootStep`) | > 3.5 seconds |
| **Scene Unload Memory Leak** | `0` leaked `AssetHandle<T>`, `0` orphan Pool GO | > 0 leaked handles |
| **Audio Voice Polyphony Cap** | At most 16 `AudioSource` active at the same time | Voice starvation / clipping |

---

## 2. Core Architecture & Module Mapping

### 2.1. Dependency Direction Rule
Strictly follow the `GameCoreFramework` architecture:
- The `GameCore.Demo.FPSArena.asmdef` assembly **may only reference** `GameCore.Kernel`, `GameCore.Abstractions`, `UniTask`, and `Unity.TextMeshPro` for all Domain, Combat, AI, Presenter, and View code.
- Only the Composition Root (`FpsArenaAppBootstrapper` / `FpsArenaSceneBootstrapper` and the Installer classes) may reference the concrete modules (`GameCore.Assets`, `GameCore.Pooling`, `GameCore.Storage`, `GameCore.Scene`, `GameCore.UI`, `GameCore.Audio`).
- Static Service Locators (such as `GameManager.Instance`) are **strictly forbidden**, as are **Coroutines**, **Reflection**, and **Odin**. All services are injected through constructors.

### 2.2. Dependency Graph (Dependency DAG)
```mermaid
flowchart TD
    Root["FpsArenaAppBootstrapper (RootScope)"]
    SceneBoot["FpsArenaSceneBootstrapper (SceneScope)"]
    Kernel["GameCore.Kernel (DI, TickRunner, ITimeService, IEventBus, Reactive, FSM)"]
    Abs["GameCore.Abstractions (All Service Contracts & IConfigRepository)"]
    ModAssets["GameCore.Assets (AssetsModuleInstaller)"]
    ModPool["GameCore.Pooling (PoolingModuleInstaller)"]
    ModStore["GameCore.Storage (StorageModuleInstaller)"]
    ModScene["GameCore.Scene (SceneModuleInstaller)"]
    ModUI["GameCore.UI (UIModuleInstaller)"]
    ModAudio["GameCore.Audio (AudioModuleInstaller)"]
    Feature["GameCore.Demo.FPSArena (Domain, Combat, AI, States, MVP UI)"]

    Root --> Kernel
    Root --> Abs
    Root --> ModAssets
    Root --> ModPool
    Root --> ModStore
    Root --> ModScene
    Root --> ModUI
    Root --> ModAudio
    SceneBoot --> Root
    SceneBoot --> Feature
    Feature --> Kernel
    Feature --> Abs
    ModAssets --> Abs
    ModPool --> Abs
    ModStore --> Abs
    ModScene --> Abs
    ModUI --> Abs
    ModAudio --> Abs
```

### 2.3. Lifecycle Separation: `RootScope` vs `SceneScope`
| Scope | Initializing Class | Registered Services (Lifetime) | Disposal Mechanism |
| :--- | :--- | :--- | :--- |
| **RootScope** (`DontDestroyOnLoad`) | `FpsArenaAppBootstrapper : AppBootstrapper` | `ILogService`, `TickRunner`, `ITimeService`, `IEventBus`, `IAssetProvider`, `IPrefabPoolService`, `IStorageService`, `IAutoSaveService`, `ISceneLoader`, `IUIService`, `IAudioService`, `IConfigRepository<string, WeaponConfig>`, `FpsCareerService`, `FpsSettingsService` | Automatically `Dispose()` in LIFO order on `OnDestroy` / app exit; `IAutoSaveService.FlushAllImmediate()` is hooked into `OnPauseChanged` & `OnQuitting`. |
| **SceneScope** (Per-Match Arena) | `FpsArenaSceneBootstrapper : SceneScopeBootstrapper` | `IAssetScope`, `FpsMatchStateModel`, `FpsEconomyService`, `FpsPlayerControllerService`, `FpsWeaponBallisticsService`, `FpsBotBrainSystem`, `FpsArenaSpatialIndex`, `FpsMatchFlowController` (`AsyncStateMachine`), `FpsVfxDirector`, `FpsAudioDirector` | On leaving `Demo1_FPSArena.unity`, `SceneCts.Cancel()` cancels every `UniTask`, `SceneScope.Dispose()` disposes every `SubscriptionBag`, `IAssetScope.ReleaseAll()` runs, and `SceneUnloadingEvent` automatically cleans up the `SceneBoundGroup` pools + `IsSceneBound` UI. |

### 2.4. Mapping of the 8 `GameCoreFramework` Modules
| Module | Interfaces / Classes Used | Specific Role in Demo 1: Tactical FPS Arena |
| :--- | :--- | :--- |
| **`GameCore.Kernel`** | `ServiceContainer`, `IModuleInstaller`, `ITickable`, `IFixedTickable`, `ILateTickable`, `IUnscaledTickable`, `ITimeService`, `IEventBus`, `SubscriptionBag`, `ReactiveValue<T>`, `ReactiveList<T>`, `AsyncStateMachine`, `AsyncBootPipeline` | DI backbone, centralized pure-C# loops for Player/Ballistics/AI, Slow-Mo Killcam through `ITimeService`, 0-GC struct EventBus, round State Machine, Reactive HUD & Killfeed. |
| **`GameCore.Abstractions`** | `IConfigRecord<string>`, `IConfigRepository<string, WeaponConfig>`, `IVersionedData`, `IPoolable`, `IBackHandler`, `IUIView`, `IUIPresenter` | All contracts between Feature and Infrastructure; strictly separates Weapon MasterData (read-only) from Career SaveData (mutable). |
| **`GameCore.Assets`** | `AssetsModuleInstaller`, `IAssetProvider`, `IAssetScope`, `AssetHandle<T>` | Loads Addressables / Resources fallback for Weapon Viewmodels, AudioClips, and VFX Prefabs; manages ref-counts and releases automatically through the `IAssetScope` of the Scene & Presenter. |
| **`GameCore.Pooling`** | `PoolingModuleInstaller`, `IPrefabPoolService`, `PoolCatalogSO`, `PoolLimitMode.RecycleOldest`, `DespawnAfter`, `RegisterSceneBoundGroup` | Allocation-free pools for Bullet Tracers (`FPS_Tracers`), Muzzle Flash (`FPS_Muzzle`), Impact Sparks (`FPS_Impacts`), Blood/Hit Bursts (`FPS_HitFX`), Shell Casings (`FPS_Shells`). |
| **`GameCore.Storage`** | `StorageModuleInstaller`, `IStorageService`, `IAutoSaveService`, `StorageOptions.Secure/Prefs/Custom`, `ISaveMigrator` | Saves the Career Profile with AES-256 encryption + GZip and a `.bak` backup; saves Audio/Mouse Sensitivity in `PlayerPrefs`; exports Match Replay/Telemetry JSON/XML to a `CustomPath`. |
| **`GameCore.Scene`** | `SceneModuleInstaller`, `ISceneLoader`, `SceneLoadRequest`, `SceneUnloadingEvent`, `SceneLoadedEvent` | Loads `Demo1_FPSArena` with `WithMinDuration(0.8f)` & a `WithActivationGate` fade overlay; raises events that automatically trigger cleanup of scene-bound Pools & UI. |
| **`GameCore.UI`** | `UIModuleInstaller`, `IUIService`, `UICatalogSO`, `UIRootConfig.LandscapeOverlay`, `UIViewBase`, `UIPresenterBase<TView, TModel>`, `ViewClosePolicy`, `GoBackAsync` | Manages 6 Canvas layers (HUD, BuyMenu, Tab Scoreboard, Pause/Settings, Round Banner, Match Summary) with a leak-free MVP + Reactive model. |
| **`GameCore.Audio`** | `AudioModuleInstaller`, `IAudioService`, `AudioLibrarySO`, `AudioChannel`, `AudioPlayOptions`, `PlayAtPositionAsync` | 3D gun audio positioned at the muzzle/bot, pitch randomization to avoid monotony, Cooldown & MaxPolyphony to prevent overload in close-range fights, cross-fade BGM. |

### 2.5. Struct Event Catalog on `IEventBus` (Zero-Alloc)
Every event is a `readonly struct : IEvent` to eliminate boxing:
- `WeaponFiredEvent(int shooterId, string weaponId, Vector3 muzzlePos, Vector3 hitPoint, bool isLocalPlayer)`
- `DamageAppliedEvent(int attackerId, int victimId, float damage, HitZone zone, Vector3 hitNormal, Vector3 attackerPos, bool isFatal)`
- `EntityEliminatedEvent(int killerId, int victimId, string weaponId, bool isHeadshot, bool isWallbang, bool isRoundDeciding)`
- `WeaponReloadStateEvent(int entityId, string weaponId, ReloadPhase phase, float duration)`
- `RoundPhaseChangedEvent(int roundNumber, MatchPhase phase, float durationSeconds)` *(sticky: true)*
- `MatchScoreChangedEvent(int playerTeamScore, int aiTeamScore, int currentRound)` *(sticky: true)*
- `CursorLockRequestEvent(bool locked, string reason)` *(sticky: true)*

---

## 3. Arena Level Design, Lighting, Materials & Visual Asset Spec

### 3.1. Tactical 3-Lane Layout (44m × 36m)
The arena is themed as an **Industrial Research Facility (*Sector-09 Foundry*)** measuring `44m (X axis) × 36m (Z axis)`, with a ceiling/perimeter wall height of `8m`. The semi-symmetrical design keeps both sides balanced while still offering varied tactical rotations.

```text
Z = +18m (NORTH - AI SQUAD SPAWN ZONE, Protected)
+-------------------------------------------------------------------+
| [S_AI_1]       [AI Spawn Hall - High Cover Wall]       [S_AI_2]   |
|    +----[B-Ramp]----+     +---[Mid Arch]---+     +----[A-Cat]---+ |
|    |                |     |                |     |              | |
| [B-Warehouse]   [B-Crates]  [Mid Pillar]  [A-Box]   [A-Connector] |
|  (CQB 6-14m)     (Low 1.1m)  (Full 2.8m)  (High)    (Sniper 30m+) |
|    |                |     |                |     |              | |
|    +---[B-Door]-----+     +---[Mid Vent]---+     +---[A-Alley]--+ |
| [S_PL_1]     [Player Spawn Bunker - Cover Pillars]     [S_PL_2]   |
+-------------------------------------------------------------------+
Z = -18m (SOUTH - PLAYER SPAWN ZONE, Protected)          X: -22m..+22m
```

### 3.2. Cover Zone, Sightline & Engagement Distance Spec
| Zone | X × Z Coordinates | Sightline | Cover Height | Optimal Weapon Role |
| :--- | :--- | :--- | :--- | :--- |
| **B-Warehouse (West Lane)** | `[-22..-9] × [-10..+10]` | Short (6m – 14m), many 90° corners | 1.25m crates (Crouch cover) & 2.6m steel shelves | Shotgun (`shotgun_m870`), SMG (`smg_vector9`) |
| **Mid Plaza (Center)** | `[-8..+8] × [-11..+11]` | Medium (12m – 24m), central pillar blocks spawn-to-spawn fire | 3.0m central octagonal pillar + 4 low 1.15m walls | Assault Rifle (`rifle_m4x`), SMG |
| **A-Connector (East Lane)** | `[+9..+22] × [-12..+12]` | Long (22m – 38m), straight corridor with 2 alcoves for taking cover | 2.4m concrete walls (no head-glitch < 0.35m allowed) | Sniper (`sniper_awp7`), Rifle tap-fire |
| **Spawn Zones (N/S)** | `[-18..+18] × [±12..±18]` | No direct sightline from one Spawn to the other | L-shaped walls protect the starting corner | BuyPhase & Spawn Protection area |

**Anti-Head-Glitch Rule**: Eye height is `1.65m` standing and `1.05m` crouching. All Low Cover objects are standardized to a height of `1.10m` (full concealment when crouching; the entire head + shoulders exposed above `0.55m` when standing to aim), preventing players from showing only the top of the helmet while still firing over the obstacle.

### 3.3. Spawn Protection & Spawn Point Selection Algorithm (Warmup / Respawn)
- Each spawn point $S_i$ receives a safety score from the formula:
  $$\text{Score}(S_i) = \min_{e \in \text{Enemies}} \text{dist}(S_i, e) - 18.0 \cdot \mathbb{I}[\text{HasLOS}(S_i, e)] - 8.0 \cdot \text{RecentUsePenalty}(S_i)$$
- **Spawn Protection**: During the first `2.0 seconds` after respawning (Warmup mode), or until the character fires its first shot, the entity receives the `IsInvulnerable = true` state (a light blue rim glow on the armor and a shield icon on the HUD).

### 3.4. Lighting, PBR Materials & Visual Assets
- **Lighting System (URP)**:
  - `Directional Light` (Key Sun): Angle `(42°, -35°, 0°)`, warm color `#FFF2DC`, Intensity `1.35`, Soft Shadows (Cascade 2, Distance `55m`).
  - `Ambient / Skybox`: Tri-light gradient (Sky `#6E8CA8`, Equator `#485461`, Ground `#262A30`) so dark areas never crush to black and bot silhouettes stay readable at 35m.
  - `Post-Processing Volume` (lightweight, FPS-optimized): ACES Tonemapping, subtle Bloom (Threshold `1.15`, Intensity `0.25` for Muzzle Flash & Tracer), dynamic Vignette for Damage Feedback (Motion Blur & Depth of Field disabled to keep competitive clarity).
- **PBR Material Table (Metallic/Smoothness Standard URP Lit)**:
  | Material | Albedo Hex | Metallic | Smoothness | Purpose & Tactical Identification |
  | :--- | :--- | :--- | :--- | :--- |
  | `Mat_ArenaFloor_Concrete` | `#4E535A` | `0.00` | `0.28` | Rough concrete floor with medium contrast; shadows and bullet marks are easy to see. |
  | `Mat_ArenaWall_Panel` | `#7A828C` | `0.10` | `0.35` | Light neutral walls make Bot silhouettes stand out instantly. |
  | `Mat_Cover_HazardCrate` | `#C88A2E` | `0.15` | `0.42` | Amber cover crates clearly mark the 1.1m-high cover areas. |
  | `Mat_Bot_Armor_Crimson` | `#C93838` | `0.35` | `0.55` | High-contrast deep red body armor for enemy AI. |
  | `Mat_Bot_Head_Visor` | `#FFCC33` | `0.60` | `0.80` | Softly glowing AI helmet/visor (Emissive `0.6`) helps the player identify the 2.0x Headshot target. |
  | `Mat_Weapon_Gunmetal` | `#24282E` | `0.78` | `0.62` | Viewmodel gun body with first-person light reflections. |
- **Weapon Viewmodel & Procedural Animation**:
  - Rendered by the `ViewmodelCamera` (Overlay Camera or Depth Clear, FOV `60°`) so the gun **never clips through walls (clipping)** when pressed against cover.
  - Driven entirely by pure C# math (`FpsWeaponViewmodelRig` receives parameters from `ILateTickable`):
    - **Walk Bob**: Figure-8 sway following the footstep phase (`sin(t)` horizontal, `abs(cos(t))` vertical), reduced by 75% during ADS.
    - **Mouse Sway**: Inertial lag opposite to `MouseDelta` (clamped to ±4°).
    - **Recoil Kickback**: Z-axis kickback (`-0.06m`) + muzzle Pitch rise (`+3.5°`), recovering along a damped spring function.
    - **Reload Dip**: Tilts the gun 35° downward following the reload progress `[0..1]`.
- **VFX Particles (Zero-Alloc Pooled)**:
  - `VFX_MuzzleFlash`: 2 crossed quads + 1 `PointLight` lasting `0.045s` (intensity toggled on/off instead of creating new ones).
  - `VFX_BulletTracer`: 2-point `LineRenderer` whose head and tail travel at `220 m/s`, lifetime `0.08s`, alpha fade through `MaterialPropertyBlock`.
  - `VFX_ImpactSpark` / `VFX_HitBurst`: ParticleSystem with `PlayOnAwake = false`, expensive Collision/SubEmitters disabled, `DespawnAfter(0.45f)`.

---

## 4. Player Controller, Camera, Recoil & Ballistics Spec

### 4.1. Movement & `CharacterController` Physics
`FpsPlayerControllerService` is a pure C# class (`ITickable`, `IFixedTickable`, `ILateTickable`) that drives `FpsPlayerRig` (which holds a Unity `CharacterController` acting only as a physics actuator).
- **Movement Parameters**:
  | State | Base Speed ($v_{\text{base}}$) | Ground Acceleration | Stopping Friction | Capsule Height | Camera Height ($y_{\text{eye}}$) |
  | :--- | :--- | :--- | :--- | :--- | :--- |
  | **Walk (WASD)** | `5.8 m/s` | `42 m/s²` | `38 m/s²` | `1.80 m` | `1.65 m` |
  | **Sprint (Left Shift)** | `8.2 m/s` (only when moving forward, not during ADS/Reload) | `36 m/s²` | `32 m/s²` | `1.80 m` | `1.65 m` |
  | **Crouch (Left Ctrl / C)** | `3.1 m/s` | `35 m/s²` | `40 m/s²` | `1.15 m` | `1.05 m` |
  | **ADS Walk (RMB)** | `3.4 m/s` | `32 m/s²` | `40 m/s²` | `1.80 m` | `1.65 m` |
  | **Jump & Gravity** | Jump velocity $v_y = \sqrt{2 g h} = 6.26\text{ m/s}$ ($h = 1.05\text{ m}$, $g = 18.6\text{ m/s}^2$) | Air Control `25%` | Coyote Time `0.09s` | Jump Buffer `0.10s` | No infinite bunny-hopping (maximum speed clamped to $1.05 \times v_{\text{sprint}}$) |
- **Effective Speed by Weapon**:
  $$v_{\text{effective}} = v_{\text{stance}} \times \text{WeaponConfig.MoveSpeedMultiplier}$$
- **Crouch Ceiling Check**: Before standing up from a crouch (`1.15m → 1.80m`), call `Physics.SphereCastNonAlloc` upward about `0.70m` above the head with radius `controller.radius - 0.03f`. If there is a low ceiling, stay crouched and check again on the next frame.

### 4.2. Camera, Mouse Look & ADS Zoom
- **Mouse Look**: Reads the raw delta and multiplies it by `Settings.MouseSensitivity` (default `1.0`, range `0.2–4.0`) and `AdsSensitivityScale` (`0.65` during ADS, `0.40` with the Sniper Scope).
  - Yaw accumulates without limit (normalized to `[0, 360)`); Pitch is hard-clamped to `[-85°, +85°]`.
  - When `ITimeService.IsPaused == true` or a modal UI is open (`BuyMenu`, `PauseMenu`), camera rotation input is blocked and the cursor is unlocked with `CursorLockMode.None`.
- **ADS FOV Interpolation**:
  $$\text{FOV}(t) = \text{Lerp}\left(\text{FOV}_{\text{current}},\; \text{FOV}_{\text{target}},\; 1 - e^{-16 \cdot \Delta t}\right)$$
  With Hip-fire $\text{FOV} = 75°$, Rifle/SMG ADS $= 58°$, Sniper Scope $= 24°$ (with a 2D scope overlay).

### 4.3. Recoil Model (Recoil Kick & Recovery) and Spread Model (Spread Bloom)
1. **Recoil Kick (camera kick per shot)**:
   Each weapon has a semi-deterministic recoil pattern consisting of a vertical axis `VerticalKick` and a horizontal axis `HorizontalKick` (with a light `±15%` seed variation):
   $$\Delta\theta_{\text{pitch}} = \text{Weapon.RecoilPitch} \times m_{\text{stance}}, \qquad \Delta\theta_{\text{yaw}} = \text{Pattern}[n_{\text{shot}}] \times \text{Weapon.RecoilYaw} \times m_{\text{stance}}$$
   where the stance factor $m_{\text{stance}} = 1.0$ (standing), $0.75$ (crouching), $0.80$ (ADS), $0.62$ (crouching + ADS).
   - **Recoil Spring Smoothing**: The actual recoil angle $\mathbf{r}_{\text{cur}}$ chases the target recoil angle $\mathbf{r}_{\text{target}}$ with stiffness `Snappiness = 18.0`:
     $$\mathbf{r}_{\text{cur}} \leftarrow \text{Lerp}(\mathbf{r}_{\text{cur}}, \mathbf{r}_{\text{target}}, 1 - e^{-\text{Snappiness} \cdot \Delta t})$$
   - **Recoil Recovery**: `0.06s` after firing stops, $\mathbf{r}_{\text{target}}$ decays exponentially to `(0, 0)` at `ReturnSpeed = Weapon.RecoilRecoveryRate`:
     $$\mathbf{r}_{\text{target}} \leftarrow \mathbf{r}_{\text{target}} \cdot e^{-\text{ReturnSpeed} \cdot \Delta t}$$
   - **Pull-Down Compensation**: If the player actively pulls the mouse down while firing, that compensation is subtracted directly from $\mathbf{r}_{\text{target}}$ so the camera does not dip toward the floor when the trigger is released (Counter-Strike/Valorant standard).
2. **Dynamic Spread Bloom (spread cone angle, in degrees)**:
   $$\alpha_{\text{total}} = \text{Clamp}\Big(\alpha_{\text{base}} + \alpha_{\text{move}} \cdot \frac{\|\mathbf{v}_{xz}\|}{v_{\text{walk}}} + \alpha_{\text{air}} \cdot \mathbb{I}[\neg\text{Grounded}] + \alpha_{\text{bloom}},\; \alpha_{\min},\; \alpha_{\max}\Big)$$
   - Each shot accumulates: $\alpha_{\text{bloom}} \leftarrow \min(\alpha_{\text{bloom}} + \text{Weapon.SpreadPerShot},\; \alpha_{\text{bloomMax}})$.
   - Continuous recovery over time: $\alpha_{\text{bloom}} \leftarrow \max(0,\; \alpha_{\text{bloom}} - \text{Weapon.SpreadRecoveryPerSec} \cdot \Delta t)$.
   - When firing, the bullet direction is sampled uniformly within a disk of angle $\alpha_{\text{total}}$ (using the square-root distribution $r = \tan(\alpha_{\text{total}}) \sqrt{u_1}$ to avoid dense clustering at the center).

### 4.4. Hitscan Ballistics, Pooled Tracer & Hitbox System
- **Hitscan Pipeline (0 Allocation)**:
  Uses the fixed buffer `private readonly RaycastHit[] _hitBuffer = new RaycastHit[16];` and calls `Physics.RaycastNonAlloc(ray, _hitBuffer, weapon.MaxRange, combatLayerMask, QueryTriggerInteraction.Ignore)`. Results are sorted locally by `distance` (in-place insertion sort for $N \le 16$, 0 GC).
- **Hitbox Multiplier & Armor Mitigation**:
  Each character (Player & Bot) has child colliders with the lightweight `FpsHitboxMarker` component (no `Update()`), declaring an `EntityId` and a `HitZone`:
  | Hit Zone (`HitZone`) | Damage Multiplier ($M_{\text{zone}}$) | Feedback Effect |
  | :--- | :--- | :--- |
  | `Head` | **`2.0x`** | Deep red hitmarker + `sfx_headshot_ding` sound + Headshot icon on the Killfeed |
  | `UpperTorso` | **`1.0x`** | White hitmarker + `sfx_hitmarker` sound |
  | `Limbs` (Arms/Legs) | **`0.75x`** | Small white hitmarker + `sfx_hitmarker` sound |
- **Final Damage Formula & Armor Mitigation**:
  $$D_{\text{raw}} = \text{DamageAtDistance}(d) \times M_{\text{zone}}$$
  If the target still has Armor ($A > 0$) and is hit in the `Head` or `UpperTorso`:
  $$D_{\text{hp}} = D_{\text{raw}} \times \big(1 - 0.35 \cdot (1 - \text{Weapon.ArmorPenetration})\big), \qquad \Delta A = D_{\text{raw}} \times 0.45$$
  Actual armor loss is $\min(A, \Delta A)$; excess damage when the armor breaks is not lost.

---

## 5. Weapon MasterData & Loadout Economy

### 5.1. MasterData Architecture (`IConfigRepository<string, WeaponConfig>`)
Follows the MasterData vs SaveData rule of `GameCore.Abstractions`:
- `WeaponConfig : IConfigRecord<string>` is immutable static data (read-only), loaded from JSON/ScriptableObject into `WeaponConfigRepository : IConfigRepository<string, WeaponConfig>`.
- The weapon's changing state during a match (rounds in magazine, reserve ammo, remaining reload time) is stored in the runtime struct/class `WeaponRuntimeState` owned by `FpsWeaponBallisticsService` — it **never overwrites `WeaponConfig`**.

```csharp
public sealed class WeaponConfig : IConfigRecord<string>
{
    public string Id { get; init; }
    public string DisplayName { get; init; }
    public WeaponCategory Category { get; init; } // Rifle, Smg, Sniper, Shotgun, Sidearm
    public FireMode FireMode { get; init; }       // Auto, SemiAuto, Pump
    public int CreditCost { get; init; }
    public int KillReward { get; init; }
    public float BaseDamage { get; init; }
    public float HeadshotMultiplier { get; init; } // Default 2.0f
    public float ArmorPenetration { get; init; }   // 0.0f .. 1.0f
    public float RoundsPerMinute { get; init; }
    public int PelletsPerShot { get; init; }       // 1 for Rifle/SMG/Sniper, 8 for Shotgun
    public float FalloffStartMeters { get; init; }
    public float FalloffEndMeters { get; init; }
    public float MinDamageRatio { get; init; }     // Minimum damage ratio at FalloffEnd
    public int MagazineSize { get; init; }
    public int MaxReserveAmmo { get; init; }
    public float TacticalReloadSeconds { get; init; }
    public float EmptyReloadSeconds { get; init; }
    public float EquipSeconds { get; init; }
    public float MoveSpeedMultiplier { get; init; }
    public float BaseSpreadDeg { get; init; }
    public float AdsSpreadDeg { get; init; }
    public float SpreadPerShotDeg { get; init; }
    public float RecoilPitchDeg { get; init; }
    public float RecoilYawDeg { get; init; }
    public float RecoilRecoveryRate { get; init; }
    public float AdsFov { get; init; }
    public string FireSfxKey { get; init; }
    public string ReloadSfxKey { get; init; }
}
```

### 5.2. Balance Table for the 4 Primary Weapons (MasterData Matrix)
| Parameter | `rifle_m4x` (Vanguard M4X) | `smg_vector9` (Vector-9 PDW) | `sniper_awp7` (AWP-7 Marksman) | `shotgun_m870` (M870 Breacher) |
| :--- | :--- | :--- | :--- | :--- |
| **Category & Fire Mode** | Rifle / `Auto` | SMG / `Auto` | Sniper / `SemiAuto` | Shotgun / `Pump` |
| **Price / Kill Reward** | `2,700 Cr` / `+300 Cr` | `1,500 Cr` / `+600 Cr` | `4,200 Cr` / `+200 Cr` | `1,800 Cr` / `+700 Cr` |
| **Base Damage × Pellets** | `32 × 1` | `22 × 1` | `95 × 1` | `18 × 8` (Max `144`) |
| **Headshot (2.0x) / Armor Pen** | `64` / `0.78` | `44` / `0.55` | `190` / `0.95` | `36/pellet` / `0.50` |
| **Fire Rate (RPM / Cooldown)** | `650 RPM` (`0.092s`) | `920 RPM` (`0.065s`) | `46 RPM` (`1.30s`) | `75 RPM` (`0.80s`) |
| **Falloff Start → End (Min %)** | `18m → 45m` (`72%`) | `10m → 30m` (`50%`) | `40m → 80m` (`90%`) | `6m → 18m` (`30%`) |
| **Magazine / Reserve** | `30 / 90` | `32 / 128` | `5 / 20` | `6 / 24` (Shell-by-shell) |
| **Reload (Tactical / Empty)** | `1.85s / 2.25s` | `1.45s / 1.75s` | `2.60s / 3.00s` | `0.48s/shell` + `0.35s` pump |
| **Equip Time / Move Mult** | `0.55s` / `0.94` | `0.35s` / `1.00` | `0.85s` / `0.82` | `0.50s` / `0.92` |
| **Spread (Hip / ADS / +Shot)** | `1.4° / 0.25° / 0.38°` | `1.8° / 0.55° / 0.28°` | `6.5° / 0.04° / 1.5°` | `4.8° / 3.6° / 0.9°` |
| **Recoil (Pitch / Yaw / Recov)** | `1.55° / 0.65° / 10.5` | `0.95° / 0.85° / 13.0` | `4.80° / 0.90° / 6.5` | `3.60° / 1.20° / 8.0` |

*(Note: The player always carries a free backup pistol, `pistol_p9` — SemiAuto `380 RPM`, `28 dmg`, `12/48`, `0 Cr` — on key `4` to avoid ever being completely out of ammo.)*

### 5.3. Distance Damage Falloff Formula (Piecewise Linear Falloff)
$$\text{DamageAtDistance}(d) = \begin{cases} D_{\text{base}}, & d \le D_{\text{start}} \\ D_{\text{base}} \cdot \text{Lerp}\left(1.0,\; R_{\min},\; \dfrac{d - D_{\text{start}}}{D_{\text{end}} - D_{\text{start}}}\right), & D_{\text{start}} < d < D_{\text{end}} \\ D_{\text{base}} \cdot R_{\min}, & d \ge D_{\text{end}} \end{cases}$$

### 5.4. Reload State Machine & Reload Cancel Exceptions
- **Tactical vs Empty Reload**: If `AmmoInMag > 0`, the reload uses `TacticalReloadSeconds`; if `AmmoInMag == 0`, it uses `EmptyReloadSeconds` (which includes chambering a round).
- **Shell-by-Shell Reload (`shotgun_m870`)**: Loads one shell every `0.48s`. If the player presses **LMB (Fire)** with at least `1` shell in the tube, the system cancels the reload immediately, waits `0.15s` to close the action, and fires right away.
- **Weapon Switch Cancel**: Switching weapons with keys `1/2/3/4` or the mouse wheel during a reload **cancels the `ReloadTimer` immediately** and **adds no ammo** (unless the `85%` commit threshold of a Tactical Reload has been passed).
- **Sprint-to-Reload Rule**: Pressing Sprint during a reload **cancels the Sprint** (finishing the reload has priority) unless the player switches weapons; firing with an empty magazine triggers Auto-Reload after `0.15s`.

### 5.5. Economy System & Buy/Loadout Menu
- **Credit Sources (`FpsEconomyService`)**:
  - Match start (Round 1): `1,600 Cr` (enough for an SMG or a Shotgun + Light Armor, forcing a tactical choice).
  - Round win reward: `+2,800 Cr`.
  - Round loss reward (Loss Streak Anti-Snowball): `1,800 + 400 × min(lossStreak - 1, 3)` (maximum `3,000 Cr`).
  - Kill reward: per `WeaponConfig.KillReward` (plus `+100 Cr` for a Headshot).
  - Tactical armor (`Armor_Full` = `100 AP`): costs `800 Cr` (replacing damaged armor costs `450 Cr`).
- **Buying Rules**: `FpsBuyMenuView` (key `B`) only opens during `FpsBuyPhaseState` (the first `10 seconds` of the round) or `FpsWarmupState`. When the BuyPhase timer reaches `0`, the menu closes itself safely through `IUIService.CloseAsync<FpsBuyMenuView>()` and the cursor is locked again.

---

## 6. Tactical AI Bot Architecture

### 6.1. Centralized Pure-C# Coordination (`FpsBotBrainSystem : ITickable`)
**Never attach `Update()` to individual AI Bots**. All 1–6 Bots are managed in the fixed array `FpsBotAgent[] _bots` inside `FpsBotBrainSystem` (registered in the `SceneScope`) and updated centrally in `Tick(float deltaTime)`, so they freeze automatically on Pause and slow down accurately when `ITimeService.TimeScale = 0.25f` (Killcam).

### 6.2. AI Bot State Diagram (Bot FSM)
```mermaid
stateDiagram-v2
    [*] --> Patrol
    Patrol --> Engage: "LOS Detected & ReactionTimer >= ReactionDelay"
    Patrol --> TakeCover: "Under Fire (DamageAppliedEvent) & HP < 55%"
    Engage --> Strafe: "Target Visible & Distance in OptimalRange"
    Strafe --> Engage: "StrafeTimer Expired"
    Engage --> TakeCover: "HP < 40% OR Exposed > 2.5s"
    Strafe --> TakeCover: "HP < 40% OR Ammo <= 15%"
    Engage --> Reload: "Ammo == 0 & No Cover Nearby"
    TakeCover --> Reload: "Reached Cover & Ammo < 50%"
    TakeCover --> Engage: "HP Stable & PeekTimer Ready"
    Reload --> Engage: "Reload Complete & Target In LOS"
    Reload --> Patrol: "Reload Complete & Target Lost"
    Patrol --> Respawn: "HP <= 0"
    Engage --> Respawn: "HP <= 0"
    Strafe --> Respawn: "HP <= 0"
    TakeCover --> Respawn: "HP <= 0"
    Reload --> Respawn: "HP <= 0"
    Respawn --> Patrol: "Warmup Respawn Timer OR Next Round Start"
```

### 6.3. Perception System (Perception — Line-of-Sight & Hearing)
- **Optimized Vision Scanning (Staggered LOS Raycast)**: Instead of raycasting for every Bot each frame, scans run at `PerceptionInterval = 0.12s`, offset between Bots (`botIndex * 0.02s`).
- Each scan checks 3 conditions in order (cheapest first):
  1. Squared distance $\|\mathbf{p}_{\text{target}} - \mathbf{p}_{\text{bot}}\|^2 \le R_{\text{sight}}^2$ (`38m`).
  2. Vision cone angle $\text{dot}(\hat{\mathbf{f}}_{\text{bot}}, \hat{\mathbf{d}}) \ge \cos(\text{FOV}/2)$ (FOV `115°`, or `360°` if the Bot has just taken damage or heard gunfire within `16m`).
  3. 2 allocation-free `Physics.RaycastNonAlloc` rays from the Bot's eyes to the target's `Head` and `UpperTorso`.
- **Last Known Position (LKP) Memory**: After losing sight, the Bot remembers the last position for `4.5s` so it can flank or hold the angle (pre-aim) instead of forgetting the target immediately.

### 6.4. Reaction Delay, Aim Error & Difficulty Scaling
Bots must never "instantly aimbot the head". On first spotting a target, a Bot must wait for `ReactionDelay` before its first shot and adds 2D normally distributed noise to its aim direction (Aim Error Cone):

| Difficulty | `ReactionDelay` | `AimErrorDeg` | `HeadshotChance` | `BurstLength` | `StrafeAgility` |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Recruit** | `0.55s` | `4.2°` | `8%` | `2–3 rounds` | Low (stands still while firing) |
| **Tactical (Default)** | `0.32s` | `2.4°` | `18%` | `3–5 rounds` | Medium (changes direction every `0.7s`) |
| **Veteran** | `0.20s` | `1.4°` | `30%` | `4–6 rounds` | High (counter-strafes between bursts) |
| **Ace** | `0.13s` | `0.8°` | `42%` | `4–7 rounds` | Very high + actively changes flanking angles |

### 6.5. Cover Utility Scoring & Squad Roles
The arena predefines 24 `TacticalCoverNode` entries (baked position + normal vector of the cover face) in `FpsArenaSpatialIndex`. When a Bot switches to `TakeCover`:
$$\text{CoverScore}(C_k) = 4.0 \cdot \mathbb{I}[\text{BlocksThreatLOS}(C_k, \mathbf{p}_{\text{threat}})] - 0.15 \cdot \text{dist}(\mathbf{p}_{\text{bot}}, C_k) - 6.0 \cdot \mathbb{I}[\text{Occupied}(C_k)] + 1.5 \cdot \text{OptimalWeaponRangeFit}(C_k)$$
- **Squad Roles**: At the start of each round, `FpsBotBrainSystem` dynamically assigns roles to the 4 AI Bots: `1 Entry Fragger` (pushes Mid), `1 Anchor` (holds A-Connector with a Rifle/Sniper), `2 Flankers` (slip through B-Warehouse).

### 6.6. Automatic Recovery When Stuck in a Corner (Stuck-Recovery Edge Case)
- Each Bot keeps a movement monitor (`StuckWatchdog`) that records a reference position every `0.6s` while in a moving state (`Patrol`, `TakeCover`, `Strafe`).
- If the distance actually moved is `< 0.28m` for 2 consecutive cycles (`1.2s`):
  1. **Level 1 (`StuckCount == 1`)**: Add a $\pm 90°$ tangential slide vector along the collision surface + a small hop (`stepOffset` assist) for `0.4s`.
  2. **Level 2 (`StuckCount == 2`)**: Skip the current Waypoint and pick the nearest Node with an unobstructed straight path (LOS clear).
  3. **Level 3 (`StuckCount >= 3`)**: Move smoothly to the nearest valid Node within $\le 2.5\text{m}$ (only triggered outside the Player's view to avoid visible popping) and write the warning log `ILogService.Warning("Bot unstuck triggered", "AI")`.

---

## 7. Match & Round Flow

### 7.1. `AsyncBootPipeline` Boot Sequence
When the game starts, `FpsArenaAppBootstrapper.OnBootCompletedAsync` runs the `AsyncBootPipeline` and reports progress through `BootProgressEvent`:
1. **Step 1 — Validate & Core Init** (`weight: 0.15`): `ServiceContainer.Validate()`, initialize `AudioLibrarySO` and `UICatalogSO`.
2. **Step 2 — `ParallelBootStep("PreloadCore")`** (`weight: 0.55`): Runs 3 independent tasks in parallel:
   - Load `WeaponConfigRepository` (MasterData JSON).
   - Load `FpsCareerProfile` from `IStorageService.LoadAsync(..., StorageOptions.Secure("FPS_Career"))` + Settings from `StorageOptions.Prefs()`.
   - Prewarm Pools with `IPrefabPoolService.PrewarmAsync(..., itemsPerFrame: 4)` to avoid frame spikes.
3. **Step 3 — Scene & UI Ready** (`weight: 0.30`): Call `ISceneLoader.LoadAsync` to load `Demo1_FPSArena` with `WithMinDuration(0.8f)` and a `WithActivationGate` screen fade, then start the `AsyncStateMachine`.

### 7.2. Match State Transition Diagram (`AsyncStateMachine`)
```mermaid
stateDiagram-v2
    [*] --> BootPipeline
    BootPipeline --> FpsWarmupState: "SceneLoadedEvent"
    FpsWarmupState --> FpsBuyPhaseState: "WarmupTimer == 0 OR Skip"
    FpsBuyPhaseState --> FpsCombatRoundState: "BuyTimer == 0 (10s)"
    FpsCombatRoundState --> FpsSlowMoKillcamState: "Final Eliminating Shot (Team Wiped)"
    FpsCombatRoundState --> FpsRoundEndState: "RoundTimer == 0 (Time Up)"
    FpsSlowMoKillcamState --> FpsRoundEndState: "1.6s Unscaled Elapsed"
    FpsRoundEndState --> FpsBuyPhaseState: "No Team Reached WinTarget (4)"
    FpsRoundEndState --> FpsMatchSummaryState: "TeamScore >= 4 (Lead >= 2 in OT)"
    FpsMatchSummaryState --> FpsWarmupState: "Rematch Clicked"
```

### 7.3. Per-State Specification (`IState` / `IState<TPayload>`)
| State Class | Interface | Duration | `EnterAsync` / `Tick` / `ExitAsync` Behavior |
| :--- | :--- | :--- | :--- |
| **`FpsWarmupState`** | `IState`, `ITickable` | `8.0s` (or press `Space` to skip) | Allows movement, practice shooting, and unlimited respawns after `2.0s`; Career scoring is disabled. Locks the cursor. |
| **`FpsBuyPhaseState`** | `IState`, `ITickable` | `10.0s` | Resets Player & AI Spawn positions, restores full HP (`100`), keeps weapons that survived the previous round, and raises invisible barriers around the Spawns. Allows pressing `B` to open `FpsBuyMenuView`. 3-2-1 countdown through `AudioChannel.Voice`. |
| **`FpsCombatRoundState`** | `IState`, `ITickable` | `75.0s` | Lowers the Spawn barriers, fully activates `FpsBotBrainSystem`, and closes `FpsBuyMenuView` if open. Listens to `EntityEliminatedEvent` to check the team-wipe condition. |
| **`FpsSlowMoKillcamState`** | `IState<KillcamPayload>`, `IUnscaledTickable` | `1.6s` (Unscaled) | Calls `_time.SetTimeScale(0.25f, syncUnityTimeScale: false)`, lowers SFX pitch to `0.55`, shows the "FINAL ELIMINATION" banner, and schedules its end with `_time.ScheduleAfter(1.6f, ..., useUnscaledTime: true)`. In `ExitAsync`, **always restores** `_time.SetTimeScale(1.0f)` inside a `finally` block. |
| **`FpsRoundEndState`** | `IState<RoundResultPayload>`, `ITickable` | `3.5s` | Updates the score, distributes win/loss/streak Credits, shows `FpsRoundBannerView`, and calls `IAutoSaveService.MarkDirty(...)` to update round statistics. Checks the Win condition (`>= 4` rounds; at `3-3`, Overtime requires a 2-round lead). |
| **`FpsMatchSummaryState`** | `IState<MatchSummaryPayload>` | Waits for the player | Unlocks the mouse (`CursorLockMode.None`), disables combat Input, and opens `FpsMatchSummaryView` showing MVP, K/D/A, Accuracy, Headshot %, and XP earned; calls `await _autoSave.FlushAllAsync(ct)` to make sure the data has reached disk. |

---

## 8. Multi-Canvas MVP UI & HUD Spec

### 8.1. Multi-Canvas Configuration & `UILayer` Layering
Initialized with `UIModuleInstaller(uiCatalogSO, UIRootConfig.LandscapeOverlay)` (Reference Resolution `1920 × 1080`, `MatchWidthOrHeight = 0.5f`). Every View is a **Dumb View** (`UIViewBase`); all `ReactiveValue` / `ReactiveList` / `IEventBus` subscription logic lives in `UIPresenterBase<TView, TModel>` using `Subscriptions` (`SubscriptionBag`) and `Assets` (`IAssetScope`).

| View Class | Presenter Class | `UILayer` | `ViewClosePolicy` | `IsSceneBound` | Technical Notes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **`FpsHudView`** | `FpsHudPresenter` | `Screen` | `CanvasToggle` | `true` | Always present during the match; never calls `SetActive(false)`, avoiding `Canvas.BuildBatch` spikes. |
| **`FpsBuyMenuView`** | `FpsBuyMenuPresenter` | `Popup` | `HideAndCache` | `true` | Implements `IBackHandler`; opens with `B`, closes with `B` or `ESC`. |
| **`FpsScoreboardView`** | `FpsScoreboardPresenter` | `Overlay` | `CanvasToggle` | `true` | Hold `Tab` to show, release to hide — `CanvasToggle` gives a `0.0ms` open time and 0 LayoutRebuild. |
| **`FpsPauseSettingsView`** | `FpsPauseSettingsPresenter` | `Popup` | `HideAndCache` | `false` | Implements `IBackHandler`; controls Pause, Audio Sliders, Mouse Sensitivity, Crosshair Color. |
| **`FpsRoundBannerView`** | `FpsRoundBannerPresenter` | `Toast` | `HideAndCache` | `true` | Uses `IUIService.EnqueueAsync(..., priority: 100)` to show round announcements one after another without overlap. |
| **`FpsMatchSummaryView`** | `FpsMatchSummaryPresenter` | `Screen` | `DestroyAndRelease` | `true` | Opens only at the end of the match; fully releases RAM & Textures when closed. |
| **`FpsFadeOverlayView`** | *(Direct `UIViewBase`)* | `Blocker` | `CanvasToggle` | `false` | Serves as the `ActivationGate` for `ISceneLoader`, blocking raycasts during scene transitions. |

### 8.2. Tactical HUD Component Specification (`FpsHudView` + `FpsHudPresenter`)
1. **Dynamic Crosshair & Hitmarker**:
   - 4 crosshair lines move apart by the gap $g_{\text{px}}$, calculated from the actual spread angle $\alpha_{\text{total}}$:
     $$g_{\text{px}} = g_{\text{base}} + k_{\text{fov}} \cdot \tan(\alpha_{\text{total}}) \cdot \frac{H_{\text{screen}}}{2 \cdot \tan(\text{FOV}/2)}$$
   - **Hitmarker**: On receiving `DamageAppliedEvent` with `attackerId == LocalPlayerId`:
     - Body/Limb hit: Flash a white `X` for `0.12s`, scale `1.0 → 1.15 → 1.0`.
     - Headshot (`HitZone.Head`): Flash a double `X` in deep red `#FF2E43` for `0.18s`, scale `1.35`, plus a subtle flare outline.
2. **Directional Damage Vignette (360° damage direction)**:
   - Compute the relative angle between the Player's horizontal view direction ($\hat{\mathbf{f}}_{xz}$) and the vector toward the shooter ($\mathbf{d}_{xz} = \mathbf{p}_{\text{attacker}} - \mathbf{p}_{\text{player}}$):
     $$\phi = \text{SignedAngle}(\hat{\mathbf{f}}_{xz},\; \mathbf{d}_{xz},\; \mathbf{y}_{\text{up}})$$
   - Rotate the damage arc around the screen center by $-\phi$, with alpha proportional to `Clamp01(damage / 45f)`, fading out over `0.75s` (supports up to 3 simultaneous arcs from a local UI pool).
3. **Vitals, Ammo & Reload Progress Bar**:
   - Bound directly through `IReadOnlyReactiveValue<int>` (`Hp`, `Armor`, `AmmoInMag`, `ReserveAmmo`, `Credits`) and `IReadOnlyReactiveValue<float>` (`ReloadProgress01`) in `Subscriptions`.
   - When `AmmoInMag <= 25% MagazineSize`, the ammo digits turn orange/red and pulse gently; when `Hp <= 30`, a subtle red pulse vignette appears at the screen edges.
4. **Tactical Radar / Minimap**:
   - Renders a static 2D arena map as the background (`44m × 36m`), rotated by the Player's Yaw (`Head-Up Mode`), converting world coordinates to map coordinates:
     $$\mathbf{u}_{\text{radar}} = \mathbf{R}(-\theta_{\text{yaw}}) \cdot \frac{(\mathbf{p}_{\text{entity}} - \mathbf{p}_{\text{player}})_{xz}}{R_{\text{radar}}}$$
   - Points outside the radius $R_{\text{radar}} = 22\text{m}$ are clamped to the edge of the radar.
   - Enemy Bots appear as red dots on the radar only when: (a) they are in direct sight of the Player/a Teammate, OR (b) they have just fired (creating a red ping that fades after `1.8s`).
5. **Killfeed (`ReactiveList<KillfeedEntry>`)**:
   - Stores at most the 5 latest entries in `ReactiveList<KillfeedEntry>` (updated through the `CollectionChangedEvent<KillfeedEntry>` struct — 0 GC).
   - Each entry shows `[KillerName] [WeaponIcon] [HeadshotBadge?] [VictimName]` and removes itself after `4.5s` through `ITimeService.ScheduleAfter`.
6. **Pause, Settings & the `GoBackAsync` + `IBackHandler` Flow**:
   - When the player presses `ESC`: call `await _ui.GoBackAsync(ct)`:
     1. If `FpsBuyMenuView` is open → `HandleBack()` returns `true`, closes the BuyMenu, and locks the cursor again (the game is not paused).
     2. If `FpsPauseSettingsView` is open → `HandleBack()` saves Settings, calls `_time.SetPaused(false)`, locks the mouse again, and closes the PauseMenu.
     3. If no Popup is open and a match is running → open `FpsPauseSettingsView`, call `_time.SetPaused(true)`, and unlock the mouse (`CursorLockMode.None`).
   - Sliders in Settings directly adjust `_audio.SetChannelVolume(AudioChannel.Music / Sfx / Ui / Voice, val)` (saved automatically to PlayerPrefs) and `FpsSettingsService.SetMouseSensitivity(val)`.

---

## 9. 3D Spatial Audio & VFX Pipeline

### 9.1. Procedural WAV Standard & `AudioLibrarySO`
So the demo runs immediately with 0 third-party dependencies while still meeting commercial standards, the audio set consists of `44.1kHz, 16-bit PCM` WAV files (generated by the Editor Procedural Audio Synthesizer or replaced directly with studio WAVs), registered in `AudioLibrarySO` with a `ChannelMixerBinding` for the `AudioMixer` (`Master → Music / Sfx / Ui / Ambience / Voice`).

| Audio Key (`Id`) | `AudioChannel` | `DefaultVolume` | `PitchVariance` | `CooldownSeconds` | `MaxPolyphony` | `SpatialBlend` | Description & Acoustic Character |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `sfx_gun_rifle` | `Sfx` | `0.85` | `0.06` | `0.05s` | `6` | `1.0` (3D) | Crisp 120ms transient blast + 220ms metallic tail |
| `sfx_gun_smg` | `Sfx` | `0.78` | `0.08` | `0.04s` | `6` | `1.0` (3D) | Short, sharp 75ms shot in the mid-high range |
| `sfx_gun_sniper` | `Sfx` | `0.95` | `0.03` | `0.25s` | `3` | `1.0` (3D) | 80Hz sub-bass punch + 650ms arena reverb |
| `sfx_gun_shotgun` | `Sfx` | `0.92` | `0.05` | `0.20s` | `4` | `1.0` (3D) | Wide-band blast + pump-action sound |
| `sfx_reload_mag` | `Sfx` | `0.65` | `0.04` | `0.15s` | `3` | `0.8` (3D) | Mechanical magazine removal/insertion |
| `sfx_footstep_concrete` | `Sfx` | `0.42` | `0.12` | `0.18s` | `4` | `1.0` (3D) | Gritty footsteps, 60% quieter when crouching |
| `sfx_impact_metal` | `Sfx` | `0.55` | `0.15` | `0.04s` | `5` | `1.0` (3D) | Metallic ricochet when bullets hit cover/walls |
| `sfx_hitmarker` | `Ui` | `0.70` | `0.05` | `0.03s` | `3` | `0.0` (2D) | Crisp 2.4kHz click confirming a hit |
| `sfx_headshot_ding` | `Ui` | `0.90` | `0.02` | `0.05s` | `2` | `0.0` (2D) | Signature metallic "dink" on a Headshot |
| `vo_round_start` / `vo_win` | `Voice` | `0.90` | `0.00` | `0.50s` | `1` | `0.0` (2D) | Announcer calling the match phase |
| `bgm_arena_tension` | `Music` | `0.45` | `0.00` | `0.00s` | `1` | `0.0` (2D) | Low-intensity electronic background music, cross-fade `0.8s` |

- **3D Attenuation**: AI gunshots play through `_audio.PlayAtPositionAsync(key, muzzleWorldPos, opt, ct)` with linear/logarithmic Rolloff (`MinDistance = 3m`, `MaxDistance = 42m`). The Local Player's gunshots lower `SpatialBlend = 0.15` so they always sound full in both ears.
- **Slow-Mo Audio Sync**: In `FpsSlowMoKillcamState`, every new `Sfx` playback multiplies `opt.Pitch *= 0.55f`; the `AudioMixer` activates a LowPass Filter snapshot (`Cutoff = 1,400 Hz`) for a distinctly cinematic feel.

### 9.2. VFX Pooling Configuration (`PoolCatalogSO`)
All VFX and Tracers are registered with `PoolLimitMode.RecycleOldest` and marked `SceneBound = true` (`RegisterSceneBoundGroup`) so they are released automatically on leaving the arena:

| Pool Group | Asset / Prefab Key | `PrewarmCount` | `MaxSize` | `LimitMode` | `SpreadItemsPerFrame` | Lifetime (`DespawnAfter`) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `FPS_Tracers` | `vfx_bullet_tracer` | `24` | `48` | `RecycleOldest` | `6` | `0.09s` |
| `FPS_Muzzle` | `vfx_muzzle_flash` | `12` | `24` | `RecycleOldest` | `4` | `0.05s` |
| `FPS_Impacts` | `vfx_impact_spark` | `20` | `40` | `RecycleOldest` | `5` | `0.45s` |
| `FPS_HitFX` | `vfx_hit_burst` | `16` | `32` | `RecycleOldest` | `4` | `0.40s` |
| `FPS_Decals` | `vfx_bullet_hole` | `30` | `60` | `RecycleOldest` | `6` | `12.0s` |

All of the Prefabs above implement `IPoolable` (`OnSpawned()` resets with `ParticleSystem.Clear()` + `Play()`; `OnDespawned()` calls `Stop(true, StopBehavior.StopEmittingAndClear)` and resets the transform).

---

## 10. Persistence, Career Stats & Settings

### 10.1. Multi-Location Storage Strategy (`IStorageService`)
| Data | Model Class | `StorageOptions` | Trigger |
| :--- | :--- | :--- | :--- |
| **Career Profile** | `FpsCareerProfileData : IVersionedData` | `StorageOptions.Secure(subFolder: "FPS_Career", compress: true)` (JSON + GZip + AES-256 + `.tmp`/`.bak` atomic swap in `PersistentData`) | `IAutoSaveService.MarkDirty("career_profile", () => _profile.CloneSnapshot(), opt, debounceSeconds: 1.5f)` at every round end or kill. |
| **User Settings** | `FpsUserSettingsData : IVersionedData` | `StorageOptions.Prefs(encrypt: false)` (`PlayerPrefs`, instant read/write < 1ms) | Saved as soon as the user releases a Volume/Sensitivity slider or closes Settings. |
| **Match Report Export** | `FpsMatchExportReport` | `StorageOptions.Custom(exportDir, StorageFormat.Json)` or `StorageFormat.Xml` | The **Export Match Stats** button on `FpsMatchSummaryView` (for QA/Leaderboard telemetry). |

### 10.2. Data Schema & Migration (`IVersionedData` + `ISaveMigrator`)
```csharp
[Serializable]
public sealed class FpsCareerProfileData : IVersionedData
{
    public int SchemaVersion { get; set; } = 2; // v1 -> v2 adds WeaponMastery & BestWinStreak
    public string PlayerCallsign = "Vanguard-01";
    public int TotalMatchesPlayed;
    public int TotalMatchesWon;
    public int TotalRoundsWon;
    public int TotalKills;
    public int TotalDeaths;
    public int TotalHeadshots;
    public long TotalDamageDealt;
    public long TotalShotsFired;
    public long TotalShotsHit;
    public int CurrentWinStreak;
    public int BestWinStreak;
    public int CareerXp;
    public string FavoriteWeaponId = "rifle_m4x";
    public List<WeaponCareerStat> WeaponStats = new();
}
```
- **Schema Migration**: Register `FpsCareerV1ToV2Migrator : ISaveMigrator` through `container.RegisterCollectionItem<ISaveMigrator>(...)`. When an old save with `SchemaVersion == 1` is detected, it automatically initializes `WeaponStats`, estimates `BestWinStreak = Math.Max(1, TotalMatchesWon > 0 ? 1 : 0)`, raises `SchemaVersion = 2`, and saves it back safely.
- **Anti-Corruption & Safe Flush**:
  - `AppBootstrapper.OnPauseChanged(true)` and `AppBootstrapper.OnQuitting` synchronously call `_autoSave.FlushAllImmediate()`.
  - If the main file is corrupted by a power loss mid-write, `GameCore.Storage` automatically restores from the `.bak` file and keeps the broken copy with a `.corrupt` extension for investigation.

---

## 11. Edge-Case & Performance Engineering Matrix

### 11.1. Matrix of 22 Tactical & Technical Edge Cases
| # | Edge Case | Risk If Unhandled | Architectural Solution in GameCore |
| :--- | :--- | :--- | :--- |
| 1 | **Switching weapons during a reload (Reload-Cancel)** | Ammo is still added to the new weapon, or the old weapon stays stuck with `IsReloading = true` forever. | Cancel `ReloadState` in `SwitchWeapon()`, commit ammo only if `ReloadProgress >= 0.85f` (Tactical), reset the flag `IsReloading = false`, and publish `WeaponReloadStateEvent(Cancelled)`. |
| 2 | **Firing while Pause / BuyMenu is open** | Clicking a UI button also fires a shot, wasting ammo and revealing the player's position. | `FpsPlayerControllerService` checks `IsGameplayInputAllowed = !_time.IsPaused && !_ui.IsOpen<FpsBuyMenuView>() && !_ui.IsOpen<FpsPauseSettingsView>() && _matchFlow.CanFire`. |
| 3 | **Two simultaneous fatal shots (Trade Kill)** | Both teams reach `0 alive` in 1 frame, causing a double transition on the `AsyncStateMachine`. | `FpsCombatRoundState` uses an atomic `_roundResolved` flag within 1 tick; if everyone dies in the same frame, the earlier `Timestamp` wins, or it is resolved as a `DrawRound` (or Defender Win). |
| 4 | **Bot Spawn Camping during Warmup** | The Player is repeatedly killed by Bots right after respawning. | Spawn scoring avoids enemy LOS + `SpawnProtection (2.0s)` grants damage immunity until it expires or the Player opens fire. |
| 5 | **Slow-Mo freezes or desynchronizes VFX / Audio** | Explosion effects linger too long, or the Killcam timer runs 4 times slower (6.4s instead of 1.6s). | `DespawnAfter` runs on `ITimeService` (slowing in sync with the VFX), while the timer that ends `FpsSlowMoKillcamState` uses `ScheduleAfter(1.6f, ..., useUnscaledTime: true)` and restores `TimeScale = 1f` in `finally`. |
| 6 | **Cursor wrongly released/locked on ESC, Pause, or Alt-Tab** | The mouse is locked while a Menu is open, or the cursor is visible while aiming. | Managed centrally in `FpsCursorService`, which listens to `AppBootstrapper.OnFocusChanged` and `CursorLockRequestEvent` (sticky); it only locks when `HasFocus && GameplayActive && NoModalOpen`. |
| 7 | **Double-click spam on UI buttons (Buy / Rematch / Settings)** | Opens 2 duplicate Popups, charges Credits twice, or calls `ChangeStateAsync` twice. | `IUIService.OpenAsync` has a built-in in-flight lock against spam; `FpsBuyMenuPresenter` checks `_isPurchasePending` + `FpsEconomyService.TryPurchase` synchronously verifies there are enough Credits before deducting. |
| 8 | **Sudden Scene change while bullets/VFX/Killcam are active** | MissingReferenceException from `DespawnAfter` and leaked Addressables resources. | `SceneUnloadingEvent` cleans up every Pool registered with `RegisterSceneBoundGroup` and all `IsSceneBound` UI; `SceneCts.Cancel()` immediately stops every `UniTask` in the State Machine. |
| 9 | **8 Shotgun pellets hitting one target duplicate the Killfeed** | 1 Shotgun blast that kills 1 Bot creates 3–4 Killfeed lines and grants 3 Kill Rewards. | `ApplyDamage` checks `if (!victim.IsAlive) return;` before processing; total damage from all 8 pellets of one shot is accumulated before publishing a single `EntityEliminatedEvent`. |
| 10 | **Crouching under a low ceiling, then releasing Crouch** | The character's head clips into static geometry, or the `CharacterController` gets stuck. | `SphereCastNonAlloc` checks the `0.70m` of clearance above the head before increasing `controller.height`; `IsCrouching = true` is kept until the character leaves the low space. |
| 11 | **Pulling the mouse down during Recoil Recovery** | The camera snaps down toward the ground after firing stops. | Subtract the player's downward mouse movement (pitch down) directly from the `RecoilTarget.x` amplitude before running the recovery decay function. |
| 12 | **Head and Torso hitboxes overlap when shot from below** | The raycast hits the shoulder before the head, unfairly denying a Headshot, or vice versa. | Sort `RaycastHit[]` by nearest `distance`; design the `Head` collider so `UpperTorso` does not cover it from the front; keep the `Hitbox` layer separate from the `CharacterController` collider. |
| 13 | **Bots stuck in a wall corner or on each other in a narrow doorway** | Bots run in place forever without fighting, breaking the round's pacing. | 3-level `StuckWatchdog` (sliding Strafe → Skip Waypoint → Soft Reposition out of view) combined with soft separation steering between teammate Bots. |
| 14 | **Very fast weapon switching with the mouse wheel (Scroll Spam)** | `EquipTimer` resets constantly, and overlapping equip sounds distort. | Debounce the mouse wheel by `0.08s` on `IUnscaledTickable`; configure the `sfx_equip` `AudioClipEntry` with `CooldownSeconds = 0.12s`, `MaxPolyphony = 1`. |
| 15 | **Primary weapon completely out of ammo** | The player clicks with no response and thinks the game is broken. | Play the empty-trigger sound `sfx_dryfire` (`Cooldown = 0.20s`), automatically Reload if reserve ammo remains, or show the `[4] SIDEARM` hint if the reserve is also `0`. |
| 16 | **Audio Polyphony Storm when 6 Bots are shooting** | More than 32 `AudioSource` overload the mix, causing clipping and FPS drops. | `AudioLibrarySO` enforces `CooldownSeconds` (`0.04–0.05s`) and `MaxPolyphony` (`3–6`) per Clip ID; `AudioModuleInstaller` fixes the Voice Pool at `16` sources. |
| 17 | **Power loss / process kill while writing the Career Save** | The save file is left truncated at 0 bytes and the player's entire progress is lost. | `StorageOptions.Secure` enables `KeepBackup = true`: it writes to `.tmp`, then does an atomic replace, keeps the previous `.bak`, and automatically falls back to it when decryption fails. |
| 18 | **Holding Tab to show the Scoreboard, then Alt-Tabbing out** | On returning to the game, the missed `KeyUp` leaves the Scoreboard stuck open forever. | Listen to `AppBootstrapper.OnFocusChanged(false)` and force an immediate `CloseAsync<FpsScoreboardView>()`. |
| 19 | **Enemy markers outside the Minimap range** | Bot icons float outside the Radar circle and cover the HUD. | If $\|\mathbf{u}_{\text{radar}}\| > 1.0$, normalize the vector to radius `0.95` and change the icon to a faded edge arrow. |
| 20 | **Slow-Mo interrupted by pressing Restart Match** | `ITimeService.TimeScale` stays stuck at `0.25f` into the next match. | Both `FpsSlowMoKillcamState.ExitAsync` and `FpsMatchFlowController.Dispose` call `_time.SetTimeScale(1.0f)` unconditionally. |
| 21 | **Negative / NaN values from Damage or Recoil when DeltaTime = 0** | When `deltaTime == 0` (Pause/Frame spike), a division produces `NaN` and the camera disappears. | Guard every `Tick` with `if (deltaTime <= 1e-6f) return;`; all math functions use `Mathf.Clamp` for angles, HP (`[0, MaxHp]`), and Credits (`[0, 16000]`). |
| 22 | **Violating Zero-GC in the combat Hot Path** | A 2–5ms GC spike at the exact moment of a 1v1 duel makes the deciding shot miss. | Forbid LINQ, `foreach` over interfaces, and string interpolation in `Tick`; use `RaycastNonAlloc`, `readonly struct IEvent`, and a `StringBuilder` / cached string table for ammo counts (`"00"`..`"99"`). |

### 11.2. Frame Budget & Zero-GC Hot Path Budget (Target 120 FPS = 8.33 ms)
| Subsystem | CPU Budget / Frame | GC Alloc Budget / Frame | Enabling Technique |
| :--- | :--- | :--- | :--- |
| **Player Input + `CharacterController`** | `≤ 0.45 ms` | `0 B` | Pure-C# `ITickable`, cached struct state. |
| **Ballistics + Hitscan (`RaycastNonAlloc`)** | `≤ 0.35 ms` | `0 B` | Fixed buffer `RaycastHit[16]`, in-place sort, `PoolLimitMode.RecycleOldest`. |
| **AI Bot Brain (6 Bots Centralized)** | `≤ 0.85 ms` | `0 B` | Staggered LOS (`0.12s`), `FpsBotAgent[6]` array, small O(1)/O(N) `FpsArenaSpatialIndex` lookups. |
| **UI HUD + Radar + Killfeed** | `≤ 0.60 ms` | `0 B` | `ReactiveValue<T>` only pushes when the value changes, cached numbers `"0".."999"`, `CanvasToggle`. |
| **3D Audio + VFX Despawn Timers** | `≤ 0.40 ms` | `0 B` | Pooled `AudioSource`, `ITimeService` timer reuse, `MaterialPropertyBlock`. |
| **Rendering + URP Post-Processing** | `≤ 4.50 ms` | `0 B` | SRP Batcher enabled, Static Batching for Arena Geometry, 1 Overlay Camera for the Viewmodel. |
| **System Headroom** | `1.18 ms` | `0 B` | Keeps 120 FPS stable (and leaves > 8ms spare for a 60 FPS target). |

---

## 12. Scene Hierarchy, Prefab Blueprint & Verification Test Plan

### 12.1. Scene Hierarchy Structure (`Demo1_FPSArena.unity`)
```text
Demo1_FPSArena.unity
├── [Bootstrap]
│   ├── FpsArenaAppBootstrapper         # Inherits AppBootstrapper (RootScope, created if missing)
│   └── FpsArenaSceneBootstrapper       # Inherits SceneScopeBootstrapper (match SceneScope)
├── [Environment_Static]                # Static Batching + Navigation/Cover Baked
│   ├── Arena_Floor_44x36
│   ├── Arena_OuterWalls
│   ├── Lane_A_Connector                # Long sightline (Sniper/Rifle)
│   ├── Lane_Mid_Plaza                  # Central pillar + Low Covers (1.1m)
│   ├── Lane_B_Warehouse                # CQB Crates + Shelves
│   ├── SpawnZone_South_Player          # SpawnPoints[0..3] + BuyBarrier_South
│   ├── SpawnZone_North_AI              # SpawnPoints[0..3] + BuyBarrier_North
│   └── TacticalCoverNodes              # 24 FpsCoverNodeMarker points (Editor baked)
├── [Lighting_And_PostFX]
│   ├── DirectionalLight_Sun
│   ├── ReflectionProbes_Arena
│   └── GlobalVolume_TacticalURP
├── [Actors_Dynamic]
│   ├── PlayerRig_Local                 # CharacterController + MainCamera + ViewmodelCamera
│   └── Bots_Container                  # 4–6 Bot instances managed by FpsBotBrainSystem
└── [Runtime_Managed]                   # Created automatically by GameCore
    ├── GameCore_UIRoot                 # 6 Canvases (Background..Blocker)
    ├── GameCore_AudioRoot              # Pooled 16 AudioSources
    └── GameCore_PoolRoot               # FPS_Tracers, FPS_Muzzle, FPS_Impacts, FPS_HitFX, FPS_Decals
```

### 12.2. Prefab Blueprint
| Prefab | Required Components | Framework Contract |
| :--- | :--- | :--- |
| **`PF_FpsPlayerRig`** | `CharacterController`, `MainCamera` (`AudioListener`), `ViewmodelCamera` + `FpsWeaponViewmodelRig` (MuzzleTransform), 3 `FpsHitboxMarker` (for versus play/replay) | No `Update()`; driven by `FpsPlayerControllerService`. |
| **`PF_FpsTacticalBot`** | `CharacterController`, Visual Mesh (`Mat_Bot_Armor_Crimson` + `Mat_Bot_Head_Visor`), `MuzzleTransform`, 3 child Colliders with `FpsHitboxMarker` (`Head`, `UpperTorso`, `Limbs`) | No `Update()`; managed centrally by `FpsBotBrainSystem : ITickable`. |
| **`PF_VfxBulletTracer`** | `LineRenderer` (2 vertices, URP Unlit Additive), `FpsPooledTracer : MonoBehaviour, IPoolable` | Managed by `IPrefabPoolService` (`FPS_Tracers`, `RecycleOldest`). |
| **`PF_VfxMuzzleFlash`** | Dual-quad mesh + `PointLight`, `FpsPooledVfx : MonoBehaviour, IPoolable` | Turns its light off after `0.045s`, `DespawnAfter(0.05s)`. |
| **`PF_VfxImpactSpark` / `PF_VfxHitBurst`** | `ParticleSystem` (Burst of 10–14 particles), `FpsPooledVfx : MonoBehaviour, IPoolable` | `SceneBound = true`, `RecycleOldest`. |
| **`PF_UI_FpsHud` / `BuyMenu` / `Scoreboard` / `PauseSettings` / `RoundBanner` / `MatchSummary`** | `RectTransform`, `CanvasGroup`, a component inheriting `UIViewBase` | Registered in `UICatalogSO`; paired with a Presenter through `IUIService.RegisterPresenterFactory<TView>()`. |

### 12.3. Automated Verification Test Plan

#### A. EditMode Unit Tests (`GameCore.Tests.EditMode` — Pure C#, runs in < 2 seconds)
| Test Case ID | Test Subject | Acceptance Criteria (Assertions) |
| :--- | :--- | :--- |
| `FPS_EM_01` | `ServiceContainer.Validate()` | The entire RootScope + SceneScope of FPS Arena has no missing dependencies or circular references. |
| `FPS_EM_02` | `WeaponConfigRepository` & Damage Falloff | Verify that `rifle_m4x`, `smg_vector9`, `sniper_awp7`, `shotgun_m870` return correct values at `d <= D_start`, the midpoint, and `d >= D_end`. |
| `FPS_EM_03` | Hitbox & Armor Formula | Verify `Head = 2.0x`, `UpperTorso = 1.0x`, `Limbs = 0.75x`, and damage reduction with Armor according to `ArmorPenetration`. |
| `FPS_EM_04` | Recoil & Spread Recovery | Check that Pull-Down Compensation causes no negative overshoot; Spread increases when moving/jumping and returns to `BaseSpread` when standing still. |
| `FPS_EM_05` | Reload & Reload-Cancel Edge Cases | Switching weapons at `50%` progress cancels the reload & keeps the old ammo count; switching at `90%` commits the ammo; the Shotgun cancels its reload when fired with $\ge 1$ shell. |
| `FPS_EM_06` | `FpsEconomyService` | Check the Start Credit (`1600`), deductions for weapon/armor purchases, rejection when funds are insufficient, and the correct Loss Streak Bonus up to `3000 Cr`. |
| `FPS_EM_07` | `FpsBotBrainSystem` FSM & Stuck Watchdog | Mock position & LOS: check the `Patrol → Engage → TakeCover → Reload` transitions, reaction delay, and unstuck activation after `1.2s` without movement. |
| `FPS_EM_08` | `FpsCareerV1ToV2Migrator` & AES Storage | Write a v1 save, read it back through `IStorageService` with `StorageOptions.Secure`, and verify that the upgrade to v2 preserves all K/D data and recovers from `.bak` when the main file is corrupt. |

#### B. PlayMode Integration Tests (`Assets/PlayModeTests/FpsArenaPlayModeTests.cs`)
| Test Case ID | Automated Scenario (End-to-End PlayMode) | Acceptance Criteria (Assertions) |
| :--- | :--- | :--- |
| `FPS_PM_01` | **Boot & Warmup Flow**: Load `Demo1_FPSArena.unity` and wait for `AsyncBootPipeline` to finish. | `GameCoreContext.Root != null`, `FpsHudView` opens successfully, 0 Errors/Exceptions in the Console. |
| `FPS_PM_02` | **BuyPhase & Economy UI**: Enter `FpsBuyPhaseState`, open `FpsBuyMenuView`, buy `smg_vector9`. | Credits drop by exactly `1,500`, the held weapon becomes `smg_vector9`, and the menu closes successfully with `GoBackAsync()`. |
| `FPS_PM_03` | **Combat Firing, Hitscan & Pooling Cap**: Fire 60 consecutive shots, exceeding the `MaxSize = 48` of `FPS_Tracers`. | The total number of active Tracers never exceeds `48` (`RecycleOldest`), ammo decreases accurately, and every `WeaponFiredEvent` is published. |
| `FPS_PM_04` | **Elimination → Slow-Mo Killcam → RoundEnd**: Eliminate all enemy Bots in `FpsCombatRoundState`. | `AsyncStateMachine` switches to `FpsSlowMoKillcamState` with `ITimeService.TimeScale == 0.25f`, restores `1.0f` after `1.6s` unscaled, and moves to `FpsRoundEndState`; the Killfeed `ReactiveList` contains the entry. |
| `FPS_PM_05` | **Pause, Audio Sliders & `GoBackAsync`**: Press ESC to open `FpsPauseSettingsView`, set the SFX slider to `0.5f`, press ESC again. | `ITimeService.IsPaused` changes `true → false`, `IAudioService.GetChannelVolume(AudioChannel.Sfx) == 0.5f`, and firing during Pause is completely blocked. |
| `FPS_PM_06` | **AutoSave Flush & Scene Unload Zero-Leak**: Switch to an empty Scene through `ISceneLoader.LoadSingleAsync`. | The Career Save file exists on disk, `SceneUnloadingEvent` cleans up all `FPS_*` Pools and closes every View with `IsSceneBound == true`, and there are 0 exceptions after unloading. |

---
*This document is the technical Single Source of Truth for the entire implementation and testing of **Demo 1: Tactical FPS Arena** on `GameCoreFramework`.*
