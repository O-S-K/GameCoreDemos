# GAME DESIGN DOCUMENT & TECHNICAL ARCHITECTURE SPECIFICATION
## DEMO 1: TACTICAL FPS ARENA — *VANGUARD PROTOCOL* (BẮN SÚNG FPS ĐỐI KHÁNG)

[English](01_FPSArena_GDD_TechSpec.md) · **Tiếng Việt**

| Thuộc tính Tài liệu | Chi tiết |
| :--- | :--- |
| **Mã Dự án** | `GC-DEMO-01-FPS` |
| **Nền tảng Framework** | `GameCoreFramework` (Unity 2022.3 LTS+, URP, UniTask, Addressables, Newtonsoft.Json) |
| **Assembly đích** | `GameCore.Demo.FPSArena` (`Assets/Samples/Demo_FPSArena/`) |
| **Scene mục tiêu** | `Assets/Scenes/Demo1_FPSArena.unity` (hỗ trợ Boot độc lập hoặc qua `AppBootstrapper`) |
| **Phiên bản Spec** | `v2.0 — Studio Production Specification` |
| **Đối tượng sử dụng** | Gameplay Programmer, AI Engineer, Technical Artist, UI/UX Engineer, QA Automation |

---

## MỤC LỤC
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

### 1.1. Tầm nhìn Sản phẩm (Product Vision)
**Tactical FPS Arena (*Vanguard Protocol*)** là bản demo chuẩn mực thương mại minh họa cách xây dựng một tựa game bắn súng góc nhìn thứ nhất chiến thuật theo vòng đấu (Round-based Tactical Arena Shooter) hoàn toàn trên nền tảng `GameCoreFramework`. Người chơi (1 Player) phối hợp hoặc đối đầu đơn độc với đội hình AI Bot chiến thuật (1v4 Tactical Squad hoặc 3v3 Mixed Bot Squad) trong đấu trường kín nhịp độ nhanh, đòi hỏi kiểm soát độ giật (recoil control), chọn góc ngắm (angle holding), quản lý kinh tế vũ khí (loadout economy), và định vị âm thanh không gian 3D.

### 1.2. Bốn Trụ cột Thiết kế (Design Pillars)
1. **Crisp Tactical Gunplay (Cảm giác bắn sắc bén)**: Độ trễ đầu vào tối thiểu (Hitscan tức thời kết hợp Pooled Tracer visual), độ giật có quy luật phục hồi đàn hồi, phản hồi đa giác quan (Dynamic Crosshair, Hitmarker, Headshot Ding 2.0x, Muzzle Flash, Camera Kick).
2. **Readable Tactical Space (Không gian chiến thuật rõ ràng)**: Bản đồ 3 làn (3-lane Arena) với độ tương phản silhouette cao giữa nhân vật/AI và môi trường, khoảng cách giao tranh được tính toán cho từng dòng súng (CQB, Mid-range, Long sightline).
3. **Intelligent Pure-C# AI Squad (AI chiến thuật thuần C#)**: Bot không chạy `MonoBehaviour.Update()` rời rạc mà được điều phối tập trung trong `FpsBotBrainSystem : ITickable`, có tầm nhìn raycast, độ trễ phản xạ, biết tìm vật che chắn (TakeCover), né đạn ngang (Strafe), và thay đạn an toàn.
4. **Zero-GC, Leak-Free Production Architecture**: Khai thác toàn diện 8 module của `GameCoreFramework` theo quy tắc dependency nghiêm ngặt, 0 Byte GC allocation trong vòng lặp bắn/AI mỗi frame, và tự động dọn sạch tài nguyên khi chuyển Scene.

### 1.3. Vòng lặp Lối chơi Cốt lõi (Core Gameplay Loop)
- **Micro Loop (2–15 giây)**: Quan sát radar & âm thanh 3D → Giữ góc/Di chuyển chiến thuật → Khai hỏa & kiểm soát Recoil/Spread → Hạ gục (Hitmarker/Killfeed) → Nạp đạn/Đổi vị trí.
- **Meso Loop (60–90 giây/Round)**: `BuyPhase` (mua súng & giáp bằng Credit) → `CombatRound` (tiêu diệt toàn bộ đội AI hoặc hết giờ) → `SlowMoKillcam` (hạ gục quyết định ở `TimeScale = 0.25x`) → `RoundEnd` (cộng thưởng thắng/thua & streak).
- **Macro Loop (5–8 phút/Match)**: Thi đấu Best-of-7 (chạm 4 vòng thắng trước, có Overtime khi 3-3) → `MatchSummary` → Lưu Career Profile (K/D, Headshot %, Win Rate, Rank XP) bằng `IAutoSaveService` mã hóa AES-256 + GZip.

### 1.4. Chỉ tiêu Kỹ thuật & Hiệu năng (Technical KPIs)
| Hạng mục | Mục tiêu Chuẩn (Target) | Ngưỡng Cảnh báo (Fail) |
| :--- | :--- | :--- |
| **Frame Rate (PC Standalone / Editor)** | ≥ 120 FPS (8.33 ms/frame) | < 60 FPS (16.67 ms/frame) |
| **GC Allocation (Combat Hot Path)** | `0 B/frame` khi bắn liên thanh + 6 Bot giao tranh | > 128 B/frame |
| **Cold Boot tới Warmup** | ≤ 1.8 giây (với `ParallelBootStep`) | > 3.5 giây |
| **Scene Unload Memory Leak** | `0` leaked `AssetHandle<T>`, `0` orphan Pool GO | > 0 leaked handles |
| **Audio Voice Polyphony Cap** | Tối đa 16 `AudioSource` hoạt động đồng thời | Voice starvation / clipping |

---

## 2. Core Architecture & Module Mapping

### 2.1. Quy tắc Hướng Phụ thuộc (Dependency Direction Rule)
Tuân thủ tuyệt đối kiến trúc `GameCoreFramework`:
- Assembly `GameCore.Demo.FPSArena.asmdef` **chỉ được phép reference** `GameCore.Kernel`, `GameCore.Abstractions`, `UniTask`, và `Unity.TextMeshPro` cho toàn bộ Domain, Combat, AI, Presenter, View.
- Chỉ duy nhất Composition Root (`FpsArenaAppBootstrapper` / `FpsArenaSceneBootstrapper` và các lớp Installer) được phép reference các concrete module (`GameCore.Assets`, `GameCore.Pooling`, `GameCore.Storage`, `GameCore.Scene`, `GameCore.UI`, `GameCore.Audio`).
- **Cấm tuyệt đối** Static Service Locator (như `GameManager.Instance`), **cấm Coroutine**, **cấm Reflection**, **cấm Odin**. Toàn bộ dịch vụ được inject qua Constructor.

### 2.2. Biểu đồ Phụ thuộc (Dependency DAG)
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

### 2.3. Phân tách Vòng đời: `RootScope` vs `SceneScope`
| Scope | Lớp Khởi tạo | Dịch vụ Đăng ký (Lifetime) | Cơ chế Hủy (Disposal) |
| :--- | :--- | :--- | :--- |
| **RootScope** (`DontDestroyOnLoad`) | `FpsArenaAppBootstrapper : AppBootstrapper` | `ILogService`, `TickRunner`, `ITimeService`, `IEventBus`, `IAssetProvider`, `IPrefabPoolService`, `IStorageService`, `IAutoSaveService`, `ISceneLoader`, `IUIService`, `IAudioService`, `IConfigRepository<string, WeaponConfig>`, `FpsCareerService`, `FpsSettingsService` | Tự động `Dispose()` theo thứ tự LIFO khi `OnDestroy` / thoát app; `IAutoSaveService.FlushAllImmediate()` gắn vào `OnPauseChanged` & `OnQuitting`. |
| **SceneScope** (Per-Match Arena) | `FpsArenaSceneBootstrapper : SceneScopeBootstrapper` | `IAssetScope`, `FpsMatchStateModel`, `FpsEconomyService`, `FpsPlayerControllerService`, `FpsWeaponBallisticsService`, `FpsBotBrainSystem`, `FpsArenaSpatialIndex`, `FpsMatchFlowController` (`AsyncStateMachine`), `FpsVfxDirector`, `FpsAudioDirector` | Khi rời `Demo1_FPSArena.unity`, `SceneCts.Cancel()` hủy mọi `UniTask`, `SceneScope.Dispose()` hủy mọi `SubscriptionBag`, `IAssetScope.ReleaseAll()`, và `SceneUnloadingEvent` tự dọn Pool `SceneBoundGroup` + UI `IsSceneBound`. |

### 2.4. Bảng Ánh xạ 8 Module của `GameCoreFramework`
| Module | Interfaces / Classes sử dụng | Vai trò cụ thể trong Demo 1: Tactical FPS Arena |
| :--- | :--- | :--- |
| **`GameCore.Kernel`** | `ServiceContainer`, `IModuleInstaller`, `ITickable`, `IFixedTickable`, `ILateTickable`, `IUnscaledTickable`, `ITimeService`, `IEventBus`, `SubscriptionBag`, `ReactiveValue<T>`, `ReactiveList<T>`, `AsyncStateMachine`, `AsyncBootPipeline` | Xương sống DI, vòng lặp thuần C# tập trung cho Player/Ballistics/AI, Slow-Mo Killcam bằng `ITimeService`, EventBus struct 0-GC, State Machine vòng đấu, Reactive HUD & Killfeed. |
| **`GameCore.Abstractions`** | `IConfigRecord<string>`, `IConfigRepository<string, WeaponConfig>`, `IVersionedData`, `IPoolable`, `IBackHandler`, `IUIView`, `IUIPresenter` | Toàn bộ hợp đồng giữa Feature và Infrastructure; tách biệt tuyệt đối Weapon MasterData (read-only) với Career SaveData (mutable). |
| **`GameCore.Assets`** | `AssetsModuleInstaller`, `IAssetProvider`, `IAssetScope`, `AssetHandle<T>` | Nạp Addressables / Resources fallback cho Weapon Viewmodel, AudioClip, Prefab VFX; quản lý ref-count và giải phóng tự động qua `IAssetScope` của Scene & Presenter. |
| **`GameCore.Pooling`** | `PoolingModuleInstaller`, `IPrefabPoolService`, `PoolCatalogSO`, `PoolLimitMode.RecycleOldest`, `DespawnAfter`, `RegisterSceneBoundGroup` | Pool không cấp phát cho Bullet Tracers (`FPS_Tracers`), Muzzle Flash (`FPS_Muzzle`), Impact Sparks (`FPS_Impacts`), Blood/Hit Bursts (`FPS_HitFX`), Shell Casings (`FPS_Shells`). |
| **`GameCore.Storage`** | `StorageModuleInstaller`, `IStorageService`, `IAutoSaveService`, `StorageOptions.Secure/Prefs/Custom`, `ISaveMigrator` | Lưu Career Profile mã hóa AES-256 + GZip có backup `.bak`; lưu Audio/Mouse Sensitivity trong `PlayerPrefs`; xuất Match Replay/Telemetry JSON/XML ra `CustomPath`. |
| **`GameCore.Scene`** | `SceneModuleInstaller`, `ISceneLoader`, `SceneLoadRequest`, `SceneUnloadingEvent`, `SceneLoadedEvent` | Tải `Demo1_FPSArena` kèm `WithMinDuration(0.8f)` & `WithActivationGate` fade overlay; phát sự kiện tự động kích hoạt dọn Pool & UI gắn với Scene. |
| **`GameCore.UI`** | `UIModuleInstaller`, `IUIService`, `UICatalogSO`, `UIRootConfig.LandscapeOverlay`, `UIViewBase`, `UIPresenterBase<TView, TModel>`, `ViewClosePolicy`, `GoBackAsync` | Quản lý 6 Canvas layers (HUD, BuyMenu, Tab Scoreboard, Pause/Settings, Round Banner, Match Summary) theo mô hình MVP + Reactive không rò rỉ bộ nhớ. |
| **`GameCore.Audio`** | `AudioModuleInstaller`, `IAudioService`, `AudioLibrarySO`, `AudioChannel`, `AudioPlayOptions`, `PlayAtPositionAsync` | Âm thanh súng 3D theo vị trí nòng/bot, pitch randomization chống lặp đơn điệu, Cooldown & MaxPolyphony chống quá tải khi đấu súng cận chiến, cross-fade BGM. |

### 2.5. Danh mục Struct Events trên `IEventBus` (Zero-Alloc)
Mọi sự kiện đều là `readonly struct : IEvent` nhằm triệt tiêu boxing:
- `WeaponFiredEvent(int shooterId, string weaponId, Vector3 muzzlePos, Vector3 hitPoint, bool isLocalPlayer)`
- `DamageAppliedEvent(int attackerId, int victimId, float damage, HitZone zone, Vector3 hitNormal, Vector3 attackerPos, bool isFatal)`
- `EntityEliminatedEvent(int killerId, int victimId, string weaponId, bool isHeadshot, bool isWallbang, bool isRoundDeciding)`
- `WeaponReloadStateEvent(int entityId, string weaponId, ReloadPhase phase, float duration)`
- `RoundPhaseChangedEvent(int roundNumber, MatchPhase phase, float durationSeconds)` *(sticky: true)*
- `MatchScoreChangedEvent(int playerTeamScore, int aiTeamScore, int currentRound)` *(sticky: true)*
- `CursorLockRequestEvent(bool locked, string reason)` *(sticky: true)*

---

## 3. Arena Level Design, Lighting, Materials & Visual Asset Spec

### 3.1. Bố cục Chiến thuật 3 Làn (Tactical 3-Lane Layout — 44m × 36m)
Đấu trường mang chủ đề **Cơ sở Nghiên cứu Công nghiệp (*Sector-09 Foundry*)** kích thước `44m (trục X) × 36m (trục Z)`, độ cao trần/tường bao `8m`. Thiết kế đối xứng lệch (semi-symmetrical) nhằm tạo sự công bằng cho cả 2 phe mà vẫn đa dạng chiến thuật xoay vòng (rotation).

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

### 3.2. Đặc tả Vùng Che chắn, Tầm nhìn & Khoảng cách Giao tranh
| Khu vực (Zone) | Tọa độ X × Z | Tầm nhìn (Sightline) | Chiều cao Cover | Vai trò Vũ khí Tối ưu |
| :--- | :--- | :--- | :--- | :--- |
| **B-Warehouse (West Lane)** | `[-22..-9] × [-10..+10]` | Ngắn (6m – 14m), nhiều góc vuông 90° | Hộp chứa 1.25m (Crouch cover) & Kệ thép 2.6m | Shotgun (`shotgun_m870`), SMG (`smg_vector9`) |
| **Mid Plaza (Center)** | `[-8..+8] × [-11..+11]` | Trung bình (12m – 24m), trụ trung tâm cản bắn xuyên spawn | Trụ bát giác trung tâm 3.0m + 4 tường thấp 1.15m | Assault Rifle (`rifle_m4x`), SMG |
| **A-Connector (East Lane)** | `[+9..+22] × [-12..+12]` | Dài (22m – 38m), hành lang thẳng có 2 hốc tránh đạn | Tường bê tông 2.4m (không cho phép head-glitch < 0.35m) | Sniper (`sniper_awp7`), Rifle tap-fire |
| **Spawn Zones (N/S)** | `[-18..+18] × [±12..±18]` | Không có sightline trực tiếp từ Spawn này sang Spawn kia | Tường chắn chữ L bảo vệ góc xuất phát | Vùng BuyPhase & Spawn Protection |

**Quy tắc Chống Head-Glitch**: Chiều cao mắt khi đứng là `1.65m`, khi ngồi (Crouch) là `1.05m`. Mọi vật che chắn dạng Low Cover được chuẩn hóa cao `1.10m` (che kín khi ngồi, lộ toàn bộ đầu + vai trên `0.55m` khi đứng ngắm), tránh tình trạng chỉ lộ đỉnh mũ mà vẫn bắn qua vật cản.

### 3.3. Thuật toán Spawn Protection & Chọn Điểm Hồi sinh (Warmup / Respawn)
- Mỗi điểm spawn $S_i$ được chấm điểm an toàn theo công thức:
  $$\text{Score}(S_i) = \min_{e \in \text{Enemies}} \text{dist}(S_i, e) - 18.0 \cdot \mathbb{I}[\text{HasLOS}(S_i, e)] - 8.0 \cdot \text{RecentUsePenalty}(S_i)$$
- **Spawn Protection**: Trong `2.0 giây` đầu sau khi hồi sinh (chế độ Warmup) hoặc cho tới khi nhân vật khai hỏa phát đầu tiên, thực thể nhận trạng thái `IsInvulnerable = true` (vòng sáng rim xanh nhạt trên giáp và biểu tượng khiên trên HUD).

### 3.4. Ánh sáng, Vật liệu PBR & Tài nguyên Hình ảnh
- **Hệ thống Ánh sáng (URP)**:
  - `Directional Light` (Key Sun): Góc nghiêng `(42°, -35°, 0°)`, màu ấm `#FFF2DC`, Intensity `1.35`, Soft Shadows (Cascade 2, Distance `55m`).
  - `Ambient / Skybox`: Gradient Tri-light (Sky `#6E8CA8`, Equator `#485461`, Ground `#262A30`) đảm bảo vùng tối không bị đen bệt, giữ độ đọc silhouette bot ở khoảng cách 35m.
  - `Post-Processing Volume` (nhẹ, tối ưu FPS): ACES Tonemapping, subtle Bloom (Threshold `1.15`, Intensity `0.25` cho Muzzle Flash & Tracer), Vignette động cho Damage Feedback (tắt Motion Blur & Depth of Field để giữ độ sắc nét thi đấu).
- **Bảng Vật liệu PBR (Metallic/Smoothness Standard URP Lit)**:
  | Vật liệu | Albedo Hex | Metallic | Smoothness | Mục đích & Nhận diện Chiến thuật |
  | :--- | :--- | :--- | :--- | :--- |
  | `Mat_ArenaFloor_Concrete` | `#4E535A` | `0.00` | `0.28` | Sàn bê tông nhám độ tương phản trung bình, dễ thấy bóng đổ và vết đạn. |
  | `Mat_ArenaWall_Panel` | `#7A828C` | `0.10` | `0.35` | Tường sáng trung tính giúp silhouette Bot nổi bật tức thì. |
  | `Mat_Cover_HazardCrate` | `#C88A2E` | `0.15` | `0.42` | Thùng che chắn màu hổ phách đánh dấu rõ vùng cover cao 1.1m. |
  | `Mat_Bot_Armor_Crimson` | `#C93838` | `0.35` | `0.55` | Giáp thân AI địch đỏ thẫm độ tương phản cao. |
  | `Mat_Bot_Head_Visor` | `#FFCC33` | `0.60` | `0.80` | Mũ/kính chắn AI phát sáng nhẹ (Emissive `0.6`) giúp người chơi nhận diện điểm Headshot 2.0x. |
  | `Mat_Weapon_Gunmetal` | `#24282E` | `0.78` | `0.62` | Thân súng Viewmodel phản xạ ánh sáng góc nhìn thứ nhất. |
- **Weapon Viewmodel & Procedural Animation**:
  - Đặt trên `ViewmodelCamera` (Overlay Camera hoặc Depth Clear FOV `60°`) để súng **không bao giờ xuyên tường (clipping)** khi áp sát cover.
  - Chuyển động hoàn toàn bằng toán học thuần C# (`FpsWeaponViewmodelRig` nhận tham số từ `ILateTickable`):
    - **Walk Bob**: Lắc hình số 8 theo pha bước chân (`sin(t)` ngang, `abs(cos(t))` dọc), giảm 75% khi ADS.
    - **Mouse Sway**: Độ trễ quán tính ngược chiều `MouseDelta` (clamp ±4°).
    - **Recoil Kickback**: Giật lùi trục Z (`-0.06m`) + hất nòng Pitch (`+3.5°`) và phục hồi theo hàm lò xo giảm chấn.
    - **Reload Dip**: Nghiêng súng 35° xuống dưới theo tiến độ nạp đạn `[0..1]`.
- **VFX Particles (Zero-Alloc Pooled)**:
  - `VFX_MuzzleFlash`: 2 quad giao nhau + 1 `PointLight` tồn tại `0.045s` (bật/tắt cường độ thay vì tạo mới).
  - `VFX_BulletTracer`: `LineRenderer` 2 điểm di chuyển đầu-đuôi với tốc độ `220 m/s`, thời gian sống `0.08s`, fade alpha qua `MaterialPropertyBlock`.
  - `VFX_ImpactSpark` / `VFX_HitBurst`: ParticleSystem `PlayOnAwake = false`, tắt Collision/SubEmitters nặng, `DespawnAfter(0.45f)`.

---

## 4. Player Controller, Camera, Recoil & Ballistics Spec

### 4.1. Di chuyển & Vật lý `CharacterController`
`FpsPlayerControllerService` là lớp thuần C# (`ITickable`, `IFixedTickable`, `ILateTickable`) điều khiển `FpsPlayerRig` (chứa Unity `CharacterController` chỉ đóng vai trò actuator vật lý).
- **Thông số Chuyển động**:
  | Trạng thái | Tốc độ gốc ($v_{\text{base}}$) | Gia tốc Mặt đất | Ma sát Dừng | Chiều cao Capsule | Chiều cao Camera ($y_{\text{eye}}$) |
  | :--- | :--- | :--- | :--- | :--- | :--- |
  | **Walk (WASD)** | `5.8 m/s` | `42 m/s²` | `38 m/s²` | `1.80 m` | `1.65 m` |
  | **Sprint (Left Shift)** | `8.2 m/s` (chỉ khi đi tiến, không ADS/Reload) | `36 m/s²` | `32 m/s²` | `1.80 m` | `1.65 m` |
  | **Crouch (Left Ctrl / C)** | `3.1 m/s` | `35 m/s²` | `40 m/s²` | `1.15 m` | `1.05 m` |
  | **ADS Walk (RMB)** | `3.4 m/s` | `32 m/s²` | `40 m/s²` | `1.80 m` | `1.65 m` |
  | **Jump & Gravity** | Vận tốc bật $v_y = \sqrt{2 g h} = 6.26\text{ m/s}$ ($h = 1.05\text{ m}$, $g = 18.6\text{ m/s}^2$) | Air Control `25%` | Coyote Time `0.09s` | Jump Buffer `0.10s` | Không Bunny-hop vô hạn (tốc độ tối đa clamp $1.05 \times v_{\text{sprint}}$) |
- **Tốc độ thực tế theo Vũ khí**:
  $$v_{\text{effective}} = v_{\text{stance}} \times \text{WeaponConfig.MoveSpeedMultiplier}$$
- **Crouch Ceiling Check**: Trước khi đứng dậy từ tư thế ngồi (`1.15m → 1.80m`), gọi `Physics.SphereCastNonAlloc` hướng lên trên đầu khoảng `0.70m` với bán kính `controller.radius - 0.03f`. Nếu có trần thấp, giữ nguyên tư thế ngồi và tiếp tục kiểm tra ở frame kế tiếp.

### 4.2. Camera, Mouse Look & ADS Zoom
- **Mouse Look**: Đọc raw delta, nhân `Settings.MouseSensitivity` (mặc định `1.0`, dải `0.2–4.0`) và `AdsSensitivityScale` (`0.65` khi ADS, `0.40` khi Sniper Scope).
  - Yaw tích lũy không giới hạn (normalize `[0, 360)`), Pitch clamp cứng `[-85°, +85°]`.
  - Khi `ITimeService.IsPaused == true` hoặc có UI modal mở (`BuyMenu`, `PauseMenu`), khóa nhận input xoay camera và mở khóa `CursorLockMode.None`.
- **ADS FOV Interpolation**:
  $$\text{FOV}(t) = \text{Lerp}\left(\text{FOV}_{\text{current}},\; \text{FOV}_{\text{target}},\; 1 - e^{-16 \cdot \Delta t}\right)$$
  Với Hip-fire $\text{FOV} = 75°$, Rifle/SMG ADS $= 58°$, Sniper Scope $= 24°$ (kèm overlay kính ngắm 2D).

### 4.3. Mô hình Độ giật (Recoil Kick & Recovery) và Độ tản đạn (Spread Bloom)
1. **Recoil Kick (Giật camera mỗi phát bắn)**:
   Mỗi vũ khí sở hữu bảng mẫu giật bán ngẫu nhiên (semi-deterministic recoil pattern) gồm trục dọc `VerticalKick` và trục ngang `HorizontalKick` (có hạt giống nhẹ `±15%`):
   $$\Delta\theta_{\text{pitch}} = \text{Weapon.RecoilPitch} \times m_{\text{stance}}, \qquad \Delta\theta_{\text{yaw}} = \text{Pattern}[n_{\text{shot}}] \times \text{Weapon.RecoilYaw} \times m_{\text{stance}}$$
   Trong đó hệ số tư thế $m_{\text{stance}} = 1.0$ (đứng), $0.75$ (ngồi), $0.80$ (ADS), $0.62$ (ngồi + ADS).
   - **Recoil Spring Smoothing**: Góc giật thực tế $\mathbf{r}_{\text{cur}}$ đuổi theo góc giật mục tiêu $\mathbf{r}_{\text{target}}$ với độ cứng `Snappiness = 18.0`:
     $$\mathbf{r}_{\text{cur}} \leftarrow \text{Lerp}(\mathbf{r}_{\text{cur}}, \mathbf{r}_{\text{target}}, 1 - e^{-\text{Snappiness} \cdot \Delta t})$$
   - **Recoil Recovery**: Sau khi ngừng bắn `0.06s`, $\mathbf{r}_{\text{target}}$ suy giảm hàm mũ về `(0, 0)` theo `ReturnSpeed = Weapon.RecoilRecoveryRate`:
     $$\mathbf{r}_{\text{target}} \leftarrow \mathbf{r}_{\text{target}} \cdot e^{-\text{ReturnSpeed} \cdot \Delta t}$$
   - **Pull-Down Compensation**: Nếu người chơi chủ động kéo chuột xuống trong lúc bắn, phần bù kéo chuột sẽ trừ trực tiếp vào $\mathbf{r}_{\text{target}}$ để ngăn camera bị tụt ngược xuống sàn khi thả cò (chuẩn Counter-Strike/Valorant).
2. **Dynamic Spread Bloom (Góc nón tản đạn, đơn vị độ)**:
   $$\alpha_{\text{total}} = \text{Clamp}\Big(\alpha_{\text{base}} + \alpha_{\text{move}} \cdot \frac{\|\mathbf{v}_{xz}\|}{v_{\text{walk}}} + \alpha_{\text{air}} \cdot \mathbb{I}[\neg\text{Grounded}] + \alpha_{\text{bloom}},\; \alpha_{\min},\; \alpha_{\max}\Big)$$
   - Mỗi phát bắn cộng dồn: $\alpha_{\text{bloom}} \leftarrow \min(\alpha_{\text{bloom}} + \text{Weapon.SpreadPerShot},\; \alpha_{\text{bloomMax}})$.
   - Phục hồi liên tục theo thời gian: $\alpha_{\text{bloom}} \leftarrow \max(0,\; \alpha_{\text{bloom}} - \text{Weapon.SpreadRecoveryPerSec} \cdot \Delta t)$.
   - Khi bắn, hướng tia đạn được lấy mẫu đều trong hình đĩa góc $\alpha_{\text{total}}$ (dùng phân phối căn bậc hai $r = \tan(\alpha_{\text{total}}) \sqrt{u_1}$ để tránh tụ tập dày đặc ở tâm).

### 4.4. Đường đạn Hitscan, Pooled Tracer & Hệ thống Hitbox
- **Hitscan Pipeline (0 Allocation)**:
  Sử dụng buffer tĩnh `private readonly RaycastHit[] _hitBuffer = new RaycastHit[16];` và gọi `Physics.RaycastNonAlloc(ray, _hitBuffer, weapon.MaxRange, combatLayerMask, QueryTriggerInteraction.Ignore)`. Sắp xếp cục bộ theo khoảng cách `distance` (insertion sort tại chỗ cho $N \le 16$, 0 GC).
- **Hitbox Multiplier & Armor Mitigation**:
  Mỗi nhân vật (Player & Bot) có các collider con gắn component nhẹ `FpsHitboxMarker` (không có `Update()`), khai báo `EntityId` và `HitZone`:
  | Vùng Trúng đạn (`HitZone`) | Hệ số Sát thương ($M_{\text{zone}}$) | Hiệu ứng Phản hồi |
  | :--- | :--- | :--- |
  | `Head` | **`2.0x`** | Hitmarker đỏ đậm + âm thanh `sfx_headshot_ding` + icon Headshot trên Killfeed |
  | `UpperTorso` | **`1.0x`** | Hitmarker trắng + âm thanh `sfx_hitmarker` |
  | `Limbs` (Tay/Chân) | **`0.75x`** | Hitmarker trắng nhỏ + âm thanh `sfx_hitmarker` |
- **Công thức Sát thương Cuối cùng & Giảm trừ Giáp (Armor)**:
  $$D_{\text{raw}} = \text{DamageAtDistance}(d) \times M_{\text{zone}}$$
  Nếu mục tiêu còn Giáp ($A > 0$) và trúng `Head` hoặc `UpperTorso`:
  $$D_{\text{hp}} = D_{\text{raw}} \times \big(1 - 0.35 \cdot (1 - \text{Weapon.ArmorPenetration})\big), \qquad \Delta A = D_{\text{raw}} \times 0.45$$
  Giáp thực tế giảm $\min(A, \Delta A)$; sát thương dư nếu giáp vỡ không bị mất.

---

## 5. Weapon MasterData & Loadout Economy

### 5.1. Kiến trúc MasterData (`IConfigRepository<string, WeaponConfig>`)
Tuân thủ quy tắc MasterData vs SaveData của `GameCore.Abstractions`:
- `WeaponConfig : IConfigRecord<string>` là dữ liệu tĩnh bất biến (read-only), khởi tạo từ JSON/ScriptableObject vào `WeaponConfigRepository : IConfigRepository<string, WeaponConfig>`.
- Trạng thái thay đổi của khẩu súng trong trận đấu (số đạn trong băng, đạn dự trữ, thời gian nạp còn lại) lưu ở struct/class runtime `WeaponRuntimeState` thuộc `FpsWeaponBallisticsService` — **không bao giờ ghi đè `WeaponConfig`**.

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
    public int PelletsPerShot { get; init; }       // 1 cho Rifle/SMG/Sniper, 8 cho Shotgun
    public float FalloffStartMeters { get; init; }
    public float FalloffEndMeters { get; init; }
    public float MinDamageRatio { get; init; }     // Tỉ lệ sát thương tối thiểu ở FalloffEnd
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

### 5.2. Bảng Thông số Cân bằng 4 Vũ khí Chính (MasterData Matrix)
| Tham số | `rifle_m4x` (Vanguard M4X) | `smg_vector9` (Vector-9 PDW) | `sniper_awp7` (AWP-7 Marksman) | `shotgun_m870` (M870 Breacher) |
| :--- | :--- | :--- | :--- | :--- |
| **Phân loại & Chế độ bắn** | Rifle / `Auto` | SMG / `Auto` | Sniper / `SemiAuto` | Shotgun / `Pump` |
| **Giá mua / Thưởng hạ gục** | `2,700 Cr` / `+300 Cr` | `1,500 Cr` / `+600 Cr` | `4,200 Cr` / `+200 Cr` | `1,800 Cr` / `+700 Cr` |
| **Base Damage × Pellets** | `32 × 1` | `22 × 1` | `95 × 1` | `18 × 8` (Max `144`) |
| **Headshot (2.0x) / Armor Pen** | `64` / `0.78` | `44` / `0.55` | `190` / `0.95` | `36/pellet` / `0.50` |
| **Tốc độ bắn (RPM / Cooldown)** | `650 RPM` (`0.092s`) | `920 RPM` (`0.065s`) | `46 RPM` (`1.30s`) | `75 RPM` (`0.80s`) |
| **Falloff Start → End (Min %)** | `18m → 45m` (`72%`) | `10m → 30m` (`50%`) | `40m → 80m` (`90%`) | `6m → 18m` (`30%`) |
| **Băng đạn / Dự trữ** | `30 / 90` | `32 / 128` | `5 / 20` | `6 / 24` (Shell-by-shell) |
| **Reload (Tactical / Empty)** | `1.85s / 2.25s` | `1.45s / 1.75s` | `2.60s / 3.00s` | `0.48s/viên` + `0.35s` pump |
| **Equip Time / Move Mult** | `0.55s` / `0.94` | `0.35s` / `1.00` | `0.85s` / `0.82` | `0.50s` / `0.92` |
| **Spread (Hip / ADS / +Shot)** | `1.4° / 0.25° / 0.38°` | `1.8° / 0.55° / 0.28°` | `6.5° / 0.04° / 1.5°` | `4.8° / 3.6° / 0.9°` |
| **Recoil (Pitch / Yaw / Recov)** | `1.55° / 0.65° / 10.5` | `0.95° / 0.85° / 13.0` | `4.80° / 0.90° / 6.5` | `3.60° / 1.20° / 8.0` |

*(Ghi chú: Người chơi luôn mang sẵn khẩu súng lục dự phòng miễn phí `pistol_p9` — SemiAuto `380 RPM`, `28 dmg`, `12/48`, `0 Cr` — ở phím `4` để tránh trạng thái hết đạn hoàn toàn).*

### 5.3. Công thức Giảm Sát thương theo Khoảng cách (Piecewise Linear Falloff)
$$\text{DamageAtDistance}(d) = \begin{cases} D_{\text{base}}, & d \le D_{\text{start}} \\ D_{\text{base}} \cdot \text{Lerp}\left(1.0,\; R_{\min},\; \dfrac{d - D_{\text{start}}}{D_{\text{end}} - D_{\text{start}}}\right), & D_{\text{start}} < d < D_{\text{end}} \\ D_{\text{base}} \cdot R_{\min}, & d \ge D_{\text{end}} \end{cases}$$

### 5.4. Máy Trạng thái Nạp đạn & Ngoại lệ Hủy Nạp đạn (Reload Cancel)
- **Tactical vs Empty Reload**: Nếu `AmmoInMag > 0`, thời gian nạp dùng `TacticalReloadSeconds`; nếu `AmmoInMag == 0`, dùng `EmptyReloadSeconds` (cộng thêm thao tác lên đạn).
- **Shell-by-Shell Reload (`shotgun_m870`)**: Nạp từng viên sau mỗi `0.48s`. Nếu người chơi bấm **LMB (Bắn)** khi đã có ít nhất `1` viên trong ống, hệ thống hủy nạp đạn tức thì, chờ `0.15s` khép nòng và bắn ngay.
- **Weapon Switch Cancel**: Đổi súng bằng phím `1/2/3/4` hoặc cuộn chuột trong khi đang nạp sẽ **hủy ngay `ReloadTimer`** mà **không cộng đạn** (trừ khi đã vượt qua ngưỡng commit `85%` đối với Tactical Reload).
- **Sprint-to-Reload Rule**: Bấm Sprint trong lúc đang nạp đạn **hủy Sprint** (ưu tiên hoàn thành nạp đạn), trừ khi người chơi đổi súng; bắn khi băng đạn còn 0 sẽ tự kích hoạt Auto-Reload sau `0.15s`.

### 5.5. Hệ thống Kinh tế & Buy/Loadout Menu
- **Nguồn thu Credit (`FpsEconomyService`)**:
  - Khởi đầu trận (Round 1): `1,600 Cr` (đủ mua SMG hoặc Shotgun + Light Armor, buộc phải lựa chọn chiến thuật).
  - Thưởng thắng vòng: `+2,800 Cr`.
  - Thưởng thua vòng (Loss Streak Anti-Snowball): `1,800 + 400 × min(lossStreak - 1, 3)` (tối đa `3,000 Cr`).
  - Thưởng hạ gục: theo `WeaponConfig.KillReward` (cộng thêm `+100 Cr` nếu Headshot).
  - Giáp chiến thuật (`Armor_Full` = `100 AP`): Giá `800 Cr` (mua bổ sung khi giáp hỏng giá `450 Cr`).
- **Quy tắc Mua sắm**: Chỉ mở `FpsBuyMenuView` (phím `B`) trong `FpsBuyPhaseState` (`10 giây` đầu vòng) hoặc `FpsWarmupState`. Khi đồng hồ BuyPhase chạm `0`, menu tự đóng an toàn qua `IUIService.CloseAsync<FpsBuyMenuView>()` và khóa lại con trỏ chuột.

---

## 6. Tactical AI Bot Architecture

### 6.1. Điều phối Tập trung Pure-C# (`FpsBotBrainSystem : ITickable`)
Tuyệt đối **không gắn `Update()` trên từng AI Bot**. Toàn bộ 1–6 Bot được quản lý trong mảng cố định `FpsBotAgent[] _bots` bên trong `FpsBotBrainSystem` (đăng ký trong `SceneScope`), cập nhật tập trung trong `Tick(float deltaTime)` nên tự động đóng băng khi Pause và chạy chậm chính xác khi `ITimeService.TimeScale = 0.25f` (Killcam).

### 6.2. Biểu đồ Trạng thái AI Bot (Bot FSM)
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

### 6.3. Hệ thống Nhận thức (Perception — Line-of-Sight & Thính giác)
- **Tối ưu Quét Tầm nhìn (Staggered LOS Raycast)**: Thay vì raycast toàn bộ Bot mỗi frame, chia lịch quét `PerceptionInterval = 0.12s` lệch pha giữa các Bot (`botIndex * 0.02s`).
- Mỗi lần quét kiểm tra 3 điều kiện tuần tự (rẻ nhất trước):
  1. Khoảng cách bình phương $\|\mathbf{p}_{\text{target}} - \mathbf{p}_{\text{bot}}\|^2 \le R_{\text{sight}}^2$ (`38m`).
  2. Góc nón tầm nhìn $\text{dot}(\hat{\mathbf{f}}_{\text{bot}}, \hat{\mathbf{d}}) \ge \cos(\text{FOV}/2)$ (FOV `115°`, hoặc `360°` nếu vừa nhận sát thương hoặc nghe tiếng súng trong bán kính `16m`).
  3. 2 tia `Physics.RaycastNonAlloc` không cấp phát từ mắt Bot tới `Head` và `UpperTorso` của mục tiêu.
- **Last Known Position (LKP) Memory**: Khi mất tầm nhìn, Bot ghi nhớ vị trí cuối cùng trong `4.5s` để tiến đánh bọc sườn hoặc giữ góc (pre-aim) thay vì quên mục tiêu ngay lập tức.

### 6.4. Độ trễ Phản xạ, Sai số Ngắm & Thang Độ khó (Difficulty Scaling)
Bot không được phép "aimbot khóa đầu tức thì". Khi mới phát hiện mục tiêu, Bot phải đợi `ReactionDelay` trước phát bắn đầu tiên và cộng nhiễu hướng ngắm theo phân phối chuẩn 2D (Aim Error Cone):

| Cấp Độ khó | `ReactionDelay` | `AimErrorDeg` | `HeadshotChance` | `BurstLength` | `StrafeAgility` |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Recruit** | `0.55s` | `4.2°` | `8%` | `2–3 viên` | Thấp (đứng yên khi bắn) |
| **Tactical (Mặc định)** | `0.32s` | `2.4°` | `18%` | `3–5 viên` | Trung bình (đổi hướng mỗi `0.7s`) |
| **Veteran** | `0.20s` | `1.4°` | `30%` | `4–6 viên` | Cao (counter-strafe giữa burst) |
| **Ace** | `0.13s` | `0.8°` | `42%` | `4–7 viên` | Rất cao + chủ động đổi góc flank |

### 6.5. Chấm điểm Vật che chắn (Cover Utility Scoring) & Vai trò Tổ đội
Arena định nghĩa sẵn 24 `TacticalCoverNode` (baking vị trí + vector pháp tuyến mặt che) trong `FpsArenaSpatialIndex`. Khi Bot chuyển sang `TakeCover`:
$$\text{CoverScore}(C_k) = 4.0 \cdot \mathbb{I}[\text{BlocksThreatLOS}(C_k, \mathbf{p}_{\text{threat}})] - 0.15 \cdot \text{dist}(\mathbf{p}_{\text{bot}}, C_k) - 6.0 \cdot \mathbb{I}[\text{Occupied}(C_k)] + 1.5 \cdot \text{OptimalWeaponRangeFit}(C_k)$$
- **Squad Roles**: Đầu mỗi vòng, `FpsBotBrainSystem` phân công động cho 4 AI Bot: `1 Entry Fragger` (đẩy Mid), `1 Anchor` (giữ A-Connector với Rifle/Sniper), `2 Flankers` (luồn qua B-Warehouse).

### 6.6. Cơ chế Tự phục hồi khi Kẹt góc (Stuck-Recovery Edge Case)
- Mỗi Bot giữ một bộ giám sát dịch chuyển (`StuckWatchdog`): ghi nhận vị trí mốc sau mỗi `0.6s` khi đang ở trạng thái di chuyển (`Patrol`, `TakeCover`, `Strafe`).
- Nếu quãng đường thực di chuyển `< 0.28m` liên tiếp trong 2 chu kỳ (`1.2s`):
  1. **Mức 1 (`StuckCount == 1`)**: Cộng vector trượt tiếp tuyến $\pm 90°$ theo mặt va chạm + nhảy nhẹ (`stepOffset` assist) trong `0.4s`.
  2. **Mức 2 (`StuckCount == 2`)**: Bỏ qua Waypoint hiện tại, chọn lại Node gần nhất có đường thẳng thông thoáng (LOS clear).
  3. **Mức 3 (`StuckCount >= 3`)**: Chuyển mượt sang vị trí Node hợp lệ gần nhất cách đó $\le 2.5\text{m}$ (chỉ kích hoạt khi ngoài tầm nhìn Player để không gây hiện tượng giật hình) và ghi log cảnh báo `ILogService.Warning("Bot unstuck triggered", "AI")`.

---

## 7. Match & Round Flow

### 7.1. Chuỗi Khởi động `AsyncBootPipeline`
Khi game khởi chạy, `FpsArenaAppBootstrapper.OnBootCompletedAsync` chạy `AsyncBootPipeline` báo tiến độ qua `BootProgressEvent`:
1. **Step 1 — Validate & Core Init** (`weight: 0.15`): `ServiceContainer.Validate()`, khởi tạo `AudioLibrarySO` và `UICatalogSO`.
2. **Step 2 — `ParallelBootStep("PreloadCore")`** (`weight: 0.55`): Chạy song song 3 tác vụ độc lập:
   - Nạp `WeaponConfigRepository` (MasterData JSON).
   - Nạp `FpsCareerProfile` từ `IStorageService.LoadAsync(..., StorageOptions.Secure("FPS_Career"))` + Settings từ `StorageOptions.Prefs()`.
   - Prewarm Pool bằng `IPrefabPoolService.PrewarmAsync(..., itemsPerFrame: 4)` tránh spike khung hình.
3. **Step 3 — Scene & UI Ready** (`weight: 0.30`): Gọi `ISceneLoader.LoadAsync` nạp `Demo1_FPSArena` với `WithMinDuration(0.8f)` và `WithActivationGate` mở màn hình fade, sau đó kích hoạt `AsyncStateMachine`.

### 7.2. Biểu đồ Chuyển trạng thái Trận đấu (`AsyncStateMachine`)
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

### 7.3. Đặc tả Từng State (`IState` / `IState<TPayload>`)
| State Class | Interface | Thời lượng | Hành vi `EnterAsync` / `Tick` / `ExitAsync` |
| :--- | :--- | :--- | :--- |
| **`FpsWarmupState`** | `IState`, `ITickable` | `8.0s` (hoặc nhấn `Space` bỏ qua) | Cho phép di chuyển, bắn thử, hồi sinh vô hạn sau `2.0s`, khóa cộng điểm Career. Khóa con trỏ chuột. |
| **`FpsBuyPhaseState`** | `IState`, `ITickable` | `10.0s` | Reset vị trí Spawn Player & AI, hồi full HP (`100`), giữ súng sống sót từ vòng trước, mở rào chắn vô hình quanh Spawn. Cho phép nhấn `B` mở `FpsBuyMenuView`. Đếm ngược 3-2-1 bằng `AudioChannel.Voice`. |
| **`FpsCombatRoundState`** | `IState`, `ITickable` | `75.0s` | Hạ rào Spawn, kích hoạt `FpsBotBrainSystem` toàn phần, đóng `FpsBuyMenuView` nếu đang mở. Lắng nghe `EntityEliminatedEvent` để kiểm tra điều kiện quét sạch đội hình. |
| **`FpsSlowMoKillcamState`** | `IState<KillcamPayload>`, `IUnscaledTickable` | `1.6s` (Unscaled) | Gọi `_time.SetTimeScale(0.25f, syncUnityTimeScale: false)`, hạ pitch SFX xuống `0.55`, hiển thị Banner "FINAL ELIMINATION", lên lịch kết thúc bằng `_time.ScheduleAfter(1.6f, ..., useUnscaledTime: true)`. Ở `ExitAsync`, **luôn khôi phục** `_time.SetTimeScale(1.0f)` trong khối `finally`. |
| **`FpsRoundEndState`** | `IState<RoundResultPayload>`, `ITickable` | `3.5s` | Cộng tỷ số, chia Credit thưởng thắng/thua/streak, kích hoạt `FpsRoundBannerView`, gọi `IAutoSaveService.MarkDirty(...)` cập nhật thống kê vòng. Kiểm tra điều kiện Win (`>= 4` vòng, nếu `3-3` vào Overtime cách biệt 2 vòng). |
| **`FpsMatchSummaryState`** | `IState<MatchSummaryPayload>` | Chờ người chơi | Mở khóa chuột (`CursorLockMode.None`), tắt Input chiến đấu, mở `FpsMatchSummaryView` hiển thị MVP, K/D/A, Accuracy, Headshot %, XP nhận được; gọi `await _autoSave.FlushAllAsync(ct)` đảm bảo dữ liệu đã xuống đĩa. |

---

## 8. Multi-Canvas MVP UI & HUD Spec

### 8.1. Cấu hình Multi-Canvas & Phân tầng `UILayer`
Khởi tạo bằng `UIModuleInstaller(uiCatalogSO, UIRootConfig.LandscapeOverlay)` (Reference Resolution `1920 × 1080`, `MatchWidthOrHeight = 0.5f`). Tất cả View đều là **Dumb View** (`UIViewBase`), toàn bộ logic đăng ký `ReactiveValue` / `ReactiveList` / `IEventBus` nằm trong `UIPresenterBase<TView, TModel>` sử dụng `Subscriptions` (`SubscriptionBag`) và `Assets` (`IAssetScope`).

| View Class | Presenter Class | `UILayer` | `ViewClosePolicy` | `IsSceneBound` | Ghi chú Kỹ thuật |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **`FpsHudView`** | `FpsHudPresenter` | `Screen` | `CanvasToggle` | `true` | Luôn nằm sẵn trong trận; không bao giờ gọi `SetActive(false)` để tránh spike `Canvas.BuildBatch`. |
| **`FpsBuyMenuView`** | `FpsBuyMenuPresenter` | `Popup` | `HideAndCache` | `true` | Implement `IBackHandler`; mở bằng phím `B`, đóng bằng `B` hoặc `ESC`. |
| **`FpsScoreboardView`** | `FpsScoreboardPresenter` | `Overlay` | `CanvasToggle` | `true` | Giữ phím `Tab` để bật, thả phím để tắt — `CanvasToggle` cho tốc độ mở `0.0ms`, 0 LayoutRebuild. |
| **`FpsPauseSettingsView`** | `FpsPauseSettingsPresenter` | `Popup` | `HideAndCache` | `false` | Implement `IBackHandler`; điều khiển Pause, Audio Sliders, Mouse Sensitivity, Crosshair Color. |
| **`FpsRoundBannerView`** | `FpsRoundBannerPresenter` | `Toast` | `HideAndCache` | `true` | Dùng `IUIService.EnqueueAsync(..., priority: 100)` hiển thị lần lượt thông báo vòng đấu không chồng đè. |
| **`FpsMatchSummaryView`** | `FpsMatchSummaryPresenter` | `Screen` | `DestroyAndRelease` | `true` | Chỉ mở cuối trận; giải phóng hoàn toàn RAM & Texture khi đóng. |
| **`FpsFadeOverlayView`** | *(Direct `UIViewBase`)* | `Blocker` | `CanvasToggle` | `false` | Dùng làm `ActivationGate` cho `ISceneLoader`, chặn raycast khi chuyển cảnh. |

### 8.2. Đặc tả Các Thành phần HUD Chiến thuật (`FpsHudView` + `FpsHudPresenter`)
1. **Dynamic Crosshair & Hitmarker**:
   - 4 vạch chữ thập dịch chuyển theo độ rộng tâm ngắm $g_{\text{px}}$ tính từ góc tản đạn thực tế $\alpha_{\text{total}}$:
     $$g_{\text{px}} = g_{\text{base}} + k_{\text{fov}} \cdot \tan(\alpha_{\text{total}}) \cdot \frac{H_{\text{screen}}}{2 \cdot \tan(\text{FOV}/2)}$$
   - **Hitmarker**: Khi nhận `DamageAppliedEvent` với `attackerId == LocalPlayerId`:
     - Body/Limb hit: Chớp chữ `X` trắng trong `0.12s`, scale `1.0 → 1.15 → 1.0`.
     - Headshot (`HitZone.Head`): Chớp chữ `X` đôi màu đỏ thẫm `#FF2E43` trong `0.18s`, scale `1.35`, cộng thêm viền lóe nhẹ.
2. **Directional Damage Vignette (Chỉ hướng Sát thương 360°)**:
   - Tính góc tương đối giữa hướng nhìn ngang của Player ($\hat{\mathbf{f}}_{xz}$) và vector hướng về kẻ bắn ($\mathbf{d}_{xz} = \mathbf{p}_{\text{attacker}} - \mathbf{p}_{\text{player}}$):
     $$\phi = \text{SignedAngle}(\hat{\mathbf{f}}_{xz},\; \mathbf{d}_{xz},\; \mathbf{y}_{\text{up}})$$
   - Xoay cung tròn báo sát thương quanh tâm màn hình theo góc $-\phi$, hiển thị alpha tỷ lệ với `Clamp01(damage / 45f)` và mờ dần trong `0.75s` (hỗ trợ tối đa 3 cung đồng thời từ pool UI cục bộ).
3. **Vitals, Ammo & Reload Progress Bar**:
   - Bind trực tiếp qua `IReadOnlyReactiveValue<int>` (`Hp`, `Armor`, `AmmoInMag`, `ReserveAmmo`, `Credits`) và `IReadOnlyReactiveValue<float>` (`ReloadProgress01`) trong `Subscriptions`.
   - Khi `AmmoInMag <= 25% MagazineSize`, chữ số đạn chuyển cam/đỏ nhấp nháy nhẹ; khi `Hp <= 30`, kích hoạt pulse vignette đỏ nhẹ ở viền màn hình.
4. **Tactical Radar / Minimap**:
   - Render nền sơ đồ 2D tĩnh của Arena (`44m × 36m`), xoay theo Yaw của Player (`Head-Up Mode`), chuyển đổi tọa độ thế giới sang tọa độ bản đồ:
     $$\mathbf{u}_{\text{radar}} = \mathbf{R}(-\theta_{\text{yaw}}) \cdot \frac{(\mathbf{p}_{\text{entity}} - \mathbf{p}_{\text{player}})_{xz}}{R_{\text{radar}}}$$
   - Clamp các điểm ngoài bán kính $R_{\text{radar}} = 22\text{m}$ dính vào viền radar.
   - Bot địch chỉ hiện chấm đỏ trên radar khi: (a) nằm trong tầm nhìn trực tiếp của Player/Đồng đội, HOẶC (b) vừa nổ súng (tạo ping đỏ mờ dần sau `1.8s`).
5. **Killfeed (`ReactiveList<KillfeedEntry>`)**:
   - Lưu tối đa 5 dòng gần nhất trong `ReactiveList<KillfeedEntry>` (cập nhật bằng struct `CollectionChangedEvent<KillfeedEntry>` — 0 GC).
   - Mỗi mục hiển thị: `[KillerName] [WeaponIcon] [HeadshotBadge?] [VictimName]`, tự xóa sau `4.5s` qua `ITimeService.ScheduleAfter`.
6. **Pause, Settings & Luồng `GoBackAsync` + `IBackHandler`**:
   - Khi người chơi nhấn `ESC`: gọi `await _ui.GoBackAsync(ct)`:
     1. Nếu `FpsBuyMenuView` đang mở → `HandleBack()` trả về `true`, đóng BuyMenu và khóa lại con trỏ chuột (không Pause game).
     2. Nếu `FpsPauseSettingsView` đang mở → `HandleBack()` lưu Settings, gọi `_time.SetPaused(false)`, khóa lại chuột và đóng PauseMenu.
     3. Nếu không có Popup nào mở và đang trong trận → mở `FpsPauseSettingsView`, gọi `_time.SetPaused(true)`, mở khóa chuột (`CursorLockMode.None`).
   - Sliders trong Settings điều chỉnh trực tiếp `_audio.SetChannelVolume(AudioChannel.Music / Sfx / Ui / Voice, val)` (tự lưu PlayerPrefs) và `FpsSettingsService.SetMouseSensitivity(val)`.

---

## 9. 3D Spatial Audio & VFX Pipeline

### 9.1. Quy chuẩn Procedural WAV & `AudioLibrarySO`
Để demo chạy được ngay với 0 phụ thuộc bên thứ ba nhưng vẫn đạt chuẩn thương mại, bộ tài nguyên âm thanh gồm các file WAV `44.1kHz, 16-bit PCM` (được tạo bằng Editor Procedural Audio Synthesizer hoặc thay thế trực tiếp bằng studio WAV) được đăng ký trong `AudioLibrarySO` kèm `ChannelMixerBinding` cho `AudioMixer` (`Master → Music / Sfx / Ui / Ambience / Voice`).

| Audio Key (`Id`) | `AudioChannel` | `DefaultVolume` | `PitchVariance` | `CooldownSeconds` | `MaxPolyphony` | `SpatialBlend` | Mô tả & Đặc trưng Âm học |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `sfx_gun_rifle` | `Sfx` | `0.85` | `0.06` | `0.05s` | `6` | `1.0` (3D) | Transient nổ giòn 120ms + đuôi kim loại 220ms |
| `sfx_gun_smg` | `Sfx` | `0.78` | `0.08` | `0.04s` | `6` | `1.0` (3D) | Tiếng nổ ngắn sắc 75ms, tần số trung-cao |
| `sfx_gun_sniper` | `Sfx` | `0.95` | `0.03` | `0.25s` | `3` | `1.0` (3D) | Sub-bass punch 80Hz + vang dội đấu trường 650ms |
| `sfx_gun_shotgun` | `Sfx` | `0.92` | `0.05` | `0.20s` | `4` | `1.0` (3D) | Bùng nổ dải rộng + tiếng lên đạn pump |
| `sfx_reload_mag` | `Sfx` | `0.65` | `0.04` | `0.15s` | `3` | `0.8` (3D) | Tháo/lắp băng đạn cơ khí |
| `sfx_footstep_concrete` | `Sfx` | `0.42` | `0.12` | `0.18s` | `4` | `1.0` (3D) | Tiếng bước chân nhám, giảm 60% âm lượng khi Crouch |
| `sfx_impact_metal` | `Sfx` | `0.55` | `0.15` | `0.04s` | `5` | `1.0` (3D) | Ricochet kim loại khi đạn đập vào cover/tường |
| `sfx_hitmarker` | `Ui` | `0.70` | `0.05` | `0.03s` | `3` | `0.0` (2D) | Click giòn tần số 2.4kHz xác nhận trúng đạn |
| `sfx_headshot_ding` | `Ui` | `0.90` | `0.02` | `0.05s` | `2` | `0.0` (2D) | Tiếng chuông kim loại "dink" đặc trưng khi Headshot |
| `vo_round_start` / `vo_win` | `Voice` | `0.90` | `0.00` | `0.50s` | `1` | `0.0` (2D) | Announcer báo pha trận đấu |
| `bgm_arena_tension` | `Music` | `0.45` | `0.00` | `0.00s` | `1` | `0.0` (2D) | Nhạc nền điện tử cường độ thấp, cross-fade `0.8s` |

- **3D Attenuation**: Các tiếng súng của AI phát qua `_audio.PlayAtPositionAsync(key, muzzleWorldPos, opt, ct)` với Rolloff tuyến tính/logarithmic (`MinDistance = 3m`, `MaxDistance = 42m`). Tiếng súng của Local Player giảm `SpatialBlend = 0.15` để luôn đầy đặn ở cả 2 tai.
- **Slow-Mo Audio Sync**: Trong `FpsSlowMoKillcamState`, mọi phát âm `Sfx` mới đều nhân `opt.Pitch *= 0.55f`; `AudioMixer` kích hoạt LowPass Filter snapshot (`Cutoff = 1,400 Hz`) tạo cảm giác điện ảnh rõ rệt.

### 9.2. Cấu hình Pooling VFX (`PoolCatalogSO`)
Mọi VFX và Tracer được đăng ký với `PoolLimitMode.RecycleOldest` và gắn `SceneBound = true` (`RegisterSceneBoundGroup`) để tự động giải phóng khi rời đấu trường:

| Pool Group | Asset / Prefab Key | `PrewarmCount` | `MaxSize` | `LimitMode` | `SpreadItemsPerFrame` | Tuổi thọ (`DespawnAfter`) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `FPS_Tracers` | `vfx_bullet_tracer` | `24` | `48` | `RecycleOldest` | `6` | `0.09s` |
| `FPS_Muzzle` | `vfx_muzzle_flash` | `12` | `24` | `RecycleOldest` | `4` | `0.05s` |
| `FPS_Impacts` | `vfx_impact_spark` | `20` | `40` | `RecycleOldest` | `5` | `0.45s` |
| `FPS_HitFX` | `vfx_hit_burst` | `16` | `32` | `RecycleOldest` | `4` | `0.40s` |
| `FPS_Decals` | `vfx_bullet_hole` | `30` | `60` | `RecycleOldest` | `6` | `12.0s` |

Tất cả các Prefab trên implement `IPoolable` (`OnSpawned()` reset `ParticleSystem.Clear()` + `Play()`, `OnDespawned()` gọi `Stop(true, StopBehavior.StopEmittingAndClear)` và reset transform).

---

## 10. Persistence, Career Stats & Settings

### 10.1. Chiến lược Lưu trữ Đa vị trí (`IStorageService`)
| Dữ liệu | Model Class | `StorageOptions` | Cơ chế Kích hoạt |
| :--- | :--- | :--- | :--- |
| **Hồ sơ Sự nghiệp (Career)** | `FpsCareerProfileData : IVersionedData` | `StorageOptions.Secure(subFolder: "FPS_Career", compress: true)` (JSON + GZip + AES-256 + `.tmp`/`.bak` atomic swap tại `PersistentData`) | `IAutoSaveService.MarkDirty("career_profile", () => _profile.CloneSnapshot(), opt, debounceSeconds: 1.5f)` mỗi khi kết thúc vòng hoặc hạ gục. |
| **Cài đặt Người dùng** | `FpsUserSettingsData : IVersionedData` | `StorageOptions.Prefs(encrypt: false)` (`PlayerPrefs`, đọc/ghi tức thì < 1ms) | Lưu ngay khi người dùng thả thanh trượt Volume/Sensitivity hoặc đóng Settings. |
| **Xuất Báo cáo Trận đấu** | `FpsMatchExportReport` | `StorageOptions.Custom(exportDir, StorageFormat.Json)` hoặc `StorageFormat.Xml` | Nút **Export Match Stats** trên `FpsMatchSummaryView` (dùng cho QA/Leaderboard telemetry). |

### 10.2. Schema Dữ liệu & Migration (`IVersionedData` + `ISaveMigrator`)
```csharp
[Serializable]
public sealed class FpsCareerProfileData : IVersionedData
{
    public int SchemaVersion { get; set; } = 2; // v1 -> v2 bổ sung WeaponMastery & BestWinStreak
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
- **Schema Migration**: Đăng ký `FpsCareerV1ToV2Migrator : ISaveMigrator` qua `container.RegisterCollectionItem<ISaveMigrator>(...)`. Khi phát hiện save cũ `SchemaVersion == 1`, tự động khởi tạo `WeaponStats`, ước lượng `BestWinStreak = Math.Max(1, TotalMatchesWon > 0 ? 1 : 0)`, nâng `SchemaVersion = 2`, và ghi lại an toàn.
- **Anti-Corruption & Flush Bảo toàn**:
  - `AppBootstrapper.OnPauseChanged(true)` và `AppBootstrapper.OnQuitting` gọi đồng bộ `_autoSave.FlushAllImmediate()`.
  - Nếu file chính bị hỏng do mất điện giữa chừng, `GameCore.Storage` tự động khôi phục từ file `.bak` và giữ lại bản lỗi dưới đuôi `.corrupt` để phục vụ điều tra.

---

## 11. Edge-Case & Performance Engineering Matrix

### 11.1. Ma trận 22 Ngoại lệ Chiến thuật & Kỹ thuật (Edge-Case Matrix)
| # | Ngoại lệ (Edge Case) | Rủi ro nếu không xử lý | Giải pháp Kiến trúc trong GameCore |
| :--- | :--- | :--- | :--- |
| 1 | **Đổi súng khi đang nạp đạn (Reload-Cancel)** | Đạn vẫn được cộng vào súng mới hoặc súng cũ bị kẹt trạng thái `IsReloading = true` mãi mãi. | Hủy `ReloadState` trong `SwitchWeapon()`, chỉ commit đạn nếu `ReloadProgress >= 0.85f` (Tactical), reset cờ `IsReloading = false` và phát `WeaponReloadStateEvent(Cancelled)`. |
| 2 | **Bắn súng khi đang mở Pause / BuyMenu** | Click nút UI kích hoạt đồng thời phát bắn, tốn đạn và làm lộ vị trí. | `FpsPlayerControllerService` kiểm tra `IsGameplayInputAllowed = !_time.IsPaused && !_ui.IsOpen<FpsBuyMenuView>() && !_ui.IsOpen<FpsPauseSettingsView>() && _matchFlow.CanFire`. |
| 3 | **Hai phát bắn chí mạng đồng thời (Trade Kill)** | Cả 2 phe cùng đạt `0 alive` trong 1 frame, gây double-transition trên `AsyncStateMachine`. | `FpsCombatRoundState` dùng cờ `_roundResolved` atomic trong 1 tick; nếu cùng frame chết hết, ưu tiên người có `Timestamp` trước hoặc xử lý `DrawRound` (hoặc Defender Win). |
| 4 | **Bot Spawn Camping trong Warmup** | Player bị Bot bắn chết liên tục ngay khi vừa hồi sinh. | Hệ thống chấm điểm Spawn tránh LOS địch + kích hoạt `SpawnProtection (2.0s)` miễn sát thương cho tới khi hết giờ hoặc Player tự khai hỏa. |
| 5 | **Slow-Mo làm đóng băng hoặc lệch nhịp VFX / Audio** | Hiệu ứng nổ giữ quá lâu hoặc đồng hồ Killcam bị chậm 4 lần (thành 6.4s thay vì 1.6s). | `DespawnAfter` chạy theo `ITimeService` (chậm đồng bộ cùng VFX), còn đồng hồ kết thúc `FpsSlowMoKillcamState` dùng `ScheduleAfter(1.6f, ..., useUnscaledTime: true)` và khôi phục `TimeScale = 1f` trong `finally`. |
| 6 | **Mất/Khóa sai Cursor khi ESC, Pause hoặc Alt-Tab** | Chuột bị khóa khi đang mở Menu hoặc bị lộ con trỏ khi đang quay súng. | Tập trung quản lý tại `FpsCursorService` lắng nghe `AppBootstrapper.OnFocusChanged` và `CursorLockRequestEvent` (sticky); chỉ lock khi `HasFocus && GameplayActive && NoModalOpen`. |
| 7 | **Spam Double-Click nút UI (Buy / Rematch / Settings)** | Mở trùng 2 Popup, trừ Credit 2 lần hoặc gọi `ChangeStateAsync` hai lần. | `IUIService.OpenAsync` có sẵn in-flight lock chống spam; `FpsBuyMenuPresenter` kiểm tra `_isPurchasePending` + `FpsEconomyService.TryPurchase` thực thi đồng bộ kiểm tra đủ Credit trước khi trừ. |
| 8 | **Chuyển Scene đột ngột khi đạn/VFX/Killcam đang chạy** | MissingReferenceException trên `DespawnAfter` và rò rỉ tài nguyên Addressables. | `SceneUnloadingEvent` tự dọn mọi Pool đăng ký `RegisterSceneBoundGroup` và UI `IsSceneBound`; `SceneCts.Cancel()` ngắt tức thì mọi `UniTask` trong State Machine. |
| 9 | **Shotgun 8 viên trúng cùng mục tiêu gây lặp Killfeed** | 1 phát Shotgun bắn chết 1 Bot tạo ra 3–4 dòng Killfeed và cộng 3 lần Kill Reward. | `ApplyDamage` kiểm tra `if (!victim.IsAlive) return;` trước khi xử lý; cộng dồn tổng sát thương của cả 8 pellets trong cùng 1 phát bắn rồi mới phát 1 `EntityEliminatedEvent` duy nhất. |
| 10 | **Ngồi chui dưới trần thấp rồi thả phím Crouch** | Đầu nhân vật xuyên vào vật thể tĩnh hoặc kẹt `CharacterController`. | `SphereCastNonAlloc` kiểm tra khoảng trống `0.70m` phía trên đầu trước khi tăng `controller.height`; giữ `IsCrouching = true` cho đến khi thoát khỏi gầm. |
| 11 | **Kéo chuột ngược khi Recoil Recovery đang chạy** | Camera bị giật ngược xuống đất sau khi ngừng xả đạn. | Trừ trực tiếp lượng kéo chuột đi xuống (pitch down) của người chơi vào biên độ `RecoilTarget.x` trước khi chạy hàm suy giảm phục hồi. |
| 12 | **Hitbox Đầu và Thân chồng lấn ở góc bắn từ dưới lên** | Raycast trúng vai trước khi tới đầu làm mất Headshot oan ức hoặc ngược lại. | Sắp xếp `RaycastHit[]` theo `distance` gần nhất; thiết kế collider `Head` không bị `UpperTorso` bao trùm phía trước, layer `Hitbox` tách biệt khỏi `CharacterController` collider. |
| 13 | **Bot kẹt góc tường hoặc kẹt lẫn nhau tại cửa hẹp** | Bot chạy tại chỗ mãi không giao tranh, phá vỡ nhịp vòng đấu. | `StuckWatchdog` 3 cấp (Strafe trượt → Skip Waypoint → Soft Reposition ngoài tầm nhìn) kết hợp lực tách mềm (separation steering) giữa các Bot cùng đội. |
| 14 | **Cuộn con lăn chuột đổi súng cực nhanh (Scroll Spam)** | `EquipTimer` reset liên tục, âm thanh equip chồng chéo gây vỡ tiếng. | Debounce cuộn chuột `0.08s` trên `IUnscaledTickable`; `AudioClipEntry` của `sfx_equip` cấu hình `CooldownSeconds = 0.12s`, `MaxPolyphony = 1`. |
| 15 | **Hết đạn hoàn toàn ở súng chính** | Người chơi bấm chuột không có phản hồi, tưởng game bị lỗi. | Phát tiếng cò rỗng `sfx_dryfire` (`Cooldown = 0.20s`), tự động kích hoạt Reload nếu còn đạn dự trữ, hoặc hiển thị gợi ý `[4] SIDEARM` nếu cả dự trữ đều bằng `0`. |
| 16 | **Bão âm thanh (Audio Polyphony Storm) khi 6 Bot đấu súng** | Quá tải 32+ `AudioSource`, gây clipping và sụt FPS. | `AudioLibrarySO` áp cứng `CooldownSeconds` (`0.04–0.05s`) và `MaxPolyphony` (`3–6`) theo từng Clip ID; `AudioModuleInstaller` cố định Voice Pool `16` nguồn. |
| 17 | **Mất điện / Kill Process khi đang ghi Career Save** | File save bị ghi dở 0 byte, mất toàn bộ tiến trình người chơi. | `StorageOptions.Secure` kích hoạt `KeepBackup = true`: ghi sang `.tmp` rồi atomic replace, giữ bản `.bak` trước đó và tự động fallback khôi phục khi giải mã thất bại. |
| 18 | **Giữ phím Tab mở Scoreboard rồi Alt-Tab ra ngoài** | Khi quay lại game, phím `KeyUp` bị lỡ khiến Scoreboard kẹt mở vĩnh viễn. | Lắng nghe `AppBootstrapper.OnFocusChanged(false)` để ép gọi `CloseAsync<FpsScoreboardView>()` ngay lập tức. |
| 19 | **Điểm địch ngoài phạm vi Minimap** | Icon Bot bay lơ lửng ra khỏi khung tròn Radar che khuất HUD. | Nếu $\|\mathbf{u}_{\text{radar}}\| > 1.0$, chuẩn hóa vector về bán kính `0.95` và chuyển icon sang dạng mũi tên viền mờ. |
| 20 | **Cảnh Slow-Mo bị hủy giữa chừng do nhấn Restart Match** | `ITimeService.TimeScale` bị giữ kẹt ở `0.25f` sang tận trận mới. | `FpsSlowMoKillcamState.ExitAsync` và `FpsMatchFlowController.Dispose` đều gọi `_time.SetTimeScale(1.0f)` không điều kiện. |
| 21 | **Giá trị âm / NaN từ Damage hoặc Recoil trên DeltaTime = 0** | Khi `deltaTime == 0` (Pause/Frame spike), phép chia gây `NaN` làm camera biến mất. | Guard `if (deltaTime <= 1e-6f) return;` đầu mọi `Tick`; mọi hàm toán học dùng `Mathf.Clamp` cho góc, HP (`[0, MaxHp]`), và Credit (`[0, 16000]`). |
| 22 | **Vi phạm Zero-GC trong Hot Path chiến đấu** | GC Spike 2–5ms đúng khoảnh khắc đấu súng 1v1 làm trượt phát bắn quyết định. | Cấm LINQ, cấm `foreach` trên interface, cấm string interpolation trong `Tick`, dùng `RaycastNonAlloc`, `readonly struct IEvent`, và `StringBuilder` / cached string table cho số đạn (`"00"`..`"99"`). |

### 11.2. Ngân sách Khung hình & Zero-GC Hot Path Budget (Target 120 FPS = 8.33 ms)
| Hệ thống con (Subsystem) | Ngân sách CPU / Frame | Ngân sách GC Alloc / Frame | Kỹ thuật Đảm bảo |
| :--- | :--- | :--- | :--- |
| **Player Input + `CharacterController`** | `≤ 0.45 ms` | `0 B` | Pure-C# `ITickable`, cached struct state. |
| **Ballistics + Hitscan (`RaycastNonAlloc`)** | `≤ 0.35 ms` | `0 B` | Buffer cố định `RaycastHit[16]`, in-place sort, `PoolLimitMode.RecycleOldest`. |
| **AI Bot Brain (6 Bots Centralized)** | `≤ 0.85 ms` | `0 B` | Staggered LOS (`0.12s`), mảng `FpsBotAgent[6]`, `FpsArenaSpatialIndex` tra cứu O(1)/O(N) nhỏ. |
| **UI HUD + Radar + Killfeed** | `≤ 0.60 ms` | `0 B` | `ReactiveValue<T>` chỉ đẩy khi giá trị đổi, cached số `"0".."999"`, `CanvasToggle`. |
| **3D Audio + VFX Despawn Timers** | `≤ 0.40 ms` | `0 B` | Pooled `AudioSource`, `ITimeService` timer reuse, `MaterialPropertyBlock`. |
| **Rendering + URP Post-Processing** | `≤ 4.50 ms` | `0 B` | SRP Batcher bật, Static Batching cho Arena Geometry, 1 Overlay Camera cho Viewmodel. |
| **Dự phòng Hệ thống (Headroom)** | `1.18 ms` | `0 B` | Đảm bảo ổn định 120 FPS (và dư > 8ms cho mục tiêu 60 FPS). |

---

## 12. Scene Hierarchy, Prefab Blueprint & Verification Test Plan

### 12.1. Cấu trúc Scene Hierarchy (`Demo1_FPSArena.unity`)
```text
Demo1_FPSArena.unity
├── [Bootstrap]
│   ├── FpsArenaAppBootstrapper         # Kế thừa AppBootstrapper (RootScope, tạo nếu chưa có)
│   └── FpsArenaSceneBootstrapper       # Kế thừa SceneScopeBootstrapper (SceneScope trận đấu)
├── [Environment_Static]                # Static Batching + Navigation/Cover Baked
│   ├── Arena_Floor_44x36
│   ├── Arena_OuterWalls
│   ├── Lane_A_Connector                # Sightline dài (Sniper/Rifle)
│   ├── Lane_Mid_Plaza                  # Trụ trung tâm + Low Covers (1.1m)
│   ├── Lane_B_Warehouse                # CQB Crates + Shelves
│   ├── SpawnZone_South_Player          # SpawnPoints[0..3] + BuyBarrier_South
│   ├── SpawnZone_North_AI              # SpawnPoints[0..3] + BuyBarrier_North
│   └── TacticalCoverNodes              # 24 điểm FpsCoverNodeMarker (Editor baked)
├── [Lighting_And_PostFX]
│   ├── DirectionalLight_Sun
│   ├── ReflectionProbes_Arena
│   └── GlobalVolume_TacticalURP
├── [Actors_Dynamic]
│   ├── PlayerRig_Local                 # CharacterController + MainCamera + ViewmodelCamera
│   └── Bots_Container                  # 4–6 Bot instances quản lý bởi FpsBotBrainSystem
└── [Runtime_Managed]                   # Sinh tự động bởi GameCore
    ├── GameCore_UIRoot                 # 6 Canvases (Background..Blocker)
    ├── GameCore_AudioRoot              # Pooled 16 AudioSources
    └── GameCore_PoolRoot               # FPS_Tracers, FPS_Muzzle, FPS_Impacts, FPS_HitFX, FPS_Decals
```

### 12.2. Bản thiết kế Prefab (Prefab Blueprint)
| Prefab | Thành phần Bắt buộc | Hợp đồng Framework |
| :--- | :--- | :--- |
| **`PF_FpsPlayerRig`** | `CharacterController`, `MainCamera` (`AudioListener`), `ViewmodelCamera` + `FpsWeaponViewmodelRig` (MuzzleTransform), 3 `FpsHitboxMarker` (khi chơi đối kháng/replay) | Không có `Update()`; được điều khiển bởi `FpsPlayerControllerService`. |
| **`PF_FpsTacticalBot`** | `CharacterController`, Visual Mesh (`Mat_Bot_Armor_Crimson` + `Mat_Bot_Head_Visor`), `MuzzleTransform`, 3 Collider con gắn `FpsHitboxMarker` (`Head`, `UpperTorso`, `Limbs`) | Không có `Update()`; quản lý tập trung bởi `FpsBotBrainSystem : ITickable`. |
| **`PF_VfxBulletTracer`** | `LineRenderer` (2 vertices, URP Unlit Additive), `FpsPooledTracer : MonoBehaviour, IPoolable` | Quản lý bởi `IPrefabPoolService` (`FPS_Tracers`, `RecycleOldest`). |
| **`PF_VfxMuzzleFlash`** | Dual-quad mesh + `PointLight`, `FpsPooledVfx : MonoBehaviour, IPoolable` | Tự tắt ánh sáng sau `0.045s`, `DespawnAfter(0.05s)`. |
| **`PF_VfxImpactSpark` / `PF_VfxHitBurst`** | `ParticleSystem` (Burst 10–14 hạt), `FpsPooledVfx : MonoBehaviour, IPoolable` | `SceneBound = true`, `RecycleOldest`. |
| **`PF_UI_FpsHud` / `BuyMenu` / `Scoreboard` / `PauseSettings` / `RoundBanner` / `MatchSummary`** | `RectTransform`, `CanvasGroup`, component kế thừa `UIViewBase` | Đăng ký trong `UICatalogSO`; ghép Presenter qua `IUIService.RegisterPresenterFactory<TView>()`. |

### 12.3. Kế hoạch Kiểm thử Tự động (Verification Test Plan)

#### A. EditMode Unit Tests (`GameCore.Tests.EditMode` — Pure C#, chạy < 2 giây)
| Test Case ID | Đối tượng Kiểm thử | Tiêu chí Nghiệm thu (Assertions) |
| :--- | :--- | :--- |
| `FPS_EM_01` | `ServiceContainer.Validate()` | Toàn bộ RootScope + SceneScope của FPS Arena không có thiếu dependency hoặc circular reference. |
| `FPS_EM_02` | `WeaponConfigRepository` & Damage Falloff | Xác minh `rifle_m4x`, `smg_vector9`, `sniper_awp7`, `shotgun_m870` trả đúng giá trị ở `d <= D_start`, trung điểm, và `d >= D_end`. |
| `FPS_EM_03` | Hitbox & Armor Formula | Xác minh `Head = 2.0x`, `UpperTorso = 1.0x`, `Limbs = 0.75x`, và giảm sát thương khi có Armor theo `ArmorPenetration`. |
| `FPS_EM_04` | Recoil & Spread Recovery | Kiểm tra Pull-Down Compensation không gây overshoot âm; Spread tăng khi di chuyển/nhảy và hồi về `BaseSpread` khi đứng yên. |
| `FPS_EM_05` | Reload & Reload-Cancel Edge Cases | Đổi súng ở tiến độ `50%` hủy nạp & giữ nguyên đạn cũ; đổi súng ở `90%` commit đạn; Shotgun hủy nạp khi bắn lúc có $\ge 1$ viên. |
| `FPS_EM_06` | `FpsEconomyService` | Kiểm tra Start Credit (`1600`), trừ tiền mua súng/giáp, từ chối khi không đủ tiền, cộng đúng Loss Streak Bonus tối đa `3000 Cr`. |
| `FPS_EM_07` | `FpsBotBrainSystem` FSM & Stuck Watchdog | Mock vị trí & LOS: kiểm tra chuyển `Patrol → Engage → TakeCover → Reload`, reaction delay, và kích hoạt unstuck sau `1.2s` không dịch chuyển. |
| `FPS_EM_08` | `FpsCareerV1ToV2Migrator` & AES Storage | Ghi save v1, đọc lại qua `IStorageService` với `StorageOptions.Secure` xác minh nâng cấp lên v2 bảo toàn toàn bộ K/D và phục hồi từ `.bak` khi file chính bị corrupt. |

#### B. PlayMode Integration Tests (`Assets/PlayModeTests/FpsArenaPlayModeTests.cs`)
| Test Case ID | Kịch bản Tự động (End-to-End PlayMode) | Tiêu chí Nghiệm thu (Assertions) |
| :--- | :--- | :--- |
| `FPS_PM_01` | **Boot & Warmup Flow**: Tải `Demo1_FPSArena.unity`, đợi `AsyncBootPipeline` hoàn tất. | `GameCoreContext.Root != null`, `FpsHudView` mở thành công, 0 Error/Exception trong Console. |
| `FPS_PM_02` | **BuyPhase & Economy UI**: Vào `FpsBuyPhaseState`, mở `FpsBuyMenuView`, mua `smg_vector9`. | Credit giảm đúng `1,500`, vũ khí đang cầm chuyển thành `smg_vector9`, đóng menu bằng `GoBackAsync()` thành công. |
| `FPS_PM_03` | **Combat Firing, Hitscan & Pooling Cap**: Bắn liên tục 60 phát vượt `MaxSize = 48` của `FPS_Tracers`. | Tổng số Tracer active không vượt `48` (`RecycleOldest`), đạn giảm chính xác, `WeaponFiredEvent` phát đủ. |
| `FPS_PM_04` | **Elimination → Slow-Mo Killcam → RoundEnd**: Hạ gục toàn bộ Bot phe địch trong `FpsCombatRoundState`. | `AsyncStateMachine` chuyển sang `FpsSlowMoKillcamState` với `ITimeService.TimeScale == 0.25f`, sau `1.6s` unscaled tự khôi phục `1.0f` và sang `FpsRoundEndState`, Killfeed `ReactiveList` có bản ghi. |
| `FPS_PM_05` | **Pause, Audio Sliders & `GoBackAsync`**: Nhấn ESC mở `FpsPauseSettingsView`, chỉnh SFX slider về `0.5f`, nhấn ESC lần nữa. | `ITimeService.IsPaused` chuyển `true → false`, `IAudioService.GetChannelVolume(AudioChannel.Sfx) == 0.5f`, bắn trong lúc Pause bị chặn hoàn toàn. |
| `FPS_PM_06` | **AutoSave Flush & Scene Unload Zero-Leak**: Chuyển sang Scene trống qua `ISceneLoader.LoadSingleAsync`. | File Career Save tồn tại trên đĩa, `SceneUnloadingEvent` dọn sạch toàn bộ Pool `FPS_*` và đóng toàn bộ View `IsSceneBound == true`, 0 exception sau khi unload. |

---
*Tài liệu này là nguồn chân lý kỹ thuật (Single Source of Truth) cho toàn bộ quá trình triển khai và kiểm thử **Demo 1: Tactical FPS Arena** trên nền tảng `GameCoreFramework`.*
