using GameCore.Kernel;

namespace GameCore.Demo.Quest
{
    /// <summary>Published when a quest's progress changes.</summary>
    public readonly struct QuestProgressedEvent : IEvent
    {
        public readonly string QuestId;
        public readonly int Progress;
        public readonly int Goal;
        public QuestProgressedEvent(string questId, int progress, int goal) { QuestId = questId; Progress = progress; Goal = goal; }
    }

    /// <summary>Published once when a quest reaches its goal (ready to claim).</summary>
    public readonly struct QuestCompletedEvent : IEvent
    {
        public readonly string QuestId;
        public QuestCompletedEvent(string questId) { QuestId = questId; }
    }

    /// <summary>Published when a reward is claimed.</summary>
    public readonly struct QuestClaimedEvent : IEvent
    {
        public readonly string QuestId;
        public readonly int Reward;
        public readonly int CoinsAfter;
        public QuestClaimedEvent(string questId, int reward, int coinsAfter) { QuestId = questId; Reward = reward; CoinsAfter = coinsAfter; }
    }

    /// <summary>Published after a daily or weekly reset.</summary>
    public readonly struct QuestsResetEvent : IEvent
    {
        public readonly QuestCategory Category;
        public QuestsResetEvent(QuestCategory category) { Category = category; }
    }
}
