using System.Collections;
using GameCore.Tutorials;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GameCore.Demo.Quest.Tests
{
    /// <summary>Runs the quest demo with the GameCore Tutorial package and walks the whole first-session tutorial.</summary>
    public sealed class QuestTutorialPlayTests
    {
        private GameObject _boot;

        [TearDown]
        public void TearDown()
        {
            var svc = TutorialService.Resolve();
            if (svc.IsRunning) svc.Stop();
            svc.Progress.Reset(QuestTutorial.Id);
            if (_boot != null) Object.Destroy(_boot);
            foreach (var go in Object.FindObjectsByType<QuestScreenView>(FindObjectsSortMode.None)) Object.Destroy(go.gameObject);
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float seconds = 5f)
        {
            float t = 0f;
            while (!condition() && t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(condition(), "timed out");
        }

        private static void Click(string anchorId)
        {
            Assert.IsTrue(TutorialAnchor.TryFind(anchorId, out var t, out _), anchorId + " not found");
            t.GetComponent<Button>().onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator FirstSession_WalksTheWholeTutorial_AndSavesCompletion()
        {
            _boot = new GameObject("QuestBoot");
            var boot = _boot.AddComponent<QuestDemoBootstrapper>();
            yield return WaitUntil(() => boot.Screen != null);

            var svc = TutorialService.Resolve();
            svc.Progress.Reset(QuestTutorial.Id);
            Core.Get<IQuestService>().ResetAll();
            Assert.IsTrue(QuestTutorial.Play(force: true));
            var quests = Core.Get<IQuestService>();

            yield return WaitUntil(() => svc.CurrentStepIndex == 0 && !(svc is TutorialService ts0 && ts0.IsWaitingForTarget));
            svc.Next();                                      // welcome -> wallet
            yield return WaitUntil(() => svc.CurrentStepIndex == 1);
            svc.Next();                                      // wallet -> claim check-in
            yield return WaitUntil(() => svc.CurrentStepIndex == 2 && !((TutorialService)Inner(svc)).IsWaitingForTarget);
            int before = quests.Coins;
            Click("quest.button.daily_login");
            Assert.Greater(quests.Coins, before, "check-in claimed");
            yield return WaitUntil(() => svc.CurrentStepIndex == 3);

            for (int i = 0; i < 3; i++) Click("quest.sim.win"); // condition step: win 3 matches
            yield return WaitUntil(() => svc.CurrentStepIndex == 4 && !((TutorialService)Inner(svc)).IsWaitingForTarget);
            Click("quest.button.daily_win3");
            Assert.IsTrue(quests.Get("daily_win3").Claimed);
            yield return WaitUntil(() => svc.CurrentStepIndex == 5 && !((TutorialService)Inner(svc)).IsWaitingForTarget);
            Click("quest.tab.weekly");
            yield return WaitUntil(() => svc.CurrentStepIndex == 6);
            yield return WaitUntil(() => !svc.IsRunning, 4f);
            Assert.IsTrue(svc.IsCompleted(QuestTutorial.Id));
            Assert.AreEqual(QuestCategory.Weekly, boot.Screen.ActiveTab);
        }

        private static ITutorialService Inner(ITutorialService svc) =>
            svc is TutorialGameCoreService gc ? gc.Inner : svc;
    }
}
