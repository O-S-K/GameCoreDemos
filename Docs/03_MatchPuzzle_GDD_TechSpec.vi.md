# Demo 3: Match-3 Saga Puzzle — Tài Liệu Thiết Kế Game (GDD) & Đặc Tả Kiến Trúc Kỹ Thuật (Tech Spec)

[English](03_MatchPuzzle_GDD_TechSpec.md) · **Tiếng Việt**

> **Dự án:** `GameCoreDemos` — Demo 3: Match-3 Saga Puzzle (100-Level Match-3 Puzzle)  
> **Nền tảng Framework:** `GameCoreFramework` (Unity 2022.3 LTS+, UniTask, Newtonsoft.Json, Optional Addressables / DOTween)  
> **Thể loại:** Casual Match-3 Saga Puzzle (Portrait `1080×1920`, 60 FPS Mobile & Desktop)  
> **Trạng thái tài liệu:** v1.0 — Studio-Grade Production Specification  
> **Assembly chính:** `GameCore.Demo.MatchPuzzle` (chỉ phụ thuộc `GameCore.Kernel`, `GameCore.Abstractions`, `UniTask`)

---

## Mục Lục

1. [Tổng Quan Điều Hành & Mục Tiêu Trụ Cột (Executive Overview & Pillar Goals)](#1-tổng-quan-điều-hành--mục-tiêu-trụ-cột)
2. [Kiến Trúc Cốt Lõi & Ánh Xạ Module GameCoreFramework](#2-kiến-trúc-cốt-lõi--ánh-xạ-module-gamecoreframework)
3. [Thiết Kế Mỹ Thuật, Gem, Bố Cục Bàn Cờ & Đặc Tả Animation](#3-thiết-kế-mỹ-thuật-gem-bố-cục-bàn-cờ--đặc-tả-animation)
4. [Engine Bàn Cờ Pure-C#, Special Tile & Ma Trận Combo Special×Special](#4-engine-bàn-cờ-pure-c-special-tile--ma-trận-combo-specialspecial)
5. [Blocker, Mục Tiêu Màn Chơi, Booster, Deadlock & Hệ Thống Gợi Ý](#5-blocker-mục-tiêu-màn-chơi-booster-deadlock--hệ-thống-gợi-ý)
6. [Máy Trạng Thái Bất Đồng Bộ Theo Lượt (Turn-Based Async State Machine)](#6-máy-trạng-thái-bất-đồng-bộ-theo-lượt-turn-based-async-state-machine)
7. [Tiến Trình Saga 100 Màn Chơi & Bản Đồ VirtualScrollView](#7-tiến-trình-saga-100-màn-chơi--bản-đồ-virtualscrollview)
8. [Đặc Tả UI Multi-Canvas MVP & HUD](#8-đặc-tả-ui-multi-canvas-mvp--hud)
9. [Pipeline Âm Thanh Pitch Tăng Dần & Juice VFX](#9-pipeline-âm-thanh-pitch-tăng-dần--juice-vfx)
10. [Lưu Trữ Đa Định Dạng & Đa Vị Trí (Multi-Format & Multi-Location Persistence)](#10-lưu-trữ-đa-định-dạng--đa-vị-trí)
11. [Ma Trận Xử Lý Edge-Case & Kỹ Thuật Tối Ưu Hiệu Năng](#11-ma-trận-xử-lý-edge-case--kỹ-thuật-tối-ưu-hiệu-năng)
12. [Cây Scene, Blueprint Prefab & Kế Hoạch Kiểm Thử (Verification Test Plan)](#12-cây-scene-blueprint-prefab--kế-hoạch-kiểm-thử)

---

## 1. Tổng Quan Điều Hành & Mục Tiêu Trụ Cột

### 1.1 Tóm Tắt Sản Phẩm
**Match-3 Saga Puzzle** là bản nâng cấp chuẩn studio từ mẫu tham chiếu `Samples~/Demo_MatchPuzzle` của `GameCoreFramework`. Trò chơi mang đến trải nghiệm giải đố Match-3 cổ điển kết hợp chiều sâu chiến thuật hiện đại qua **100 màn chơi Saga** được thiết kế theo đường cong độ khó khoa học, hệ thống **4 loại Special Tile** cùng **6 tổ hợp Special×Special**, **Ice Blocker 2 lớp máu**, **3 loại Booster chủ động**, **tự động phát hiện Deadlock & Shuffle**, và **công cụ Export/Import màn chơi định dạng XML** ngay trong game.

### 1.2 Bốn Trụ Cột Thiết Kế (Design & Engineering Pillars)
| Trụ cột | Mô tả cốt lõi | Tiêu chí đo lường thành công |
| :--- | :--- | :--- |
| **1. Tactile Cascade Feel** | Mỗi thao tác đổi ô (swap), phá băng (ice crack), chuỗi nổ dây chuyền (cascade combo) mang lại phản hồi thị giác – âm thanh tức thì với cao độ âm thanh tăng dần theo combo. | Latency đầu vào < 16 ms; Cascade nhịp nhàng 180–240 ms/bước; 60 FPS ổn định khi nổ toàn bàn cờ (`Rainbow + Rainbow`). |
| **2. Pure-C# Headless Determinism** | Toàn bộ luật bàn cờ, tìm match, tạo Special, nổ dây chuyền, kiểm tra Deadlock và sinh Hint nằm trong `PuzzleBoardEngine` thuần C#, tách rời 100% khỏi `UnityEngine`. | Chạy mô phỏng 10.000 lượt bàn cờ trong EditMode Test dưới 1,5 giây; 100% deterministic với seed cố định. |
| **3. Zero-Alloc Scalable UI** | Bản đồ 100 màn chơi sử dụng `VirtualScrollView<LevelEntryModel, LevelGridItemView>` lưới 4 cột gắn trực tiếp `ReactiveList<LevelEntryModel>`, không dùng `LayoutGroup`. | Tối đa ~24–28 ô item tồn tại trong RAM dù danh sách có 100 (hoặc 10.000) màn; 0 B GC Alloc mỗi khung hình khi cuộn. |
| **4. Bulletproof Multi-Format Storage** | Khai thác trọn vẹn 3 trục trực giao của `GameCore.Storage`: Encrypted+GZip JSON cho Save tiến độ (`.tmp`/`.bak`), PlayerPrefs cho Settings, và XML tại CustomPath cho Level Editor. | Không mất dữ liệu khi tắt app đột ngột; khôi phục tự động từ `.bak` khi file chính hỏng; migrate schema V1→V2 tự động. |

### 1.3 Phạm Vi Mở Rộng So Với Baseline Prototype
Baseline `Samples~/Demo_MatchPuzzle` chỉ có lưới `int[,]` cơ bản, 3 trạng thái FSM (`PuzzleInputState`, `PuzzleResolveState`, `PuzzleEndState`) và điểm số đơn mục tiêu. Phiên bản Studio-Grade trong tài liệu này mở rộng toàn diện thành:
- Lưới cấu trúc `TileCell[,]` hỗ trợ **6 màu Gem + 4 SpecialType + Ice Blocker (HP 0/1/2) + ID theo dõi animation**.
- Máy trạng thái 5 trạng thái (`PuzzleIdleInputState`, `PuzzleSwapState`, `PuzzleResolveCascadeState`, `PuzzleDeadlockShuffleState`, `PuzzleWinLoseState`).
- Hệ mục tiêu đa dạng (Target Score, Collect Color, Clear Ice), 3 Booster (`Hammer`, `Shuffle`, `+5 Moves`), Milestone Chest mỗi 10 màn, Hint sau 4 giây không thao tác, và Import/Export XML hai chiều có kiểm duyệt schema.

---

## 2. Kiến Trúc Cốt Lõi & Ánh Xạ Module GameCoreFramework

### 2.1 Nguyên Tắc Kiến Trúc Bắt Buộc
Tuân thủ tuyệt đối 7 quy tắc của `GameCoreFramework`:
1. **Dependency Direction**: Assembly `GameCore.Demo.MatchPuzzle` **chỉ** tham chiếu `GameCore.Kernel`, `GameCore.Abstractions`, `UniTask` (và `GameCore.UI` chỉ cho base class `UIViewBase`/`UIPresenterBase`/`VirtualScrollView` trong tầng Presentation). **Cấm** tham chiếu trực tiếp `GameCore.Storage`, `GameCore.Audio`, `GameCore.Pooling`, `GameCore.Assets`, `GameCore.Scene` ngoài Composition Root (`PuzzleDemoBootstrapper` / `PuzzleSceneScopeBootstrapper`).
2. **Zero Static God Class**: Không dùng Singleton tĩnh (`Main.UI`, `GameManager.Instance`). Toàn bộ dịch vụ tiêm qua Constructor trong `PuzzleModuleInstaller : IModuleInstaller`.
3. **Pure C# First**: `PuzzleBoardEngine`, `PuzzleGameController`, `PuzzleBoosterService`, `PuzzleHintService`, toàn bộ `IState` và `UIPresenterBase` là lớp C# thuần, vận hành bằng `ITickable` / `IUnscaledTickable`.
4. **Zero Reflection & Zero Odin**: Không dùng Odin Inspector hay data binding qua Reflection. Trạng thái chia sẻ dùng `ReactiveValue<T>` và `ReactiveList<T>`.
5. **Async-First**: Toàn bộ luồng animation, cascade, popup và I/O dùng `UniTask` + `CancellationToken`. Tuyệt đối không dùng Coroutine.
6. **MVP + Reactive UI**: View kế thừa `UIViewBase` hoàn toàn "dumb" (chỉ nhận lệnh `Render(...)` và bắn C# `event Action`), logic ở `UIPresenterBase<TView, TModel>`.
7. **Leak-Free Lifecycles**: Mọi đăng ký `IEventBus`, `ReactiveValue`, `ITimeService.ScheduleAfter` đều nạp vào `SubscriptionBag`; mọi asset động tải qua `IAssetScope`.

### 2.2 Sơ Đồ Kiến Trúc Tổng Thể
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

### 2.3 Bảng Ánh Xạ Chi Tiết Với Các Module `GameCoreFramework`
| Thành phần Demo 3 | Module Framework | API / Contract chính xác được sử dụng | Vai trò kỹ thuật |
| :--- | :--- | :--- | :--- |
| Dependency Injection & Lifecycle | `GameCore.Kernel` | `ServiceContainer`, `AppBootstrapper`, `SceneScopeBootstrapper`, `IModuleInstaller`, `container.Validate()` | Khởi tạo toàn bộ service, kiểm tra vòng lặp phụ thuộc lúc Boot, tự động `Dispose()` theo thứ tự LIFO khi unload scene. |
| Turn-Based Cascade FSM | `GameCore.Kernel` | `AsyncStateMachine`, `IStateMachine`, `IState`, `IState<TPayload>`, `StateChangedEvent` | Điều phối luồng Swap → Cascade → Deadlock → Win/Lose bất đồng bộ, hàng đợi `_pendingQueue` chống đệ quy. |
| Event & Reactive HUD | `GameCore.Kernel` | `IEventBus`, `IEvent` (`readonly struct`), `SubscriptionBag`, `ReactiveValue<T>`, `IReadOnlyReactiveValue<T>`, `ReactiveList<T>` | Cập nhật HUD, mục tiêu, booster, bản đồ 100 màn không cấp phát rác (0 GC). |
| Pause & Hint Timers | `GameCore.Kernel` | `ITimeService`, `ITickable`, `IUnscaledTickable` | Đếm ngược 4 giây Hint dừng khi Pause (`ITickable`); Debounce AutoSave & UI Fade chạy khi Pause (`IUnscaledTickable`). |
| 100-Level MasterData | `GameCore.Abstractions` | `IConfigRecord<int>`, `IConfigRepository<int, PuzzleLevelConfig>` | Tách biệt tuyệt đối dữ liệu màn chơi tĩnh (read-only) khỏi SaveData thay đổi được. |
| Multi-Canvas MVP & Map | `GameCore.UI` | `IUIService`, `UIViewBase`, `UIPresenterBase<TView, TModel>`, `UILayer`, `ViewClosePolicy`, `UIRootConfig.PortraitOverlay`, `EnqueueAsync`, `GoBackAsync`, `IBackHandler`, `VirtualScrollView<TModel, TItemView>`, `IVirtualScrollItem<TModel>` | Quản lý Screen/Popup/Toast/Blocker, xếp hàng Popup Thắng + Rương Milestone theo độ ưu tiên, ảo hóa 100 màn chơi. |
| Multi-Format Persistence | `GameCore.Storage` | `IStorageService`, `IAutoSaveService`, `StorageOptions.Secure`, `StorageOptions.Prefs`, `StorageOptions.Custom`, `StorageFormat.Json`, `StorageFormat.Xml`, `StorageLocation.CustomPath`, `IVersionedData`, `ISaveMigrator` | Lưu tiến độ AES-256 + GZip + `.bak`, lưu Settings vào PlayerPrefs, Export/Import màn XML ra thư mục ngoài. |
| Audio Rising Pitch & SFX | `GameCore.Audio` | `IAudioService`, `AudioLibrarySO`, `AudioClipEntry`, `AudioChannel`, `AudioPlayOptions` | Chime tăng pitch theo combo, giới hạn polyphony & cooldown chống vỡ tiếng khi nổ dây chuyền, crossfade BGM. |
| VFX & Floating Popups | `GameCore.Pooling` | `IPrefabPoolService`, `IPoolable`, `PoolLimitMode.RecycleOldest`, `PrewarmAsync`, `DespawnAfter`, `RegisterSceneBoundGroup` | Pool hóa hạt nổ gem, mảnh băng vỡ, text điểm bay (`+350`, `COMBO x4!`), tự dọn dẹp khi `SceneUnloadingEvent` bắn ra. |
| Scoped Asset Loading | `GameCore.Assets` | `IAssetProvider`, `IAssetScope`, `AssetHandle<T>` | Tải Sprite gem/icon theo `IAssetScope` của Scene hoặc Presenter, tránh rò rỉ VRAM/RAM. |
| Scene Transitions | `GameCore.Scene` | `ISceneLoader`, `SceneLoadRequest`, `SceneUnloadingEvent`, `SceneLoadedEvent` | Chuyển cảnh mượt từ Boot sang Gameplay với `WithMinDuration` và `WithActivationGate`. |

---

## 3. Thiết Kế Mỹ Thuật, Gem, Bố Cục Bàn Cờ & Đặc Tả Animation

### 3.1 Bộ 6 Viên Gem (Color-Blind Accessible Silhouettes)
Mỗi loại Gem sở hữu **hình dáng hình học (silhouette)**, **màu sắc độ tương phản cao**, và **biểu tượng nội tại** riêng biệt để người chơi mù màu vẫn phân biệt chính xác 100% ở tốc độ cao:

| `GemColor` ID | Tên Gem | Hình dáng Silhouette | Mã màu chính (Hex) | Mã màu Highlight | Ký hiệu Glyph fallback |
| :---: | :--- | :--- | :---: | :---: | :---: |
| `0` | **Ruby Flame** | Kim cương nhọn (Diamond) | `#EB4747` | `#FF9E9E` | `◆` |
| `1` | **Sapphire Drop** | Giọt nước / Lục giác đứng (Hexagon) | `#3DB8F0` | `#A8E4FF` | `⬡` |
| `2` | **Emerald Leaf** | Vuông bo tròn (Rounded Square) | `#52D66B` | `#B2F5BE` | `■` |
| `3` | **Topaz Sun** | Tam giác đều đỉnh trên (Triangle) | `#F5C733` | `#FFF099` | `▲` |
| `4` | **Amethyst Star** | Ngôi sao 5 cánh / Ngũ giác (Pentagon) | `#BD5CEB` | `#E6B8FF` | `★` |
| `5` | **Amber Orb** | Hình tròn pha lê (Circle) | `#F5802E` | `#FFC494` | `●` |

### 3.2 Lớp Phủ Special Tile & Ice Blocker
1. **Special Tile Overlays** (vẽ đè lên sprite Gem cùng màu, riêng Rainbow dùng sprite đa sắc độc lập):
   - `SpecialType.StripedH` (Sọc ngang): 2 mũi tên phát sáng chỉ trái–phải + dải năng lượng ngang dao động nhịp `sin(t * 6)`.
   - `SpecialType.StripedV` (Sọc dọc): 2 mũi tên phát sáng chỉ lên–xuống + dải năng lượng dọc dao động.
   - `SpecialType.Bomb` (Bom 3×3): Viền năng lượng bao bọc (Wrapped Candy glow) + hiệu ứng nhịp đập scale `1.00 → 1.08` chu kỳ `0.7s`.
   - `SpecialType.Rainbow` (Cầu vồng / Color Bomb): Quả cầu pha lê 6 sắc xoay chậm `90°/s`, không phụ thuộc `GemColor` (`ColorId = -1`), viền hạt lấp lánh liên tục.
2. **Ice Blocker Layers** (vẽ trên lớp **Cell Underlay + Overlay** độc lập với Gem, Gem bên trong vẫn có thể swap nếu không bị khóa đóng băng cứng — ở thiết kế chuẩn Saga, ô có **Ice Blocker** là lớp băng nền/vỏ bọc: Gem bên trên vẫn swap được bình thường và vỡ băng khi Gem ở ô đó tham gia match hoặc trúng vụ nổ Special; cấu hình tùy chọn `IsFrostLock` có thể khóa không cho swap):
   - **Ice HP = 2 (Thick Ice):** Khối băng dày mờ xanh trắng (`#CFEFFF`, alpha `0.82`), viền tuyết nổi rõ, phủ nhẹ ánh phản chiếu chéo.
   - **Ice HP = 1 (Cracked Ice):** Chuyển ngay sang sprite băng nứt (`#A6E0FF`, alpha `0.55`) với 4 đường nứt trắng sắc nét + bung 6 mảnh băng nhỏ từ Pool.
   - **Ice HP = 0 (Cleared):** Biến mất kèm hiệu ứng vỡ tinh thể băng + giảm 1 đơn vị `IceRemaining` trên HUD.

### 3.3 Bố Cục Bàn Cờ & Tọa Độ Responsive (`1080×1920` Portrait)
- `UIRootConfig.PortraitOverlay`: `ReferenceResolution = (1080, 1920)`, `MatchWidthOrHeight = 0.5f`.
- **Vùng Top HUD:** `Y ∈ [1540, 1920]` (cao `380 px`) — Hiển thị Số màn, Thanh tiến độ Sao, Mục tiêu (Score / Color / Ice), Số nước đi còn lại (`MovesLeft`), nút Pause & Map.
- **Vùng Board Container:** Tâm màn hình `Y ∈ [440, 1480]` (khung vuông tối đa `960 × 960 px`, padding `24 px`).
  - Kích thước lưới `Size` linh hoạt `7×7` hoặc `8×8` tùy `PuzzleLevelConfig.GridSize`.
  - Công thức tính kích thước ô động:
    $$\text{CellSize} = \left\lfloor \frac{\text{BoardInnerWidth} - (\text{Size} - 1) \times \text{Gap}}{\text{Size}} \right\rfloor, \quad \text{Gap} = 8\text{ px}$$
  - Quy ước tọa độ mảng 2 chiều: `Row = 0` là **hàng trên cùng**, `Row = Size - 1` là **hàng dưới cùng**; `Col = 0` là **cột trái nhất**. Tọa độ local UI của ô `(r, c)`:
    $$x(c) = \left(c - \frac{\text{Size} - 1}{2}\right) \times (\text{CellSize} + \text{Gap}), \quad y(r) = \left(\frac{\text{Size} - 1}{2} - r\right) \times (\text{CellSize} + \text{Gap})$$
- **Vùng Bottom Booster & Tool Bar:** `Y ∈ [80, 380]` (cao `300 px`) — 3 nút Booster (`Hammer`, `Shuffle`, `+5 Moves`), thanh trạng thái Combo/Hint, và nút mở nhanh `100 Levels` / `XML Tool`.

### 3.4 Đặc Tả Animation Bất Đồng Bộ Bằng UniTask (Zero Coroutine)
Mọi chuyển động của Gem dùng vòng lặp `UniTask.Yield(PlayerLoopTiming.Update, ct)` đọc `ITimeService.DeltaTime` (tự động đóng băng khi Pause) hoặc `DOTween` tùy chọn (`GAMECORE_DOTWEEN`), đảm bảo hủy sạch tức thì qua `CancellationToken`:

| Pha Animation | Thời lượng | Đường cong Easing | Mô tả hành vi chi tiết |
| :--- | :---: | :--- | :--- |
| **Select Pulse** | Lặp `0.5s` | `SineInOut` | Viên Gem đang chọn scale dao động `1.0 → 1.12` + vòng highlight sáng. |
| **Valid Swap** | `150 ms` | `OutCubic` | 2 ô hoán đổi vị trí mượt; ô được người chơi chọn/kéo nâng `sortingOrder` cao hơn. |
| **Invalid Swap Bounce** | `120 ms` + `120 ms` | `OutQuad` → `InBack` | Đổi sang vị trí đích `120 ms`, không tạo match → rung ngang `±6 px` và bật ngược về vị trí cũ `120 ms`. |
| **Pop & Clear Scale** | `140 ms` | `InBack(1.7)` | Gem phồng nhẹ `1.0 → 1.18` trong `45 ms`, sau đó thu nhỏ `1.18 → 0.0` + fade alpha `1 → 0` trong `95 ms` và spawn Burst VFX. |
| **Special Spawn Morph** | `180 ms` | `OutBack(2.0)` | Các Gem trong cụm 4/L/T/5 hút về tọa độ Anchor trong `90 ms`, sau đó viên Special mới bật nảy `0.4 → 1.2 → 1.0`. |
| **Special Blast Wave** | `160–240 ms` | `OutExpo` | Tia laser ngang/dọc cho `Striped`, sóng xung kích tròn cho `Bomb`, các tia sét đa sắc nối từ `Rainbow` tới từng mục tiêu (stagger `18 ms`/tia). |
| **Collapse & Gravity Fall** | `95 ms` + `38 ms × ΔRow` | `InQuad` + Landing Bounce `OutBack(1.3)` | Gem rơi từ trên xuống theo khoảng cách `ΔRow`; các Gem mới spawn từ `Row = -1, -2...` (bên ngoài `RectMask2D` của Board) rơi xuống kèm stagger `12 ms` giữa các cột. |
| **Deadlock Shuffle** | `420 ms` | `InOutCubic` | Toàn bộ Gem bình thường gom về tâm bàn cờ (`180 ms`), đổi màu trong bộ nhớ, rồi bung tỏa ra vị trí mới (`240 ms`). |
| **Idle Hint Pulse** | Lặp `1.1s` | `SineInOut` | Sau `4.0s` không thao tác, cặp ô gợi ý nhấp nháy viền vàng và nghiêng nhẹ hướng về nhau (`±5 px`). |

---

## 4. Engine Bàn Cờ Pure-C#, Special Tile & Ma Trận Combo Special×Special

### 4.1 Mô Hình Dữ Liệu Lõi (`TileCell` & `BoardResolutionStep`)
`PuzzleBoardEngine` hoàn toàn không phụ thuộc `UnityEngine`. Mọi thay đổi trên bàn cờ trả về danh sách các **Diff/Command Structs** bất biến để tầng Presentation phát animation chính xác mà không cần đoán trạng thái:

```csharp
public enum SpecialType : byte
{
    None = 0,
    StripedH = 1,   // Phá toàn bộ hàng
    StripedV = 2,   // Phá toàn bộ cột
    Bomb = 3,       // Nổ vùng 3x3
    Rainbow = 4     // Xóa toàn bộ 1 màu
}

public struct TileCell
{
    public int TileId;          // ID duy nhất để View theo dõi animation rơi/swap
    public int ColorId;         // 0..5 cho Gem thường; -1 cho Empty hoặc Rainbow
    public SpecialType Special; // Loại Special Tile
    public byte IceHp;          // 0 = không băng, 1 = băng nứt, 2 = băng dày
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

### 4.2 Thuật Toán Nhận Diện Match & Quy Tắc Tạo Special Tile
Thay vì chỉ đánh dấu mảng `bool[,]` đơn giản như bản prototype, `PuzzleBoardEngine` thực hiện quy trình 3 bước chuẩn:
1. **Quét Run-Length Ngang & Dọc**: Tìm mọi đoạn liên tiếp $\ge 3$ ô cùng `ColorId >= 0` (lưu ý `Rainbow` có `ColorId = -1` nên không tự match theo màu).
2. **Gộp Thành Phần Liên Thông (Connected Match Groups)**: Dùng BFS/Union-Find gộp các đoạn ngang và dọc cùng `ColorId` có chung ít nhất 1 ô thành một `MatchGroup` (phát hiện chính xác hình chữ **L**, **T**, **+** và đoạn dài **4**, **5+**).
3. **Phân Loại & Chọn Tọa Độ Anchor Sinh Special**:
   - **Ưu tiên tọa độ Anchor**: Nếu người chơi vừa thực hiện swap `(A, B)` và một trong hai ô nằm trong `MatchGroup`, ưu tiên đặt Special mới tại ô vừa được swap vào nhóm đó; nếu là Cascade tự động rơi xuống, đặt tại giao điểm của chữ L/T hoặc ô trung tâm của đoạn thẳng.

| Hình dạng `MatchGroup` | Điều kiện hình học | Special sinh ra | Ghi chú định hướng |
| :--- | :--- | :--- | :--- |
| **Match-3 cơ bản** | Đoạn thẳng dài đúng 3 (`maxH == 3, maxV <= 1` hoặc ngược lại) | `SpecialType.None` | Xóa 3 ô bình thường. |
| **Match-4 thẳng** | Đoạn thẳng dài đúng 4 | `StripedH` hoặc `StripedV` | Swap **ngang** (hoặc match chạy dọc) → `StripedV`; Swap **dọc** (hoặc match chạy ngang) → `StripedH` (tạo chiều phá vuông góc giàu chiến thuật). |
| **Hình chữ L / T / +** | Giao nhau của 1 đoạn ngang $\ge 3$ và 1 đoạn dọc $\ge 3$ (tổng $\ge 5$ ô) | `SpecialType.Bomb` | Giữ nguyên `ColorId` của nhóm match. |
| **Match-5+ thẳng** | Một đoạn thẳng đơn liên tục dài $\ge 5$ ô | `SpecialType.Rainbow` | Đặt `ColorId = -1`, ưu tiên cao nhất nếu vừa thẳng $\ge 5$ vừa giao chữ T. |

### 4.3 Ma Trận 6 Tổ Hợp Special×Special (Khi Người Chơi Trực Tiếp Swap 2 Ô)
Khi người chơi swap 2 ô liền kề `(A, B)`, nếu **cả hai đều là Special**, HOẶC **một trong hai là `Rainbow` và ô kia là Gem thường**, lượt đi **luôn hợp lệ** (bỏ qua yêu cầu tạo Match-3 thông thường) và kích hoạt combo ngay tại tọa độ đích `B`:

| Tổ hợp Swap | Tên Combo | Phạm vi tác động (Blast Footprint) | Điểm cộng cơ sở | Hiệu ứng đặc biệt |
| :--- | :--- | :--- | :---: | :--- |
| `Striped` + `Striped` | **Cross Blast** | Toàn bộ hàng `B.Row` + toàn bộ cột `B.Col` (bất kể H hay V). | `250` + `45/ô` | 2 tia laser vuông góc tỏa từ tâm `B`. |
| `Striped` + `Bomb` | **Giant Cross (3×Row + 3×Col)** | 3 hàng `[B.Row-1 .. B.Row+1]` + 3 cột `[B.Col-1 .. B.Col+1]`. | `450` + `50/ô` | Gem phình khổng lồ trước khi phóng 6 tia laser song song. |
| `Bomb` + `Bomb` | **5×5 Mega Blast** | Toàn bộ hình vuông `5×5` quanh `B`: `|r - B.Row| ≤ 2` và `|c - B.Col| ≤ 2`. | `500` + `55/ô` | Sóng xung kích kép + rung màn hình mạnh. |
| `Rainbow` + `Normal Gem(C)` | **Color Clear** | Mọi ô trên bàn cờ có `ColorId == C` + chính ô `Rainbow`. | `350` + `50/ô` | Phóng tia sét cầu vồng đến từng viên màu `C`. |
| `Rainbow` + `Striped/Bomb(C)` | **Convert All & Trigger** | Tìm mọi viên Gem thường màu `C`, **biến đổi tất cả thành bản sao của Special đó** (nếu `Striped`, gán ngẫu nhiên 50% H / 50% V), sau đó kích nổ tuần tự toàn bộ theo hàng đợi chain! | `600` + chuỗi nổ | Khoảnh khắc "wow" cao nhất; hỗ trợ phá Ice 2 lớp cực hiệu quả. |
| `Rainbow` + `Rainbow` | **Full Board Wipe** | Quét sạch **100% các ô trên toàn bàn cờ**, gây 1 sát thương lên mọi ô Ice Blocker và kích hoạt toàn bộ Special khác. | `1000` + `60/ô` | Sóng ánh sáng cầu vồng quét từ tâm ra biên; tự xóa mọi mục tiêu Gem. |

### 4.4 Giải Thuật Kích Nổ Dây Chuyền (Chain Reaction BFS) & Công Thức Tính Điểm
- Khi một ô bị phá bởi Match thường hoặc bởi Special khác, nếu ô đó đang chứa một `Special` chưa nổ và **chưa nằm trong tập `triggeredSet`**:
  - Đưa `(Pos, Special)` vào `Queue<GridPos> chainQueue` và đánh dấu vào `HashSet<GridPos> triggeredSet` (ngăn tuyệt đối vòng lặp vô hạn khi 2 quả bom nổ chồng lên nhau).
  - Nếu một ô `Rainbow` bị nổ gián tiếp bởi `Striped`/`Bomb` (không phải do người chơi swap trực tiếp), `Rainbow` tự động chọn `ColorId` **có số lượng nhiều nhất trên bàn cờ** (ưu tiên màu đang thuộc Objective `CollectColor`) để thực hiện **Color Clear**.
- **Công thức điểm mỗi bước Cascade $k$ ($k = 1, 2, 3, \dots$):**
  $$\text{StepScore}(k) = \left(\text{NormalCleared} \times 35 + \text{SpecialCleared} \times 60 + \text{IceDamaged} \times 80 + \text{ComboBaseBonus}\right) \times M(k)$$
  với hệ số nhân Cascade: $M(k) = 1.0 + 0.5 \times (k - 1)$ (ví dụ: Cascade 1 = `×1.0`, Cascade 2 = `×1.5`, Cascade 3 = `×2.0`, giới hạn trần `×5.0` để tránh lạm phát điểm ở bảng 8×8).
- **End-of-Level Remaining Moves Bonus**: Khi người chơi hoàn thành tất cả mục tiêu mà vẫn còn $R > 0$ nước đi, mỗi nước đi dư cộng thêm `150 × R` điểm bonus (và biến ngẫu nhiên tối đa `min(R, 4)` ô thành `Striped` nổ ăn mừng nếu bật chế độ "Sugar Crush" bonus), giúp đạt 2–3 sao dễ dàng hơn.

---

## 5. Blocker, Mục Tiêu Màn Chơi, Booster, Deadlock & Hệ Thống Gợi Ý

### 5.1 Quy Tắc Ice Blocker
- Mỗi ô `(r, c)` có thuộc tính `IceHp ∈ {0, 1, 2}` độc lập với Gem nằm trên ô đó.
- **Cơ chế gây sát thương băng:**
  1. **Overlapping Match / Special Blast**: Bất kỳ ô nào có `IceHp > 0` nằm trong danh sách `ClearedCells` của bước Match hoặc vùng nổ Special bị trừ `1` HP băng mỗi bước Cascade (không trừ 2 HP trong cùng một vụ nổ đơn lẻ, trừ khi chịu 2 đợt nổ riêng biệt trong chain hoặc `Hammer` đánh 2 lần).
  2. **Adjacent Splash (Tùy chọn cho màn khó với Frost Wall)**: Với ô Ice thông thường, sát thương áp dụng trực tiếp khi Gem trên ô đó vỡ; riêng ô **Locked Ice** (chỉ mở ở Chương 4–5) cho phép gây sát thương từ Match **kề cạnh 4 hướng** (`|Δr| + |Δc| == 1`).
- Khi `IceHp` giảm từ `2 → 1` hoặc `1 → 0`, `PuzzleBoardEngine` ghi nhận vào `DamagedIceCells`, phát SFX `puz_ice_crack` và giảm biến `ReactiveValue<int> IceRemaining` khi đạt `0`.

### 5.2 Hệ Thống Mục Tiêu Màn Chơi (Level Objectives)
Một màn chơi (`PuzzleLevelConfig`) có thể kết hợp đồng thời **1 đến 3 loại mục tiêu**:
1. **Target Score (`TargetScore > 0`)**: Đạt tổng điểm $\ge \text{TargetScore}$.
2. **Collect Color (`CollectColorId >= 0, CollectTargetCount > 0`)**: Thu thập đủ số lượng Gem thuộc 1–2 màu chỉ định.
3. **Clear Ice (`InitialIceCells.Count > 0`)**: Phá sạch 100% số lớp băng trên bàn cờ (`IceRemaining == 0`).

Điều kiện thắng màn: `Score >= TargetScore && CollectRemaining == 0 && IceRemaining == 0` được kiểm tra **sau khi chuỗi Cascade hiện tại hoàn tất** (xem Edge Case mục 11).

### 5.3 Ba Loại Booster Chủ Động (`PuzzleBoosterService`)
Mỗi Booster được lưu số lượng trong `PuzzleProgressSaveData.BoosterInventory` (tặng miễn phí khi qua mốc Milestone Chest hoặc mua bằng xu thưởng hoàn thành màn):

| Booster | `BoosterType` | Cơ chế hoạt động | Tiêu tốn Move? | Điều kiện sử dụng |
| :--- | :--- | :--- | :---: | :--- |
| **Hammer (Búa)** | `BoosterType.Hammer` | Bấm kích hoạt chế độ ngắm (Overlay mờ nhẹ bàn cờ), click vào **1 ô bất kỳ**: phá hủy Gem tại ô đó, trừ `1` HP băng (nếu có); nếu đập trúng Special Tile thì **kích hoạt ngay Special đó** → bước vào `PuzzleResolveCascadeState` xử lý rơi & cascade. | **Không** | Chỉ ở `PuzzleIdleInputState`, số lượng > 0. Bấm lại nút Hammer hoặc vùng ngoài để hủy ngắm (không mất búa). |
| **Shuffle (Xáo bài)** | `BoosterType.Shuffle` | Xáo trộn toàn bộ các Gem thường trên bàn cờ (giữ nguyên vị trí `IceHp` và các ô `Special`), đảm bảo không tự nổ ngay lập tức và **có ít nhất 1 nước đi hợp lệ**. | **Không** | Chỉ ở `PuzzleIdleInputState`, số lượng > 0. |
| **+5 Moves** | `BoosterType.ExtraMoves` | Cộng trực tiếp `+5` vào `MovesLeft`, phát hiệu ứng bay số xanh lục và SFX hồi năng lượng. Có thể dùng ngay trong trận hoặc tại nút cứu thua nhanh khi sắp hết nước. | **Không** | Ở `PuzzleIdleInputState` hoặc Popup Out-of-Moves (tối đa 3 lần/màn). |

### 5.4 Phát Hiện Deadlock Tự Động & Thuật Toán Auto-Shuffle
- **Thuật toán `FindAllValidMoves()`** chạy ở cuối mỗi lượt Resolve trước khi trả về `PuzzleIdleInputState`:
  - Quét mọi cặp ô kề ngang `(r, c) ↔ (r, c+1)` và kề dọc `(r, c) ↔ (r+1, c)` — tổng chỉ $2 \times \text{Size} \times (\text{Size} - 1)$ cặp (với `7×7` chỉ có **84 cặp**, thực thi dưới **0.08 ms**).
  - Một cặp `(A, B)` là **nước đi hợp lệ** nếu:
    1. Cả hai không bị khóa cứng, VÀ
    2. Ít nhất một ô là `Rainbow`, HOẶC cả hai cùng là `Special`, HOẶC sau khi hoán đổi tạm thời có tồn tại đoạn match $\ge 3$ đi qua `A` hoặc `B` (kiểm tra cục bộ $O(1)$ theo hàng/cột của `A` và `B`, không cần quét toàn bàn!).
- **Cơ chế `AutoShuffle()`** (khi `FindAllValidMoves().Count == 0`):
  - Chuyển FSM sang `PuzzleDeadlockShuffleState`.
  - Thu thập danh sách màu hiện có của các ô thường, xáo Fisher-Yates (tối đa `20` lần thử) để thỏa 2 bất biến: **(a) Không có Match-3 sẵn**, **(b) Có ít nhất 1 nước đi hợp lệ**.
  - **Fallback đảm bảo 100% hội tụ**: Nếu cả 20 lần xáo vẫn bất khả thi (ví dụ bàn cờ còn quá ít ô cùng màu do phân bố cực đoan), chọn ngẫu nhiên 3 ô tạo hình chữ L cách 1 bước swap và đồng bộ `ColorId` của chúng sao cho tạo đúng 1 nước đi hợp lệ mà không tự nổ.

### 5.5 Hệ Thống Gợi Ý Sau 4 Giây (`PuzzleHintService : ITickable`)
- `PuzzleHintService` triển khai `ITickable` (nên tự động tạm dừng khi `ITimeService.SetPaused(true)`).
- Biến `_idleSeconds` chỉ cộng dồn khi `FSM.CurrentState is PuzzleIdleInputState` và không mở Popup modal.
- Khi `_idleSeconds >= 4.0f` và chưa có Hint đang hiển thị:
  - Gọi `_board.FindBestHintMove()` chọn cặp `(A, B)` có **trọng số cao nhất**:
    - Ưu tiên 1: Combo `Special × Special` (trọng số `+100`).
    - Ưu tiên 2: Nước đi tạo `Rainbow` (`+80`) / `Bomb` (`+65`) / `Striped` (`+50`).
    - Ưu tiên 3: Nước đi phá ô có `IceHp > 0` (`+40`) hoặc đúng màu `CollectColorId` (`+30`).
    - Ưu tiên 4: Nước đi tạo Match-3 bình thường (`+10`).
  - Bắn struct event `PuzzleHintShownEvent(r1, c1, r2, c2)` lên `IEventBus` để `PuzzleBoardView` kích hoạt nhịp pulse trên đúng 2 ô đó.
- Ngay khi người chơi chạm bất kỳ ô nào, kích hoạt Booster, hoặc rời `PuzzleIdleInputState`, `_idleSeconds = 0f` và bắn `PuzzleHintClearedEvent`.

---

## 6. Máy Trạng Thái Bất Đồng Bộ Theo Lượt (Turn-Based Async State Machine)

### 6.1 Thiết Kế 5 Trạng Thái Trên `AsyncStateMachine`
Sử dụng trực tiếp `GameCore.Kernel.AsyncStateMachine` với 5 lớp `IState` / `IState<TPayload>` đăng ký tường minh bằng `fsm.AddState(...)` (không dùng Reflection):

1. **`PuzzleIdleInputState : IState`**
   - `EnterAsync`: Mở khóa tương tác (`_state.InputLocked = false`), kích hoạt lại đồng hồ Hint (`_hint.ResetAndEnable()`).
   - `ExitAsync`: Khóa tương tác ngay lập tức (`_state.InputLocked = true`), tắt Hint pulse.
2. **`PuzzleSwapState : IState<SwapRequestPayload>`**
   - Nhận tọa độ `(R1, C1, R2, C2)` từ click 2 ô liền kề hoặc thao tác vuốt (drag-swipe > `28 px`).
   - Phát animation Swap `150 ms` + SFX `puz_swap`.
   - Kiểm tra hợp lệ: nếu là `Special×Special`, `Rainbow+Gem`, hoặc `_board.HasMatchesAfterSwap(...)` → trừ `1` `MovesLeft` và chuyển sang `PuzzleResolveCascadeState` với `ResolvePayload(swap, isBooster: false)`.
   - Nếu không hợp lệ → phát SFX `puz_invalid` + animation bật ngược `120 ms`, hoàn tác dữ liệu trên `_board`, sau đó quay về `PuzzleIdleInputState`.
3. **`PuzzleResolveCascadeState : IState<ResolvePayload>`**
   - Chạy vòng lặp `while` bất đồng bộ cho tới khi hết mọi trận match & chain reaction:
     1. Nếu lượt mở đầu là Combo `Special×Special` hoặc Booster `Hammer`, thực thi lệnh nổ tương ứng ở bước `combo = 1`.
     2. Chờ animation Pop & Special Blast (`160–220 ms`), cập nhật điểm, mục tiêu, băng vỡ, phát SFX tăng dần pitch `1.0f + 0.12f * (combo - 1)`, bắn `PuzzleMatchClearedEvent`.
     3. Gọi `_board.CollapseAndRefill()` trả về danh sách `FallMovements`, chờ animation rơi theo trọng lực (`180–260 ms`).
     4. Quét `_board.FindMatchGroups()` tiếp theo; nếu còn match, tăng `combo++` và lặp lại.
   - Sau khi vòng lặp Cascade kết thúc sạch sẽ:
     - Kiểm tra **Thắng** (`AreAllObjectivesMet()`) → chuyển `PuzzleWinLoseState` với `LevelResultPayload(won: true, ...)`.
     - Kiểm tra **Thua** (`MovesLeft <= 0`) → chuyển `PuzzleWinLoseState` với `LevelResultPayload(won: false, ...)`.
     - Kiểm tra **Deadlock** (`!_board.HasAnyValidMove()`) → chuyển `PuzzleDeadlockShuffleState`.
     - Ngược lại → chuyển về `PuzzleIdleInputState`.
4. **`PuzzleDeadlockShuffleState : IState`**
   - Hiển thị Toast/Banner `"No moves left — Shuffling!"`, phát SFX `puz_shuffle`, chờ `420 ms` animation gom-và-bung, gọi `_board.AutoShuffleGuaranteed()`, cập nhật View, sau đó chuyển về `PuzzleIdleInputState`.
5. **`PuzzleWinLoseState : IState<LevelResultPayload>`**
   - Nếu **Thắng**: chạy chuỗi thưởng Move dư (nếu `MovesLeft > 0`), tính số Sao (1–3), lưu tiến độ qua `IAutoSaveService.MarkDirty(...)`, phát `puz_win`, đẩy `PuzzleResultPopupView` vào Priority Queue (`priority: 100`). Nếu vượt qua màn chia hết cho 10 lần đầu, đẩy thêm `MilestoneChestPopupView` (`priority: 90`) để mở nối tiếp ngay sau khi đóng Result Popup!
   - Nếu **Thua**: phát `puz_lose`, đẩy `PuzzleResultPopupView` (`won: false`, có tùy chọn dùng Booster `+5 Moves` hoặc `RETRY`).

### 6.2 Sơ Đồ Luồng Chuyển Trạng Thái (Mermaid State Diagram)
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

### 6.3 Cơ Chế Khóa Input & Hàng Đợi Chuyển Trạng Thái Re-Entrant
- **Chống Re-Entrancy bằng `AsyncStateMachine._pendingQueue`**: Trong `GameCore.Kernel.AsyncStateMachine`, khi `PuzzleResolveCascadeState.EnterAsync(...)` gọi `_fsm.ChangeStateAsync<PuzzleIdleInputState>(ct)` trước khi `EnterAsync` trả về, cờ `IsTransitioning == true` sẽ đưa yêu cầu vào `_pendingQueue` thay vì gọi đệ quy chồng stack. Vòng lặp `RunTransitionLoopAsync` hoàn tất `EnterAsync` hiện tại rồi mới lấy phần tử kế tiếp ra chạy tuần tự `ExitAsync → EnterAsync`.
- **Khóa Input 2 lớp**:
  1. Tầng Logic: `PuzzleGameController.HandleTileSelected` kiểm tra `if (_state.InputLocked || _fsm.IsTransitioning) return;`.
  2. Tầng UI: Khi chuyển màn hoặc mở Popup quan trọng, `IUIService.SetInputBlocked(true)` bật lớp `UILayer.Blocker` chặn toàn bộ raycast.
- **Hủy An Toàn (Cancellation)**: Mỗi màn chơi cấp phát một `CancellationTokenSource _levelCts` liên kết (linked) với `SceneCancellationToken`. Khi người chơi bấm Restart, chọn màn khác từ bản đồ 100 màn, hoặc unload scene, `_levelCts.Cancel()` ngắt mọi `UniTask.Delay` / animation đang chờ trong `PuzzleResolveCascadeState` mà không để lại coroutine ma hay lỗi `NullReferenceException`.

---

## 7. Tiến Trình Saga 100 Màn Chơi & Bản Đồ VirtualScrollView

### 7.1 Kiến Trúc `PuzzleLevelRepository` & 5 Chương Saga (100 Màn)
`PuzzleLevelRepository` cài đặt `IConfigRepository<int, PuzzleLevelConfig>` cung cấp 100 màn chơi bất biến (Read-Only MasterData), kết hợp **15 màn thủ công tiêu biểu** (màn hướng dẫn & màn boss mỗi chương: 1, 2, 3, 5, 10, 20, 21, 30, 40, 50, 60, 70, 80, 90, 100) với **hệ công thức cân bằng theo Chương** cho 85 màn còn lại:

| Chương (Chapter) | Dải màn | Chủ đề & Cơ chế mới | `GridSize` | `ColorCount` | Loại mục tiêu chính | Số ô Ice | Công thức `TargetScore` & `MaxMoves` |
| :---: | :---: | :--- | :---: | :---: | :--- | :---: | :--- |
| **Ch.1: Crystal Meadow** | `1 – 20` | Làm quen Match-3, Striped, Bomb, Rainbow | `7×7` | `4` (Lv1–3) → `5` | Target Score + Collect Color (từ Lv6) | `0` (Lv1–10) → `4–8` (HP1) | `Score = 500 + Lv × 130`; `Moves = 18 - (Lv % 4)` |
| **Ch.2: Frost Cavern** | `21 – 40` | Ra mắt Ice HP 1 & HP 2, combo phá băng | `7×7` | `5` → `6` (từ Lv30) | Clear Ice + Target Score | `8–16` (30% HP2) | `Score = 1200 + Lv × 140`; `Moves = 20 - (Lv % 5)` |
| **Ch.3: Prism Ruins** | `41 – 60` | Bàn `8×8`, thu thập 2 màu + băng dày | `8×8` | `6` | Collect Color + Clear Ice | `14–22` (50% HP2) | `Score = 2000 + Lv × 160`; `Moves = 22 - (Lv % 5)` |
| **Ch.4: Astral Spire** | `61 – 80` | Thử thách chiến thuật hẹp nước đi, chuỗi combo cao | `8×8` | `6` | All 3 Objectives kết hợp | `18–26` (70% HP2) | `Score = 3000 + Lv × 180`; `Moves = 20 - (Lv % 4)` |
| **Ch.5: Zenith Crown** | `81 – 100` | Màn đỉnh cao, Màn 100 Boss Saga (32 băng HP2) | `8×8` | `6` | All 3 Objectives + Boss Ice | `22–32` (85% HP2) | `Score = 4500 + Lv × 210`; `Moves = 24 - (Lv % 5)` |

### 7.2 Công Thức Xếp Hạng Sao (1 / 2 / 3 Stars) & Milestone Chest
- **Ngưỡng Sao** (tính dựa trên `FinalScore` bao gồm cả Remaining Moves Bonus):
  - **1 Sao**: Hoàn thành mọi mục tiêu và `FinalScore >= TargetScore`.
  - **2 Sao**: `FinalScore >= TargetScore × 1.45` (hoặc `MovesLeft >= 4` khi hoàn thành).
  - **3 Sao**: `FinalScore >= TargetScore × 2.00` (hoặc `MovesLeft >= 7` khi hoàn thành).
- **Kinh tế Xu & Milestone Chest**:
  - Hoàn thành màn lần đầu: `+50 Coins` (`+20 Coins` mỗi sao đạt thêm khi chơi lại phá kỷ lục sao).
  - Mỗi mốc **10 màn** (`Lv 10, 20, ..., 100`): Mở khóa **Milestone Chest** tặng `+200 Coins`, `+1 Hammer`, `+1 Shuffle`, `+1 ExtraMoves` (ghi nhận vào `ClaimedMilestones` để chỉ nhận 1 lần).

### 7.3 Đặc Tả `VirtualScrollView` 4-Cột Cho Bản Đồ 100 Màn
Sử dụng trực tiếp `GameCore.UI.VirtualScrollView<LevelEntryModel, LevelGridItemView>` kế thừa thành `PuzzleLevelVirtualGrid`:
- **Quy tắc bắt buộc**: Tuyệt đối **KHÔNG** gắn `GridLayoutGroup`, `VerticalLayoutGroup`, hay `ContentSizeFitter` lên `Content` của `ScrollRect` (tránh Canvas `LayoutRebuild` mỗi khung hình).
- **Cấu hình lưới 4 cột** (`ConfigureRuntime` hoặc Serialize Inspector):
  - `ScrollAxis.Vertical`, `_crossAxisCount = 4`, `_itemSize = (180, 140)`, `_spacing = (20, 20)`, `_paddingStart = (24, 24)`, `_paddingEnd = (24, 32)`, `_bufferLines = 2`.
  - Tổng số hàng ảo: $\lceil 100 / 4 \rceil = 25$ hàng. Viewport hiển thị ~5 hàng + 2 hàng đệm trên/dưới = tối đa **28–32 GameObject** trong pool cho toàn bộ 100 màn.
- **Reactive Binding**:
  - `PuzzleLevelSelectPresenter.OnOpenAsync` gọi `Subscriptions.Add(View.Grid.Bind(_state.LevelCatalogItems, resetPosition: false));`
  - Khi thắng màn mới, `PuzzleGameController` cập nhật `LevelCatalogItems.ReplaceAll(list)` → phát duy nhất 1 sự kiện `CollectionChangeOp.Reset` (0 GC) làm mới các ô đang hiển thị.
- **Trạng thái hiển thị trên `LevelGridItemView : IVirtualScrollItem<LevelEntryModel>`**:
  - **Locked**: Nền xám đậm, biểu tượng ổ khóa, `Button.interactable = false`.
  - **Current Unlocked (Màn cao nhất đang mở)**: Viền vàng phát sáng nhấp nháy, badge `"PLAY"`, `Button.interactable = true`.
  - **Completed**: Nền màu theo Chương (Xanh lá / Xanh băng / Tím / Cam / Vàng kim), hiển thị 1–3 ngôi sao vàng thực tế.
  - **Milestone Badge**: Các màn bội số 10 (`10, 20, ..., 100`) hiển thị thêm icon rương nhỏ ở góc trên phải (đóng nếu chưa nhận, mở/tick nếu đã nhận).
- **Jump to Current Level**: Ngay khi mở Popup Map (và khi bấm nút `"Jump to Current"`), Presenter gọi:
  ```csharp
  int currentIndex = Mathf.Clamp(_state.SaveData.HighestUnlockedLevel - 1, 0, 99);
  await View.Grid.JumpToIndexAsync(currentIndex, duration: 0.35f, alignment: ScrollAlignment.Center, useUnscaledTime: true, ct: ViewToken);
  ```

---

## 8. Đặc Tả UI Multi-Canvas MVP & HUD

### 8.1 Bảng Phân Tầng Canvas (`UILayer`) & Chính Sách Đóng (`ViewClosePolicy`)
Toàn bộ UI được quản lý qua `IUIService` với `UIRootConfig.PortraitOverlay` và `UICatalogSO` (hoặc `DictionaryUIViewCatalog` khi chạy procedural):

| View Class | Presenter Class | `UILayer` | `ViewClosePolicy` | `IsSceneBound` | Ghi chú hành vi |
| :--- | :--- | :---: | :---: | :---: | :--- |
| `PuzzleBoardView` | `PuzzleBoardPresenter` | `Screen` | `CanvasToggle` | `true` | Màn chơi chính; dùng `CanvasToggle` giữ nguyên cây UI không tốn chi phí rebuild. |
| `PuzzleLevelSelectPopupView` | `PuzzleLevelSelectPresenter` | `Popup` | `HideAndCache` | `true` | Bản đồ 100 màn `VirtualScrollView`; cache sẵn các item pool để mở lại < 1 ms. |
| `PuzzleResultPopupView` | `PuzzleResultPopupPresenter` | `Popup` | `HideAndCache` | `true` | Mở qua `EnqueueAsync(..., priority: 100)` sau khi Win/Lose. |
| `MilestoneChestPopupView` | `MilestoneChestPopupPresenter` | `Popup` | `DestroyAndRelease` | `true` | Mở qua `EnqueueAsync(..., priority: 90)` ngay sau Result Popup ở màn 10/20/.../100; giải phóng RAM sau khi nhận. |
| `PuzzlePauseSettingsView` | `PuzzlePauseSettingsPresenter` | `Popup` | `HideAndCache` | `true` | Chứa slider Audio BGM/SFX, Toggle Hint, Resume, Restart, nút mở XML Tool; cài đặt `IBackHandler`. |
| `PuzzleXmlToolPopupView` | `PuzzleXmlToolPresenter` | `Popup` | `DestroyAndRelease` | `true` | Công cụ Export màn hiện tại ra XML & Import file XML vào bàn chơi để test/chia sẻ màn tùy chỉnh. |
| `PuzzleComboToastView` | *(Simple `UIViewBase<ToastModel>`)* | `Toast` | `CanvasToggle` | `true` | Banner thông báo `"DEADLOCK — SHUFFLING!"`, `"EXPORTED XML!"`, không chặn input bàn cờ. |
| `TransitionFadeOverlay` | *(Simple `UIViewBase`)* | `Overlay` | `CanvasToggle` | `false` | Dùng làm `ActivationGate` khi chuyển cảnh. |
| *(Built-in Input Blocker)* | *(Managed by `UIService`)* | `Blocker` | — | `false` | Tự động bật bởi `UIOpenOptions.BlockInputDuringTransition` hoặc `_ui.SetInputBlocked(true)`. |

### 8.2 Chi Tiết Các Thành Phần HUD & Popup
1. **Top HUD (trong `PuzzleBoardView`)**:
   - **Level Badge**: `"LEVEL 24"` + tên Chương.
   - **Star Progress Bar**: Thanh fill mượt có 3 mốc vạch Sao (`1.0×`, `1.45×`, `2.0×` của `TargetScore`); từng ngôi sao bật sáng + nảy `OutBack` ngay khi đạt ngưỡng trong trận.
   - **Objective Chips (1–3 chip)**: Icon mục tiêu + số còn lại (`Score: 1,240/1,500`, `Ruby: 12`, `Ice: 6`), chuyển thành dấu tick xanh lá khi hoàn thành.
   - **Moves Counter**: Con số lớn nổi bật; chuyển màu đỏ cam và nhịp đập cảnh báo khi `MovesLeft <= 3`.
2. **Interactive Grid Board + Booster Bar**:
   - Lưới ô hỗ trợ **cả hai kiểu điều khiển**: (a) Click chọn ô 1 → Click ô 2 liền kề, và (b) **PointerDown + Drag quá `28 px`** theo 1 trong 4 hướng để swap tức thì bằng 1 ngón tay.
   - **Booster Bar**: 3 nút (`Hammer`, `Shuffle`, `+5 Moves`) kèm badge số lượng reactive (`ReactiveValue<int>`) và trạng thái viền sáng khi đang bật chế độ ngắm `Hammer`.
3. **Floating Combo & Score Popups**:
   - Quản lý bởi `IPrefabPoolService` (nhóm `"PuzzleUI_FX"`, `maxSize: 24`, `PoolLimitMode.RecycleOldest`), spawn tại tọa độ trung tâm cụm Match với text `"+240"`, `"CASCADE x3!"`, `"MEGA BLAST!"` bay lên `60 px` và mờ dần trong `650 ms` (`DespawnAfter(go, 0.65f)`).
4. **Priority Popup Queue & Back Navigation (`GoBackAsync`)**:
   - Khi hoàn thành màn 10: `PuzzleWinLoseState` gọi `EnqueueAsync<PuzzleResultPopupView>(model, priority: 100)` và `EnqueueAsync<MilestoneChestPopupView>(chestModel, priority: 90)`. `UIService` hiển thị Result trước; ngay khi người chơi bấm đóng/tiếp tục, Milestone Chest tự động bật lên tuần tự không chồng chéo.
   - Bấm phím `Escape` (Desktop) hoặc nút Back (Android) gọi `_ui.GoBackAsync(ct)`: kiểm tra `IBackHandler` của View trên cùng (nếu đang ngắm Hammer → hủy ngắm; nếu đang mở Pause/Map/XML → đóng Popup; nếu đang ở màn chơi chính → mở Pause Modal).
5. **In-Game XML Level Export / Import Tool (`PuzzleXmlToolPopupView`)**:
   - **Export Current Level**: Gọi `IStorageService.Save($"level_{id}", currentConfig, StorageOptions.Custom(exportDir, StorageFormat.Xml))` → hiển thị đường dẫn thực tế + nút Copy Path.
   - **Import XML Level**: Liệt kê các key `.xml` có sẵn qua `_storage.ListKeys(xmlOpt)` hoặc nhập tên file → `_storage.Load<PuzzleLevelConfig>(key, null, xmlOpt)` → kiểm duyệt biên hợp lệ (`GridSize ∈ [5, 8]`, `ColorCount ∈ [3, 6]`, `MaxMoves ∈ [5, 50]`, `TargetScore >= 100`) → nạp chơi thử ngay lập tức mà không ghi đè MasterData gốc.

---

## 9. Pipeline Âm Thanh Pitch Tăng Dần & Juice VFX

### 9.1 Danh Mục Âm Thanh Procedural & `AudioLibrarySO`
Toàn bộ SFX và BGM đều có thể tổng hợp procedural thành `AudioClip` PCM 22.05 kHz/44.1 kHz ở boot (không cần file rời để chạy được ngay) và dễ dàng thay thế bằng file `.wav`/`.ogg` qua Addressables key trong `AudioLibrarySO`:

| Clip ID | `AudioChannel` | Đặc tả sóng âm Procedural / Thiết kế âm thanh | `DefaultVolume` | `CooldownSeconds` | `MaxPolyphony` |
| :--- | :---: | :--- | :---: | :---: | :---: |
| `bgm_saga_loop` | `Music` | Hợp âm marimba/pad ngũ cung ấm áp lặp mượt (`Loop = true`), crossfade `0.8s`. | `0.35` | `0.0` | `1` |
| `puz_select` | `Ui` | Tiếng gõ pha lê ngắn `880 Hz`, `55 ms`, envelope decay nhanh. | `0.40` | `0.03` | `3` |
| `puz_swap` | `Sfx` | Tiếng gió lướt (filtered noise + sine sweep `300→620 Hz`), `110 ms`. | `0.45` | `0.04` | `3` |
| `puz_invalid` | `Sfx` | Tiếng cụp trầm (thud kép `180→110 Hz`), `140 ms`, tạo cảm giác bị dội ngược. | `0.55` | `0.08` | `2` |
| `puz_match` | `Sfx` | Chime trong trẻo (sine + harmonic bậc 2 `520→780 Hz`), `150 ms`. | `0.50` | `0.03` | `5` |
| `puz_special_create` | `Sfx` | Arpeggio 3 nốt đi lên sáng (`C5-E5-G5`), `220 ms`. | `0.60` | `0.05` | `3` |
| `puz_striped_zap` | `Sfx` | Tia laser quét tần số cao `1200→320 Hz`, `200 ms`. | `0.62` | `0.04` | `4` |
| `puz_bomb_boom` | `Sfx` | Nổ trầm punchy (`140→42 Hz` + white noise burst), `280 ms`. | `0.70` | `0.05` | `4` |
| `puz_rainbow_beam` | `Sfx` | Dải hợp âm lấp lánh kéo dài (`660→1760 Hz` shimmer), `380 ms`. | `0.72` | `0.06` | `3` |
| `puz_ice_crack` | `Sfx` | Tiếng băng nứt sắc gọn (high-pass burst `2800 Hz` + click), `120 ms`. | `0.55` | `0.03` | `5` |
| `puz_shuffle` | `Ui` | Chuỗi xào bài 4 nhịp nhanh, `360 ms`. | `0.50` | `0.15` | `2` |
| `puz_win` | `Ui` | Fanfare chiến thắng 4 nốt trưởng (`C5-E5-G5-C6`), `550 ms`. | `0.65` | `0.20` | `1` |
| `puz_lose` | `Ui` | Chuỗi 3 nốt giảm nhẹ (`G4-Eb4-C4`), `480 ms`. | `0.55` | `0.20` | `1` |

### 9.2 Công Thức Rising-Pitch Theo Cascade Combo
Mỗi bước Cascade liên tiếp tăng cao độ âm `puz_match` để tạo cảm giác hưng phấn dâng trào (Dopamine escalation) nhưng có giới hạn trần chống chói tai:
$$\text{Pitch}(\text{combo}) = \min\Big(2.0,\; 1.0 + 0.12 \times (\text{combo} - 1)\Big)$$
*(Chú thích: Với `combo` bắt đầu từ `1`, bước 1 = `1.00`, bước 2 = `1.12`, bước 3 = `1.24`, ..., đạt trần `2.00` ở combo $\ge 9$; khi áp dụng công thức `1.0 + 0.12 * combo` với chỉ số 0-based thì kết quả hoàn toàn tương đương.)*

Cấu hình phát trong `PuzzleResolveCascadeState`:
```csharp
var opt = AudioPlayOptions.DefaultSfx;
opt.Pitch = Mathf.Min(2.0f, 1.0f + 0.12f * (step.ComboIndex - 1));
opt.PitchVariance = 0.015f; // Biến thiên rất nhẹ tránh hiệu ứng comb-filtering
_audio.PlayAsync("puz_match", opt, ct).Forget();
```

### 9.3 Juice VFX Pipeline & Pooling An Toàn
- **Prewarm mượt không giật khung hình**: Khi vào Scene, gọi `await _pool.PrewarmAsync(...)` hoặc `Prewarm` đồng bộ cho 4 nhóm VFX đăng ký `_pool.RegisterSceneBoundGroup("PuzzleVFX")`:
  1. `vfx_gem_burst` (`maxSize: 48`, `PoolLimitMode.RecycleOldest`): Hạt nổ đổi màu theo `GemColor` ngay trong `IPoolable.OnSpawned()`.
  2. `vfx_ice_shatter` (`maxSize: 24`, `PoolLimitMode.RecycleOldest`): 6 mảnh tinh thể băng bắn xoay có trọng lực.
  3. `vfx_line_beam` (`maxSize: 16`, `PoolLimitMode.RecycleOldest`): Tia laser ngang/dọc cho `Striped` & `Giant Cross`.
  4. `vfx_shockwave` (`maxSize: 8`, `PoolLimitMode.RecycleOldest`): Vòng sóng xung kích cho `Bomb` & `Rainbow`.
- **Micro Screen-Shake**: Rung container bàn cờ (không rung HUD) biên độ `4 px` (`100 ms`) khi nổ `Bomb` và `9 px` (`180 ms`) khi kích hoạt `Bomb+Bomb`, `Striped+Bomb`, hoặc `Rainbow+Rainbow`.
- Mọi VFX tự động trả về pool bằng `_pool.DespawnAfter(go, duration)` dùng `ITimeService` (dừng lại đúng lúc khi người chơi Pause).

---

## 10. Lưu Trữ Đa Định Dạng & Đa Vị Trí

### 10.1 Ba Kênh Lưu Trữ Song Song Trên `IStorageService`
Demo 3 minh họa sức mạnh kiến trúc 3 trục trực giao (`Format × Location × Pipeline`) của `GameCore.Storage`:

| Dữ liệu | Key | `StorageOptions` | Định dạng & Bảo mật | Tần suất ghi |
| :--- | :--- | :--- | :--- | :--- |
| **Tiến độ Saga, Sao, Xu, Booster** | `"puzzle_progress"` | `StorageOptions.Secure("Puzzle_Slot1", compress: true)` | `Json` → `GZipCompressor` → `AES-256` → `PersistentData/Puzzle_Slot1/` + atomic `.tmp` + `.bak` | Debounced via `IAutoSaveService.MarkDirty(..., debounceSeconds: 1.0f)` + tự flush đồng bộ khi Pause/Quit. |
| **Cấu hình Âm thanh & Tùy chọn** | `"puzzle_settings"` | `StorageOptions.Prefs(encrypt: false)` | `Json` → `PlayerPrefs` (đọc/ghi nhanh tức thì, không giữ `.bak`). | Lưu trực tiếp khi đóng Settings hoặc debounce `0.4s` khi kéo slider. |
| **Xuất / Nhập Màn Chơi Tùy Chỉnh** | `$"level_{id}"` | `StorageOptions.Custom(exportDir, StorageFormat.Xml, encrypt: false)` | `Xml` (`XmlDataSerializer`) → `CustomPath` (`<persistentDataPath>/PuzzleExports/`), đọc được bằng text editor để designer chỉnh tay. | Theo thao tác nút Export / Import của người chơi. |

### 10.2 Schema Dữ Liệu & Di Trú Phiên Bản (`IVersionedData` + `ISaveMigrator`)
```csharp
[Serializable]
public sealed class PuzzleProgressSaveData : IVersionedData
{
    public int SchemaVersion { get; set; } = 2; // V1: chỉ có HighestUnlockedLevel + StarsByLevel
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
- **Migration V1 → V2 (`PuzzleProgressV1ToV2Migrator : ISaveMigrator`)**: Đăng ký qua `container.RegisterCollectionItem<ISaveMigrator>(...)`. Khi đọc file save từ bản prototype V1 (`SchemaVersion == 1`), migrator tự động khởi tạo `Coins = 150`, nạp `BoosterInventory` mặc định, khởi tạo `ClaimedMilestones` rỗng và nâng `SchemaVersion = 2`.

### 10.3 Luồng Ghi Nguyên Tử (Atomic Write) & Khôi Phục `.bak`
```mermaid
flowchart LR
    Dirty["Gameplay Change (Win / Spend Booster)"] --> AutoSave["IAutoSaveService.MarkDirty (debounce 1.0s)"]
    AutoSave --> Encode["NewtonsoftJsonSerializer → GZip → AES-256"]
    Encode --> WriteTmp["LocalFileBackend: Write puzzle_progress.json.tmp"]
    WriteTmp --> AtomicSwap["File.Replace(.tmp → .json, backup: .bak)"]
    AppPause["OnApplicationPause / Quit"] --> FlushSync["IAutoSaveService.FlushAllImmediate()"]
    FlushSync --> Encode

    Load["LoadAsync('puzzle_progress')"] --> ReadMain{"Đọc .json & giải mã thành công?"}
    ReadMain -- Có --> Migrate["ISaveMigrator (V1→V2)"] --> Ready["PuzzleSessionState.SaveData"]
    ReadMain -- Lỗi/Hỏng --> Preserve["Đổi tên file lỗi → .corrupt"]
    Preserve --> ReadBak{"File .bak tồn tại & hợp lệ?"}
    ReadBak -- Có --> Migrate
    ReadBak -- Không --> DefaultData["Trả về new PuzzleProgressSaveData()"]
```

---

## 11. Ma Trận Xử Lý Edge-Case & Kỹ Thuật Tối Ưu Hiệu Năng

### 11.1 Ma Trận 22 Edge-Case Quan Trọng Cần Kiểm Soát
| # | Tình huống Edge-Case | Rủi ro nếu không xử lý | Giải pháp kỹ thuật bắt buộc |
| :-: | :--- | :--- | :--- |
| 1 | **Click liên tiếp cực nhanh khi đang Cascade** | Kích hoạt 2 lượt Swap chồng nhau, hỏng bảng dữ liệu. | Kiểm tra `_state.InputLocked || _fsm.IsTransitioning` ở `HandleTileSelected`; input chỉ mở lại trong `PuzzleIdleInputState.EnterAsync`. |
| 2 | **Xung đột Click và Drag-Swipe trên cùng 1 ô** | Bắt đầu vuốt ô A sang B nhưng nhả chuột lại bắn thêm `OnClick` chọn B. | `PuzzleTileInputHandler` đặt cờ `_dragTriggered = true` khi vượt ngưỡng `28 px` và bỏ qua `OnPointerClick` trong cùng chu kỳ chạm. |
| 3 | **Chuỗi nổ kích hoạt đồng thời 2 Special cùng lúc** | Mất hiệu ứng 1 trong 2 Special hoặc trừ điểm sai. | Đẩy cả 2 vào `chainQueue` theo thứ tự BFS; chạy animation nổ cùng wave nhưng tính điểm cộng dồn đầy đủ. |
| 4 | **Vòng lặp vô hạn khi 2 quả Bomb nằm trong tầm nổ của nhau** | Treo game (`StackOverflow` / infinite loop). | Mọi ô Special đã đưa vào `chainQueue` được ghi ngay vào `HashSet<GridPos> triggeredSet`; không bao giờ xếp hàng lại lần 2. |
| 5 | **Swap `Rainbow` với ô có Ice Blocker (HP 1/2)** | Không rõ màu mục tiêu hoặc băng không chịu sát thương. | Nếu ô bên kia chứa Gem thường màu `C` (dù có Ice bên dưới), `Rainbow` xóa toàn bộ màu `C` **và** trừ `1` HP băng tại cả 2 ô Swap lẫn các ô băng chứa màu `C`. |
| 6 | **Swap `Rainbow + Rainbow` khi bàn cờ có Ice HP 2** | Người chơi kỳ vọng xóa hết nhưng Ice HP 2 giảm về HP 1. | Theo đúng luật: `Rainbow + Rainbow` gây đúng **1 sát thương** lên toàn bộ ô băng (HP2 → HP1, HP1 → 0) và xóa toàn bộ Gem; rõ ràng, công bằng và nhất quán. |
| 7 | **Special mới vừa sinh ra từ Match-4 bị nổ ngay trong cùng bước** | Viên Striped/Bomb mới tạo bị chính cú match sinh ra nó phá hủy. | Tách biệt tập `NewlySpawnedSpecials` khỏi `ClearedCells` của bước hiện tại; Special mới miễn nhiễm phá hủy cho tới bước Cascade kế tiếp. |
| 8 | **0 nước đi hợp lệ ngay sau khi Refill** | Người chơi bị kẹt cứng, không thể thao tác tiếp. | Cuối `PuzzleResolveCascadeState`, gọi `!_board.HasAnyValidMove()` → chuyển tự động sang `PuzzleDeadlockShuffleState`. |
| 9 | **Shuffle ngẫu nhiên 20 lần vẫn không ra nước đi hợp lệ** | Vòng lặp vô tận trong `AutoShuffle`. | Áp dụng nhánh Fallback đảm bảo 100%: cưỡng bức gán cùng 1 `ColorId` cho 3 ô cấu hình chữ L cách 1 swap và xác nhận không tự match sẵn. |
| 10 | **Thắng màn ở nước đi cuối cùng (`MovesLeft == 0`) nhờ Cascade** | Kiểm tra `MovesLeft <= 0` trước điều kiện thắng khiến người chơi bị xử Thua oan! | **Luôn kiểm tra `AreAllObjectivesMet()` TRƯỚC `MovesLeft <= 0`**, và chỉ kiểm tra sau khi vòng lặp Cascade hoàn toàn lắng xuống. |
| 11 | **Thắng màn sớm khi Cascade đang dở giữa chừng** | Cắt ngang combo đang nổ làm tụt cảm giác đã tay và hụt điểm Sao. | Không ngắt giữa vòng lặp `while (matches.Count > 0)`. Cho chạy hết chuỗi Cascade tích đủ điểm/sao rồi mới chuyển `PuzzleWinLoseState`. |
| 12 | **Dùng `Hammer` đập vào ô có `Rainbow` hoặc `Bomb`** | Búa phá mất Special vô ích thay vì kích nổ. | `Hammer` trên Special Tile sẽ **kích hoạt hiệu ứng của Special đó** (riêng `Rainbow` tự chọn màu nhiều nhất/mục tiêu), sau đó chạy Cascade bình thường. |
| 13 | **Dùng `Hammer` đập vào ô có Ice HP 2 không chứa Gem (nếu mở rộng) hoặc Gem+Ice** | Chỉ phá Gem mà quên trừ máu băng. | `Hammer` luôn áp dụng song song: phá/kích hoạt Gem + trừ `1` HP Ice tại tọa độ đích. |
| 14 | **Bấm nút Booster khi đang chạy animation Cascade** | Xung đột trạng thái giữa Booster và Cascade. | Mọi nút Booster bị vô hiệu hóa (`interactable = false`) và chặn thêm ở tầng Service khi `FSM.CurrentState is not PuzzleIdleInputState`. |
| 15 | **Pause game giữa lúc Gem đang rơi hoặc Cascade đang delay** | Animation vẫn chạy ngầm phía sau Popup Pause. | Mọi vòng lặp animation dùng `ITimeService.DeltaTime` và `UniTask.Delay(..., DelayType.DeltaTime)` dừng ngay khi `_time.SetPaused(true)`; riêng UI Fade dùng unscaled time. |
| 16 | **Cuộn nhanh 100 màn trên `VirtualScrollView` gây GC Spike** | Drop FPS trên mobile tầm trung do cấp phát string/closure. | `LevelGridItemView` tái sử dụng không cấp phát closure mới trong `Bind()`; cache chuỗi `"LV 1".."LV 100"` sẵn trong mảng tĩnh; không gắn `LayoutGroup`. |
| 17 | **Nổ `Rainbow + Rainbow` trên bàn `8×8` (64 ô) tràn VFX Pool** | Bùng nổ 64+ particle system làm tụt FPS xuống < 30. | Đặt trần `maxSize: 48` + `PoolLimitMode.RecycleOldest` trên `IPrefabPoolService`, đồng thời stagger spawn hạt theo sóng từ tâm (`3–4` ô/frame) giữ ổn định 60 FPS. |
| 18 | **Bấm đúp nhanh nút mở Popup Map / Settings** | Mở 2 bản sao Popup chồng lên nhau hoặc lệch stack lịch sử. | `IUIService.OpenAsync<TView>` có sẵn in-flight lock (`_inFlightOpens`) chặn tuyệt đối mở trùng lặp. |
| 19 | **File save `.json` bị hỏng do mất điện giữa chừng** | Crash khi deserialize hoặc mất trắng tiến độ 100 màn. | `LocalFileBackend` ghi atomic `.tmp → .json` tạo `.bak`; khi `LoadAsync` lỗi sẽ lưu bản hỏng sang `.corrupt` và tự động khôi phục từ `.bak`. |
| 20 | **Import file XML bị sửa tay sai cấu trúc hoặc giá trị âm (`GridSize = 99`)** | `IndexOutOfRangeException` hoặc tràn bộ nhớ khi dựng bàn cờ. | `PuzzleXmlImportValidator` kiểm tra `null`, bắt `XmlException`, clamp & reject mọi trường vượt biên (`GridSize ∈ [5..8]`, `ColorCount ∈ [3..6]`, `MaxMoves ∈ [5..50]`) và hiển thị Toast lỗi rõ ràng. |
| 21 | **Unload Scene hoặc Restart màn giữa lúc `ResolveCascadeState` đang chờ `UniTask.Delay`** | Rò rỉ Task, ghi đè dữ liệu bàn mới hoặc `MissingReferenceException`. | Mọi `await` nhận `ct` liên kết từ `_levelCts` & `SceneCancellationToken`; bắt `OperationCanceledException` sạch sẽ; `SubscriptionBag` và `IAssetScope` tự `Dispose()`. |
| 22 | **Chạy bản build WebGL không hỗ trợ hệ thống file cục bộ** | Ghi file `PersistentData` thất bại trên trình duyệt. | `StorageService.NormalizeOptionsForPlatform` tự động định tuyến `StorageLocation.PersistentData` sang `PlayerPrefs`/IndexedDB trên `UNITY_WEBGL`; riêng XML Export trên WebGL chuyển sang copy chuỗi XML vào Clipboard/RawText preview. |

### 11.2 Ngân Sách Hiệu Năng (Performance Budget — 60 FPS Target)
| Hạng mục | Ngân sách mục tiêu | Biện pháp kỹ thuật áp dụng |
| :--- | :---: | :--- |
| **Frame Time (Gameplay bình thường)** | `< 8.0 ms` (CPU) | Pure C# `PuzzleBoardEngine` không dùng `MonoBehaviour.Update` trên từng ô (49–64 ô được 1 `PuzzleBoardView` điều phối tập trung). |
| **Frame Time (Peak Rainbow+Rainbow)** | `< 14.0 ms` (CPU) | VFX Pool `RecycleOldest` (`maxSize: 48`), Audio `MaxPolyphony` & `CooldownSeconds`, không cấp phát `List`/`HashSet` mới trong vòng lặp Cascade (tái sử dụng buffer nội bộ). |
| **GC Allocation (Idle / Scrolling 100 Levels)** | `0 B / frame` | `readonly struct` EventBus, `ReactiveList` struct notification, `VirtualScrollView` không dùng `LayoutGroup`, cache chuỗi HUD. |
| **Draw Calls (Board + HUD)** | `< 25` Batches | Đóng gói toàn bộ Sprite Gem + Special + Ice + UI Icons vào 1 `SpriteAtlas`; tách Canvas `Screen` và Canvas `Popup` để animation bàn cờ không làm dirty Canvas tĩnh. |
| **RAM Footprint (UI + Audio + VFX)** | `< 65 MB` | `ViewClosePolicy.DestroyAndRelease` cho Popup ít dùng (`MilestoneChest`, `XmlTool`); `IAssetScope` giải phóng asset ngay khi đóng View/Scene. |

---

## 12. Cây Scene, Blueprint Prefab & Kế Hoạch Kiểm Thử

### 12.1 Kiến Trúc Assembly (`.asmdef`) & Cây Scene
```text
Assets/Game/Features/MatchPuzzle/
├── GameCore.Demo.MatchPuzzle.Domain.asmdef       # References: GameCore.Kernel, GameCore.Abstractions, UniTask (Pure C# — 0 Unity UI)
├── GameCore.Demo.MatchPuzzle.Presentation.asmdef # References: Domain, GameCore.Kernel, GameCore.Abstractions, GameCore.UI, UniTask
├── GameCore.Demo.MatchPuzzle.Bootstrap.asmdef    # References: All GameCore.* Concrete Installers + Domain + Presentation (Composition Root ONLY)
└── Tests/
    ├── EditMode/GameCore.Demo.MatchPuzzle.Tests.EditMode.asmdef
    └── PlayMode/GameCore.Demo.MatchPuzzle.Tests.PlayMode.asmdef
```

**Cấu trúc Hierarchy Scene (`MatchPuzzle.unity` — 100% Clean Composition Root):**
```text
MatchPuzzle.unity
├── [Bootstrapper] PuzzleDemoBootstrapper   (Hoặc PuzzleSceneScopeBootstrapper khi boot từ Boot.unity)
├── Main Camera                             (Orthographic, Solid Color #141926)
├── EventSystem                             (StandaloneInputModule / InputSystemUIInputModule)
└── [Runtime Auto-Created by GameCore]
    ├── [GameCore_TickRunner]               (DontDestroyOnLoad — điều phối ITickable / IUnscaledTickable)
    ├── [GameCore_UIRoot]                   (6 Sub-Canvas: Background, Screen, Popup, Toast, Overlay, Blocker)
    │   ├── Layer_Screen/PuzzleBoardView
    │   ├── Layer_Popup/PuzzleLevelSelectPopupView (chứa PuzzleLevelVirtualGrid + ~28 pooled LevelGridItemView)
    │   ├── Layer_Popup/PuzzleResultPopupView
    │   └── Layer_Toast/PuzzleComboToastView
    ├── [GameCore_AudioRoot]                (Pooled AudioSources + 2 BGM Crossfade Sources)
    └── [GameCore_PoolRoot]                 (Groups: "PuzzleVFX", "PuzzleUI_FX" — Scene-Bound)
```

### 12.2 Blueprint Prefab & ScriptableObject
| Tài nguyên | Đường dẫn chuẩn / Key | Thành phần cốt lõi |
| :--- | :--- | :--- |
| `PuzzleUICatalog.asset` | `Assets/Game/Configs/PuzzleUICatalog.asset` | `UICatalogSO` ánh xạ 6 View Type → Prefab hoặc Addressables key. |
| `PuzzleAudioLibrary.asset` | `Assets/Game/Configs/PuzzleAudioLibrary.asset` | `AudioLibrarySO` khai báo 13 `AudioClipEntry` + `ChannelMixers` (`Music`, `Sfx`, `Ui`). |
| `PuzzlePoolCatalog.asset` | `Assets/Game/Configs/PuzzlePoolCatalog.asset` | `PoolCatalogSO` cấu hình Prewarm & `PoolLimitMode.RecycleOldest` cho 4 VFX + Floating Score Text. |
| `PF_PuzzleBoardView.prefab` | `Assets/Game/Prefabs/UI/PF_PuzzleBoardView.prefab` | Top HUD (Level, StarsBar, Objectives, Moves), `BoardContainer` (`RectMask2D`), Bottom Booster Bar. |
| `PF_PuzzleTileCell.prefab` | `Assets/Game/Prefabs/UI/PF_PuzzleTileCell.prefab` | `Image` (CellBg), `Image` (GemSprite), `Image` (SpecialOverlay), `Image` (IceLayer), `Image` (SelectHighlight), `PuzzleTileInputHandler`. |
| `PF_LevelSelectPopup.prefab` | `Assets/Game/Prefabs/UI/PF_LevelSelectPopup.prefab` | Header tổng sao (`X / 300 ★`), nút `Jump To Current`, `ScrollRect` + `PuzzleLevelVirtualGrid` (không `LayoutGroup`). |
| `PF_LevelGridItem.prefab` | `Assets/Game/Prefabs/UI/PF_LevelGridItem.prefab` | `LevelGridItemView : IVirtualScrollItem<LevelEntryModel>` (Background, LevelText, 3 Star Icons, Lock/Chest Badge). |

### 12.3 Kế Hoạch Kiểm Thử Xác Minh (Verification Test Plan)

#### A. EditMode Unit Tests (Pure C# Headless — Chạy < 2 giây trên CI)
1. **Board Generation & Invariants (`BoardEngineTests`)**:
   - `GenerateBoard_HasZeroInitialMatches_AndAtLeastOneValidMove`: Chạy với 500 seed ngẫu nhiên cho cả `7×7` (5 màu) và `8×8` (6 màu).
   - `AreAdjacent_RejectsDiagonalsAndSameCell`: Xác nhận chỉ chấp nhận Manhattan distance = `1`.
2. **Match Classification & Special Spawning (`SpecialCreationTests`)**:
   - Kiểm chứng tạo đúng `StripedH` / `StripedV` cho Match-4 theo hướng swap.
   - Kiểm chứng tạo `Bomb` cho hình chữ **L**, **T**, và dấu **+** ở mọi phép xoay 90°.
   - Kiểm chứng tạo `Rainbow` cho Match-5 thẳng và ưu tiên `Rainbow` khi đoạn 5 giao với chữ T.
3. **Ma trận 6 Tổ Hợp Special×Special & Chain Reaction (`SpecialComboTests`)**:
   - 6 test độc lập cho: `Striped+Striped`, `Striped+Bomb` (đúng 3 hàng + 3 cột), `Bomb+Bomb` (đúng 25 ô `5×5` khi ở tâm, clamp biên khi ở góc), `Rainbow+Gem`, `Rainbow+Special` (biến đổi toàn bộ màu đích rồi kích nổ hết), `Rainbow+Rainbow` (quét sạch 100% bàn cờ).
   - `ChainBlast_TwoAdjacentBombs_TerminatesWithoutInfiniteLoop`: Xác nhận `triggeredSet` chặn lặp vô hạn.
4. **Blocker, Booster, Deadlock & Hint (`MechanicsTests`)**:
   - `IceBlocker_HP2_TakesTwoSeparateHitsToClear`: Xác nhận HP 2 → 1 → 0 và giảm `IceRemaining`.
   - `HammerBooster_OnSpecialTile_TriggersSpecialEffect`: Xác nhận Hammer kích nổ Bomb/Striped.
   - `DeadlockDetector_DetectsZeroMoves_AndAutoShuffleGuaranteesValidMove`: Dựng bàn cờ deadlock thủ công → xác nhận `HasAnyValidMove() == false` → gọi `AutoShuffle()` → xác nhận `HasAnyValidMove() == true` và không tự match sẵn.
   - `HintService_PrioritizesSpecialComboOverNormalMatch3`: Xác nhận trọng số gợi ý chính xác.
5. **100-Level Balance, Storage Migration & XML Validation (`ProgressionAndStorageTests`)**:
   - `LevelRepository_All100Levels_ValidBoundsAndIncreasingChallenge`: Kiểm tra 100 màn không ngoại lệ, `TargetScore > 0`, `MaxMoves >= 10`.
   - `MonteCarlo_10000Swaps_NoExceptionOrNaN`: Chạy mô phỏng ngẫu nhiên 10.000 lượt swap trên bàn cờ đảm bảo không có trạng thái trống rỗng sau Refill.
   - `SaveMigrator_V1ToV2_PreservesStarsAndAddsDefaultBoosters`: Kiểm thử nâng cấp dữ liệu save.
   - `XmlLevelImport_RejectsMalformedOrOutOfRangeConfig`: Kiểm thử từ chối XML hỏng / `GridSize = 99`.

#### B. PlayMode End-to-End Tests (Unity Runtime Integration)
1. **`PlayMode_FullSwapAndCascadeLoop_UpdatesScoreAndAudioPitch`**: Khởi chạy `PuzzleDemoBootstrapper`, bơm seed cố định có sẵn bước tạo Cascade x2, giả lập 2 click hợp lệ → xác nhận FSM đi qua `PuzzleIdleInputState → PuzzleSwapState → PuzzleResolveCascadeState → PuzzleIdleInputState`, điểm tăng đúng công thức và input khóa chặt trong suốt pha animation.
2. **`PlayMode_InvalidSwap_BouncesBackWithoutConsumingMove`**: Giả lập swap không tạo match → xác nhận `MovesLeft` không đổi và vị trí 2 ô trở về ban đầu.
3. **`PlayMode_VirtualScrollView_100Levels_MaintainsLowInstanceCountAndJumps`**: Mở `PuzzleLevelSelectPopupView`, xác nhận số child active của `Content` $\le 32$ dù `LevelCatalogItems.Count == 100`, gọi `JumpToIndexAsync(74)` → xác nhận ô `LV 75` nằm trong khung nhìn và click chọn mở đúng màn 75.
4. **`PlayMode_WinMilestoneLevel10_ShowsResultThenChestInPriorityOrder`**: Giả lập hoàn thành màn 10 → xác nhận `PuzzleResultPopupView` (priority 100) mở trước; sau khi đóng Result, `MilestoneChestPopupView` (priority 90) tự động mở kế tiếp và cộng đúng `+200 Coins` cùng Booster.
5. **`PlayMode_EncryptedSaveBackupRecovery_AndXmlExportImport`**: Lưu tiến độ qua `StorageOptions.Secure("Puzzle_Slot1")`, cố tình ghi rác đè file `.json` chính (giữ `.bak`), tải lại → xác nhận khôi phục nguyên vẹn từ `.bak`; thực hiện Export XML màn hiện tại → đọc lại qua Import XML → xác nhận trùng khớp 100% thông số.
6. **`PlayMode_SceneUnloadMidCascade_CancelsCleanlyWithZeroLeaks`**: Kích hoạt Cascade rồi lập tức hủy `CancellationToken` / unload scene → xác nhận không có exception log, `PrefabPoolService` đã dọn sạch nhóm `"PuzzleVFX"`, và mọi `SubscriptionBag` / `IAssetScope` đã giải phóng.
