using System;
using System.Collections.Generic;

namespace GameCore.Demo.Quest
{
    /// <summary>Saved progress of one quest.</summary>
    [Serializable]
    public sealed class QuestProgressEntry
    {
        public string Id;
        public int Progress;
        public bool Claimed;
    }

    /// <summary>Everything the quest demo saves (one storage key). Lists, not dictionaries, so any serializer handles it.</summary>
    [Serializable]
    public sealed class QuestSaveData
    {
        public int SchemaVersion = 1;
        public int Coins;
        /// <summary>UTC ticks of the last daily / weekly reset boundary that was applied.</summary>
        public long DailyResetTicks;
        public long WeeklyResetTicks;
        public List<QuestProgressEntry> Quests = new();
    }
}
