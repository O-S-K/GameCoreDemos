# Demo 2: Survivor.io Roguelite (Horde Survival) — Game Design Document & Technical Architecture Specification

**English** · [Tiếng Việt](02_SurvivorIO_GDD_TechSpec.vi.md)

| Metadata | Details |
| :--- | :--- |
| **Project name** | Demo 2: Survivor.io Roguelite (Horde Survival / Bullet-Heaven) |
| **Technical platform** | Unity 2022.3 LTS+ / URP / `GameCoreFramework` (UniTask, Addressables, Newtonsoft.Json) |
| **Standard namespace** | `GameCore.Demo.SurvivorIO` |
| **Document scope** | Game Design (GDD) + Technical Architecture (Tech Spec) + Data Schema + Test Plan |
| **Version** | v2.0 — Studio Production Spec |

---

## Table of Contents

1. [Executive Overview & Pillar Goals](#chapter-1-executive-overview--pillar-goals)
2. [Core Architecture & Module Mapping](#chapter-2-core-architecture--module-mapping)
3. [Arena Environment, Procedural Ground/Props, Lighting & Visual Readability Spec](#chapter-3-arena-environment-procedural-groundprops-lighting--visual-readability-spec)
4. [Multi-Weapon Auto-Combat & Evolution System](#chapter-4-multi-weapon-auto-combat--evolution-system)
5. [Horde AI, Spatial Separation & 5 Enemy Archetypes](#chapter-5-horde-ai-spatial-separation--5-enemy-archetypes)
6. [Wave Director, Pickups & Field Interactables](#chapter-6-wave-director-pickups--field-interactables)
7. [Roguelite Progression, Level-Up Synergy & Priority Popup Queue](#chapter-7-roguelite-progression-level-up-synergy--priority-popup-queue)
8. [Multi-Canvas MVP UI & HUD Spec](#chapter-8-multi-canvas-mvp-ui--hud-spec)
9. [Anti-Spam Audio & Pooled VFX Pipeline](#chapter-9-anti-spam-audio--pooled-vfx-pipeline)
10. [Meta-Progression Persistence & Save Migration](#chapter-10-meta-progression-persistence--save-migration)
11. [Edge-Case & Performance Engineering Matrix](#chapter-11-edge-case--performance-engineering-matrix)
12. [Scene Hierarchy, Prefab Blueprint & Verification Test Plan](#chapter-12-scene-hierarchy-prefab-blueprint--verification-test-plan)

---

## Chapter 1: Executive Overview & Pillar Goals

### 1.1 Product Vision
**Demo 2: Survivor.io Roguelite** is a top-down 3D survival action game in the **Bullet-Heaven / Horde Survival** genre. The player only controls movement (one hand / `WASD` / Virtual Joystick) to dodge endless waves of hundreds of enemies, while the multi-weapon **Auto-Combat** system automatically aims, mows down enemies, drops XP gems, and pulls the player into an addictive roguelite upgrade loop lasting **10 minutes per Run**.

Technically, Demo 2 serves as a **studio-grade Reference Showcase** for `GameCoreFramework`: it demonstrates how to run **200+ simultaneous entities at a stable 60 FPS (0 B/frame steady-state GC)** with **a single centralized `ITickable` loop**, `PoolLimitMode.RecycleOldest`, freezing gameplay through `ITimeService` without stalling UI/AutoSave, a priority-based popup queue (`IUIService.EnqueueAsync`), distortion-free audio (`CooldownSeconds` + `MaxPolyphony`), and Meta-Progression persistence with AES-256 encryption + GZip compression and `.bak` recovery.

### 1.2 Core Pillars
1. **One-Handed Mastery, Tactical Positioning**: Controls are minimal (movement only); depth comes from positioning to dodge Telegraphs, herding enemies into AoE zones, and timing the route for XP/Magnet collection.
2. **Escalating Power Fantasy & Synergy**: The player starts with 1 basic weapon (Kunai Lv.1) and ends minute 10 with 4 evolved weapons (Evolution) clearing the whole screen amid dozens of VFX and constantly popping damage numbers.
3. **Instant Visual Readability in Chaos**: Even with 200 enemies and 150 projectiles on screen, the player can still tell within `< 150ms` which is the Hero, which is the red Boss Slam zone, and which are the XP gems/Magnet.
4. **Zero-Allocation Framework Showcase**: All combat, AI, spatial grid, wave director and presenter logic is **Pure C#**, fully decoupled from `MonoBehaviour`, and strictly follows the dependency direction rules of `GameCoreFramework`.

### 1.3 Core & Meta Loop

```mermaid
flowchart LR
    A["Lobby & Meta Talent Shop"] --> B["Start Run (Wave 1)"]
    B --> C["Move & Dodge (Auto-Combat)"]
    C --> D["Kill Horde & Elites"]
    D --> E["Collect XP Gems / Magnet / Gold"]
    E --> F{"Enough XP to level up?"}
    F -- "Yes" --> G["ITimeService.SetPaused(true)"]
    G --> H["Popup with 3 Upgrade / Evolution Cards"]
    H --> C
    F -- "Not yet" --> I{"Boss Wave 3/6/10 reached?"}
    I -- "Yes" --> J["Boss Warning + BGM Cross-fade + Boss Fight"]
    J --> K{"Boss defeated / 10:00 elapsed?"}
    K -- "Continue" --> C
    I -- "Not yet" --> L{"HP <= 0?"}
    L -- "No" --> C
    L -- "Yes (Defeat)" --> M["Run Summary + AutoSave Flush"]
    K -- "Wave 10 Clear (Victory)" --> M
    M --> A
```

### 1.4 Performance & Experience KPI Targets
| Metric | Design target | Guarantee mechanism |
| :--- | :--- | :--- |
| **Stable framerate** | `>= 60 FPS` with `200` enemies + `150` projectiles + `180` XP Gems | 1 centralized `ITickable` + O(1) `SpatialHashGrid2D` + 0 `Rigidbody` |
| **Managed GC Alloc** | `0 B/frame` during steady-state combat | `RecycleOldest` pooling, struct `IEvent`, cached damage strings |
| **Level-Up cadence (Dopamine)** | Every 12–22 seconds (minutes 0–3); every 25–45 seconds (minutes 4–10) | Non-linear XP curve formula + Gem Merging |
| **Duration of 1 Run** | `10:00` (600 seconds) across 10 Waves and 3 Boss milestones | `WaveDirectorSystem` driven by `ITimeService.GameplayElapsed` |

---

## Chapter 2: Core Architecture & Module Mapping

### 2.1 Assembly Rules & Dependency Direction
Per the mandatory `GameCoreFramework` architecture:
- The feature assembly `GameCore.Demo.SurvivorIO.asmdef` **may only reference** `GameCore.Kernel`, `GameCore.Abstractions`, `UniTask`, and `Unity.TextMeshPro`.
- Direct references to `GameCore.UI`, `GameCore.Audio`, `GameCore.Storage`, `GameCore.Pooling`, `GameCore.Assets`, `GameCore.Scene` inside Domain/Simulation/Presenter are **strictly forbidden**.
- Only the **Composition Root** (`SurvivorDemoBootstrapper : AppBootstrapper` or `SurvivorSceneBootstrapper : SceneScopeBootstrapper`) and the `IModuleInstaller` classes in the bootstrapper assembly may instantiate the concrete module installers (`UIModuleInstaller`, `PoolingModuleInstaller`, `StorageModuleInstaller`, `AudioModuleInstaller`, `AssetsModuleInstaller`, `SceneModuleInstaller`).
- **Zero Static God Class**: Every service is injected through constructors via `ServiceContainer`, and dependency cycles are checked at startup with `container.Validate()`.

### 2.2 Centralized Simulation: 1 `ITickable` vs 200+ Entities
Instead of attaching `Update()` to 200 Enemies + 150 Bullets + 180 XP Gems (causing ~530 Native C++ → Managed C# context switches per frame and destroying the CPU cache), all entities use **Data-Oriented Pure C# Buffers** orchestrated by **a single class, `SurvivorSimulationSystem : ITickable, ILateTickable, IDisposable`**:
- Each entity type is stored in a flat `List<TData>` (or struct arrays `EnemyAgent[]`, `ProjectileAgent[]`, `PickupAgent[]`) with **O(1) Swap-Back** removal (swap the removed element with the last one in the list, then decrement `Count`).
- The Unity prefabs for enemies/projectiles/gems carry only 1 very lightweight dumb view component (`SurvivorEnemyVisual : MonoBehaviour, IPoolable`) that caches `Transform`, `MeshRenderer`, `MaterialPropertyBlock` — with **absolutely no `Update()`, `FixedUpdate()`, `Collider`, or `Rigidbody`**.
- `Tick(float deltaTime)` always clamps `float dt = Mathf.Min(deltaTime, 0.05f)` to prevent tunneling through objects during lag spikes.

### 2.3 Time Isolation: `ITimeService` vs `IUnscaledTickable`
The system fully separates the two time domains driven by `TickRunner`:

| Time domain | Interface / API | When `_time.SetPaused(true)` | Systems using it in Demo 2 |
| :--- | :--- | :--- | :--- |
| **Gameplay Scaled Time** | `ITickable`, `ITimeService.DeltaTime`, `GameplayElapsed`, `ScheduleAfter(..., useUnscaledTime: false)` | **Completely frozen** (`DeltaTime = 0`, `Tick` skipped) | `SurvivorSimulationSystem`, `WaveDirectorSystem`, `WeaponSystem`, `IPrefabPoolService.DespawnAfter`, Camera Trauma decay |
| **Real Unscaled Time** | `IUnscaledTickable`, `ITimeService.UnscaledDeltaTime`, `ScheduleAfter(..., useUnscaledTime: true)` | **Keeps running 100% smoothly** | `AutoSaveService` debounce timer, `CanvasGroupFadeTransition`, UI Popup animations, `AudioService` BGM cross-fade, Input `ESC` / `GoBackAsync` |

### 2.4 Overall Architecture & `IModuleInstaller`

```mermaid
flowchart TB
    Boot["SurvivorDemoBootstrapper (AppBootstrapper)"]
    Boot --> CoreInst["Framework Installers: Assets, Pooling, Storage, Scene, UI, Audio"]
    Boot --> SurvInst["SurvivorFeatureInstaller (IModuleInstaller)"]
    Boot --> FSM["AsyncStateMachine (Boot -> Lobby -> Playing -> RunEnd)"]

    SurvInst --> Repo["IConfigRepository: Weapons, Passives, Enemies, Waves, Talents"]
    SurvInst --> State["SurvivorRunState (ReactiveValue / ReactiveList)"]
    SurvInst --> Pause["PauseCoordinator (Ref-Counted Pause Locks)"]
    SurvInst --> Sim["SurvivorSimulationSystem (1x ITickable + ILateTickable)"]

    Sim --> Grid["SpatialHashGrid2D (O(1) Separation & Queries)"]
    Sim --> Wpn["WeaponOrchestrator (4 Pure-C# IWeaponController)"]
    Sim --> Wave["WaveDirectorSystem (10-Min Schedule)"]
    Sim --> Pool["IPrefabPoolService (RecycleOldest + SceneBoundGroup)"]
    Sim --> Audio["IAudioService (Cooldown + Polyphony + BGM Cross-fade)"]
    Sim --> Bus["IEventBus (Zero-Alloc readonly struct IEvent)"]
    Sim --> Save["IAutoSaveService (Debounce + Pause/Quit Flush)"]

    Bus --> UI["IUIService (Multi-Canvas + Priority Popup Queue)"]
    State --> UI
```

### 2.5 Full Mapping to `GameCoreFramework`
| Framework module | Interfaces / Classes used | Specific role in Demo 2 |
| :--- | :--- | :--- |
| **Kernel (DI & Lifecycle)** | `ServiceContainer`, `IModuleInstaller`, `AppBootstrapper`, `SceneScopeBootstrapper`, `ITickable`, `IUnscaledTickable`, `ILateTickable` | Wires every feature without merge conflicts; automatic LIFO cleanup on scene change |
| **Kernel (Time & State)** | `ITimeService`, `AsyncStateMachine`, `IState`, `ReactiveValue<T>`, `ReactiveList<T>` | Freezes gameplay when a Popup opens; manages the Lobby ↔ Run ↔ Summary flow; reactive HUD |
| **Kernel (EventBus)** | `IEventBus`, `IEvent` (`readonly struct`), `SubscriptionBag` | Publishes `LevelUpEvent`, `BossSpawnedEvent`, `EnemyKilledEvent`, `DamageDealtEvent` with 0 GC |
| **Abstractions** | `IConfigRecord<TId>`, `IConfigRepository<TId, TConfig>`, `IVersionedData` | Separates immutable MasterData (Weapons, Enemies, Waves) from mutable SaveData |
| **Pooling** | `IPrefabPoolService`, `IPoolable`, `PoolLimitMode.RecycleOldest`, `PrewarmAsync`, `RegisterSceneBoundGroup`, `DespawnAfter` | Hard RAM limits for 200 enemies, 150 projectiles, 220 gems, 80 damage texts, 60 VFX |
| **UI** | `IUIService`, `UIViewBase`, `UIPresenterBase<TView, TModel>`, `UILayer`, `ViewClosePolicy`, `IBackHandler`, `EnqueueAsync` | Multi-Canvas HUD + Priority Popup Queue (LevelUp `100` > BossChest `80` > BossWarning `50` > Milestone `20`) |
| **Audio** | `IAudioService`, `AudioLibrarySO`, `AudioClipEntry`, `AudioPlayOptions`, `AudioChannel` | Distortion-free procedural SFX (`CooldownSeconds` + `MaxPolyphony`), BGM Cross-fade on Boss encounters |
| **Storage** | `IStorageService`, `IAutoSaveService`, `StorageOptions.Secure`, `StorageOptions.Prefs`, `ISaveMigrator` | Saves `SurvivorMetaSaveData` (AES-256 + GZip + `.bak`), upgrades schema v1 → v2, auto-flushes on Pause/Quit |
| **Assets & Scene** | `IAssetProvider`, `IAssetScope`, `ISceneLoader`, `SceneLoadRequest`, `SceneUnloadingEvent` | Loads sprites/icons with the View lifecycle (`UIPresenterBase.Assets`), releases pools automatically on scene change |

---

## Chapter 3: Arena Environment, Procedural Ground/Props, Lighting & Visual Readability Spec

### 3.1 Arena Size & Procedural Terrain
- **Arena size**: A flat `120m x 120m` square (XZ coordinates from `-60` to `+60`).
- **Movement limits (Boundary Clamp)**:
  - **Soft Warning Zone**: When the player enters the `|x| > 54m` or `|z| > 54m` band, an orange-red energy fence gradually lights up (`alpha = InverseLerp(54, 58, maxCoord)`).
  - **Hard Clamp**: The character's coordinates are clamped to `[-58f, 58f]`, keeping the sliding velocity along the wall (`sliding clamp`) so movement does not stall when running diagonally into the map edge.
- **Procedural Tiled Grid ground**:
  - Uses a single plane, or a `3x3` tile grid repositioned around the camera, with a **Procedural World-Space Grid Shader** (or a 512×512 procedural Texture2D generated at boot) with `4m x 4m` cell lines, so the player's eyes immediately sense movement speed.
  - **Non-colliding Micro-Props (Visual Landmarks)**: `45` fixed ground-crack decals, energy marker posts, and moss/rubble patches scattered from a deterministic seed (for spatial orientation only; they do not block movement, so enemies never get stuck in a bullet-heaven).

### 3.2 Top-Down Camera & Trauma-Based Screen Shake
- **View angle**: Perspective Camera with `FOV = 42°`, fixed tilt `Pitch = 58°`, `Yaw = 0°`.
- **Standard offset**: `Vector3(0f, 22f, -12.5f)` relative to the Hero — guarantees a look-ahead view of `~28m` horizontally and `~18m` vertically on a `16:9` screen.
- **Follow Smoothing (`ILateTickable`)**:
  - Updated in `SurvivorSimulationSystem.LateTick(float dt)` with an FPS-independent exponential damping function:
  $$\vec{P}_{\text{cam}} = \text{Lerp}\left(\vec{P}_{\text{cam}},\ \vec{P}_{\text{hero}} + \vec{O}_{\text{cam}},\ 1 - e^{-10 \cdot \Delta t}\right) + \vec{S}_{\text{shake}}$$
- **Trauma Screen Shake**:
  - The `_trauma` variable is within `[0, 1]` and decays linearly with `ITimeService.DeltaTime`: `_trauma = Max(0, _trauma - 2.2f * dt)` (shaking stops immediately on Pause!).
  - Shake amplitude follows the square of trauma: `shake = _trauma * _trauma * MaxOffset (0.65m)` multiplied by time-based Perlin Noise.
  - Suggested trauma values: Player hit (`+0.35`), Fireball explosion (`+0.12`), Boss Slam (`+0.65`), Screen-Clear Bomb (`+0.85`). Fully disabled if the player turns off the `ScreenShakeEnabled` option.

### 3.3 Hero Rig & Visual Readability Hierarchy
To keep 200+ objects from turning the screen into a "color soup", the palette follows a **3-tier Saturation & Brightness rule (Value/Saturation Budget)**:

| Priority tier | Objects | Color tone (Hex / HSV) | Shape & outline |
| :--- | :--- | :--- | :--- |
| **Tier 0 (Ground)** | Arena floor & Props | Dark moss gray `#1D2421` / grid `#27312D` (Value 15–22%, Saturation < 18%) | Flat, no harsh reflections, no noisy shadows |
| **Tier 1 (Horde)** | 5 Enemy types | Medium-contrast warm/dark tones: Swarmer `#58B347`, Charger `#E85D2A`, Spitter `#A64DFF`, Slime `#2CC9A8`, Boss `#C9182B` | Clearly different sizes (`0.8m` → `3.4m`) and shapes (Cube, Prism, Diamond, Sphere, Titan) |
| **Tier 2 (Hero & Pickups)** | Hero, XP, Magnet, Medkit | Bright Cyan Hero `#29B6F6` + white foot ring; XP Green `#39FF6B` / Blue `#33C6FF` / Purple `#D966FF`; Gold `#FFD54F` | Arrow direction ring around the Hero's feet + mini HP bar below the feet + faint Magnet radius ring |
| **Tier 3 (Danger & Combat)** | Telegraph Ring, Enemy projectiles, weapon VFX | Glowing red `#FF2A3B` (Telegraph), Neon Pink `#FF33CC` (Spitter projectile), Yellow/White Emissive (Kunai/Lightning/Fireball) | Always rendered at height `y = 0.06m` (Decal) or `y = 0.9m` (Projectile), prioritizing readability of the most dangerous attacks |

### 3.4 Ground Decals & Telegraph Rings
- **Boss Slam Telegraph**: A circle with a fixed outer radius of `R_impact = 5.5m` (bold red outline `#FF2A3B`), with a translucent red disc inside that grows linearly from `0` to `R_impact` by the ratio `elapsed / windupDuration`. At the exact moment the inner disc touches the outer ring (`t = 1.0`), the damage and explosion VFX trigger.
- **Charger Line Telegraph**: A red arrow rectangle extending from the Charger's position along the locked target direction (`length = 8.5m`, `width = 1.2m`), blinking for `0.55s` before the dash.
- **Lighting**: A single Directional Light (`Rotation 55°, -35°, 0°`, intensity `1.15`, light soft shadows only for the Hero and Boss to save shadow draw calls; the 200 small enemies use a flat **Blob Shadow Decal** under their feet).

---

## Chapter 4: Multi-Weapon Auto-Combat & Evolution System

### 4.1 Pure-C# Weapon Controllers & MasterData Architecture
All 4 weapons and 4 passives are configured immutably through `IConfigRepository<string, WeaponConfig>` and `IConfigRepository<string, PassiveConfig>`. Each weapon on the character is 1 slot running a pure-C# controller that implements `IWeaponController`:

```csharp
public interface IWeaponController
{
    string WeaponId { get; }
    void Tick(float dt, in WeaponTickContext ctx, WeaponRuntimeSlot slot);
    void OnUpgraded(WeaponRuntimeSlot slot, WeaponLevelSpec newSpec);
    void Cleanup(IPrefabPoolService pool);
}
```

The player can own up to **4 Weapon Slots** and **4 Passive Slots** in one Run. Every Run starts with `wpn_kunai` (Lv.1).

### 4.2 General Damage Formula
Every weapon attack is computed consistently in a single function, `CombatMath.ComputeDamage(...)`:

$$\text{Dmg}_{\text{final}} = \max\left(1,\ \text{round}\left(\text{BaseDmg}_{L} \times (1 + M_{\text{metaATK}} + M_{\text{passiveATK}}) \times C_{\text{crit}}\right)\right)$$

- $\text{BaseDmg}_{L}$: The weapon's base damage at level $L$ in `WeaponConfig`.
- $M_{\text{metaATK}}$: Attack bonus from the `ATK` Meta Talent (`+5%` per level, up to `+50%`).
- $M_{\text{passiveATK}}$: Attack bonus from the `pas_hi_power_bullet` Passive (`+12%` per level, up to `+60%`).
- $C_{\text{crit}}$: Base critical chance `8%` (increased by Passives/Evo), critical multiplier `1.75x`.
- **Effective cooldown**: $\text{CD}_{\text{eff}} = \max\left(0.08,\ \text{BaseCD}_{L} \times (1 - \min(0.55,\ M_{\text{cdr}}))\right)$.

### 4.3 The 4 Weapons in Detail, Level 1–5 Balance & Evolution

#### 1. Auto-Aim Kunai (`wpn_kunai`) → Evo: **Spirit Shuriken** (`wpn_kunai_evo`)
- **Mechanics**: Queries `SpatialHashGrid2D` for the enemy closest to the Hero within `15m`, throws a fast kunai (`26 m/s`) that rotates to its flight direction. With multiple kunai (`Count > 1`), fires them in sequence `0.06s` apart (burst) so targets switch automatically when the first enemy dies.
- **Paired passive (Synergy)**: `pas_koga_scroll` (**Koga Scroll** — `+10%` Fire Rate & `+8%` XP Gain / level).
- **Evolution effect**: Switches to non-stop rapid fire (`CD = 0.11s`), pierces 2 targets, glowing purple shuriken, plus a `+15%` crit bonus.

| Level | Base Damage | Cooldown (s) | Kunai per burst | Pierce | Lock range (m) |
| :---: | :---: | :---: | :---: | :---: | :---: |
| **Lv.1** | 22 | 0.90 | 1 | 0 | 14.0 |
| **Lv.2** | 28 | 0.80 | 2 | 0 | 14.5 |
| **Lv.3** | 36 | 0.72 | 2 | 1 | 15.0 |
| **Lv.4** | 46 | 0.64 | 3 | 1 | 15.5 |
| **Lv.5** | 58 | 0.56 | 4 | 1 | 16.0 |
| **EVO (Lv.6)** | **48 (Rapid fire)** | **0.11** | **1 (Stream)** | **2** | **18.0** |

#### 2. Orbiting Sawblades (`wpn_sawblade`) → Evo: **Phantom Chakram** (`wpn_sawblade_evo`)
- **Mechanics**: Spawns $N$ sawblades orbiting evenly around the Hero at radius `R`, lasting `Duration` seconds and then resting for `Cooldown` seconds. Lightly knocks enemies back (`knockback = 2.8 m/s` for `0.12s`) and uses a `perEnemyHitCooldown = 0.35s` table to avoid dealing damage 60 times per second.
- **Paired passive**: `pas_exo_bracer` (**Exo-Bracer** — `+15%` Duration & `+10%` Weapon Radius / level).
- **Evolution effect**: Spins **permanently** (`Cooldown = 0`, 6 blades rotating at `420°/s`), an absolute defensive ring against approaching Swarmers.

| Level | Base Damage | Blade count | Radius (m) | Angular speed (°/s) | Duration / Rest (s) |
| :---: | :---: | :---: | :---: | :---: | :---: |
| **Lv.1** | 16 | 2 | 2.6 | 210 | 3.5 / 2.2 |
| **Lv.2** | 21 | 3 | 2.8 | 235 | 4.0 / 2.0 |
| **Lv.3** | 27 | 3 | 3.1 | 260 | 4.5 / 1.8 |
| **Lv.4** | 34 | 4 | 3.4 | 290 | 5.0 / 1.5 |
| **Lv.5** | 42 | 5 | 3.7 | 320 | 5.5 / 1.2 |
| **EVO (Lv.6)** | **55** | **6** | **4.2** | **420** | **Permanent (∞ / 0)** |

#### 3. Chain Lightning Strike (`wpn_lightning`) → Evo: **Thunderstorm Emitter** (`wpn_lightning_evo`)
- **Mechanics**: Randomly picks (prioritizing Elites/Bosses within `16m`) $K$ targets to strike with lightning from the sky (main damage + a small `1.4m` AoE), then **chain jumps** to the `ChainCount` nearest neighboring enemies within `5.5m` (each jump loses `15%` damage; no enemy is hit twice in the same chain).
- **Paired passive**: `pas_energy_cube` (**Energy Cube** — `-8%` Cooldown on all weapons / level).
- **Evolution effect**: Calls down `4` large lightning pillars in a row + leaves an electrified area with a `2.4m` radius that slows enemies by `35%` for `1.5s`.

| Level | Base Damage | Cooldown (s) | Initial bolts | Jumps (Chain) | Jump radius (m) |
| :---: | :---: | :---: | :---: | :---: | :---: |
| **Lv.1** | 45 | 2.8 | 1 | 2 | 5.0 |
| **Lv.2** | 60 | 2.5 | 2 | 2 | 5.2 |
| **Lv.3** | 78 | 2.2 | 2 | 3 | 5.5 |
| **Lv.4** | 98 | 1.9 | 3 | 3 | 5.8 |
| **Lv.5** | 125 | 1.6 | 3 | 4 | 6.2 |
| **EVO (Lv.6)** | **165** | **1.05** | **4 (+ Slow Field)** | **5** | **6.8** |

#### 4. Explosive Fireball AoE (`wpn_fireball`) → Evo: **Inferno Nova** (`wpn_fireball_evo`)
- **Mechanics**: Launches a medium-speed fireball (`13 m/s`) toward the densest enemy cluster (or the direction the Hero is facing). On hitting an enemy or reaching `13m`, it explodes, dealing damage within `BlastRadius` and leaving a burning area (`Burn DoT`: `25% BaseDmg/s` for `2.5s`, ticking every `0.5s`).
- **Paired passive**: `pas_he_fuel` (**HE Fuel** — `+12%` AoE Area & `+10%` Explosion Damage / level).
- **Evolution effect**: Fires `3` giant fireballs in a fan; each explosion splits into `3` smaller embers that detonate in succession after `0.3s`.

| Level | Base Damage | Cooldown (s) | Fireballs | Blast Radius (m) | Burn DoT (/0.5s) |
| :---: | :---: | :---: | :---: | :---: | :---: |
| **Lv.1** | 40 | 3.0 | 1 | 2.5 | 6 |
| **Lv.2** | 54 | 2.8 | 1 | 2.9 | 9 |
| **Lv.3** | 70 | 2.6 | 2 | 3.2 | 12 |
| **Lv.4** | 90 | 2.4 | 2 | 3.6 | 16 |
| **Lv.5** | 115 | 2.1 | 3 | 4.0 | 22 |
| **EVO (Lv.6)** | **160 (+3 Cluster)** | **1.7** | **3** | **5.0** | **34** |

### 4.4 C# Data Schema (Read-Only MasterData)
```csharp
public sealed class WeaponConfig : IConfigRecord<string>
{
    public string Id { get; init; }
    public string DisplayName { get; init; }
    public string IconAssetKey { get; init; }
    public string SynergyPassiveId { get; init; }
    public string EvolvedWeaponId { get; init; }
    public WeaponLevelSpec[] Levels { get; init; } // Index 0..4 = Lv1..5, Index 5 = Evo
}

public readonly struct WeaponLevelSpec
{
    public readonly float BaseDamage, Cooldown, RadiusOrRange, Duration, Speed;
    public readonly int Count, PierceOrChain;
}

public sealed class WeaponRuntimeSlot
{
    public string WeaponId;
    public int Level;          // 1..5, 6 = Evolved
    public bool IsEvolved => Level >= 6;
    public float CooldownRemaining;
    public float ActiveTimer;
    public float OrbitAngleDeg;
    public long TotalDamageDealt; // Used for the DPS chart in the Run Summary
}
```

---

## Chapter 5: Horde AI, Spatial Separation & 5 Enemy Archetypes

### 5.1 The 5 Enemy Archetypes
Each archetype is declared through `EnemyArchetypeConfig : IConfigRecord<string>` and scales with survival time $t$ (in minutes):
$$\text{HP}(t) = \text{BaseHP} \times \left(1 + 0.32 \cdot t + 0.045 \cdot t^2\right), \quad \text{Dmg}(t) = \text{BaseDmg} \times (1 + 0.14 \cdot t)$$

| Archetype ID | Display name | Base HP | Speed (m/s) | Base Contact Dmg | Radius (m) | XP / Gold | AI behavior & Telegraph |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| `enemy_swarmer` | **Swarmer** | 32 | 3.8 | 8 | 0.45 | 10 XP / 0–1 G | Chases head-on in large packs; light and easily knocked back |
| `enemy_charger` | **Fast Charger** | 85 | 3.4 / **11.5** | 16 | 0.55 | 35 XP / 2 G | Stops at `7.0m`, shows a **red Telegraph line for `0.55s`**, dashes straight for `0.45s`, recovers for `1.8s` |
| `enemy_spitter` | **Ranged Spitter** | 65 | 2.9 | 10 (Projectile: 14) | 0.50 | 35 XP / 2 G | Keeps a `9–12m` distance; every `2.6s` winds up for `0.4s` and fires a purple acid orb (`6.5 m/s`, lives `4s`) |
| `enemy_splitter` | **Splitter Slime** | 140 | 2.4 | 15 | 0.72 | 35 XP / 3 G | Slow and tanky; on death splits into **2 Mini-Slimes** (`45% HP`, `1.25x Speed`, invulnerable for `0.2s` right after splitting) |
| `enemy_boss` | **Iron Behemoth (Boss)** | 2,400 | 3.2 | 28 (Slam: 42) | 1.65 | 150 XP x3 + Chest | 3-phase state machine: Chase → **Red Telegraph AoE Slam** (`r=5.5m`, `1.1s` windup) → Fires a ring of 12 orbs; below `40% HP` enters Enrage (`+25%` speed & skill frequency) |

### 5.2 O(1) Spatial Hash Grid & Anti-Stacking (Soft Separation)
A classic Horde game bug is 150 enemies all running straight at the Hero's position, so after just 5 seconds they **collapse into a single point**. In Demo 2, `SpatialHashGrid2D` (pure C#, **0 GC**) solves this completely while also serving every combat query:

- **Zero-GC data structure**:
  - Cell size: `CellSize = 2.5f` meters. With a `120m x 120m` arena, the fixed grid has `48 x 48 = 2,304` cells (`int[] _cellHead = new int[2304]`, `int[] _nextEnemy = new int[MAX_ENEMIES]`).
  - At the start of each `Tick` frame: `Array.Fill(_cellHead, -1)` (takes `< 0.01ms`), then each living enemy is inserted into the array-index linked list of its `(cx, cz)` cell — **O(N) cost and 0 bytes allocated**.
- **Soft Separation Force**:
  - For each enemy $i$, only the **9 neighboring cells** `(cx-1..cx+1, cz-1..cz+1)` are visited, considering at most `K_max = 10` nearest neighbors to guarantee a strict $O(N \cdot K_{\max})$ complexity.
  - If the squared distance $d^2 < (r_i + r_j)^2$ and $d > 0.0001$:
    $$\vec{F}_{\text{sep}}(i) = \sum_{j \in \mathcal{N}(i)} \frac{\vec{P}_i - \vec{P}_j}{d} \cdot \left(r_i + r_j - d\right) \cdot w_{\text{sep}}$$
    with $w_{\text{sep}} = 4.5$ (the Boss alone has a push weight of `0.05` so small enemies move aside for it).
  - Final velocity of enemy $i$:
    $$\vec{V}_i = \text{ClampMagnitude}\left(\hat{D}_{\text{toHero}} \cdot v_i + \vec{F}_{\text{sep}}(i),\ v_i \cdot 1.35\right) + \vec{V}_{\text{knockback}}$$
- **Additional benefits of `SpatialHashGrid2D`**:
  1. **Kunai Auto-Aim**: Expands the search in concentric cell rings around the Hero (stops at the first ring that contains an enemy).
  2. **Fireball AoE & Chain Lightning**: Only checks cells intersecting the circle of radius `R`, `15–25x` faster than scanning the whole array of `200` enemies.
  3. **Projectile / Sawblade / Player Contact**: Fully replaces Unity Physics (0 `Collider`, 0 `Physics.Simulate` overhead).

### 5.3 Boss AI State Machine (`BossBehaviorController`)

```mermaid
stateDiagram-v2
    [*] --> BossChase
    BossChase --> SlamTelegraph: "Dist <= 7.5m & SlamCD <= 0"
    BossChase --> RadialBarrage: "BarrageCD <= 0"
    SlamTelegraph --> SlamImpact: "Windup == 1.1s (Enrage: 0.85s)"
    SlamImpact --> BossRecovery: "Deal AoE Dmg + Camera Trauma 0.65"
    RadialBarrage --> BossRecovery: "Spawn 12 Enemy Orbs (16 in Enrage)"
    BossRecovery --> BossChase: "Recovery == 0.9s"
    BossChase --> [*]: "HP <= 0 (Drop Boss Chest + 3 Large Gems)"
```

---

## Chapter 6: Wave Director, Pickups & Field Interactables

### 6.1 10-Minute Wave Schedule (`WaveDirectorSystem`)
`WaveDirectorSystem` reads its configuration from `IConfigRepository<int, WaveConfig>` based on `ITimeService.GameplayElapsed`. When the Wave changes, it publishes `SurvivorWaveStartedEvent(waveNumber, isBossWave)` on `IEventBus`.

| Wave | Time | Spawn interval (s) | Active limit | Composition ratio (Sw / Ch / Sp / Sl) | Special event (Elite / Boss) |
| :---: | :---: | :---: | :---: | :---: | :--- |
| **1** | 00:00–01:00 | 1.10 | 35 | 100 / 0 / 0 / 0 | Gentle opening to learn movement & Level-Up |
| **2** | 01:00–02:00 | 0.85 | 55 | 80 / 20 / 0 / 0 | **Fast Charger** appears + 1 Supply Crate |
| **3** | 02:00–03:00 | 0.75 | 70 | 65 / 20 / 15 / 0 | **BOSS WAVE 1 (02:30)**: Mini-Boss `Iron Behemoth` (HP `1.0x`) + BGM Cross-fade |
| **4** | 03:00–04:00 | 0.62 | 90 | 55 / 20 / 15 / 10 | **Splitter Slime** appears + switch to fast-paced BGM |
| **5** | 04:00–05:00 | 0.50 | 115 | 45 / 25 / 15 / 15 | **Swarm Rush** (04:30): 35 Swarmers surround the player in a `16m` radius circle |
| **6** | 05:00–06:00 | 0.45 | 130 | 40 / 25 / 20 / 15 | **BOSS WAVE 2 (05:30)**: Boss `Crimson Behemoth` (HP `2.4x`) + Elite Charger |
| **7** | 06:00–07:00 | 0.38 | 150 | 35 / 25 / 20 / 20 | Elite Slime appears (size `1.4x`, HP `3.5x`, drops Gold + Large XP) |
| **8** | 07:00–08:00 | 0.32 | 170 | 30 / 30 / 20 / 20 | **Double Swarm Rush** (07:20) + 2 Elite Spitters |
| **9** | 08:00–09:00 | 0.28 | 190 | 30 / 25 / 25 / 20 | Pressure peak, close to the pool limit of `200` |
| **10** | 09:00–10:00 | 0.35 | 200 | 25 / 25 / 25 / 25 | **FINAL BOSS (09:15)**: `Overlord Titan` (HP `4.8x`). Defeat it = **VICTORY!** |

### 6.2 Spawn Ring Geometry
- Enemies always spawn on a ring outside the camera frame: radius $R_{\text{spawn}} \in [17\text{m}, 22\text{m}]$ around the Hero's current position, angle $\theta \sim \text{Uniform}(0, 2\pi)$.
- If the spawn point falls outside the Arena limits `[-56, 56]`, the angle $\theta$ is reflected back across the arena center `(0, 0)` so enemies never spawn right next to a player hugging a corner (a minimum distance of `>= 14m` is always kept).

### 6.3 Pickups & Field Interactables
| Item type | ID / Color | Specific effect | Attraction mechanics & Pool limit |
| :--- | :--- | :--- | :--- |
| **XP Gem — Small** | `gem_sm` (Green `#39FF6B`) | `+10 XP` (multiplied by Passive/Meta modifiers) | Attracted within `MagnetRadius` (`2.8m` base); shared pool `maxSize = 220`, `RecycleOldest` |
| **XP Gem — Medium** | `gem_md` (Blue `#33C6FF`) | `+35 XP` | Dropped by Charger, Spitter, Splitter Slime |
| **XP Gem — Large** | `gem_lg` (Purple/Gold `#D966FF`) | `+150 XP` | Dropped by Elites, Bosses, or produced by the **Gem Merging** algorithm |
| **Gold Coin** | `pickup_gold` (Gold `#FFD54F`) | `+5` or `+25` Gold × `(1 + MetaGreed)` | Attracted within the same Magnet radius; calls `IAutoSaveService.MarkDirty` |
| **Magnet Orb** | `item_magnet` (Spinning electric blue) | Triggers a **Global Sweep**: pulls in every XP Gem & Gold on the arena with velocity accelerating `12 → 34 m/s` | Dropped by Supply Crates (`30%`) or Elites (`20%`) |
| **Medkit Heal** | `item_medkit` (White box with red cross) | Instantly heals `35% MaxHP` + shows a green `+HP` number | Dropped by Supply Crates (`35%`) or enemies (`0.6%` when HP < 70%) |
| **Screen-Clear Bomb** | `item_bomb` (Blinking red grenade) | Deals `9,999` true damage to all regular enemies within `26m` and `15% MaxHP` to the Boss + White flash + Shockwave | Dropped by Supply Crates (`20%`), at most `2` exist at the same time |
| **Supply Crate** | `prop_crate` (Wooden crate with a bright outline) | Spawns every `35s` at a `12–22m` radius; any `1` weapon hit breaks it and drops 1 of 4 special items | Does not block movement; an arrow at the screen edge points to it when it is `< 28m` from the Hero |

- **XP Gem Merging (prevents XP loss at the Pool cap)**: When more than `160` XP Gems are active, `SurvivorSimulationSystem` merges the `10` `gem_sm` farthest from the Hero (`dist > 15m`) into `1` `gem_lg` (total XP is 100% preserved) at the cluster center, so `RecycleOldest` at the `220` threshold almost never has to destroy uncollected XP.

---

## Chapter 7: Roguelite Progression, Level-Up Synergy & Priority Popup Queue

### 7.1 Experience Curve Formula (XP Curve)
XP required to go from level $L$ to $L+1$:
$$\text{XP}_{\text{req}}(L) = \left\lfloor 15 + 10 \cdot (L - 1) + 2.2 \cdot (L - 1)^{1.65} \right\rfloor$$

| Level ($L \to L+1$) | XP required | Cumulative XP | Expected time | Pacing purpose |
| :---: | :---: | :---: | :---: | :--- |
| **1 → 2** | 15 | 15 | ~00:12 | Very fast level-up for a strong first impression |
| **2 → 3** | 27 | 42 | ~00:26 | Unlocks the 2nd weapon |
| **5 → 6** | 76 | 242 | ~01:20 | A 3-weapon build starts to take shape |
| **10 → 11** | 187 | 920 | ~03:05 | Strong enough to face Boss Wave 1 |
| **15 → 16** | 328 | 2,265 | ~05:15 | Unlocks the **first Evolution** |
| **20 → 21** | 494 | 4,380 | ~07:45 | Reaches 2–3 Evolutions to dominate the late game |

### 7.2 Drawing the 3 Upgrade Cards (Weighted Synergy Draft)
On each Level-Up, `UpgradeDraftService` generates up to **3 unique cards** based on the current `SurvivorRunState`:
1. **Eligibility Filter**:
   - No new weapon is offered when all `4/4` Weapon Slots are full; no new Passive when all `4/4` Passive Slots are full.
   - Removes every card that has reached `MaxLevel (Lv.5)` (except Evolutions) and cards in the current Run's `BanishedIds` list.
   - An **Evolution** card is only eligible when `Weapon.Level == 5` **and** `HasPassive(Weapon.SynergyPassiveId)`.
2. **Priority Weights**:
   - **Evolution** card: weight `5.0x` (ensures the player gets the Synergy reward early).
   - Upgrade for an **owned** Weapon/Passive: weight `2.2x`.
   - Paired Passive for an owned Weapon at level `>= 3`: weight `2.0x` (labeled `"EVO SYNERGY"` on the HUD).
   - Completely new Weapon/Passive: weight `1.0x`.
3. **Actions in the Popup**:
   - **Reroll** (`2` free per Run, then `30 Gold` each): Draws 3 new cards, preferring to exclude the 3 IDs on display if the eligible set still has `>= 3`.
   - **Banish** (`2` per Run): Switches to a mode where the player picks 1 card to remove permanently from the current Run's draw pool, and that card is replaced immediately.
   - **Fallback when the entire Build is maxed**: Automatically offers 2 unlimited cards, `Gold Pouch (+50 Gold)` and `Emergency Roast (+30% MaxHP Heal)`, so the Popup is never empty.

### 7.3 Gameplay Freeze & Priority Popup Queue (`IUIService.EnqueueAsync`)
To prevent the paused state from being overwritten when several Popups open/close in succession, Demo 2 uses a **`PauseCoordinator`** with a `HashSet<PauseReason>` lock set (`LevelUpPopup`, `BossChestPopup`, `PauseModal`, `RunEnd`): `ITimeService.SetPaused(true)` when `_locks.Count > 0`, and `SetPaused(false)` only when `_locks.Count == 0`.

The system uses the built-in priority queue of `IUIService.EnqueueAsync<TView>(model, priority)` as is:

| Priority | View Class | Pauses gameplay? | Trigger condition |
| :---: | :--- | :---: | :--- |
| **`100`** | `SurvivorUpgradePopupView` | Yes (`PauseReason.LevelUpPopup`) | Every time `Xp >= XpToNext` is reached |
| **`80`** | `BossChestPopupView` | Yes (`PauseReason.BossChestPopup`) | Picking up the chest dropped after defeating a Boss (automatically prioritizes Evolutions) |
| **`50`** | `BossWarningBannerView` | No (or `0.25x` slow-mo for `1.6s`) | Start of Boss Wave 3, 6, 10 |
| **`20`** | `MetaMilestoneToastView` | No | New Kills record / first-time Meta milestone unlock |

```mermaid
sequenceDiagram
    participant Sim as SurvivorSimulationSystem
    participant Time as ITimeService
    participant UI as IUIService (Priority Queue)
    participant Audio as IAudioService

    Note over Sim: In the same tick: the Hero levels up and reaches both Wave 3 (Boss) & the 100 Kills Milestone
    Sim->>UI: EnqueueAsync(MetaMilestoneToastView, priority: 20)
    Sim->>UI: EnqueueAsync(BossWarningBannerView, priority: 50)
    Sim->>UI: EnqueueAsync(SurvivorUpgradePopupView, priority: 100)

    UI->>UI: Sort queue in descending order: [100] -> [50] -> [20]
    UI->>Time: PauseCoordinator.Acquire(LevelUpPopup) -> SetPaused(true)
    Note over Sim,Time: All enemies, projectiles, wave timer, DespawnAfter are FROZEN
    Note over UI,Audio: UI Fade & Audio keep running smoothly via IUnscaledTickable

    UI-->>UI: Player picks 1 of 3 upgrade cards
    UI->>Time: PauseCoordinator.Release(LevelUpPopup) -> SetPaused(false)
    UI->>UI: Automatically shows the next item [50] BossWarningBannerView
    UI->>Audio: PlayMusicAsync("bgm_boss", crossFadeSeconds: 0.8f)
    UI-->>UI: Banner hides after 1.8s -> Automatically shows [20] MetaMilestoneToastView
```

---

## Chapter 8: Multi-Canvas MVP UI & HUD Spec

### 8.1 Multi-Canvas Layering & `ViewClosePolicy`
Uses `UIRootConfig.LandscapeOverlay` (`1920x1080`, `MatchWidthOrHeight = 0.5f`) with independent Canvases per `UILayer`, so changing numbers on the HUD does not trigger a mesh Rebuild of the Popups:

| View Class | `UILayer` | `ViewClosePolicy` | `IsSceneBound` | `IBackHandler` | Role & optimization notes |
| :--- | :---: | :---: | :---: | :---: | :--- |
| `SurvivorLobbyView` | `Screen` | `HideAndCache` | `false` | No | Main screen: Play button, Talents button, Best Kills/Wave records |
| `SurvivorHudView` | `Screen` | **`CanvasToggle`** | `true` | No | Combat HUD open throughout the match; `CanvasToggle` avoids LayoutRebuild spikes |
| `SurvivorUpgradePopupView` | `Popup` | `HideAndCache` | `true` | **Yes** (blocks closing) | 3 upgrade cards + Reroll + Banish; consumes `Back` so no upgrade pick is lost |
| `BossChestPopupView` | `Popup` | `HideAndCache` | `true` | **Yes** | Opens the evolution reward after a Boss |
| `PauseSettingsModalView` | `Popup` | `HideAndCache` | `true` | **Yes** (Resume) | Resume, Volume sliders (`Music`/`Sfx`/`Ui`), DamageText & Shake toggles, Quit |
| `MetaTalentShopView` | `Popup` | `DestroyAndRelease` | `false` | **Yes** (Close) | Shop for the 5 permanent Talent upgrades in the Lobby; releases icon RAM through `Assets` on close |
| `RunSummaryView` | `Popup` | `HideAndCache` | `true` | **Yes** | Victory/Defeat summary, DPS chart of the 4 weapons, Gold earned, Replay/Lobby |
| `BossWarningBannerView` | `Toast` | `HideAndCache` | `true` | No | Flashing red warning banner `"WARNING: BOSS APPROACHING"` |
| `MetaMilestoneToastView` | `Toast` | `HideAndCache` | `false` | No | Achievement notification sliding in at the top right |

### 8.2 MVP + Reactive Binding Standard
- **Dumb View (`UIViewBase`)**: Only holds references to `TMP_Text`, `Image`, `Slider`, `Button`, exposes `RenderHp(int hp, int maxHp)` and `RenderXp(int xp, int next, int lv)`, and raises plain C# `event Action` when buttons are pressed. **Contains no computation logic and never calls `ServiceContainer`**.
- **Pure C# Presenter (`UIPresenterBase<TView, TModel>`)**: Receives services through its constructor when registered with `ui.RegisterPresenterFactory<TView>(...)`. All `ReactiveValue<T>.Subscribe(...)` and `IEventBus.Subscribe<T>(...)` registrations go into `Subscriptions` (`SubscriptionBag`), and card icon sprites are loaded through `Assets.LoadAsync<Sprite>(key, ViewToken)` — 100% released automatically when the View closes.

### 8.3 HUD Layout (`SurvivorHudView`)
1. **Top Edge**: A full-width **XP Progress Bar** (Cyan with a golden glow when almost full), with an `LV. XX` badge on the left.
2. **Top Center**: A large `MM:SS` survival timer + the `WAVE X / 10` subtitle.
3. **Top Right**: The **Kills** counter (skull icon), **Gold** (gold coin), and the **Pause (`||`)** button.
4. **Top-Below Timer (Dynamic)**: A dark red **Boss HP Bar** with the Boss name, sliding down on `BossSpawnedEvent` and hiding on `BossDefeatedEvent`.
5. **Bottom Left**: Two compact icon rows showing the `4 Weapon Slots` (top) and `4 Passive Slots` (bottom) with 5 level stars; the frame turns bright gold once a weapon has Evolved.

### 8.4 Floating Damage Numbers (Zero-GC Pooled)
- Rendered on a separate Canvas (`UILayer.Background` or `WorldSpaceOverlay` with `GraphicRaycaster` disabled to bring the raycast cost to `0`).
- Managed by `IPrefabPoolService` with `maxSize = 80`, `PoolLimitMode.RecycleOldest`, group `"BattleVFX"`.
- **No string allocation (0 B GC)**:
  - Pre-caches a `string[1000]` array for integers `0..999` at initialization; numbers `>= 1000` use `TMP_Text.SetText("{0:1}K", value * 0.001f)` (TextMeshPro's zero-alloc API).
- **Clear color coding**:
  - Normal damage: White (`#FFFFFF`, scale `0.9x`).
  - Critical hit (Crit): Orange-yellow (`#FFCC00`, scale `1.35x`, pop-in bounce).
  - Burning (Burn DoT): Deep orange (`#FF7043`, scale `0.75x`).
  - Damage taken by the Hero: Red (`#FF3B30`, scale `1.2x`).
  - Healing (Medkit/Upgrade): Green (`#4CD964`, prefix `+`).

---

## Chapter 9: Anti-Spam Audio & Pooled VFX Pipeline

### 9.1 Procedural WAV SFX Fallback & `AudioLibrarySO`
So that Demo 2 runs immediately without external audio files yet is ready to be replaced with real clips from Addressables, `AudioLibrarySO` supports both `DirectClip` (procedural waveforms generated with `AudioClip.Create` at boot using Sine/Square/Noise envelopes) and `AssetKey` through `IAssetProvider`, while routing to the correct `AudioMixerGroup` through `AudioLibrarySO.ChannelMixers` (`Music`, `Sfx`, `Ui`).

### 9.2 Smooth Music Transitions (BGM Cross-fade)
- **Lobby**: `_audio.PlayMusicAsync("bgm_lobby", crossFadeSeconds: 0.6f, volume: 0.65f, ct)`
- **Wave 1–3**: `_audio.PlayMusicAsync("bgm_arena_main", crossFadeSeconds: 0.8f, volume: 0.70f, ct)`
- **Boss Wave 3/6/10**: On `BossSpawnedEvent`, calls `_audio.PlayMusicAsync("bgm_boss", crossFadeSeconds: 0.8f, volume: 0.80f, ct)`. When the Boss is defeated (`BossDefeatedEvent`), cross-fades back to `"bgm_arena_intense"` (`crossFadeSeconds: 1.0f`).
- All music and SFX automatically pause/resume when the app goes to the background, thanks to the built-in `AppBootstrapper.OnPauseChanged` integration in `AudioService`.

### 9.3 Anti-Spam Audio Policy (`CooldownSeconds` + `MaxPolyphony`)
When the player triggers a **Screen-Clear Bomb** or **Inferno Nova** that kills **30–60 enemies in the same frame**, playing 60 `AudioSource` at once would cause clipping and an FPS drop. `IAudioService` enforces hard limits with `CooldownSeconds` and `MaxPolyphony` per clip:

| Clip Key | `AudioChannel` | `CooldownSeconds` | `MaxPolyphony` | `PitchVariance` | `DefaultVolume` | Technical notes |
| :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| `sfx_kunai_throw` | `Sfx` | `0.06` | `4` | `0.10` | `0.28` | Prevents distortion when Evo Spirit Shuriken fires `9 shots/s` |
| `sfx_enemy_hit` | `Sfx` | `0.04` | `4` | `0.12` | `0.22` | Only plays for prioritized hits; no more than 4 voices |
| `sfx_enemy_death` | `Sfx` | `0.05` | `4` | `0.16` | `0.30` | 30 enemies dying in 1 frame → at most 1–2 thick pops |
| `sfx_lightning` | `Sfx` | `0.12` | `3` | `0.08` | `0.42` | Crisp high-frequency sound, limited to 3 overlapping voices |
| `sfx_fireball_boom` | `Sfx` | `0.10` | `3` | `0.09` | `0.48` | Deep explosion bass, avoids resonance above 0 dBFS |
| `sfx_xp_pickup` | `Sfx` | `0.035` | `5` | `0.0` (Rising!) | `0.25` | Pitch rises with the consecutive pickup combo (`1.0 → 1.45`) during a Magnet sweep |
| `sfx_bomb_blast` | `Sfx` | `0.40` | `1` | `0.0` | `0.75` | Exclusive, 1 voice |
| `sfx_boss_siren` | `Ui` | `1.00` | `1` | `0.0` | `0.65` | Plays alongside `BossWarningBannerView` |
| `sfx_levelup` | `Ui` | `0.15` | `2` | `0.0` | `0.60` | Plays even while gameplay is Paused |

### 9.4 Pooled VFX Pipeline & Spread Prewarm
- **Automatic per-Scene cleanup**: Calls `_pool.RegisterSceneBoundGroup("BattleVFX")`, `"BattleEnemies"`, `"BattleProjectiles"`, `"BattlePickups"` when entering a Run — every pool is cleared automatically when `SceneUnloadingEvent` is published.
- **Spread Prewarm without frame hitches**: During the arena loading screen, runs `PrewarmAsync(key, count, group, maxSize, PoolLimitMode.RecycleOldest, itemsPerFrame: 4, ct)` in parallel to avoid frame spikes > 16ms.
- **Hit Flash without Material instances**: Every `SurvivorEnemyVisual` uses 1 shared `MaterialPropertyBlock` to change `_FlashAmount` (`1.0 → 0.0` over `0.09s`), preserving 100% of SRP Batcher / GPU Instancing.

| VFX Key | `maxSize` | `PoolLimitMode` | `DespawnAfter` (s) | Visual description |
| :--- | :---: | :---: | :---: | :--- |
| `vfx_hit_spark` | 50 | `RecycleOldest` | 0.22 | Small spark at the hit point |
| `vfx_enemy_death` | 45 | `RecycleOldest` | 0.35 | Ring of exploding particles in the enemy archetype's color |
| `vfx_lightning_arc` | 24 | `RecycleOldest` | 0.18 | 6-segment jagged `LineRenderer` from the sky down & linking the Chain |
| `vfx_fireball_ring` | 18 | `RecycleOldest` | 0.45 | Fire ring expanding to exactly `BlastRadius` + Burn Decal area |
| `vfx_boss_slam` | 4 | `RecycleOldest` | 0.65 | Ground-cracking shockwave with a `5.5m` radius |
| `vfx_levelup_pillar` | 2 | `RecycleOldest` | 0.80 | Gold-green light pillar bursting around the Hero |

---

## Chapter 10: Meta-Progression Persistence & Save Migration

### 10.1 `SurvivorMetaSaveData` Schema (`IVersionedData`)
All of the player's long-term progress is stored in 1 plain `[Serializable]` POCO implementing `IVersionedData`, completely separate from MasterData:

```csharp
[Serializable]
public sealed class SurvivorMetaSaveData : IVersionedData
{
    public int SchemaVersion { get; set; } = 2;

    // Achievements & Resources
    public int TotalGold;
    public int BestKills;
    public float BestSurvivalSeconds;
    public int HighestWave = 1;
    public int TotalRunsPlayed;
    public int TotalVictories;

    // 5 Permanent Talent Upgrades (Level 0..10)
    public int AtkTalentLevel;     // +5% Base ATK / lv
    public int HpTalentLevel;      // +12 MaxHP / lv
    public int SpeedTalentLevel;   // +3% MoveSpeed / lv
    public int MagnetTalentLevel;  // +10% Magnet Radius / lv
    public int GreedTalentLevel;   // +8% Gold Gain / lv

    // IDs of Milestones whose rewards have been claimed
    public List<string> ClaimedMilestoneIds = new();
}
```

### 10.2 Balance Table for the 5 Permanent Talent Upgrades
Upgrade cost formula from level $k$ to $k+1$ ($k \in [0, 9]$):
$$\text{Cost}(k) = \left\lfloor \text{BaseCost} \times 1.45^{k} \right\rfloor$$

| Talent | Base Cost | Cost Lv.1 → Lv.10 | Effect per level | Maximum total (Lv.10) |
| :--- | :---: | :---: | :---: | :---: |
| **ATK (`AtkTalentLevel`)** | 100 G | 100 → 2,835 G | `+5%` Damage for all weapons | `+50%` ATK |
| **HP (`HpTalentLevel`)** | 80 G | 80 → 2,268 G | `+12` Starting max HP | `+120` MaxHP (220 HP) |
| **Speed (`SpeedTalentLevel`)** | 100 G | 100 → 2,835 G | `+3%` Movement speed | `+30%` MoveSpeed |
| **Magnet (`MagnetTalentLevel`)** | 70 G | 70 → 1,984 G | `+10%` XP/Gold attraction radius | `+100%` Magnet (`5.6m`) |
| **Greed (`GreedTalentLevel`)** | 120 G | 120 → 3,402 G | `+8%` Gold from Coins & Bosses | `+80%` Gold Gain |

### 10.3 Security, Backup & Self-Recovery Pipeline (`.tmp` → `.bak` → `.corrupt`)
- **Meta save options**: `StorageOptions.Secure(subFolder: "Survivor_Meta", compress: true)` sets up all 3 axes:
  1. **Serializer**: `NewtonsoftJsonSerializer` (`StorageFormat.Json`).
  2. **Pipeline**: `GZipCompressor` (reduces size by ~65%) → `AesEncryptor` (AES-256, prevents manual JSON editing).
  3. **Backend**: `LocalFileBackend` (`StorageLocation.PersistentData`, automatically routed to `PlayerPrefs`/IndexedDB on WebGL) with `KeepBackup = true`:
     - Writes the temporary file `survivor_meta.sav.tmp` first → renames the current file to `survivor_meta.sav.bak` → renames `.tmp` to the main file (atomic swap).
     - If an abrupt device shutdown corrupts the main file, the next load automatically keeps the broken file as `.corrupt` for investigation and **restores everything intact from `.bak`**.
- **Settings save options**: Volume, Mute, and the Damage Numbers/Screen Shake toggles are saved lightly through `StorageOptions.Prefs()` for instant reads at boot.

### 10.4 Save Data Upgrade (`ISaveMigrator` v1 → v2)
When upgrading from the original Sample version (`SchemaVersion = 1` with only `BestKills`, `TotalGold`, `HighestWave`) to v2 (with 5 Talents and `BestSurvivalSeconds`), register `SurvivorMetaV1ToV2Migrator` in DI through `container.RegisterCollectionItem<ISaveMigrator>(_ => new SurvivorMetaV1ToV2Migrator())`:

```csharp
public sealed class SurvivorMetaV1ToV2Migrator : ISaveMigrator
{
    public bool CanMigrate(Type dataType, int fromVersion)
        => dataType == typeof(SurvivorMetaSaveData) && fromVersion == 1;

    public object Migrate(Type dataType, object data, int fromVersion)
    {
        var meta = (SurvivorMetaSaveData)data;
        meta.ClaimedMilestoneIds ??= new List<string>();
        meta.BestSurvivalSeconds = Mathf.Max(meta.BestSurvivalSeconds, (meta.HighestWave - 1) * 60f);
        meta.TotalGold += 150; // Thank-you gift for existing players to unlock the Talent system
        meta.SchemaVersion = 2;
        return meta;
    }
}
```

### 10.5 Deferred Write Strategy with `IAutoSaveService`
- **Never** call `_storage.SaveAsync` every time 1 Gold is picked up during a match.
- During gameplay: whenever Gold is received or a Kills/Wave record is broken, call `_autoSave.MarkDirty("survivor_meta", () => _state.MetaSave, _metaOpts, debounceSeconds: 2.0f)`. `AutoSaveService` (running on `IUnscaledTickable`) batches all changes within 2 seconds into a single disk write.
- **Immediate Flush**:
  - When a Run ends (`RunSummary`) or a Talent is bought in the Shop: call `await _autoSave.FlushAllAsync(ct)`.
  - When the app is hidden (`OnApplicationPause(true)`) or quits (`OnApplicationQuit`): `AutoSaveService` automatically calls `FlushAllImmediate()` synchronously so not a single Gold is lost.

---

## Chapter 11: Edge-Case & Performance Engineering Matrix

### 11.1 Matrix of 22 Critical Edge Cases & Handling

| # | Edge case | What breaks if unhandled | Deterministic solution & `GameCoreFramework` API |
| :---: | :--- | :--- | :--- |
| **01** | **Picking up 1 Giant Boss Gem (+150 XP) grants 3 levels at once** | Only 1 Level-Up Popup opens, swallowing 2 card picks | Use a `while (Xp.Value >= XpToNext.Value)` loop that subtracts XP, increments `Level`, and calls `EnqueueAsync<SurvivorUpgradePopupView>(priority: 100)` exactly `N` times |
| **02** | **The Hero dies in the very frame an XP pickup levels them up** | The Level-Up Popup still opens over the Game Over screen, allowing a bugged revival | Fixed Tick order: `ResolveEnemyDamage` runs before `ResolvePickups`. If `Hp <= 0`, set `_isDead = true`, skip all pickups & call `CloseAllAsync(UILayer.Popup)` before opening `RunSummaryView` |
| **03** | **Boss Wave triggers in the same frame as a Level-Up** | 2 Popups overlap or the Pause is lost | `IUIService.EnqueueAsync` enforces strict ordering: Level-Up (`100`) opens & pauses first; after a card is chosen and gameplay unpauses, Boss Warning (`50`) appears automatically |
| **04** | **Pressing ESC (Pause) at the exact moment the Level-Up closes** | `SetPaused(false)` overwrites the Modal's Pause state | Use `PauseCoordinator` holding a `HashSet<PauseReason>`; only call `ITimeService.SetPaused(false)` when the lock set is completely empty |
| **05** | **Hitting the 200-enemy cap (`RecycleOldest`) during a Boss fight** | Newly spawned regular enemies cause the Boss to be recycled and vanish! | Separate the `"Bosses"` pool group (`PoolLimitMode.Expand`, max 2) from the `"BattleEnemies"` pool (`maxSize: 200`, `RecycleOldest`). Also prioritize recycling the Swarmers farthest from the Hero |
| **06** | **20 Swarmers touch the Hero in the same frame** | The Hero loses `20 x 8 = 160 HP` and dies instantly within 16ms | Apply a **Damage Invulnerability Window (I-Frames)** of `0.45s` after each contact hit (with a red Hero flash; I-Frames must not cause a Boss Slam to be skipped for more than `0.15s`) |
| **07** | **Picking up a Magnet Orb exactly when a Level-Up triggers** | XP gems keep flying into the player while they are choosing a card | Magnet velocity is integrated with `ITimeService.DeltaTime` (`0` while Paused), so the whole gem stream freezes nicely and resumes as soon as the Popup closes |
| **08** | **A Splitter Slime dies while the enemy count is at the `200/200` cap** | It cannot split, or the 2 new Mini-Slimes die immediately from the same Fireball | Check headroom; if full, despawn the 2 farthest Swarmers. Both Mini-Slimes get `spawnImmunityTimer = 0.20s` to be immune to the AoE that killed the parent Slime |
| **09** | **Spamming Double-Click on 1 upgrade card** | The same 1 upgrade is applied 2 times, or a re-entry error occurs | `IUIService` has an in-flight lock + `SurvivorUpgradePopupPresenter` sets `_committed = true` on the very first click and disables button interaction during fade-out |
| **10** | **All 4 Weapons & 4 Passives have reached Max Level/Evo** | `UpgradeDraftService` returns an empty array and the Popup hangs with no way out | Mandatory fallback: always fill the cards with `Gold Pouch (+50 Gold)` and `Emergency Roast (+30% Heal)`, which have no level limit |
| **11** | **Reroll returns the exact same 3 cards** | Bad experience; the player thinks the Reroll button is broken | Pass an `excludeIds` set containing the 3 IDs just shown to `Draft3Cards(excludeIds)`; only allow repeats if the remaining eligible cards total `< 3` |
| **12** | **More than 180 XP Gems are lying on the arena floor** | `RecycleOldest` deletes old gems and the player unfairly loses XP | When `activeGems > 160`, run `MergeDistantSmallGems()` to merge the 10 farthest `gem_sm` (`dist > 15m`) into 1 `gem_lg` (100% of XP preserved) |
| **13** | **60 enemies die in 1 frame from a Screen-Clear Bomb** | Severe audio distortion and an FPS drop from 60 VFX + 60 Gems spawning at once | Audio `CooldownSeconds=0.05s` + `MaxPolyphony=4`; VFX `maxSize=45` (`RecycleOldest`); the Bomb groups XP into `gem_md`/`gem_lg` instead of 60 `gem_sm` |
| **14** | **The Hero is pressed into the corner `(-58, -58)` when a Boss/Wave spawns** | The Boss spawns outside the map or right on top of the Hero | `SpawnRingSampler` clamps coordinates to `[-56, 56]` and checks `dist >= 14m`; on violation it reflects the spawn angle toward the center `(0, 0)` |
| **15** | **A Sawblade or Kunai passing through deals damage every frame** | 1 sawblade passing through an enemy in `0.2s` deals damage 12 times | Each `ProjectileAgent` / `SawbladeSlot` keeps a small `HitRecord(enemyIndex, generation, nextAllowedTime)` array with `hitCooldown = 0.35s` |
| **16** | **Chain Lightning jumps to an enemy that just died or a slot that was just recycled** | Lightning strikes empty space or the wrong new enemy in another corner of the map | Every entity in the array has a `uint GenerationId` incremented on each spawn; every reference (Chain target, HitRecord) checks `IsAlive && Generation == targetGen` |
| **17** | **Alt-Tab / a `0.8s` lag spike makes `deltaTime` jump** | Projectiles pass through enemies without exploding, Chargers dash out of the map | Clamp the simulation step with `float dt = Mathf.Min(deltaTime, 0.05f)` at the start of `SurvivorSimulationSystem.Tick` |
| **18** | **Calling `int.ToString()` for 80 Floating Damage Texts per second** | Produces 5–10 KB of GC garbage per second, causing GC.Collect hitches | Prebuilt `string[1000]` cache for `0..999` + `TMP_Text.SetText("{0:1}K", ...)` for large numbers (0 B GC) |
| **19** | **Power loss / Crash while the Meta Save file is being written** | The JSON file is truncated and the player loses all Gold & Talents | `LocalFileBackend` writes atomically through a `.tmp` → `.bak` swap; the next load isolates the broken file as `.corrupt` and restores `.bak` |
| **20** | **Reloading the Scene / Restarting the Run while `DespawnAfter` is counting down** | The `Despawn` callback touches a destroyed GameObject, causing a `MissingReferenceException` | Every combat pool registers `RegisterSceneBoundGroup(...)` + `SceneScopeBootstrapper` cleans up all `SubscriptionBag` & `IAssetScope` when `SceneUnloadingEvent` is published |
| **21** | **Pressing Android Back / `ESC` while the Level-Up Popup is open** | The card selection screen closes and the Hero permanently loses the upgrade point | `SurvivorUpgradePopupView` implements `IBackHandler` returning `true` (swallows the Back event), forcing the player to pick a card or deliberately choose the Skip button |
| **22** | **Playing many consecutive Runs bloats UI Texture/Sprite memory** | Addressables Reference Counts leak when `MetaTalentShopView` is opened/closed many times | Every icon in a Presenter is loaded through `UIPresenterBase.Assets` (`IAssetScope`); when the View closes (`DestroyAndRelease`), every `AssetHandle<T>` is released automatically |

### 11.2 Performance Budget (Frame Budget @ 60 FPS — 16.67ms)
| Subsystem | Maximum budget (ms) | Test load (Stress Load) | Core optimization strategy |
| :--- | :---: | :--- | :--- |
| **`SpatialHashGrid2D` Rebuild** | `0.35 ms` | 200 Enemies | Static `int[]` array + `Array.Fill(-1)`, 0 allocation |
| **Horde AI + Separation + Collisions** | `1.40 ms` | 200 Enemies + 150 Projectiles + 220 Pickups | 1 `ITickable` iterating contiguous arrays, limited to `K_max = 10` neighbors |
| **Weapon Controllers & VFX Update** | `0.45 ms` | 4 Evo Weapons active simultaneously | `IPrefabPoolService.Spawn<TComponent>` caches components |
| **UI & Floating Damage Numbers** | `1.10 ms` | 80 Damage Texts + Reactive HUD | Separate Multi-Canvas layers, `CanvasToggle`, 0-GC text |
| **Rendering (URP / SRP Batcher)** | `5.50 ms` | 200 Enemies + Blob Shadows + VFX | `MaterialPropertyBlock` for Hit Flash, 1 Directional Light |
| **Audio & Storage Unscaled Tick** | `0.25 ms` | 16 AudioSources + Debounce Timer | `MaxPolyphony` cap, async file writes off the main thread |
| **Total / Headroom** | **`9.05 ms / 16.67 ms`** | **~110 FPS by design (Safe 60 FPS on mobile)** | **Steady-state Managed GC Alloc: `0 B / frame`** |

---

## Chapter 12: Scene Hierarchy, Prefab Blueprint & Verification Test Plan

### 12.1 Scene Architecture & Hierarchy Blueprint
The project supports both **Production Multi-Scene** mode (`Boot.unity` → `Lobby.unity` → `SurvivorArena.unity` loaded through `ISceneLoader` with an `ActivationGate`) and **Zero-Setup Quick Run** mode (1 empty Scene with `SurvivorDemoBootstrapper` attached).

```text
[Boot.unity — Persistent Root]
└── AppRoot (SurvivorDemoBootstrapper : AppBootstrapper, DontDestroyOnLoad)
    ├── TickRunnerBridge
    ├── UIRoot (Auto-created by UIModuleInstaller)
    │   ├── Canvas_Background (Order 0)   -> FloatingDamageNumberPool
    │   ├── Canvas_Screen     (Order 100) -> SurvivorLobbyView / SurvivorHudView
    │   ├── Canvas_Popup      (Order 200) -> UpgradePopup / BossChest / Pause / TalentShop / Summary
    │   ├── Canvas_Toast      (Order 300) -> BossWarningBanner / MetaMilestoneToast
    │   ├── Canvas_Overlay    (Order 400) -> SceneFadeOverlay
    │   └── Canvas_Blocker    (Order 500) -> TransitionInputBlocker
    ├── AudioRoot (Auto-created by AudioModuleInstaller: 2 BGM + 16 Pooled SFX Sources)
    └── PoolRoot  (Auto-created by PoolingModuleInstaller, grouped by lifecycle)

[SurvivorArena.unity — Per-Run SceneScope]
├── SurvivorSceneScope (SurvivorSceneBootstrapper : SceneScopeBootstrapper)
├── MainCamera (TopDownCamera + AudioListener)
├── DirectionalLight (SunLight — Shadows: Hero & Boss only)
├── ArenaEnvironment
│   ├── ProceduralGroundPlane (120x120m World-Space Grid)
│   ├── BoundaryEnergyWalls (4 soft-glow planes at ±58m)
│   └── MicroPropsRoot (45 non-colliding landmarks)
└── HeroRoot (SurvivorHeroVisual: Mesh + FacingRing + MagnetAura + MiniHpBar)
```

### 12.2 Prefab & ScriptableObject Catalog Blueprint
| Asset / Prefab | Standard location | Main component | Pool / Lifecycle notes |
| :--- | :--- | :--- | :--- |
| `PoolCatalog_Survivor.asset` | `Assets/Game/SurvivorIO/Configs/` | `PoolCatalogSO` | Predeclared prewarm for Enemies, Bullets, Gems, VFX, DamageText |
| `UICatalog_Survivor.asset` | `Assets/Game/SurvivorIO/Configs/` | `UICatalogSO` | Maps 9 `UIViewBase` by `UILayer` & `ViewClosePolicy` |
| `AudioLibrary_Survivor.asset` | `Assets/Game/SurvivorIO/Configs/` | `AudioLibrarySO` | 3 BGM + 9 SFX with `CooldownSeconds`, `MaxPolyphony`, `AudioMixerGroup` |
| `PF_Enemy_*.prefab` (x5) | `Assets/Game/SurvivorIO/Prefabs/Enemies/` | `SurvivorEnemyVisual : IPoolable` | No `Collider`, no `Rigidbody`, has `BlobShadow` & `MaterialPropertyBlock` |
| `PF_Proj_*.prefab` (x4) | `Assets/Game/SurvivorIO/Prefabs/Combat/` | `SurvivorProjectileVisual : IPoolable` | Kunai, Sawblade, Fireball, EnemyAcidOrb |
| `PF_Pickup_*.prefab` (x7) | `Assets/Game/SurvivorIO/Prefabs/Pickups/` | `SurvivorPickupVisual : IPoolable` | 3 XP Gems, Gold, Magnet, Medkit, Bomb |
| `PF_DamageText.prefab` | `Assets/Game/SurvivorIO/Prefabs/UI/` | `FloatingDamageTextItem : IPoolable` | `TMP_Text`, `RaycastTarget = false`, pool `maxSize = 80` |

### 12.3 Automated Verification Test Plan

#### A. EditMode Unit Tests (`Tests/EditMode/SurvivorEditModeTests.cs` — Pure C#, runs in `< 2s`)
| ID | Test Case name | Input conditions | Expected result (Assert) |
| :---: | :--- | :--- | :--- |
| **UT-01** | `XpCurve_MultiLevelUp_EnqueuesExactCount` | Hero at Lv.1 receives `150 XP` at once | Hero reaches Lv.5, leftover `Xp` matches the formula, the `LevelUp` event fires exactly `4` times |
| **UT-02** | `SpatialHashGrid_Separates200StackedEnemies` | Place 200 Enemies at the same position `(0, 0)`, tick 30 steps | Average distance between neighboring pairs `>= 0.75 * (r_i + r_j)`, no `NaN` |
| **UT-03** | `WeaponEvolution_UnlocksOnlyWithPairedPassive` | Kunai Lv.5 with/without `pas_koga_scroll` | Without the Passive → Evo is not drafted; with the Passive at Lv.1 → Evo appears with weight `5.0x` |
| **UT-04** | `UpgradeDraft_RerollBanishAndMaxFallback` | Banish 2 cards, max out all 4 Weapons + 4 Passives | Reroll does not repeat old cards; when everything is maxed it always returns `Gold Pouch` & `Emergency Roast` |
| **UT-05** | `CombatMath_DamageFormula_AndCritBounds` | Meta ATK Lv.10 + Passive ATK Lv.5 + Crit | Matches the rounding formula; minimum damage is always `>= 1` |
| **UT-06** | `PauseCoordinator_NestedLocks_NeverUnpauseEarly` | Acquire `LevelUp` + `PauseModal`, Release `LevelUp` | `ITimeService.IsPaused` stays `true` until `PauseModal` is Released |
| **UT-07** | `SaveMigrator_V1ToV2_PreservesProgressAndAddsBonus` | Load a `SchemaVersion = 1` payload (`TotalGold = 200`, `HighestWave = 4`) | After migration: `SchemaVersion == 2`, `TotalGold == 350`, `BestSurvivalSeconds >= 180f` |
| **UT-08** | `StorageService_EncryptedCorruptFile_RecoversFromBak` | Overwrite the main `.sav` with garbage bytes while a valid `.bak` exists | `LoadAsync` returns the correct `.bak` data and creates a `.corrupt` file |

#### B. PlayMode Integration & Stress Tests (`Tests/PlayMode/SurvivorPlayModeTests.cs`)
| ID | Test Case name | Execution scenario | Pass Criteria |
| :---: | :--- | :--- | :--- |
| **PT-01** | `HordeStress_200Enemies_60Seconds` | Spawn 200 enemies + 4 Evo weapons running automatically for 60 seconds | 0 Exception/NullRef; `ActiveEnemies <= 200`; average `SimulationTick < 2.5ms`; enemies do not collapse into 1 point |
| **PT-02** | `PriorityPopupQueue_OrderAndPauseIsolation` | Enqueue Milestone (`20`), BossWarning (`50`), LevelUp (`100`) at the same time | Display order must be `100 → 50 → 20`; while `100` is open, `GameplayElapsed` increases by `0.000s` while `UnscaledDeltaTime > 0` |
| **PT-03** | `SameFrame_DeathAndLevelUp_PrioritizesGameOver` | Reduce the Hero's HP to `0` and add `100 XP` in the same 1 tick | `RunSummaryView` opens, `SurvivorUpgradePopupView` does NOT open |
| **PT-04** | `ScreenClearBomb_60Kills_CapsAudioAndVfx` | Detonate a Bomb with 60 enemies around the Hero | Simultaneous `AudioSource` playing `sfx_enemy_death` `<= 4`; active VFX `<= 45`; 0 XP lost thanks to Gem Merging |
| **PT-05** | `SceneReload_LeakAudit_ZeroDanglingRefs` | Play a Run for 15 seconds → Restart the Scene 3 times in a row | `BattleEnemies`/`BattleVFX` pools reset to `0` active after `SceneUnloadingEvent`; 0 callbacks from the old `SubscriptionBag` still running |
| **PT-06** | `AutoSave_DebounceAndPauseFlush` | Add Gold 20 times in a row within 0.5s, then simulate `OnApplicationPause(true)` | Exactly `1` disk write, at the moment of Pause; reading back with `IStorageService.LoadAsync` matches the total Gold 100% |
