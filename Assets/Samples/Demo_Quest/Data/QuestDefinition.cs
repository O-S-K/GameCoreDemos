using System;
using UnityEngine;

namespace GameCore.Demo.Quest
{
    /// <summary>How often a quest's progress starts over.</summary>
    public enum QuestCategory
    {
        /// <summary>Resets every day at the catalog's reset hour (UTC).</summary>
        Daily = 0,
        /// <summary>Resets every Monday at the reset hour (UTC).</summary>
        Weekly = 1,
        /// <summary>Never resets: claimed once for good.</summary>
        Achievement = 2
    }

    /// <summary>One quest in the catalog. Gameplay reports <see cref="Trigger"/>; the quest completes at <see cref="Goal"/>.</summary>
    [Serializable]
    public sealed class QuestDefinition
    {
        [Tooltip("Stable id stored in the save. Never rename a shipped id.")]
        public string Id = "quest_id";
        public string Title = "Quest";
        [TextArea(1, 3)] public string Description = "";
        public QuestCategory Category = QuestCategory.Daily;
        [Tooltip("Event key gameplay reports, e.g. \"match.win\". Several quests may share one trigger.")]
        public string Trigger = "match.win";
        [Min(1)] public int Goal = 1;
        [Min(0)] public int RewardCoins = 50;

        public QuestDefinition() { }

        public QuestDefinition(string id, string title, string description, QuestCategory category, string trigger, int goal, int reward)
        {
            Id = id; Title = title; Description = description; Category = category;
            Trigger = trigger; Goal = goal; RewardCoins = reward;
        }
    }
}
