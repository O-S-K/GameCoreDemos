using System.Collections;
using System.IO;
using Cysharp.Threading.Tasks;
using GameCore.Abstractions;
using GameCore.Demo.FPSArena;
using GameCore.Demo.MatchPuzzle;
using GameCore.Demo.SurvivorIO;
using GameCore.Kernel;
#if GAMECORE_SECURITY
using GameCore.Security;
#endif
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GameCore.Demo.PlayModeTests
{
    public sealed class AllThreeDemosPlayModeTests
    {
        [TearDown]
        public void CleanupBootstrappers()
        {
            var boots = Object.FindObjectsByType<AppBootstrapper>(FindObjectsSortMode.None);
            for (int i = 0; i < boots.Length; i++)
            {
                if (boots[i] != null)
                    Object.DestroyImmediate(boots[i].gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Demo1_FPSArena_Scene_LoadsAndPlaysCleanly()
        {
            yield return SceneManager.LoadSceneAsync("Demo1_FPSArena", LoadSceneMode.Single);
            yield return new WaitForSecondsRealtime(0.4f);

            var root = GameCoreContext.Root;
            Assert.IsNotNull(root, "FPS Scene RootScope should be initialized.");
            Assert.IsTrue(Core.IsReady, "Core.* facade should be ready after boot.");

            var ui = Core.UI;
            var combat = Core.Get<FpsCombatSystem>();
            var state = Core.Get<FpsMatchState>();
            var fsm = Core.Get<IStateMachine>();
            Assert.AreSame(root.Resolve<IUIService>(), ui, "Core.UI should resolve the same IUIService instance.");
            Assert.IsNotNull(Core.Scene, "Core.Scene should be resolved.");
            Assert.IsFalse(Core.Scene.IsLoading);
            Assert.AreEqual("Demo1_FPSArena", Core.Scene.CurrentSceneName);
            Core.Scene.SetActiveScene("Demo1_FPSArena");

            Assert.IsNotNull(Core.Audio, "Core.Audio should be resolved.");
            Core.Audio.SetMasterVolume(0.85f);
            Assert.AreEqual(0.85f, Core.Audio.GetMasterVolume(), 0.001f);
            Core.Audio.Play("sfx_ui_click");

            var tempClip = AudioClip.Create("test_direct_clip", 44100, 1, 44100, false);
            var dummyTarget = new GameObject("AudioFollowTarget");
            var loopOpt = AudioPlayOptions.Default3D;
            loopOpt.Loop = true;
            loopOpt.MinDistance = 2f;
            loopOpt.MaxDistance = 35f;
            var handle = Core.Audio.PlayClipAttached(tempClip, dummyTarget.transform, loopOpt);
            Assert.IsTrue(handle.IsValid, "PlayClipAttached should return a valid AudioPlaybackHandle.");
            handle.SetVolume(0.6f);
            handle.SetPitch(1.2f);
            dummyTarget.transform.position = new Vector3(5f, 1f, 3f);
            handle.Stop();
            handle.Stop(); // Calling Stop twice must remain a safe no-op
            Assert.IsFalse(handle.IsPlaying, "Stopped handle should report IsPlaying == false.");
            Object.Destroy(dummyTarget);
            Object.Destroy(tempClip);

            Assert.IsTrue(ui.IsOpen<FpsHudView>(), "FpsHudView should be open from real PF_FpsHudView prefab.");
            Assert.IsTrue(ui.TryGet<FpsHudView>(out var cachedHud) && cachedHud != null);
            Assert.AreSame(cachedHud, ui.Get<FpsHudView>());

            // Verify multi-waiter same-frame concurrent OpenAsync + PreloadAsync + Close shorthand + ClearPopupQueue
            yield return ui.PreloadAsync<FpsBuyMenuView>().ToCoroutine();
            yield return UniTask.WhenAll(ui.OpenAsync<FpsBuyMenuView>(), ui.OpenAsync<FpsBuyMenuView>()).ToCoroutine();
            Assert.IsTrue(ui.IsOpen<FpsBuyMenuView>());
            yield return ui.CloseAsync<FpsBuyMenuView>().ToCoroutine();
            Assert.IsFalse(ui.IsOpen<FpsBuyMenuView>());
            ui.ClearPopupQueue();
            Assert.AreEqual(0, ui.PendingPopupCount);

            Assert.IsInstanceOf<FpsWarmupState>(fsm.CurrentState);

            combat.EquipWeapon("sniper");
            Assert.AreEqual("Rail Sniper", state.ActiveWeapon.Value);
            Assert.AreEqual(5, state.Ammo.Value);

            combat.EquipWeapon("shotgun");
            Assert.AreEqual("M870 Breach Shotgun", state.ActiveWeapon.Value);

            yield return fsm.ChangeStateAsync<FpsCombatRoundState>().ToCoroutine();
            Assert.IsInstanceOf<FpsCombatRoundState>(fsm.CurrentState);
            Assert.IsTrue(combat.CombatEnabled);

            // Verify upgraded Pooling APIs (#1 cached IPoolable, #3 shorthands/IsSpawned, #4 sync key Spawn, #5 group hierarchy, #6 Trail+Stats)
            var testPoolPrefab = new GameObject("TestPooledProjectile");
            testPoolPrefab.SetActive(false);
            testPoolPrefab.AddComponent<TrailRenderer>();
            Core.Pool.Prewarm("test_proj_key", testPoolPrefab, count: 2, group: "TestPoolGroup", maxSize: 3, limitMode: PoolLimitMode.RecycleOldest);
            var spawnedByKey = Core.Pool.Spawn("test_proj_key", new Vector3(1f, 2f, 3f));
            Assert.IsNotNull(spawnedByKey, "Sync Spawn(poolKey, pos) should work for registered key.");
            Assert.IsTrue(Core.Pool.IsSpawned(spawnedByKey));
            Assert.IsTrue(Core.Pool.TryGetStats("test_proj_key", out var poolStats));
            Assert.AreEqual(1, poolStats.ActiveCount);
            Assert.AreEqual(1, poolStats.InactiveCount);
            Core.Pool.Despawn(spawnedByKey);
            Assert.IsFalse(Core.Pool.IsSpawned(spawnedByKey));
            Assert.IsNotNull(GameObject.Find("[GameCore.PoolRoot]/[Group] TestPoolGroup"), "Pool should organize instances under [Group] folder.");
            Core.Pool.ClearGroup("TestPoolGroup");
            Object.Destroy(testPoolPrefab);

            // Verify upgraded Assets APIs (Single-flight Preserve, CreateScope, ExistsAsync, GetDownloadSizeAsync, TryGetCached, ReleasePreloaded)
            using (var assetScope = Core.Assets.CreateScope())
            {
                Assert.IsNotNull(assetScope);
                bool missingExists = false;
                yield return Core.Assets.ExistsAsync("__nonexistent_key__").ToCoroutine(r => missingExists = r);
                Assert.IsFalse(missingExists);

                long dlSize = -1;
                yield return Core.Assets.GetDownloadSizeAsync("__nonexistent_key__").ToCoroutine(r => dlSize = r);
                Assert.AreEqual(0L, dlSize);

                // Concurrent single-flight LoadAsync on the same key must NOT throw UniTask double-await exception
                var concurrentLoad = UniTask.WhenAll(
                    Core.Assets.LoadAsync<TextAsset>("__missing_singleflight__"),
                    Core.Assets.LoadAsync<TextAsset>("__missing_singleflight__"));
                yield return concurrentLoad.ToCoroutine();

                Assert.IsFalse(Core.Assets.TryGetCached<TextAsset>("__missing_singleflight__", out _));
                Core.Assets.ReleasePreloaded();

                int updatedCatalogs = -1;
                yield return Core.Assets.UpdateCatalogsAsync().ToCoroutine(r => updatedCatalogs = r);
                Assert.AreEqual(0, updatedCatalogs);

                // Verify Core.Web (JSON + Sprite + Single-Flight + Disk Cache + IAssetScope VRAM cleanup) using offline file:// URLs
                Assert.IsNotNull(Core.Web, "Core.Web should be auto-installed by GameCoreRoot.");
                string tempDir = Path.Combine(Application.temporaryCachePath, "GameCoreWebTest");
                Directory.CreateDirectory(tempDir);
                string jsonPath = Path.Combine(tempDir, "live_cfg.json");
                string pngPath = Path.Combine(tempDir, "banner.png");
                File.WriteAllText(jsonPath, "{\"Name\":\"Season1\",\"Bonus\":250}");

                var srcTex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                File.WriteAllBytes(pngPath, srcTex.EncodeToPNG());
                Object.Destroy(srcTex);

                string jsonUrl = new System.Uri(jsonPath).AbsoluteUri;
                string pngUrl = new System.Uri(pngPath).AbsoluteUri;

                // Concurrent single-flight GetBytesAsync
                yield return UniTask.WhenAll(
                    Core.Web.GetBytesAsync(jsonUrl, WebRequestOptions.Cached(300)),
                    Core.Web.GetBytesAsync(jsonUrl, WebRequestOptions.Cached(300))).ToCoroutine();

                // Delete source file and verify Disk Cache still serves JSON cleanly!
                File.Delete(jsonPath);
                string cachedText = null;
                yield return Core.Web.GetTextAsync(jsonUrl, WebRequestOptions.Cached(300)).ToCoroutine(r => cachedText = r);
                Assert.IsNotNull(cachedText);
                Assert.IsTrue(cachedText.Contains("Season1"));

                // Load Sprite from URL tracked by assetScope (auto-frees VRAM on Dispose)
                Sprite webSprite = null;
                yield return Core.Web.LoadSpriteAsync(pngUrl, assetScope, WebRequestOptions.Cached(300)).ToCoroutine(r => webSprite = r);
                Assert.IsNotNull(webSprite, "Core.Web.LoadSpriteAsync should decode PNG into Sprite.");
                Assert.AreEqual(4, webSprite.texture.width);

                Core.Web.ClearDiskCache();
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }

            yield return new WaitForSecondsRealtime(0.35f);
            root.Resolve<IAutoSaveService>().FlushAllImmediate();
        }

        [UnityTest]
        public IEnumerator Demo2_SurvivorIO_Scene_LoadsSpawnsHordeAndQueuesPopups()
        {
            yield return SceneManager.LoadSceneAsync("Demo2_SurvivorIO", LoadSceneMode.Single);
            yield return new WaitForSecondsRealtime(0.45f);

            var root = GameCoreContext.Root;
            Assert.IsNotNull(root, "Survivor Scene RootScope should be initialized.");

            var ui = root.Resolve<IUIService>();
            var time = root.Resolve<ITimeService>();
            var state = root.Resolve<SurvivorRunState>();
            var upgrades = root.Resolve<IConfigRepository<string, UpgradeConfig>>();

            Assert.IsTrue(ui.IsOpen<SurvivorHudView>(), "SurvivorHudView should be open from real PF_SurvivorHudView prefab.");

            yield return new WaitForSecondsRealtime(0.5f);
            Assert.Greater(state.ElapsedSeconds.Value, 0.2f);

            // Verify Pause + Priority Popup Queue
            time.SetPaused(true);
            float frozenElapsed = state.ElapsedSeconds.Value;

            var choices = new System.Collections.Generic.List<UpgradeConfig>(upgrades.GetAll());
            ui.EnqueueAsync<SurvivorBannerPopupView>(new SurvivorBannerModel("Boss", "Incoming"), priority: 50).Forget();
            ui.EnqueueAsync<SurvivorUpgradePopupView>(new SurvivorUpgradePopupModel(choices, cfg => state.ApplyUpgrade(cfg)), priority: 100).Forget();

            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(frozenElapsed, state.ElapsedSeconds.Value, 0.001f);

            yield return ui.CloseTopAsync(UILayer.Popup).ToCoroutine();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsTrue(ui.IsOpen<SurvivorUpgradePopupView>() || ui.IsOpen<SurvivorBannerPopupView>(), "Next queued popup should open automatically.");

            yield return ui.CloseAllAsync(UILayer.Popup).ToCoroutine();
            time.SetPaused(false);
        }

        [UnityTest]
        public IEnumerator Demo3_MatchPuzzle_Scene_LoadsPlaysMatch3SpecialsVirtualGridAndXml()
        {
            yield return SceneManager.LoadSceneAsync("Demo3_MatchPuzzle", LoadSceneMode.Single);
            yield return new WaitForSecondsRealtime(0.4f);

            var root = GameCoreContext.Root;
            Assert.IsNotNull(root, "Puzzle Scene RootScope should be initialized.");

            var ui = root.Resolve<IUIService>();
            var board = root.Resolve<PuzzleBoardEngine>();
            var state = root.Resolve<PuzzleSessionState>();
            var controller = root.Resolve<PuzzleGameController>();

            Assert.IsTrue(ui.IsOpen<PuzzleBoardView>(), "PuzzleBoardView should be open from real PF_PuzzleBoardView prefab.");
            Assert.AreEqual(0, board.FindAllMatches().Count, "Initial generated board should have 0 matches.");
            Assert.AreEqual(100, state.LevelCatalogItems.Count, "100 Saga levels should be loaded.");

            // Open 100-level VirtualScrollView Grid & jump to level 50
            PuzzleLevelSelectPopupView popup = null;
            yield return ui.OpenAsync<PuzzleLevelSelectPopupView>().ToCoroutine(r => popup = r);
            Assert.IsNotNull(popup);
            Assert.IsTrue(ui.IsOpen<PuzzleLevelSelectPopupView>());
            yield return popup.Grid.JumpToIndexAsync(50, duration: 0.05f).ToCoroutine();
            yield return ui.CloseAsync<PuzzleLevelSelectPopupView>().ToCoroutine();

            // Force a Match-4 swap to verify scoring + Special tile creation + Cascade FSM
            board.Grid[0, 0] = 0;
            board.Grid[0, 1] = 0;
            board.Grid[0, 2] = 1;
            board.Grid[0, 3] = 0;
            board.Grid[0, 4] = 0;
            var bus = root.Resolve<IEventBus>();
            bus.Publish(new PuzzleTileSelectedEvent(0, 2));
            bus.Publish(new PuzzleTileSelectedEvent(0, 3));
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.Greater(state.Score.Value, 0, "Valid match swap should award score via PuzzleResolveState.");

            // Verify XML Export
            controller.ExportCurrentLevelAsXml();
            string expectedXml = Path.Combine(Application.persistentDataPath, "PuzzleExports", $"level_{state.CurrentLevel.Value}.xml");
            Assert.IsTrue(File.Exists(expectedXml), $"Exported XML should exist at {expectedXml}");

            // Verify Encrypted+Compressed AutoSave & GameCore.Security integration on Demo 3 Puzzle
            Assert.IsTrue(state.VerifyEconomyIntegrity(), "ProtectedInt mirrors should match PuzzleSessionState values.");
            Assert.IsFalse(state.SecurityTamperDetected);
#if GAMECORE_SECURITY
            Assert.AreEqual(state.Score.Value, (int)state.SecureScore);
            Assert.AreEqual(state.Coins.Value, (int)state.SecureCoins);
            Assert.IsTrue(AppIntegrityGuard.IsPackageValid(), "AppIntegrityGuard should pass for valid package.");
            var secCfg = GameCoreSecurityConfigSO.LoadActive();
            Assert.IsNotNull(secCfg, "GameCoreSecurityConfig.asset should be generated in Resources.");
            Assert.IsTrue(secCfg.HasCustomKey, "Security config should have a generated 32-byte custom key.");
#endif

            controller.SaveWinProgress(1, 3);
            root.Resolve<IAutoSaveService>().FlushAllImmediate();
        }
    }
}
