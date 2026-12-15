# Demo 2: Survivor.io Roguelite (Horde Survival) — Game Design Document & Technical Architecture Specification

[English](02_SurvivorIO_GDD_TechSpec.md) · **Tiếng Việt**

| Metadata | Chi tiết |
| :--- | :--- |
| **Tên dự án** | Demo 2: Survivor.io Roguelite (Horde Survival / Bullet-Heaven) |
| **Nền tảng kỹ thuật** | Unity 2022.3 LTS+ / URP / `GameCoreFramework` (UniTask, Addressables, Newtonsoft.Json) |
| **Namespace chuẩn** | `GameCore.Demo.SurvivorIO` |
| **Phạm vi tài liệu** | Game Design (GDD) + Kiến trúc Kỹ thuật (Tech Spec) + Data Schema + Test Plan |
| **Phiên bản** | v2.0 — Studio Production Spec |

---

## Mục lục

1. [Executive Overview & Pillar Goals](#chương-1-executive-overview--pillar-goals)
2. [Core Architecture & Module Mapping](#chương-2-core-architecture--module-mapping)
3. [Arena Environment, Procedural Ground/Props, Lighting & Visual Readability Spec](#chương-3-arena-environment-procedural-groundprops-lighting--visual-readability-spec)
4. [Multi-Weapon Auto-Combat & Evolution System](#chương-4-multi-weapon-auto-combat--evolution-system)
5. [Horde AI, Spatial Separation & 5 Enemy Archetypes](#chương-5-horde-ai-spatial-separation--5-enemy-archetypes)
6. [Wave Director, Pickups & Field Interactables](#chương-6-wave-director-pickups--field-interactables)
7. [Roguelite Progression, Level-Up Synergy & Priority Popup Queue](#chương-7-roguelite-progression-level-up-synergy--priority-popup-queue)
8. [Multi-Canvas MVP UI & HUD Spec](#chương-8-multi-canvas-mvp-ui--hud-spec)
9. [Anti-Spam Audio & Pooled VFX Pipeline](#chương-9-anti-spam-audio--pooled-vfx-pipeline)
10. [Meta-Progression Persistence & Save Migration](#chương-10-meta-progression-persistence--save-migration)
11. [Edge-Case & Performance Engineering Matrix](#chương-11-edge-case--performance-engineering-matrix)
12. [Scene Hierarchy, Prefab Blueprint & Verification Test Plan](#chương-12-scene-hierarchy-prefab-blueprint--verification-test-plan)

---

## Chương 1: Executive Overview & Pillar Goals

### 1.1 Tầm nhìn sản phẩm (Product Vision)
**Demo 2: Survivor.io Roguelite** là trò chơi hành động sinh tồn thể loại **Bullet-Heaven / Horde Survival** góc nhìn top-down 3D. Người chơi chỉ cần điều khiển di chuyển (một tay / `WASD` / Virtual Joystick) để né tránh làn sóng hàng trăm kẻ địch tràn vào liên tục, trong khi hệ thống **Auto-Combat đa vũ khí** tự động ngắm bắn, càn quét quái, rơi ngọc XP và đẩy người chơi vào vòng lặp nâng cấp roguelite gây nghiện kéo dài **10 phút mỗi lượt chơi (Run)**.

Về mặt kỹ thuật, Demo 2 đóng vai trò **Reference Showcase cấp studio** cho `GameCoreFramework`: chứng minh cách vận hành **200+ thực thể đồng thời ở 60 FPS ổn định (0 B/frame GC steady-state)** bằng **1 vòng lặp `ITickable` tập trung**, `PoolLimitMode.RecycleOldest`, đóng băng gameplay bằng `ITimeService` mà không làm đứng UI/AutoSave, hàng đợi Popup theo độ ưu tiên (`IUIService.EnqueueAsync`), âm thanh chống rè (`CooldownSeconds` + `MaxPolyphony`), và lưu trữ Meta-Progression mã hóa AES-256 + nén GZip có khôi phục `.bak`.

### 1.2 Bốn trụ cột thiết kế (Core Pillars)
1. **One-Handed Mastery, Tactical Positioning**: Thao tác điều khiển tối giản (chỉ di chuyển), chiều sâu nằm ở chọn vị trí né Telegraph, gom quái vào vùng AoE, và dẫn hướng hút XP/Magnet đúng thời điểm.
2. **Escalating Power Fantasy & Synergy**: Người chơi bắt đầu với 1 vũ khí cơ bản (Kunai Lv.1) và kết thúc phút thứ 10 với 4 vũ khí tiến hóa (Evolution) càn quét cả màn hình cùng hàng chục VFX/số sát thương nhảy liên tục.
3. **Instant Visual Readability in Chaos**: Ngay cả khi có 200 quái và 150 đạn trên màn hình, người chơi vẫn nhận diện ngay trong `< 150ms` đâu là Hero, đâu là vùng đỏ Boss Slam, đâu là ngọc XP/Magnet.
4. **Zero-Allocation Framework Showcase**: Toàn bộ logic chiến đấu, AI, spatial grid, wave director và presenter đều là **Pure C#**, tách biệt hoàn toàn khỏi `MonoBehaviour`, tuân thủ tuyệt đối quy tắc hướng phụ thuộc của `GameCoreFramework`.

### 1.3 Vòng lặp lối chơi cốt lõi (Core & Meta Loop)

```mermaid
flowchart LR
    A["Lobby & Meta Talent Shop"] --> B["Bắt đầu Run (Wave 1)"]
    B --> C["Di chuyển & Né đòn (Auto-Combat)"]
    C --> D["Tiêu diệt Horde & Elite"]
    D --> E["Nhặt XP Gems / Magnet / Gold"]
    E --> F{"Đủ XP lên cấp?"}
    F -- "Có" --> G["ITimeService.SetPaused(true)"]
    G --> H["Popup 3 Thẻ Nâng Cấp / Tiến Hóa"]
    H --> C
    F -- "Chưa" --> I{"Mốc Boss Wave 3/6/10?"}
    I -- "Có" --> J["Boss Warning + BGM Cross-fade + Boss Fight"]
    J --> K{"Thắng Boss / Hết 10:00?"}
    K -- "Tiếp tục" --> C
    I -- "Chưa" --> L{"HP <= 0?"}
    L -- "Không" --> C
    L -- "Có (Defeat)" --> M["Run Summary + AutoSave Flush"]
    K -- "Wave 10 Clear (Victory)" --> M
    M --> A
```

### 1.4 Mục tiêu KPI hiệu năng & trải nghiệm
| Chỉ số | Mục tiêu thiết kế | Cơ chế bảo chứng |
| :--- | :--- | :--- |
| **Framerate ổn định** | `>= 60 FPS` với `200` quái + `150` đạn + `180` XP Gems | 1 `ITickable` tập trung + `SpatialHashGrid2D` O(1) + 0 `Rigidbody` |
| **Managed GC Alloc** | `0 B/frame` ở trạng thái chiến đấu ổn định | Pooling `RecycleOldest`, struct `IEvent`, cache string damage |
| **Nhịp Level-Up (Dopamine)** | 12–22 giây/lần (phút 0–3); 25–45 giây/lần (phút 4–10) | Công thức đường cong XP phi tuyến + Gem Merging |
| **Thời lượng 1 Run** | `10:00` (600 giây) qua 10 Wave, 3 mốc Boss | `WaveDirectorSystem` theo `ITimeService.GameplayElapsed` |

---

## Chương 2: Core Architecture & Module Mapping

### 2.1 Quy tắc Assembly & Dependency Direction
Theo kiến trúc bắt buộc của `GameCoreFramework`:
- Assembly tính năng `GameCore.Demo.SurvivorIO.asmdef` **chỉ được tham chiếu** `GameCore.Kernel`, `GameCore.Abstractions`, `UniTask`, và `Unity.TextMeshPro`.
- **Nghiêm cấm** tham chiếu trực tiếp `GameCore.UI`, `GameCore.Audio`, `GameCore.Storage`, `GameCore.Pooling`, `GameCore.Assets`, `GameCore.Scene` bên trong Domain/Simulation/Presenter.
- Chỉ lớp **Composition Root** (`SurvivorDemoBootstrapper : AppBootstrapper` hoặc `SurvivorSceneBootstrapper : SceneScopeBootstrapper`) và các `IModuleInstaller` trong assembly bootstrapper mới được khởi tạo concrete module installers (`UIModuleInstaller`, `PoolingModuleInstaller`, `StorageModuleInstaller`, `AudioModuleInstaller`, `AssetsModuleInstaller`, `SceneModuleInstaller`).
- **Zero Static God Class**: Mọi service được inject qua constructor thông qua `ServiceContainer`, kiểm tra vòng lặp phụ thuộc lúc khởi động bằng `container.Validate()`.

### 2.2 Mô phỏng tập trung 1 `ITickable` vs 200+ Thực thể
Thay vì gắn `Update()` lên 200 Enemy + 150 Bullet + 180 XP Gem (gây ~530 lần chuyển ngữ cảnh Native C++ → Managed C# mỗi frame và phá vỡ CPU cache), toàn bộ thực thể đều dùng **Data-Oriented Pure C# Buffers** do **1 lớp duy nhất `SurvivorSimulationSystem : ITickable, ILateTickable, IDisposable`** điều phối:
- Mỗi loại thực thể được lưu trong `List<TData>` phẳng (hoặc mảng cấu trúc `EnemyAgent[]`, `ProjectileAgent[]`, `PickupAgent[]`) với xóa phần tử theo kỹ thuật **Swap-Back O(1)** (đổi phần tử bị hủy với phần tử cuối danh sách rồi giảm `Count`).
- Prefab Unity của quái/đạn/ngọc chỉ giữ 1 component dumb view rất nhẹ (`SurvivorEnemyVisual : MonoBehaviour, IPoolable`) lưu cache `Transform`, `MeshRenderer`, `MaterialPropertyBlock` — **tuyệt đối không có `Update()`, `FixedUpdate()`, `Collider`, hay `Rigidbody`**.
- `Tick(float deltaTime)` luôn kẹp `float dt = Mathf.Min(deltaTime, 0.05f)` để chống xuyên vật thể khi lag spike.

### 2.3 Cách ly thời gian: `ITimeService` vs `IUnscaledTickable`
Hệ thống tách bạch hoàn toàn hai miền thời gian do `TickRunner` vận hành:

| Miền thời gian | Interface / API | Khi `_time.SetPaused(true)` | Hệ thống sử dụng trong Demo 2 |
| :--- | :--- | :--- | :--- |
| **Gameplay Scaled Time** | `ITickable`, `ITimeService.DeltaTime`, `GameplayElapsed`, `ScheduleAfter(..., useUnscaledTime: false)` | **Đóng băng hoàn toàn** (`DeltaTime = 0`, `Tick` bỏ qua) | `SurvivorSimulationSystem`, `WaveDirectorSystem`, `WeaponSystem`, `IPrefabPoolService.DespawnAfter`, Camera Trauma decay |
| **Real Unscaled Time** | `IUnscaledTickable`, `ITimeService.UnscaledDeltaTime`, `ScheduleAfter(..., useUnscaledTime: true)` | **Tiếp tục chạy mượt 100%** | `AutoSaveService` debounce timer, `CanvasGroupFadeTransition`, UI Popup animations, `AudioService` BGM cross-fade, Input `ESC` / `GoBackAsync` |

### 2.4 Kiến trúc tổng thể & `IModuleInstaller`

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

### 2.5 Bảng ánh xạ đầy đủ vào `GameCoreFramework`
| Module Framework | Interface / Class sử dụng | Vai trò cụ thể trong Demo 2 |
| :--- | :--- | :--- |
| **Kernel (DI & Lifecycle)** | `ServiceContainer`, `IModuleInstaller`, `AppBootstrapper`, `SceneScopeBootstrapper`, `ITickable`, `IUnscaledTickable`, `ILateTickable` | Nối dây toàn bộ feature không merge conflict; tự động dọn LIFO khi đổi scene |
| **Kernel (Time & State)** | `ITimeService`, `AsyncStateMachine`, `IState`, `ReactiveValue<T>`, `ReactiveList<T>` | Đóng băng gameplay khi mở Popup; quản lý luồng Lobby ↔ Run ↔ Summary; reactive HUD |
| **Kernel (EventBus)** | `IEventBus`, `IEvent` (`readonly struct`), `SubscriptionBag` | Phát sự kiện `LevelUpEvent`, `BossSpawnedEvent`, `EnemyKilledEvent`, `DamageDealtEvent` 0-GC |
| **Abstractions** | `IConfigRecord<TId>`, `IConfigRepository<TId, TConfig>`, `IVersionedData` | Tách biệt MasterData bất biến (Vũ khí, Quái, Wave) khỏi SaveData khả biến |
| **Pooling** | `IPrefabPoolService`, `IPoolable`, `PoolLimitMode.RecycleOldest`, `PrewarmAsync`, `RegisterSceneBoundGroup`, `DespawnAfter` | Giới hạn cứng RAM cho 200 quái, 150 đạn, 220 ngọc, 80 damage text, 60 VFX |
| **UI** | `IUIService`, `UIViewBase`, `UIPresenterBase<TView, TModel>`, `UILayer`, `ViewClosePolicy`, `IBackHandler`, `EnqueueAsync` | Multi-Canvas HUD + Priority Popup Queue (LevelUp `100` > BossChest `80` > BossWarning `50` > Milestone `20`) |
| **Audio** | `IAudioService`, `AudioLibrarySO`, `AudioClipEntry`, `AudioPlayOptions`, `AudioChannel` | Procedural SFX chống rè (`CooldownSeconds` + `MaxPolyphony`), BGM Cross-fade khi gặp Boss |
| **Storage** | `IStorageService`, `IAutoSaveService`, `StorageOptions.Secure`, `StorageOptions.Prefs`, `ISaveMigrator` | Lưu `SurvivorMetaSaveData` (AES-256 + GZip + `.bak`), nâng cấp schema v1 → v2, auto-flush khi Pause/Quit |
| **Assets & Scene** | `IAssetProvider`, `IAssetScope`, `ISceneLoader`, `SceneLoadRequest`, `SceneUnloadingEvent` | Tải sprite/icon theo vòng đời View (`UIPresenterBase.Assets`), tự động xả pool khi đổi scene |

---

## Chương 3: Arena Environment, Procedural Ground/Props, Lighting & Visual Readability Spec

### 3.1 Kích thước đấu trường & Địa hình Procedural
- **Kích thước Arena**: Hình vuông phẳng `120m x 120m` (tọa độ XZ từ `-60` đến `+60`).
- **Giới hạn di chuyển (Boundary Clamp)**:
  - **Soft Warning Zone**: Khi người chơi tiến vào dải `|x| > 54m` hoặc `|z| > 54m`, hàng rào năng lượng màu đỏ cam phát sáng dần (`alpha = InverseLerp(54, 58, maxCoord)`).
  - **Hard Clamp**: Tọa độ nhân vật bị kẹp chặt trong `[-58f, 58f]`, giữ vận tốc trượt dọc theo tường (`sliding clamp`) để không bị khựng khi đi chéo vào mép bản đồ.
- **Sàn đấu Procedural Tiled Grid**:
  - Sử dụng 1 mặt phẳng duy nhất hoặc lưới tile `3x3` tái định vị quanh camera với **Procedural World-Space Grid Shader** (hoặc Texture2D procedural 512×512 sinh lúc boot) có vạch chia ô `4m x 4m`, giúp mắt người chơi cảm nhận tốc độ di chuyển tức thì.
  - **Micro-Props phi va chạm (Visual Landmarks)**: Rải cố định `45` decal nứt đất, cọc mốc năng lượng, và mảng rêu/đá vụn theo deterministic seed (chỉ mang tính định hướng không gian, không cản đường di chuyển để tránh kẹt quái trong bullet-heaven).

### 3.2 Top-Down Camera & Trauma-Based Screen Shake
- **Góc nhìn**: Perspective Camera `FOV = 42°`, góc nghiêng cố định `Pitch = 58°`, `Yaw = 0°`.
- **Offset chuẩn**: `Vector3(0f, 22f, -12.5f)` so với vị trí Hero — bảo đảm tầm nhìn thấy trước hướng di chuyển trên màn hình `16:9` đạt `~28m` ngang và `~18m` dọc.
- **Follow Smoothing (`ILateTickable`)**:
  - Cập nhật trong `SurvivorSimulationSystem.LateTick(float dt)` dùng hàm giảm chấn mũ độc lập FPS:
  $$\vec{P}_{\text{cam}} = \text{Lerp}\left(\vec{P}_{\text{cam}},\ \vec{P}_{\text{hero}} + \vec{O}_{\text{cam}},\ 1 - e^{-10 \cdot \Delta t}\right) + \vec{S}_{\text{shake}}$$
- **Trauma Screen Shake**:
  - Biến `_trauma` nằm trong `[0, 1]`, giảm tuyến tính theo `ITimeService.DeltaTime`: `_trauma = Max(0, _trauma - 2.2f * dt)` (dừng rung ngay khi Pause!).
  - Biên độ rung theo bình phương trauma: `shake = _trauma * _trauma * MaxOffset (0.65m)` nhân Perlin Noise theo thời gian.
  - Mức trauma gợi ý: Player dính đòn (`+0.35`), Fireball nổ (`+0.12`), Boss Slam (`+0.65`), Screen-Clear Bomb (`+0.85`). Tắt hoàn toàn nếu người chơi tắt tùy chọn `ScreenShakeEnabled`.

### 3.3 Hero Rig & Visual Readability Hierarchy
Để 200+ đối tượng không biến màn hình thành "súp màu", bảng màu tuân thủ **Quy tắc 3 tầng Độ bão hòa & Độ sáng (Value/Saturation Budget)**:

| Tầng ưu tiên | Đối tượng | Tông màu (Hex / HSV) | Hình khối & Đường viền |
| :--- | :--- | :--- | :--- |
| **Tầng 0 (Nền)** | Sàn đấu & Props | Xám rêu tối `#1D2421` / lưới `#27312D` (Value 15–22%, Saturation < 18%) | Phẳng, không phản chiếu gắt, không đổ bóng nhiễu |
| **Tầng 1 (Horde)** | 5 loại Quái vật | Tông nóng/tối tương phản vừa: Swarmer `#58B347`, Charger `#E85D2A`, Spitter `#A64DFF`, Slime `#2CC9A8`, Boss `#C9182B` | Khác biệt rõ về kích thước (`0.8m` → `3.4m`) và hình khối (Cube, Prism, Diamond, Sphere, Titan) |
| **Tầng 2 (Hero & Pickups)** | Hero, XP, Magnet, Medkit | Hero Xanh Cyan sáng `#29B6F6` + vòng chân trắng; XP Xanh lá `#39FF6B` / Lam `#33C6FF` / Tím `#D966FF`; Gold `#FFD54F` | Vòng định hướng mũi tên quanh chân Hero + thanh HP mini dưới chân + vòng bán kính hút Magnet mờ |
| **Tầng 3 (Danger & Combat)** | Telegraph Ring, Đạn địch, VFX vũ khí | Đỏ phát sáng `#FF2A3B` (Telegraph), Hồng Neon `#FF33CC` (Đạn Spitter), Vàng/Trắng Emissive (Kunai/Lightning/Fireball) | Luôn render ở độ cao `y = 0.06m` (Decal) hoặc `y = 0.9m` (Projectile), ưu tiên đọc rõ đòn nguy hiểm nhất |

### 3.4 Hệ thống Ground Decals & Telegraph Rings
- **Boss Slam Telegraph**: Vòng tròn bán kính ngoài cố định bằng `R_impact = 5.5m` (viền đỏ đậm `#FF2A3B`), bên trong là đĩa đỏ mờ phóng to tuyến tính từ `0` đến `R_impact` theo tỉ lệ `elapsed / windupDuration`. Đúng khoảnh khắc đĩa trong chạm viền ngoài (`t = 1.0`), sát thương và VFX nổ kích hoạt.
- **Charger Line Telegraph**: Hình chữ nhật mũi tên đỏ kéo dài từ vị trí Charger theo hướng khóa mục tiêu (`length = 8.5m`, `width = 1.2m`) nhấp nháy trong `0.55s` trước khi lao.
- **Lighting**: 1 Directional Light duy nhất (`Rotation 55°, -35°, 0°`, cường độ `1.15`, đổ bóng mềm nhẹ chỉ cho Hero và Boss để tiết kiệm shadow drawcall; 200 quái nhỏ dùng **Blob Shadow Decal** phẳng dưới chân).

---

## Chương 4: Multi-Weapon Auto-Combat & Evolution System

### 4.1 Kiến trúc Pure-C# Weapon Controllers & MasterData
Toàn bộ 4 vũ khí và 4 bị động (Passives) được cấu hình bất biến qua `IConfigRepository<string, WeaponConfig>` và `IConfigRepository<string, PassiveConfig>`. Mỗi vũ khí trên nhân vật là 1 slot chạy controller pure-C# implement `IWeaponController`:

```csharp
public interface IWeaponController
{
    string WeaponId { get; }
    void Tick(float dt, in WeaponTickContext ctx, WeaponRuntimeSlot slot);
    void OnUpgraded(WeaponRuntimeSlot slot, WeaponLevelSpec newSpec);
    void Cleanup(IPrefabPoolService pool);
}
```

Người chơi sở hữu tối đa **4 Weapon Slots** và **4 Passive Slots** trong một Run. Bắt đầu Run luôn có sẵn `wpn_kunai` (Lv.1).

### 4.2 Công thức tính sát thương tổng quát (Damage Formula)
Mọi đòn đánh từ vũ khí đều tính toán nhất quán tại 1 hàm duy nhất `CombatMath.ComputeDamage(...)`:

$$\text{Dmg}_{\text{final}} = \max\left(1,\ \text{round}\left(\text{BaseDmg}_{L} \times (1 + M_{\text{metaATK}} + M_{\text{passiveATK}}) \times C_{\text{crit}}\right)\right)$$

- $\text{BaseDmg}_{L}$: Sát thương cơ bản ở cấp $L$ của vũ khí trong `WeaponConfig`.
- $M_{\text{metaATK}}$: Thưởng công từ Meta Talent `ATK` (`+5%` mỗi cấp, tối đa `+50%`).
- $M_{\text{passiveATK}}$: Thưởng công từ Passive `pas_hi_power_bullet` (`+12%` mỗi cấp, tối đa `+60%`).
- $C_{\text{crit}}$: Tỉ lệ chí mạng cơ bản `8%` (tăng thêm bởi Passive/Evo), hệ số chí mạng `1.75x`.
- **Cooldown thực tế**: $\text{CD}_{\text{eff}} = \max\left(0.08,\ \text{BaseCD}_{L} \times (1 - \min(0.55,\ M_{\text{cdr}}))\right)$.

### 4.3 Chi tiết 4 Vũ khí, Cân bằng Level 1–5 & Tiến hóa (Evolution)

#### 1. Auto-Aim Kunai (`wpn_kunai`) → Evo: **Spirit Shuriken** (`wpn_kunai_evo`)
- **Cơ chế**: Truy vấn `SpatialHashGrid2D` tìm kẻ địch gần Hero nhất trong tầm `15m`, bắn phi tiêu tốc độ cao (`26 m/s`), tự xoay theo hướng bay. Nếu có nhiều phi tiêu (`Count > 1`), bắn loạt nối tiếp cách nhau `0.06s` (burst) để tự chuyển mục tiêu khi quái đầu chết.
- **Passive ghép cặp (Synergy)**: `pas_koga_scroll` (**Koga Scroll** — `+10%` Tốc độ bắn & `+8%` XP Gain / cấp).
- **Hiệu ứng Tiến hóa**: Chuyển sang chế độ bắn liên thanh không ngừng (`CD = 0.11s`), xuyên 2 mục tiêu, phi tiêu ánh tím phát sáng, kèm crit bonus `+15%`.

| Cấp độ | Base Damage | Cooldown (s) | Số phi tiêu / loạt | Pierce | Tầm khóa (m) |
| :---: | :---: | :---: | :---: | :---: | :---: |
| **Lv.1** | 22 | 0.90 | 1 | 0 | 14.0 |
| **Lv.2** | 28 | 0.80 | 2 | 0 | 14.5 |
| **Lv.3** | 36 | 0.72 | 2 | 1 | 15.0 |
| **Lv.4** | 46 | 0.64 | 3 | 1 | 15.5 |
| **Lv.5** | 58 | 0.56 | 4 | 1 | 16.0 |
| **EVO (Lv.6)** | **48 (Liên thanh)** | **0.11** | **1 (Stream)** | **2** | **18.0** |

#### 2. Orbiting Sawblades (`wpn_sawblade`) → Evo: **Phantom Chakram** (`wpn_sawblade_evo`)
- **Cơ chế**: Sinh ra $N$ lưỡi cưa quay đều quanh tâm Hero ở bán kính `R`, tồn tại trong `Duration` giây rồi nghỉ `Cooldown` giây. Đẩy lùi quái nhẹ (`knockback = 2.8 m/s` trong `0.12s`) và dùng bảng `perEnemyHitCooldown = 0.35s` để tránh gây sát thương 60 lần/giây.
- **Passive ghép cặp**: `pas_exo_bracer` (**Exo-Bracer** — `+15%` Thời gian tồn tại & `+10%` Bán kính vũ khí / cấp).
- **Hiệu ứng Tiến hóa**: Quay **vĩnh viễn** (`Cooldown = 0`, 6 đĩa cưa xoay tốc độ `420°/s`), vòng bảo hộ tuyệt đối chống Swarmer áp sát.

| Cấp độ | Base Damage | Số lưỡi cưa | Bán kính (m) | Tốc độ góc (°/s) | Thời lượng / Nghỉ (s) |
| :---: | :---: | :---: | :---: | :---: | :---: |
| **Lv.1** | 16 | 2 | 2.6 | 210 | 3.5 / 2.2 |
| **Lv.2** | 21 | 3 | 2.8 | 235 | 4.0 / 2.0 |
| **Lv.3** | 27 | 3 | 3.1 | 260 | 4.5 / 1.8 |
| **Lv.4** | 34 | 4 | 3.4 | 290 | 5.0 / 1.5 |
| **Lv.5** | 42 | 5 | 3.7 | 320 | 5.5 / 1.2 |
| **EVO (Lv.6)** | **55** | **6** | **4.2** | **420** | **Vĩnh viễn (∞ / 0)** |

#### 3. Chain Lightning Strike (`wpn_lightning`) → Evo: **Thunderstorm Emitter** (`wpn_lightning_evo`)
- **Cơ chế**: Chọn ngẫu nhiên (ưu tiên Elite/Boss trong tầm `16m`) $K$ mục tiêu để giáng tia sét từ trên trời xuống (gây sát thương chính + AoE nhỏ `1.4m`), sau đó **nhảy chuỗi (Chain Jump)** sang `ChainCount` quái lân cận gần nhất trong bán kính `5.5m` (mỗi lần nhảy giảm `15%` sát thương, không nhảy trùng quái trong cùng 1 chuỗi).
- **Passive ghép cặp**: `pas_energy_cube` (**Energy Cube** — `-8%` Cooldown toàn bộ vũ khí / cấp).
- **Hiệu ứng Tiến hóa**: Giáng `4` cột sét lớn liên tiếp + để lại vùng nhiễu điện bán kính `2.4m` làm chậm quái `35%` trong `1.5s`.

| Cấp độ | Base Damage | Cooldown (s) | Số tia khởi đầu | Số lần nhảy (Chain) | Bán kính nhảy (m) |
| :---: | :---: | :---: | :---: | :---: | :---: |
| **Lv.1** | 45 | 2.8 | 1 | 2 | 5.0 |
| **Lv.2** | 60 | 2.5 | 2 | 2 | 5.2 |
| **Lv.3** | 78 | 2.2 | 2 | 3 | 5.5 |
| **Lv.4** | 98 | 1.9 | 3 | 3 | 5.8 |
| **Lv.5** | 125 | 1.6 | 3 | 4 | 6.2 |
| **EVO (Lv.6)** | **165** | **1.05** | **4 (+ Slow Field)** | **5** | **6.8** |

#### 4. Explosive Fireball AoE (`wpn_fireball`) → Evo: **Inferno Nova** (`wpn_fireball_evo`)
- **Cơ chế**: Phóng quả cầu lửa tốc độ trung bình (`13 m/s`) về hướng cụm quái dày đặc nhất (hoặc hướng đối diện Hero). Khi chạm quái hoặc đạt tầm `13m`, phát nổ gây sát thương vùng bán kính `BlastRadius` và để lại vùng cháy (`Burn DoT`: `25% BaseDmg/s` trong `2.5s`, tick mỗi `0.5s`).
- **Passive ghép cặp**: `pas_he_fuel` (**HE Fuel** — `+12%` Diện tích AoE & `+10%` Sát thương nổ / cấp).
- **Hiệu ứng Tiến hóa**: Bắn `3` cầu lửa khổng lồ xếp hình quạt, mỗi vụ nổ tách thêm `3` tàn lửa con phát nổ nối tiếp sau `0.3s`.

| Cấp độ | Base Damage | Cooldown (s) | Số cầu lửa | Blast Radius (m) | Burn DoT (/0.5s) |
| :---: | :---: | :---: | :---: | :---: | :---: |
| **Lv.1** | 40 | 3.0 | 1 | 2.5 | 6 |
| **Lv.2** | 54 | 2.8 | 1 | 2.9 | 9 |
| **Lv.3** | 70 | 2.6 | 2 | 3.2 | 12 |
| **Lv.4** | 90 | 2.4 | 2 | 3.6 | 16 |
| **Lv.5** | 115 | 2.1 | 3 | 4.0 | 22 |
| **EVO (Lv.6)** | **160 (+3 Cluster)** | **1.7** | **3** | **5.0** | **34** |

### 4.4 Data Schema C# (MasterData Read-Only)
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
    public long TotalDamageDealt; // Dùng hiển thị biểu đồ DPS ở Run Summary
}
```

---

## Chương 5: Horde AI, Spatial Separation & 5 Enemy Archetypes

### 5.1 Năm chủng loại kẻ địch (5 Enemy Archetypes)
Mỗi chủng loại được khai báo qua `EnemyArchetypeConfig : IConfigRecord<string>` và scale theo thời gian sống sót $t$ (tính bằng phút):
$$\text{HP}(t) = \text{BaseHP} \times \left(1 + 0.32 \cdot t + 0.045 \cdot t^2\right), \quad \text{Dmg}(t) = \text{BaseDmg} \times (1 + 0.14 \cdot t)$$

| Archetype ID | Tên hiển thị | Base HP | Speed (m/s) | Base Contact Dmg | Bán kính (m) | XP / Gold | Hành vi AI & Telegraph |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| `enemy_swarmer` | **Swarmer** | 32 | 3.8 | 8 | 0.45 | 10 XP / 0–1 G | Bám đuổi trực diện theo đàn lớn, nhẹ dễ bị đẩy lùi |
| `enemy_charger` | **Fast Charger** | 85 | 3.4 / **11.5** | 16 | 0.55 | 35 XP / 2 G | Đến cự ly `7.0m` dừng lại, hiện **đường đỏ Telegraph `0.55s`**, lao thẳng `0.45s`, hồi sức `1.8s` |
| `enemy_spitter` | **Ranged Spitter** | 65 | 2.9 | 10 (Đạn: 14) | 0.50 | 35 XP / 2 G | Giữ khoảng cách `9–12m`; cứ `2.6s` gồng `0.4s` bắn cầu axit tím (`6.5 m/s`, sống `4s`) |
| `enemy_splitter` | **Splitter Slime** | 140 | 2.4 | 15 | 0.72 | 35 XP / 3 G | Chậm, máu dày; khi chết tách làm **2 Mini-Slime** (`45% HP`, `1.25x Speed`, bất tử `0.2s` lúc vừa tách) |
| `enemy_boss` | **Iron Behemoth (Boss)** | 2,400 | 3.2 | 28 (Slam: 42) | 1.65 | 150 XP x3 + Chest | Máy trạng thái 3 pha: Đuổi → **Red Telegraph AoE Slam** (`r=5.5m`, gồng `1.1s`) → Bắn vòng 12 đạn; dưới `40% HP` vào Enrage (`+25%` tốc độ & tần suất skill) |

### 5.2 Thuật toán Spatial Hash Grid O(1) & Chống chồng chập (Soft Separation)
Một lỗi kinh điển của game Horde là 150 con quái cùng chạy thẳng vào tọa độ Hero nên chỉ sau 5 giây sẽ **chồng khít thành 1 điểm duy nhất**. Trong Demo 2, `SpatialHashGrid2D` (thuần C#, **0 GC**) giải quyết triệt để vấn đề này đồng thời phục vụ toàn bộ truy vấn chiến đấu:

- **Cấu trúc dữ liệu Zero-GC**:
  - Kích thước ô: `CellSize = 2.5f` mét. Với đấu trường `120m x 120m`, lưới cố định gồm `48 x 48 = 2,304` ô (`int[] _cellHead = new int[2304]`, `int[] _nextEnemy = new int[MAX_ENEMIES]`).
  - Đầu mỗi frame `Tick`: `Array.Fill(_cellHead, -1)` (mất `< 0.01ms`), sau đó chèn từng quái còn sống vào linked-list chỉ số mảng trong ô `(cx, cz)` tương ứng — **tốn O(N) và 0 byte cấp phát bộ nhớ**.
- **Soft Separation Force**:
  - Với mỗi quái $i$, chỉ duyệt **9 ô lân cận** `(cx-1..cx+1, cz-1..cz+1)` và xét tối đa `K_max = 10` láng giềng gần nhất để đảm bảo độ phức tạp $O(N \cdot K_{\max})$ tuyệt đối.
  - Nếu khoảng cách bình phương $d^2 < (r_i + r_j)^2$ và $d > 0.0001$:
    $$\vec{F}_{\text{sep}}(i) = \sum_{j \in \mathcal{N}(i)} \frac{\vec{P}_i - \vec{P}_j}{d} \cdot \left(r_i + r_j - d\right) \cdot w_{\text{sep}}$$
    với $w_{\text{sep}} = 4.5$ (riêng Boss có trọng số bị đẩy bằng `0.05` để quái nhỏ dạt ra nhường đường cho Boss).
  - Vận tốc cuối cùng của quái $i$:
    $$\vec{V}_i = \text{ClampMagnitude}\left(\hat{D}_{\text{toHero}} \cdot v_i + \vec{F}_{\text{sep}}(i),\ v_i \cdot 1.35\right) + \vec{V}_{\text{knockback}}$$
- **Lợi ích kép của `SpatialHashGrid2D`**:
  1. **Kunai Auto-Aim**: Mở rộng tìm kiếm theo vòng ô đồng tâm quanh Hero (dừng ngay ở vòng đầu tiên có quái).
  2. **Fireball AoE & Chain Lightning**: Chỉ kiểm tra các ô giao với hình tròn bán kính `R`, nhanh gấp `15–25x` so với duyệt toàn mảng `200` quái.
  3. **Projectile / Sawblade / Player Contact**: Thay thế hoàn toàn hệ thống Unity Physics (0 `Collider`, 0 `Physics.Simulate` overhead).

### 5.3 Máy trạng thái AI Boss (`BossBehaviorController`)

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

## Chương 6: Wave Director, Pickups & Field Interactables

### 6.1 Lịch trình Wave 10 phút (`WaveDirectorSystem`)
`WaveDirectorSystem` đọc cấu hình từ `IConfigRepository<int, WaveConfig>` theo `ITimeService.GameplayElapsed`. Khi chuyển Wave, phát `SurvivorWaveStartedEvent(waveNumber, isBossWave)` lên `IEventBus`.

| Wave | Thời gian | Chu kỳ Spawn (s) | Giới hạn Active | Tỉ lệ thành phần (Sw / Ch / Sp / Sl) | Sự kiện đặc biệt (Elite / Boss) |
| :---: | :---: | :---: | :---: | :---: | :--- |
| **1** | 00:00–01:00 | 1.10 | 35 | 100 / 0 / 0 / 0 | Mở màn nhẹ nhàng, làm quen di chuyển & Level-Up |
| **2** | 01:00–02:00 | 0.85 | 55 | 80 / 20 / 0 / 0 | Xuất hiện **Fast Charger** + 1 Supply Crate |
| **3** | 02:00–03:00 | 0.75 | 70 | 65 / 20 / 15 / 0 | **BOSS WAVE 1 (02:30)**: Mini-Boss `Iron Behemoth` (HP `1.0x`) + BGM Cross-fade |
| **4** | 03:00–04:00 | 0.62 | 90 | 55 / 20 / 15 / 10 | Xuất hiện **Splitter Slime** + chuyển BGM nhịp nhanh |
| **5** | 04:00–05:00 | 0.50 | 115 | 45 / 25 / 15 / 15 | **Swarm Rush** (04:30): 35 Swarmer bao vây vòng tròn bán kính `16m` |
| **6** | 05:00–06:00 | 0.45 | 130 | 40 / 25 / 20 / 15 | **BOSS WAVE 2 (05:30)**: Boss `Crimson Behemoth` (HP `2.4x`) + Elite Charger |
| **7** | 06:00–07:00 | 0.38 | 150 | 35 / 25 / 20 / 20 | Xuất hiện Elite Slime (kích thước `1.4x`, HP `3.5x`, rơi Gold + Large XP) |
| **8** | 07:00–08:00 | 0.32 | 170 | 30 / 30 / 20 / 20 | **Double Swarm Rush** (07:20) + 2 Elite Spitter |
| **9** | 08:00–09:00 | 0.28 | 190 | 30 / 25 / 25 / 20 | Cao trào áp lực gần đạt giới hạn pool `200` |
| **10** | 09:00–10:00 | 0.35 | 200 | 25 / 25 / 25 / 25 | **FINAL BOSS (09:15)**: `Overlord Titan` (HP `4.8x`). Hạ gục = **VICTORY!** |

### 6.2 Hình học sinh quái (Spawn Ring Geometry)
- Quái luôn spawn trên vành khuyên ngoài khung hình camera: bán kính $R_{\text{spawn}} \in [17\text{m}, 22\text{m}]$ quanh vị trí Hero hiện tại, góc $\theta \sim \text{Uniform}(0, 2\pi)$.
- Nếu điểm spawn nằm ngoài giới hạn Arena `[-56, 56]`, góc $\theta$ được phản xạ ngược qua tâm đấu trường `(0, 0)` để bảo đảm quái không bao giờ sinh ngay cạnh người chơi khi người chơi ép góc tường (luôn giữ khoảng cách tối thiểu `>= 14m`).

### 6.3 Vật phẩm rơi (Pickups) & Vật thể tương tác (Field Interactables)
| Loại vật phẩm | Mã / Màu sắc | Hiệu ứng cụ thể | Cơ chế hút & Giới hạn Pool |
| :--- | :--- | :--- | :--- |
| **XP Gem — Small** | `gem_sm` (Xanh lá `#39FF6B`) | `+10 XP` (nhân hệ số Passive/Meta) | Hút khi trong bán kính `MagnetRadius` (`2.8m` cơ bản); Pool chung `maxSize = 220`, `RecycleOldest` |
| **XP Gem — Medium** | `gem_md` (Xanh lam `#33C6FF`) | `+35 XP` | Rơi từ Charger, Spitter, Splitter Slime |
| **XP Gem — Large** | `gem_lg` (Tím/Vàng `#D966FF`) | `+150 XP` | Rơi từ Elite, Boss, hoặc từ thuật toán **Gem Merging** |
| **Gold Coin** | `pickup_gold` (Vàng `#FFD54F`) | `+5` hoặc `+25` Gold × `(1 + MetaGreed)` | Hút cùng bán kính Magnet; gọi `IAutoSaveService.MarkDirty` |
| **Magnet Orb** | `item_magnet` (Xanh điện xoay) | Kích hoạt **Global Sweep**: hút toàn bộ XP Gem & Gold đang có trên đấu trường với vận tốc tăng tốc `12 → 34 m/s` | Rơi từ Supply Crate (`30%`) hoặc Elite (`20%`) |
| **Medkit Heal** | `item_medkit` (Hộp trắng chữ thập đỏ) | Hồi ngay `35% MaxHP` + hiện số xanh lá `+HP` | Rơi từ Supply Crate (`35%`) hoặc quái (`0.6%` khi HP < 70%) |
| **Screen-Clear Bomb** | `item_bomb` (Lựu đạn đỏ nhấp nháy) | Gây `9,999` sát thương chuẩn cho toàn bộ quái thường trong `26m` và `15% MaxHP` lên Boss + Flash trắng + Shockwave | Rơi từ Supply Crate (`20%`), tối đa `2` quả tồn tại đồng thời |
| **Supply Crate** | `prop_crate` (Thùng gỗ viền sáng) | Spawn mỗi `35s` ở bán kính `12–22m`; nhận `1` hit bất kỳ từ vũ khí để vỡ và rơi 1 trong 4 vật phẩm đặc biệt | Không cản đường đi, hiển thị mũi tên chỉ hướng ngoài rìa màn hình nếu cách Hero `< 28m` |

- **Cơ chế XP Gem Merging (Chống mất XP khi chạm trần Pool)**: Khi số XP Gem đang kích hoạt vượt `160` viên, `SurvivorSimulationSystem` gom `10` viên `gem_sm` nằm xa Hero nhất (`dist > 15m`) thành `1` viên `gem_lg` (tổng XP bảo toàn 100%) tại tâm cụm, giúp `RecycleOldest` ở ngưỡng `220` hầu như không bao giờ phải hủy XP chưa nhặt.

---

## Chương 7: Roguelite Progression, Level-Up Synergy & Priority Popup Queue

### 7.1 Công thức Đường cong Kinh nghiệm (XP Curve)
Lượng XP cần để lên từ cấp $L$ lên $L+1$:
$$\text{XP}_{\text{req}}(L) = \left\lfloor 15 + 10 \cdot (L - 1) + 2.2 \cdot (L - 1)^{1.65} \right\rfloor$$

| Cấp độ ($L \to L+1$) | XP yêu cầu | Tổng XP tích lũy | Thời gian kỳ vọng | Ý nghĩa nhịp độ |
| :---: | :---: | :---: | :---: | :--- |
| **1 → 2** | 15 | 15 | ~00:12 | Level-up cực nhanh tạo ấn tượng đầu tiên |
| **2 → 3** | 27 | 42 | ~00:26 | Mở khóa vũ khí thứ 2 |
| **5 → 6** | 76 | 242 | ~01:20 | Bắt đầu hình thành build 3 vũ khí |
| **10 → 11** | 187 | 920 | ~03:05 | Đủ sức đối đầu Boss Wave 1 |
| **15 → 16** | 328 | 2,265 | ~05:15 | Mở khóa **Evolution đầu tiên** |
| **20 → 21** | 494 | 4,380 | ~07:45 | Đạt 2–3 Evolution càn quét cuối game |

### 7.2 Thuật toán bốc 3 thẻ nâng cấp (Weighted Synergy Draft)
Mỗi lần Level-Up, `UpgradeDraftService` sinh ra tối đa **3 thẻ không trùng lặp** dựa trên trạng thái hiện tại của `SurvivorRunState`:
1. **Lọc hợp lệ (Eligibility Filter)**:
   - Không hiển thị vũ khí mới nếu đã đủ `4/4` Weapon Slots; không hiển thị Passive mới nếu đã đủ `4/4` Passive Slots.
   - Loại bỏ mọi thẻ đã đạt `MaxLevel (Lv.5)` (trừ Evolution) và các thẻ nằm trong danh sách `BanishedIds` của Run hiện tại.
   - Một thẻ **Evolution** chỉ hợp lệ khi `Weapon.Level == 5` **và** `HasPassive(Weapon.SynergyPassiveId)`.
2. **Trọng số ưu tiên (Weights)**:
   - Thẻ **Evolution**: trọng số `5.0x` (đảm bảo người chơi sớm nhận phần thưởng Synergy).
   - Nâng cấp Vũ khí/Passive **đang sở hữu**: trọng số `2.2x`.
   - Passive ghép cặp cho một Vũ khí đang có cấp `>= 3`: trọng số `2.0x` (gắn nhãn HUD `"EVO SYNERGY"`).
   - Vũ khí/Passive mới hoàn toàn: trọng số `1.0x`.
3. **Thao tác trong Popup**:
   - **Reroll** (`2` lượt miễn phí/Run, sau đó tốn `30 Gold`): Bốc lại 3 thẻ mới, ưu tiên loại trừ 3 ID đang hiển thị nếu tập hợp lệ còn `>= 3`.
   - **Banish** (`2` lượt/Run): Chuyển sang chế độ chọn 1 thẻ để xóa vĩnh viễn khỏi bể bốc của Run hiện tại và ngay lập tức thay thế thẻ đó.
   - **Fallback khi Max toàn bộ Build**: Tự động đưa vào 2 thẻ vô hạn: `Gold Pouch (+50 Gold)` và `Emergency Roast (+30% MaxHP Heal)` để Popup không bao giờ trống.

### 7.3 Cơ chế Đóng băng Gameplay & Priority Popup Queue (`IUIService.EnqueueAsync`)
Để chống lỗi ghi đè trạng thái tạm dừng khi nhiều Popup mở/đóng nối tiếp nhau, Demo 2 sử dụng **`PauseCoordinator`** với tập khóa `HashSet<PauseReason>` (`LevelUpPopup`, `BossChestPopup`, `PauseModal`, `RunEnd`): `ITimeService.SetPaused(true)` khi `_locks.Count > 0` và chỉ mở lại `SetPaused(false)` khi `_locks.Count == 0`.

Hệ thống tận dụng nguyên bản hàng đợi ưu tiên của `IUIService.EnqueueAsync<TView>(model, priority)`:

| Priority | View Class | Chặn Pause? | Điều kiện kích hoạt |
| :---: | :--- | :---: | :--- |
| **`100`** | `SurvivorUpgradePopupView` | Có (`PauseReason.LevelUpPopup`) | Mỗi lần đạt ngưỡng `Xp >= XpToNext` |
| **`80`** | `BossChestPopupView` | Có (`PauseReason.BossChestPopup`) | Nhặt rương rơi ra sau khi hạ Boss (tự động ưu tiên Evolution) |
| **`50`** | `BossWarningBannerView` | Không (hoặc slow-mo `0.25x` trong `1.6s`) | Bắt đầu Boss Wave 3, 6, 10 |
| **`20`** | `MetaMilestoneToastView` | Không | Đạt kỷ lục Kills mới / mở khóa mốc Meta lần đầu |

```mermaid
sequenceDiagram
    participant Sim as SurvivorSimulationSystem
    participant Time as ITimeService
    participant UI as IUIService (Priority Queue)
    participant Audio as IAudioService

    Note over Sim: Trong cùng 1 tick: Hero vừa lên cấp vừa chạm mốc Wave 3 (Boss) & Milestone 100 Kills
    Sim->>UI: EnqueueAsync(MetaMilestoneToastView, priority: 20)
    Sim->>UI: EnqueueAsync(BossWarningBannerView, priority: 50)
    Sim->>UI: EnqueueAsync(SurvivorUpgradePopupView, priority: 100)

    UI->>UI: Sắp xếp hàng đợi giảm dần: [100] -> [50] -> [20]
    UI->>Time: PauseCoordinator.Acquire(LevelUpPopup) -> SetPaused(true)
    Note over Sim,Time: Toàn bộ quái, đạn, wave timer, DespawnAfter ĐÓNG BĂNG
    Note over UI,Audio: UI Fade & Audio vẫn chạy mượt qua IUnscaledTickable

    UI-->>UI: Người chơi chọn 1 trong 3 thẻ nâng cấp
    UI->>Time: PauseCoordinator.Release(LevelUpPopup) -> SetPaused(false)
    UI->>UI: Tự động bung phần tử kế tiếp [50] BossWarningBannerView
    UI->>Audio: PlayMusicAsync("bgm_boss", crossFadeSeconds: 0.8f)
    UI-->>UI: Banner tự ẩn sau 1.8s -> Tự động hiện [20] MetaMilestoneToastView
```

---

## Chương 8: Multi-Canvas MVP UI & HUD Spec

### 8.1 Phân tầng Multi-Canvas & `ViewClosePolicy`
Sử dụng `UIRootConfig.LandscapeOverlay` (`1920x1080`, `MatchWidthOrHeight = 0.5f`) với các Canvas độc lập theo `UILayer` để thay đổi số trên HUD không kéo theo Rebuild lưới của Popup:

| View Class | `UILayer` | `ViewClosePolicy` | `IsSceneBound` | `IBackHandler` | Vai trò & Ghi chú tối ưu |
| :--- | :---: | :---: | :---: | :---: | :--- |
| `SurvivorLobbyView` | `Screen` | `HideAndCache` | `false` | Không | Màn hình chính: Nút Play, nút Talents, kỷ lục Best Kills/Wave |
| `SurvivorHudView` | `Screen` | **`CanvasToggle`** | `true` | Không | HUD chiến đấu mở suốt trận; `CanvasToggle` tránh spike LayoutRebuild |
| `SurvivorUpgradePopupView` | `Popup` | `HideAndCache` | `true` | **Có** (chặn đóng) | 3 thẻ nâng cấp + Reroll + Banish; tiêu thụ `Back` để không mất lượt nâng cấp |
| `BossChestPopupView` | `Popup` | `HideAndCache` | `true` | **Có** | Mở thưởng tiến hóa sau Boss |
| `PauseSettingsModalView` | `Popup` | `HideAndCache` | `true` | **Có** (Resume) | Resume, Volume sliders (`Music`/`Sfx`/`Ui`), toggle DamageText & Shake, Quit |
| `MetaTalentShopView` | `Popup` | `DestroyAndRelease` | `false` | **Có** (Close) | Cửa hàng nâng cấp 5 Talent vĩnh viễn ở Lobby; xả RAM icon qua `Assets` khi đóng |
| `RunSummaryView` | `Popup` | `HideAndCache` | `true` | **Có** | Tổng kết Victory/Defeat, biểu đồ DPS 4 vũ khí, Gold nhận được, Replay/Lobby |
| `BossWarningBannerView` | `Toast` | `HideAndCache` | `true` | Không | Dải cảnh báo đỏ chớp nháy `"WARNING: BOSS APPROACHING"` |
| `MetaMilestoneToastView` | `Toast` | `HideAndCache` | `false` | Không | Thông báo thành tựu trượt góc trên phải |

### 8.2 Quy chuẩn MVP + Reactive Binding
- **Dumb View (`UIViewBase`)**: Chỉ giữ tham chiếu `TMP_Text`, `Image`, `Slider`, `Button`, cung cấp các hàm `RenderHp(int hp, int maxHp)`, `RenderXp(int xp, int next, int lv)` và phát `event Action` thuần C# khi nút được bấm. **Không chứa logic tính toán, không gọi `ServiceContainer`**.
- **Pure C# Presenter (`UIPresenterBase<TView, TModel>`)**: Nhận services qua constructor khi đăng ký `ui.RegisterPresenterFactory<TView>(...)`. Toàn bộ đăng ký `ReactiveValue<T>.Subscribe(...)` và `IEventBus.Subscribe<T>(...)` được đưa vào `Subscriptions` (`SubscriptionBag`), còn sprite icon thẻ tải qua `Assets.LoadAsync<Sprite>(key, ViewToken)` — tự động giải phóng 100% khi View đóng.

### 8.3 Bố cục HUD (`SurvivorHudView`)
1. **Top Edge**: Thanh **XP Progress Bar** chạy full chiều ngang (màu Xanh Cyan ánh vàng khi gần đầy), badge `LV. XX` bên trái.
2. **Top Center**: Đồng hồ sinh tồn `MM:SS` cỡ lớn + phụ đề `WAVE X / 10`.
3. **Top Right**: Bộ đếm **Kills** (biểu tượng sọ), **Gold** (đồng xu vàng), và nút **Pause (`||`)**.
4. **Top-Below Timer (Dynamic)**: **Boss HP Bar** màu đỏ sẫm có tên Boss, trượt xuống khi nhận `BossSpawnedEvent` và ẩn khi nhận `BossDefeatedEvent`.
5. **Bottom Left**: Hai hàng icon nhỏ gọn hiển thị `4 Weapon Slots` (trên) và `4 Passive Slots` (dưới) với 5 chấm sao cấp độ; khung đổi sang viền vàng rực khi vũ khí đã Tiến hóa.

### 8.4 Hệ thống Floating Damage Numbers (Zero-GC Pooled)
- Render trên Canvas riêng (`UILayer.Background` hoặc `WorldSpaceOverlay` tắt `GraphicRaycaster` để giảm raycast cost bằng `0`).
- Quản lý bởi `IPrefabPoolService` với `maxSize = 80`, `PoolLimitMode.RecycleOldest`, nhóm `"BattleVFX"`.
- **Chống cấp phát chuỗi (0 B GC)**:
  - Pre-cache mảng `string[1000]` cho các số nguyên `0..999` lúc khởi tạo; số `>= 1000` dùng `TMP_Text.SetText("{0:1}K", value * 0.001f)` (API zero-alloc của TextMeshPro).
- **Mã màu rõ ràng**:
  - Sát thương thường: Trắng (`#FFFFFF`, scale `0.9x`).
  - Chí mạng (Crit): Vàng cam (`#FFCC00`, scale `1.35x`, nảy pop-in).
  - Thiêu đốt (Burn DoT): Cam đậm (`#FF7043`, scale `0.75x`).
  - Hero nhận sát thương: Đỏ (`#FF3B30`, scale `1.2x`).
  - Hồi máu (Medkit/Upgrade): Xanh lá (`#4CD964`, tiền tố `+`).

---

## Chương 9: Anti-Spam Audio & Pooled VFX Pipeline

### 9.1 Procedural WAV SFX Fallback & `AudioLibrarySO`
Để Demo 2 có thể chạy ngay lập tức không cần file âm thanh ngoài nhưng vẫn sẵn sàng thay thế bằng clip thật từ Addressables, `AudioLibrarySO` hỗ trợ cả `DirectClip` (sinh procedural waveform `AudioClip.Create` lúc boot với dạng sóng Sine/Square/Noise envelope) lẫn `AssetKey` qua `IAssetProvider`, đồng thời định tuyến đúng `AudioMixerGroup` qua `AudioLibrarySO.ChannelMixers` (`Music`, `Sfx`, `Ui`).

### 9.2 Chuyển nhạc nền mượt (BGM Cross-fade)
- **Lobby**: `_audio.PlayMusicAsync("bgm_lobby", crossFadeSeconds: 0.6f, volume: 0.65f, ct)`
- **Wave 1–3**: `_audio.PlayMusicAsync("bgm_arena_main", crossFadeSeconds: 0.8f, volume: 0.70f, ct)`
- **Boss Wave 3/6/10**: Khi nhận `BossSpawnedEvent`, gọi `_audio.PlayMusicAsync("bgm_boss", crossFadeSeconds: 0.8f, volume: 0.80f, ct)`. Khi Boss bị tiêu diệt (`BossDefeatedEvent`), cross-fade trở lại `"bgm_arena_intense"` (`crossFadeSeconds: 1.0f`).
- Toàn bộ nhạc và SFX tự động pause/resume khi ứng dụng xuống nền nhờ tích hợp sẵn `AppBootstrapper.OnPauseChanged` trong `AudioService`.

### 9.3 Chính sách Anti-Spam Audio (`CooldownSeconds` + `MaxPolyphony`)
Khi người chơi kích hoạt **Screen-Clear Bomb** hoặc **Inferno Nova** tiêu diệt **30–60 quái trong cùng 1 frame**, nếu phát 60 `AudioSource` đồng thời sẽ gây méo tiếng (clipping) và tụt FPS. `IAudioService` chặn cứng bằng `CooldownSeconds` và `MaxPolyphony` cho từng clip:

| Clip Key | `AudioChannel` | `CooldownSeconds` | `MaxPolyphony` | `PitchVariance` | `DefaultVolume` | Ghi chú kỹ thuật |
| :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| `sfx_kunai_throw` | `Sfx` | `0.06` | `4` | `0.10` | `0.28` | Ngăn rè khi Evo Spirit Shuriken bắn `9 phát/s` |
| `sfx_enemy_hit` | `Sfx` | `0.04` | `4` | `0.12` | `0.22` | Chỉ phát trên đòn trúng ưu tiên; không quá 4 voice |
| `sfx_enemy_death` | `Sfx` | `0.05` | `4` | `0.16` | `0.30` | 30 quái chết 1 frame → chỉ phát tối đa 1–2 tiếng pop dày |
| `sfx_lightning` | `Sfx` | `0.12` | `3` | `0.08` | `0.42` | Âm thanh giòn cao tần, giới hạn 3 voice chồng |
| `sfx_fireball_boom` | `Sfx` | `0.10` | `3` | `0.09` | `0.48` | Bass nổ trầm, tránh cộng hưởng quá ngưỡng 0 dBFS |
| `sfx_xp_pickup` | `Sfx` | `0.035` | `5` | `0.0` (Rising!) | `0.25` | Pitch tăng dần theo combo nhặt liên tiếp (`1.0 → 1.45`) khi hút Magnet |
| `sfx_bomb_blast` | `Sfx` | `0.40` | `1` | `0.0` | `0.75` | Độc quyền 1 voice |
| `sfx_boss_siren` | `Ui` | `1.00` | `1` | `0.0` | `0.65` | Phát song song với `BossWarningBannerView` |
| `sfx_levelup` | `Ui` | `0.15` | `2` | `0.0` | `0.60` | Phát kể cả khi gameplay đang Pause |

### 9.4 Pooled VFX Pipeline & Spread Prewarm
- **Đăng ký tự dọn theo Scene**: Gọi `_pool.RegisterSceneBoundGroup("BattleVFX")`, `"BattleEnemies"`, `"BattleProjectiles"`, `"BattlePickups"` lúc vào Run — toàn bộ pool tự động xả sạch khi `SceneUnloadingEvent` phát ra.
- **Spread Prewarm không giật khung hình**: Trong màn hình loading vào đấu trường, chạy song song `PrewarmAsync(key, count, group, maxSize, PoolLimitMode.RecycleOldest, itemsPerFrame: 4, ct)` để tránh frame spike > 16ms.
- **Hit Flash không tạo bản sao Material**: Mọi `SurvivorEnemyVisual` dùng 1 `MaterialPropertyBlock` dùng chung để đổi `_FlashAmount` (`1.0 → 0.0` trong `0.09s`), bảo toàn 100% SRP Batcher / GPU Instancing.

| VFX Key | `maxSize` | `PoolLimitMode` | `DespawnAfter` (s) | Mô tả trực quan |
| :--- | :---: | :---: | :---: | :--- |
| `vfx_hit_spark` | 50 | `RecycleOldest` | 0.22 | Tia lóe nhỏ tại điểm trúng đạn |
| `vfx_enemy_death` | 45 | `RecycleOldest` | 0.35 | Vòng hạt nổ theo màu của chủng loại quái |
| `vfx_lightning_arc` | 24 | `RecycleOldest` | 0.18 | `LineRenderer` gãy khúc 6 đoạn từ trời xuống & nối chuỗi Chain |
| `vfx_fireball_ring` | 18 | `RecycleOldest` | 0.45 | Vòng lửa mở rộng đúng bán kính `BlastRadius` + vùng Burn Decal |
| `vfx_boss_slam` | 4 | `RecycleOldest` | 0.65 | Sóng xung kích đất nứt bán kính `5.5m` |
| `vfx_levelup_pillar` | 2 | `RecycleOldest` | 0.80 | Cột sáng vàng xanh bùng lên quanh Hero |

---

## Chương 10: Meta-Progression Persistence & Save Migration

### 10.1 Schema `SurvivorMetaSaveData` (`IVersionedData`)
Toàn bộ tiến trình lâu dài của người chơi được lưu trong 1 POCO thuần `[Serializable]` implement `IVersionedData`, tách biệt hoàn toàn khỏi MasterData:

```csharp
[Serializable]
public sealed class SurvivorMetaSaveData : IVersionedData
{
    public int SchemaVersion { get; set; } = 2;

    // Thành tích & Tài nguyên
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

    // Danh sách ID Milestone đã nhận thưởng
    public List<string> ClaimedMilestoneIds = new();
}
```

### 10.2 Bảng cân bằng 5 Permanent Talent Upgrades
Công thức giá nâng cấp từ cấp $k$ lên $k+1$ ($k \in [0, 9]$):
$$\text{Cost}(k) = \left\lfloor \text{BaseCost} \times 1.45^{k} \right\rfloor$$

| Talent | Base Cost | Giá Lv.1 → Lv.10 | Hiệu ứng mỗi cấp | Tổng tối đa (Lv.10) |
| :--- | :---: | :---: | :---: | :---: |
| **ATK (`AtkTalentLevel`)** | 100 G | 100 → 2,835 G | `+5%` Sát thương mọi vũ khí | `+50%` ATK |
| **HP (`HpTalentLevel`)** | 80 G | 80 → 2,268 G | `+12` Máu tối đa khởi đầu | `+120` MaxHP (220 HP) |
| **Speed (`SpeedTalentLevel`)** | 100 G | 100 → 2,835 G | `+3%` Tốc độ di chuyển | `+30%` MoveSpeed |
| **Magnet (`MagnetTalentLevel`)** | 70 G | 70 → 1,984 G | `+10%` Bán kính hút XP/Gold | `+100%` Magnet (`5.6m`) |
| **Greed (`GreedTalentLevel`)** | 120 G | 120 → 3,402 G | `+8%` Vàng nhận từ Coin & Boss | `+80%` Gold Gain |

### 10.3 Pipeline Bảo mật, Sao lưu & Tự phục hồi (`.tmp` → `.bak` → `.corrupt`)
- **Tùy chọn lưu Meta**: `StorageOptions.Secure(subFolder: "Survivor_Meta", compress: true)` thiết lập đầy đủ 3 trục:
  1. **Serializer**: `NewtonsoftJsonSerializer` (`StorageFormat.Json`).
  2. **Pipeline**: `GZipCompressor` (giảm ~65% dung lượng) → `AesEncryptor` (AES-256 chống chỉnh sửa JSON thủ công).
  3. **Backend**: `LocalFileBackend` (`StorageLocation.PersistentData`, trên WebGL tự động định tuyến sang `PlayerPrefs`/IndexedDB) với `KeepBackup = true`:
     - Ghi ra file tạm `survivor_meta.sav.tmp` trước → đổi file hiện tại thành `survivor_meta.sav.bak` → đổi tên `.tmp` thành file chính (atomic swap).
     - Nếu người chơi tắt nóng thiết bị làm hỏng file chính, lần tải tiếp theo tự động lưu giữ file lỗi sang `.corrupt` để điều tra và **khôi phục nguyên vẹn từ `.bak`**.
- **Tùy chọn lưu Cài đặt (Settings)**: Âm lượng, Mute, Toggle Damage Numbers/Screen Shake lưu nhẹ qua `StorageOptions.Prefs()` để đọc tức thì khi boot.

### 10.4 Nâng cấp dữ liệu Save (`ISaveMigrator` v1 → v2)
Khi nâng cấp từ phiên bản Sample gốc (`SchemaVersion = 1` chỉ có `BestKills`, `TotalGold`, `HighestWave`) lên v2 (có 5 Talent và `BestSurvivalSeconds`), đăng ký `SurvivorMetaV1ToV2Migrator` vào DI qua `container.RegisterCollectionItem<ISaveMigrator>(_ => new SurvivorMetaV1ToV2Migrator())`:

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
        meta.TotalGold += 150; // Quà tri ân người chơi cũ mở khóa hệ thống Talent
        meta.SchemaVersion = 2;
        return meta;
    }
}
```

### 10.5 Chiến lược Ghi trễ `IAutoSaveService`
- **Tuyệt đối không** gọi `_storage.SaveAsync` mỗi lần nhặt 1 đồng Gold trong trận.
- Trong gameplay: mỗi khi nhận Gold hoặc phá kỷ lục Kills/Wave, gọi `_autoSave.MarkDirty("survivor_meta", () => _state.MetaSave, _metaOpts, debounceSeconds: 2.0f)`. `AutoSaveService` (chạy trên `IUnscaledTickable`) gom mọi thay đổi trong 2 giây thành 1 lần ghi đĩa duy nhất.
- **Ghi tức thì (Immediate Flush)**:
  - Khi kết thúc Run (`RunSummary`) hoặc mua Talent trong Shop: gọi `await _autoSave.FlushAllAsync(ct)`.
  - Khi app bị ẩn (`OnApplicationPause(true)`) hoặc thoát (`OnApplicationQuit`): `AutoSaveService` tự động gọi `FlushAllImmediate()` đồng bộ để không mất bất kỳ đồng Gold nào.

---

## Chương 11: Edge-Case & Performance Engineering Matrix

### 11.1 Ma trận 22 Edge-Case quan trọng & Cơ chế xử lý

| # | Tình huống biên (Edge Case) | Lỗi xảy ra nếu không xử lý | Giải pháp xác định & API `GameCoreFramework` |
| :---: | :--- | :--- | :--- |
| **01** | **Nhặt 1 Giant Boss Gem (+150 XP) tăng liền 3 cấp** | Chỉ mở 1 Popup Level-Up, nuốt mất 2 lượt chọn thẻ | Dùng vòng lặp `while (Xp.Value >= XpToNext.Value)` trừ XP, tăng `Level`, và gọi `EnqueueAsync<SurvivorUpgradePopupView>(priority: 100)` đủ `N` lần |
| **02** | **Hero chết ở chính frame nhặt XP lên cấp** | Popup Level-Up vẫn bật đè lên màn hình Game Over, cho phép hồi sinh lỗi | Thứ tự Tick cố định: `ResolveEnemyDamage` chạy trước `ResolvePickups`. Nếu `Hp <= 0` set `_isDead = true`, bỏ qua toàn bộ pickup & gọi `CloseAllAsync(UILayer.Popup)` trước khi mở `RunSummaryView` |
| **03** | **Boss Wave kích hoạt cùng frame với Level-Up** | 2 Popup đè lên nhau hoặc mất Pause | `IUIService.EnqueueAsync` xếp thứ tự chặt: Level-Up (`100`) mở & pause trước; sau khi chọn thẻ và unpause, Boss Warning (`50`) tự động hiện |
| **04** | **Bấm ESC (Pause) đúng khoảnh khắc Level-Up đóng** | `SetPaused(false)` ghi đè trạng thái Pause của Modal | Dùng `PauseCoordinator` giữ `HashSet<PauseReason>`; chỉ gọi `ITimeService.SetPaused(false)` khi tập khóa rỗng hoàn toàn |
| **05** | **Đạt trần 200 quái (`RecycleOldest`) khi đang đánh Boss** | Quái thường mới spawn đẩy Boss bị recycle biến mất! | Tách riêng pool group `"Bosses"` (`PoolLimitMode.Expand`, tối đa 2) khỏi pool `"BattleEnemies"` (`maxSize: 200`, `RecycleOldest`). Ngoài ra ưu tiên recycle Swarmer ở xa Hero nhất |
| **06** | **20 con Swarmer chạm Hero cùng 1 frame** | Hero mất `20 x 8 = 160 HP` và tử vong tức thì trong 16ms | Áp dụng **Damage Invulnerability Window (I-Frames)** `0.45s` sau mỗi lần dính sát thương tiếp xúc (kèm nháy đỏ Hero & không áp dụng I-Frame làm bỏ qua Boss Slam quá `0.15s`) |
| **07** | **Nhặt Magnet Orb đúng lúc đang kích hoạt Level-Up** | Ngọc XP tiếp tục bay vào người trong lúc đang đứng chọn thẻ | Vận tốc hút Magnet tích phân theo `ITimeService.DeltaTime` (bằng `0` khi Pause) nên toàn bộ dòng ngọc đóng băng đẹp mắt rồi hút tiếp ngay khi đóng Popup |
| **08** | **Splitter Slime chết khi số quái đang ở ngưỡng `200/200`** | Không tách được hoặc 2 Mini-Slime vừa sinh ra chết ngay vì cùng viên Fireball | Kiểm tra headroom; nếu đầy thì despawn 2 Swarmer xa nhất. Hai Mini-Slime nhận `spawnImmunityTimer = 0.20s` để miễn nhiễm đòn AoE vừa giết Slime mẹ |
| **09** | **Spam Double-Click lên 1 thẻ nâng cấp** | Áp dụng cùng 1 nâng cấp 2 lần hoặc lỗi re-entry | `IUIService` có in-flight lock + `SurvivorUpgradePopupPresenter` đặt cờ `_committed = true` ngay cú click đầu tiên và vô hiệu hóa tương tác nút trong lúc fade-out |
| **10** | **Tất cả 4 Vũ khí & 4 Passive đã đạt Max Level/Evo** | `UpgradeDraftService` trả về mảng rỗng, treo Popup không thoát được | Fallback bắt buộc: luôn bù đủ thẻ bằng `Gold Pouch (+50 Gold)` và `Emergency Roast (+30% Heal)` không giới hạn cấp |
| **11** | **Bấm Reroll ra lại đúng 3 thẻ cũ** | Trải nghiệm tệ, người chơi tưởng nút Reroll bị lỗi | Truyền tập `excludeIds` chứa 3 ID vừa hiển thị vào `Draft3Cards(excludeIds)`; chỉ cho phép trùng nếu tổng số thẻ hợp lệ còn lại `< 3` |
| **12** | **Đấu trường có hơn 180 XP Gem rơi trên mặt đất** | `RecycleOldest` xóa ngọc cũ làm người chơi mất oan XP | Khi `activeGems > 160`, chạy `MergeDistantSmallGems()` gộp 10 viên `gem_sm` xa nhất (`dist > 15m`) thành 1 `gem_lg` (bảo toàn 100% XP) |
| **13** | **60 quái chết trong 1 frame bởi Screen-Clear Bomb** | Rè loa cực độ, tụt FPS do 60 VFX + 60 Gem spawn cùng lúc | Audio `CooldownSeconds=0.05s` + `MaxPolyphony=4`; VFX `maxSize=45` (`RecycleOldest`); Bomb nhóm XP thành các viên `gem_md`/`gem_lg` thay vì 60 `gem_sm` |
| **14** | **Hero ép sát góc tường `(-58, -58)` khi Boss/Wave spawn** | Boss sinh ra ngoài bản đồ hoặc đè ngay trên đầu Hero | `SpawnRingSampler` kẹp tọa độ trong `[-56, 56]` và kiểm tra `dist >= 14m`; nếu vi phạm sẽ phản xạ góc spawn về phía trung tâm `(0, 0)` |
| **15** | **Sawblade hoặc Kunai xuyên gây sát thương liên tục mỗi frame** | 1 lưỡi cưa đi qua quái trong `0.2s` gây 12 lần sát thương | Mỗi `ProjectileAgent` / `SawbladeSlot` lưu mảng nhỏ `HitRecord(enemyIndex, generation, nextAllowedTime)` với `hitCooldown = 0.35s` |
| **16** | **Chain Lightning nhảy vào quái vừa chết hoặc slot vừa bị recycle** | Sét đánh vào khoảng không hoặc nhầm sang con quái mới ở góc khác bản đồ | Mỗi thực thể trong mảng có `uint GenerationId` tăng mỗi lần spawn; mọi tham chiếu (Chain target, HitRecord) đều kiểm tra `IsAlive && Generation == targetGen` |
| **17** | **Alt-Tab / Lag spike kéo dài `0.8s` làm `deltaTime` vọt cao** | Đạn xuyên qua quái không nổ, Charger lao xuyên ra ngoài map | Kẹp bước mô phỏng `float dt = Mathf.Min(deltaTime, 0.05f)` tại đầu hàm `SurvivorSimulationSystem.Tick` |
| **18** | **Gọi `int.ToString()` cho 80 Floating Damage Text mỗi giây** | Sinh 5–10 KB rác GC/giây gây khựng GC.Collect | Bảng cache sẵn `string[1000]` cho `0..999` + `TMP_Text.SetText("{0:1}K", ...)` cho số lớn (0 B GC) |
| **19** | **Rút nguồn / Crash đúng lúc đang ghi file Save Meta** | File JSON bị cắt cụt, mất toàn bộ Gold & Talent của người chơi | `LocalFileBackend` ghi nguyên tử qua `.tmp` → `.bak` swap; lần load sau tự cách ly file lỗi sang `.corrupt` và khôi phục `.bak` |
| **20** | **Tải lại Scene / Restart Run khi `DespawnAfter` đang đếm ngược** | Callback `Despawn` chạm vào GameObject đã bị destroy gây `MissingReferenceException` | Mọi pool chiến đấu đăng ký `RegisterSceneBoundGroup(...)` + `SceneScopeBootstrapper` dọn sạch toàn bộ `SubscriptionBag` & `IAssetScope` khi `SceneUnloadingEvent` phát |
| **21** | **Bấm nút Back Android / `ESC` khi Popup Level-Up đang mở** | Đóng mất màn hình chọn thẻ khiến Hero mất vĩnh viễn điểm nâng cấp | `SurvivorUpgradePopupView` implement `IBackHandler` trả về `true` (nuốt sự kiện Back), buộc người chơi chọn thẻ hoặc chọn nút Skip có chủ đích |
| **22** | **Chơi nhiều Run liên tiếp gây phình bộ nhớ Texture/Sprite UI** | Rò rỉ Reference Count Addressables khi mở/đóng `MetaTalentShopView` nhiều lần | Mọi icon trong Presenter tải qua `UIPresenterBase.Assets` (`IAssetScope`); khi View đóng (`DestroyAndRelease`), toàn bộ `AssetHandle<T>` được giải phóng tự động |

### 11.2 Ngân sách Hiệu năng (Frame Budget @ 60 FPS — 16.67ms)
| Phân hệ | Ngân sách tối đa (ms) | Tải thử nghiệm (Stress Load) | Chiến lược tối ưu cốt lõi |
| :--- | :---: | :--- | :--- |
| **`SpatialHashGrid2D` Rebuild** | `0.35 ms` | 200 Enemies | Mảng tĩnh `int[]` + `Array.Fill(-1)`, 0 allocation |
| **Horde AI + Separation + Collisions** | `1.40 ms` | 200 Enemies + 150 Projectiles + 220 Pickups | 1 `ITickable` duyệt mảng liên tiếp, giới hạn `K_max = 10` láng giềng |
| **Weapon Controllers & VFX Update** | `0.45 ms` | 4 Evo Weapons active đồng thời | `IPrefabPoolService.Spawn<TComponent>` cache component |
| **UI & Floating Damage Numbers** | `1.10 ms` | 80 Damage Texts + Reactive HUD | Multi-Canvas tách lớp, `CanvasToggle`, 0-GC text |
| **Rendering (URP / SRP Batcher)** | `5.50 ms` | 200 Enemies + Blob Shadows + VFX | `MaterialPropertyBlock` cho Hit Flash, 1 Directional Light |
| **Audio & Storage Unscaled Tick** | `0.25 ms` | 16 AudioSources + Debounce Timer | `MaxPolyphony` cap, ghi file chạy async ngoài main thread |
| **Tổng cộng / Dự phòng** | **`9.05 ms / 16.67 ms`** | **Đạt ~110 FPS thiết kế (An toàn 60 FPS mobile)** | **Managed GC Alloc steady-state: `0 B / frame`** |

---

## Chương 12: Scene Hierarchy, Prefab Blueprint & Verification Test Plan

### 12.1 Kiến trúc Scene & Hierarchy Blueprint
Dự án hỗ trợ cả chế độ **Production Multi-Scene** (`Boot.unity` → `Lobby.unity` → `SurvivorArena.unity` tải qua `ISceneLoader` kèm `ActivationGate`) lẫn chế độ **Zero-Setup Quick Run** (1 Scene trống gắn `SurvivorDemoBootstrapper`).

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
| Asset / Prefab | Vị trí chuẩn | Component chính | Ghi chú Pool / Lifecycle |
| :--- | :--- | :--- | :--- |
| `PoolCatalog_Survivor.asset` | `Assets/Game/SurvivorIO/Configs/` | `PoolCatalogSO` | Prewarm khai báo sẵn cho Enemies, Bullets, Gems, VFX, DamageText |
| `UICatalog_Survivor.asset` | `Assets/Game/SurvivorIO/Configs/` | `UICatalogSO` | Ánh xạ 9 `UIViewBase` theo `UILayer` & `ViewClosePolicy` |
| `AudioLibrary_Survivor.asset` | `Assets/Game/SurvivorIO/Configs/` | `AudioLibrarySO` | 3 BGM + 9 SFX có `CooldownSeconds`, `MaxPolyphony`, `AudioMixerGroup` |
| `PF_Enemy_*.prefab` (x5) | `Assets/Game/SurvivorIO/Prefabs/Enemies/` | `SurvivorEnemyVisual : IPoolable` | Không `Collider`, không `Rigidbody`, có `BlobShadow` & `MaterialPropertyBlock` |
| `PF_Proj_*.prefab` (x4) | `Assets/Game/SurvivorIO/Prefabs/Combat/` | `SurvivorProjectileVisual : IPoolable` | Kunai, Sawblade, Fireball, EnemyAcidOrb |
| `PF_Pickup_*.prefab` (x7) | `Assets/Game/SurvivorIO/Prefabs/Pickups/` | `SurvivorPickupVisual : IPoolable` | 3 XP Gems, Gold, Magnet, Medkit, Bomb |
| `PF_DamageText.prefab` | `Assets/Game/SurvivorIO/Prefabs/UI/` | `FloatingDamageTextItem : IPoolable` | `TMP_Text`, `RaycastTarget = false`, pool `maxSize = 80` |

### 12.3 Kế hoạch Kiểm thử Tự động (Verification Test Plan)

#### A. EditMode Unit Tests (`Tests/EditMode/SurvivorEditModeTests.cs` — Pure C#, chạy `< 2s`)
| ID | Tên Test Case | Điều kiện đầu vào | Kết quả mong đợi (Assert) |
| :---: | :--- | :--- | :--- |
| **UT-01** | `XpCurve_MultiLevelUp_EnqueuesExactCount` | Hero Lv.1 nhận `150 XP` cùng lúc | Hero đạt Lv.5, `Xp` dư khớp công thức, sự kiện `LevelUp` bắn đúng `4` lần |
| **UT-02** | `SpatialHashGrid_Separates200StackedEnemies` | Đặt 200 Enemy tại cùng tọa độ `(0, 0)`, tick 30 bước | Khoảng cách trung bình giữa các cặp lân cận `>= 0.75 * (r_i + r_j)`, không có `NaN` |
| **UT-03** | `WeaponEvolution_UnlocksOnlyWithPairedPassive` | Kunai Lv.5 có/không có `pas_koga_scroll` | Không có Passive → không draft Evo; có Passive Lv.1 → Evo xuất hiện với trọng số `5.0x` |
| **UT-04** | `UpgradeDraft_RerollBanishAndMaxFallback` | Banish 2 thẻ, Max toàn bộ 4 Weapon + 4 Passive | Reroll không lặp thẻ cũ; khi Max hết luôn trả về `Gold Pouch` & `Emergency Roast` |
| **UT-05** | `CombatMath_DamageFormula_AndCritBounds` | Meta ATK Lv.10 + Passive ATK Lv.5 + Crit | Khớp công thức làm tròn, sát thương tối thiểu luôn `>= 1` |
| **UT-06** | `PauseCoordinator_NestedLocks_NeverUnpauseEarly` | Acquire `LevelUp` + `PauseModal`, Release `LevelUp` | `ITimeService.IsPaused` vẫn là `true` cho tới khi `PauseModal` được Release |
| **UT-07** | `SaveMigrator_V1ToV2_PreservesProgressAndAddsBonus` | Load payload `SchemaVersion = 1` (`TotalGold = 200`, `HighestWave = 4`) | Sau migrate: `SchemaVersion == 2`, `TotalGold == 350`, `BestSurvivalSeconds >= 180f` |
| **UT-08** | `StorageService_EncryptedCorruptFile_RecoversFromBak` | Ghi đè byte rác vào `.sav` chính khi có `.bak` hợp lệ | `LoadAsync` trả về đúng dữ liệu `.bak` và tạo file `.corrupt` |

#### B. PlayMode Integration & Stress Tests (`Tests/PlayMode/SurvivorPlayModeTests.cs`)
| ID | Tên Test Case | Kịch bản thực thi | Tiêu chí đạt (Pass Criteria) |
| :---: | :--- | :--- | :--- |
| **PT-01** | `HordeStress_200Enemies_60Seconds` | Spawn 200 quái + 4 vũ khí Evo chạy tự động 60 giây | 0 Exception/NullRef; `ActiveEnemies <= 200`; trung bình `SimulationTick < 2.5ms`; không chồng thành 1 điểm |
| **PT-02** | `PriorityPopupQueue_OrderAndPauseIsolation` | Enqueue cùng lúc Milestone (`20`), BossWarning (`50`), LevelUp (`100`) | Thứ tự hiển thị bắt buộc `100 → 50 → 20`; trong lúc `100` mở, `GameplayElapsed` tăng `0.000s` còn `UnscaledDeltaTime > 0` |
| **PT-03** | `SameFrame_DeathAndLevelUp_PrioritizesGameOver` | Giảm HP Hero về `0` và cộng `100 XP` trong cùng 1 tick | `RunSummaryView` mở, `SurvivorUpgradePopupView` KHÔNG mở |
| **PT-04** | `ScreenClearBomb_60Kills_CapsAudioAndVfx` | Kích nổ Bomb khi có 60 quái quanh Hero | Số `AudioSource` phát `sfx_enemy_death` đồng thời `<= 4`; số VFX active `<= 45`; 0 XP bị mất nhờ Gem Merging |
| **PT-05** | `SceneReload_LeakAudit_ZeroDanglingRefs` | Chơi Run 15 giây → Restart Scene 3 lần liên tiếp | `BattleEnemies`/`BattleVFX` pool reset về `0` active sau `SceneUnloadingEvent`; 0 callback từ `SubscriptionBag` cũ còn chạy |
| **PT-06** | `AutoSave_DebounceAndPauseFlush` | Cộng Gold liên tiếp 20 lần trong 0.5s rồi giả lập `OnApplicationPause(true)` | Chỉ ghi đĩa `1` lần duy nhất ngay lúc Pause; đọc lại bằng `IStorageService.LoadAsync` khớp 100% tổng Gold |
