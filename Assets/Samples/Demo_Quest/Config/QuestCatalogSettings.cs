using System.Collections.Generic;
using UnityEngine;

namespace GameCore.Demo.Quest
{
    /// <summary>
    /// The quest list and reset rules. <c>[GameCoreSettings("Game/Quest")]</c> puts it on the Hub page GAME > Quest,
    /// next to <see cref="QuestCardSettings"/>: one page, one card per settings type.
    /// </summary>
    [GameCoreSettings("Game/Quest", Order = 10, Title = "Quest Catalog",
        DefaultAssetPath = "Assets/Demos/Quest/Configs/QuestCatalogSettings.asset",
        Description = "Quests, goals, rewards and when daily / weekly quests reset.")]
    [CreateAssetMenu(fileName = "QuestCatalogSettings", menuName = "GameCore Demos/Quest/Catalog Settings")]
    public sealed class QuestCatalogSettings : ScriptableObject
    {
        [Tooltip("Hour of day (UTC) when daily quests reset; weekly quests reset on Monday at this hour.")]
        [Range(0, 23)] public int ResetHourUtc = 0;
        [Tooltip("Coins a new player starts with.")]
        [Min(0)] public int StartingCoins = 120;
        public List<QuestDefinition> Quests = new();

        public QuestDefinition Find(string id)
        {
            for (int i = 0; i < Quests.Count; i++)
                if (Quests[i] != null && Quests[i].Id == id) return Quests[i];
            return null;
        }

        /// <summary>Fills the demo catalog (used when the scene has no asset and by "Reset to demo quests").</summary>
        public void FillDemoQuests()
        {
            Quests = new List<QuestDefinition>
            {
                new("daily_login", "Daily check-in", "Open the game today.", QuestCategory.Daily, QuestTriggers.Login, 1, 30),
                new("daily_win3", "Win 3 matches", "Win any 3 matches.", QuestCategory.Daily, QuestTriggers.MatchWin, 3, 80),
                new("daily_gems50", "Gem collector", "Collect 50 gems.", QuestCategory.Daily, QuestTriggers.GemsCollected, 50, 60),
                new("daily_ad", "Support us", "Watch 2 reward videos.", QuestCategory.Daily, QuestTriggers.AdWatched, 2, 40),
                new("weekly_win15", "Weekly champion", "Win 15 matches this week.", QuestCategory.Weekly, QuestTriggers.MatchWin, 15, 400),
                new("weekly_gems300", "Treasure hunter", "Collect 300 gems this week.", QuestCategory.Weekly, QuestTriggers.GemsCollected, 300, 300),
                new("ach_level5", "Rising star", "Reach player level 5.", QuestCategory.Achievement, QuestTriggers.LevelUp, 4, 250),
                new("ach_win50", "Veteran", "Win 50 matches in total.", QuestCategory.Achievement, QuestTriggers.MatchWin, 50, 1000),
            };
        }

        public static QuestCatalogSettings CreateDefault()
        {
            var s = CreateInstance<QuestCatalogSettings>();
            s.name = "QuestCatalogSettings (default)";
            s.FillDemoQuests();
            return s;
        }

        private void Reset() => FillDemoQuests();
    }
}
