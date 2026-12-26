#if GAMECORE_INPUT && GAMECORE_PLATFORM
using System.Collections;
using Cysharp.Threading.Tasks;
using GameCore.Abstractions;
using GameCore.Demo.SurvivorIO;
using GameCore.Inputs;
using GameCore.Kernel;
using GameCore.Platforms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GameCore.Demo.PlayModeTests
{
    /// <summary>Plays the real Survivor scene with simulated devices.</summary>
    public sealed class SurvivorInputPlatformPlayModeTests : InputTestFixture
    {
        private Keyboard _keyboard;
        private Gamepad _pad;
        private SurvivorSimulationSystem _sim;

        public override void TearDown()
        {
            foreach (var boot in Object.FindObjectsByType<AppBootstrapper>(FindObjectsSortMode.None))
                Object.DestroyImmediate(boot.gameObject);
            base.TearDown();
        }

        private IEnumerator Load()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _pad = InputSystem.AddDevice<Gamepad>();
            yield return SceneManager.LoadSceneAsync("Demo2_SurvivorIO", LoadSceneMode.Single);
            // GameCore Debug may have made its own EventSystem before the scene brought one.
            foreach (var es in Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
                if (es.gameObject.scene.name == "Demo2_SurvivorIO") EventSystem.current = es;
            yield return Wait(0.5f);
            _sim = Core.Get<SurvivorSimulationSystem>();
            Assert.AreEqual(InputContext.Gameplay, Core.Get<IInputService>().ActiveContext);
        }

        // Longer than the popup fade.
        private static IEnumerator Wait(float seconds = 0.35f) { yield return new WaitForSecondsRealtime(seconds); }

        private IEnumerator Tap(ButtonControl button)
        {
            Press(button, queueEventOnly: true);
            yield return Wait(0.05f);
            Release(button, queueEventOnly: true);
            yield return Wait();
        }

        private static bool ShopOpen => Core.UI.IsOpen<SurvivorPauseTalentPopupView>();

        [UnityTest]
        public IEnumerator Gamepad_moves_the_hero_and_uses_the_pause_shop()
        {
            yield return Load();
            float x = _sim.PlayerTransform.position.x;
            Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
            yield return Wait(0.2f);
            Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
            Assert.Greater(_sim.PlayerTransform.position.x, x + 0.1f);
            yield return Wait(0.05f);

            yield return Tap(_pad.startButton);
            Assert.IsTrue(ShopOpen, "Start opens the shop.");
            Assert.IsTrue(Core.Time.IsPaused);
            var selected = EventSystem.current.currentSelectedGameObject;
            Assert.IsNotNull(selected, "The shop has the gamepad focus.");
            Assert.IsNotNull(selected.GetComponentInParent<SurvivorPauseTalentPopupView>());

            yield return Tap(_pad.buttonEast);
            Assert.IsFalse(ShopOpen, "B closes it.");
            Assert.IsFalse(Core.Time.IsPaused);
        }

        [UnityTest]
        public IEnumerator Escape_and_P_open_and_close_the_pause_shop_once()
        {
            yield return Load();
            foreach (var key in new[] { _keyboard.escapeKey, _keyboard.pKey })
            {
                yield return Tap(key);
                Assert.IsTrue(ShopOpen, $"{key.name} opens the shop.");
                yield return Tap(key);
                Assert.IsFalse(ShopOpen, $"{key.name} closes the shop and does not open it again.");
                Assert.IsFalse(Core.Time.IsPaused);
            }
        }

        [UnityTest]
        public IEnumerator Losing_the_gamepad_pauses()
        {
            yield return Load();
            Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
            yield return Wait(0.1f);
            InputSystem.RemoveDevice(_pad);
            yield return Wait();
            Assert.IsTrue(ShopOpen);
        }

        [UnityTest]
        public IEnumerator Game_over_sends_the_score_and_can_be_retried_with_a_gamepad()
        {
            yield return Load();
            var platform = Core.Get<IPlatformService>();
            Core.Events.Publish(new SurvivorWaveStartedEvent(5, false));
            Assert.IsTrue(platform.IsAchievementUnlocked("SURVIVOR_WAVE_5"));

            int kills = Core.Get<SurvivorRunState>().Kills.Value;
            _sim.TriggerGameOver();
            yield return Wait();
            Assert.IsTrue(platform.IsAchievementUnlocked("SURVIVOR_FIRST_RUN"));
            var scores = platform.GetScoresAsync("SURVIVOR_KILLS").GetAwaiter().GetResult();
            Assert.AreEqual(1, scores.Count);
            Assert.GreaterOrEqual(scores[0].Score, kills);
            var popup = Core.UI.Get<SurvivorGameOverPopupView>();
            Assert.IsTrue(System.Array.Exists(popup.GetComponentsInChildren<Text>(), t => t.text.Contains("BEST (Local)")));

            yield return Tap(_pad.dpad.down); // the first press only shows the focus
            yield return Tap(_pad.buttonSouth);
            Assert.IsFalse(Core.UI.IsOpen<SurvivorGameOverPopupView>());
            Assert.IsFalse(Core.Time.IsPaused);
        }
    }
}
#endif
