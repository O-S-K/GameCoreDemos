#if GAMECORE_TUTORIAL
using GameCore.Tutorials;
using UnityEngine;

namespace GameCore.Demo.Quest
{
    /// <summary>
    /// First-session tutorial of the quest screen, built in code (a TutorialSequence asset works the same way).
    /// Shows the GameCore Tutorial package inside a real screen: anchors on generated UI, a Condition step driven by
    /// game state, tap steps on quest buttons that move when the list re-sorts, and completion saved via IStorageService.
    /// </summary>
    public static class QuestTutorial
    {
        public const string Id = "demo_quest_intro";
        private const string Win3Ready = "quest.daily_win3.ready";

        public static TutorialSequence Create()
        {
            return TutorialSequence.Create(Id,
                new TutorialStep("", "Quests give you coins for things you already do: playing, winning, logging in.", TutorialAdvance.NextButton)
                    { Title = "Quests", NextLabel = "Show me" },
                new TutorialStep("quest.wallet", "Rewards land in your wallet.", TutorialAdvance.TapAnywhere)
                    { Pointer = TutorialPointerMode.Arrow, Padding = new Vector2(24f, 20f) },
                new TutorialStep("quest.button.daily_login", "Your daily check-in is done. <b>Claim</b> it!", TutorialAdvance.TapTarget)
                    { WaitForTarget = 2f },
                new TutorialStep("quest.sim.win", "Quests progress while you play. Win <b>3 matches</b>.", TutorialAdvance.Condition)
                    { SignalKey = Win3Ready, Pointer = TutorialPointerMode.Tap, Checkpoint = true },
                new TutorialStep("quest.button.daily_win3", "Quest complete! Claim your reward.", TutorialAdvance.TapTarget)
                    { WaitForTarget = 2f },
                new TutorialStep("quest.tab.weekly", "Weekly quests are bigger and reset every Monday.", TutorialAdvance.TapTarget)
                    { Pointer = TutorialPointerMode.Tap },
                new TutorialStep("", "That's it. New daily quests every day!", TutorialAdvance.Delay)
                    { Title = "All set", Delay = 2f, DialogPlacement = TutorialDialogPlacement.Center });
        }

        /// <summary>Registers the game-state conditions the sequence uses.</summary>
        public static void RegisterConditions(IQuestService quests)
        {
            TutorialConditions.Register(Win3Ready, () =>
            {
                var q = quests.Get("daily_win3");
                return q.CanClaim || q.Claimed;
            });
        }

        /// <summary>Plays the tutorial for new players (or always with <paramref name="force"/>).</summary>
        public static bool Play(bool force = false)
        {
            var svc = TutorialService.Resolve();
            if (svc.IsRunning) svc.Stop();
            return svc.Play(Create(), force: force);
        }

        public static void ResetProgress() => TutorialService.Resolve().Progress.Reset(Id);
    }
}
#endif
