using System;
using System.Collections.Generic;
using GameCore.Abstractions;
using GameCore.Kernel;

namespace GameCore.Demo.Quest
{
    /// <summary>Read-only view of one quest for UI.</summary>
    public readonly struct QuestView
    {
        public readonly QuestDefinition Definition;
        public readonly int Progress;
        public readonly bool Claimed;

        public QuestView(QuestDefinition definition, int progress, bool claimed) { Definition = definition; Progress = progress; Claimed = claimed; }

        public bool IsComplete => Progress >= Definition.Goal;
        public bool CanClaim => IsComplete && !Claimed;
        public float Fraction => Definition.Goal <= 0 ? 1f : Math.Min(1f, Progress / (float)Definition.Goal);
    }

    public interface IQuestService
    {
        int Coins { get; }
        /// <summary>Quests ready to claim (for a red badge).</summary>
        int ClaimableCount { get; }
        IReadOnlyList<QuestDefinition> Definitions { get; }
        QuestView Get(string questId);
        /// <summary>Adds <paramref name="amount"/> to every unclaimed quest listening to <paramref name="trigger"/>.</summary>
        void Report(string trigger, int amount = 1);
        /// <summary>Claims a completed quest; returns the reward (0 when it cannot be claimed).</summary>
        int Claim(string questId);
        /// <summary>Applies any daily / weekly reset that is due. Called on load and on every report.</summary>
        void CheckResets();
        /// <summary>Forces the next daily (and weekly when <paramref name="includeWeekly"/>) reset now — demo "new day" button.</summary>
        void ForceReset(bool includeWeekly);
        /// <summary>Deletes the save and starts fresh.</summary>
        void ResetAll();
        event Action Changed;
    }

    /// <summary>
    /// Quest progress, claiming and daily / weekly resets. Plain C#: no MonoBehaviour, so it is unit-testable.
    /// Saves through <see cref="IStorageService"/> when one is given and publishes Quest* events on <see cref="IEventBus"/>.
    /// </summary>
    public sealed class QuestService : IQuestService
    {
        public const string SaveKey = "demo.quest.progress";

        private readonly QuestCatalogSettings _catalog;
        private readonly IStorageService _storage;
        private readonly IEventBus _events;
        private readonly Func<DateTime> _utcNow;
        private QuestSaveData _save;

        public event Action Changed;

        public QuestService(QuestCatalogSettings catalog, IStorageService storage = null, IEventBus events = null, Func<DateTime> utcNow = null)
        {
            _catalog = catalog != null ? catalog : QuestCatalogSettings.CreateDefault();
            _storage = storage;
            _events = events;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            Load();
            CheckResets();
            Report(QuestTriggers.Login);
        }

        public int Coins => _save.Coins;
        public IReadOnlyList<QuestDefinition> Definitions => _catalog.Quests;

        public int ClaimableCount
        {
            get
            {
                int n = 0;
                foreach (var q in _catalog.Quests)
                    if (q != null && Get(q.Id).CanClaim) n++;
                return n;
            }
        }

        public QuestView Get(string questId)
        {
            var def = _catalog.Find(questId);
            if (def == null) throw new ArgumentException($"Unknown quest '{questId}'.", nameof(questId));
            var e = Find(questId, create: false);
            return new QuestView(def, e?.Progress ?? 0, e?.Claimed ?? false);
        }

        public void Report(string trigger, int amount = 1)
        {
            if (string.IsNullOrEmpty(trigger) || amount <= 0) return;
            CheckResets();

            bool changed = false;
            foreach (var def in _catalog.Quests)
            {
                if (def == null || def.Trigger != trigger) continue;
                var e = Find(def.Id, create: true);
                if (e.Claimed || e.Progress >= def.Goal) continue;

                e.Progress = Math.Min(def.Goal, e.Progress + amount);
                changed = true;
                _events?.Publish(new QuestProgressedEvent(def.Id, e.Progress, def.Goal));
                if (e.Progress >= def.Goal)
                    _events?.Publish(new QuestCompletedEvent(def.Id));
            }

            if (changed) SaveAndNotify();
        }

        public int Claim(string questId)
        {
            var def = _catalog.Find(questId);
            if (def == null) return 0;
            var e = Find(questId, create: true);
            if (e.Claimed || e.Progress < def.Goal) return 0;

            e.Claimed = true;
            _save.Coins += def.RewardCoins;
            UnityEngine.Debug.Log($"[QuestDemo] Claimed '{def.Id}' +{def.RewardCoins} coins (total {_save.Coins}).");
            _events?.Publish(new QuestClaimedEvent(questId, def.RewardCoins, _save.Coins));
            SaveAndNotify();
            return def.RewardCoins;
        }

        public void CheckResets()
        {
            DateTime now = _utcNow();
            long daily = LastDailyBoundary(now).Ticks;
            long weekly = LastWeeklyBoundary(now).Ticks;
            bool changed = false;

            if (_save.DailyResetTicks < daily)
            {
                // A brand-new save adopts the current boundary without wiping anything.
                if (_save.DailyResetTicks != 0) { ClearCategory(QuestCategory.Daily); changed = true; }
                _save.DailyResetTicks = daily;
            }
            if (_save.WeeklyResetTicks < weekly)
            {
                if (_save.WeeklyResetTicks != 0) { ClearCategory(QuestCategory.Weekly); changed = true; }
                _save.WeeklyResetTicks = weekly;
            }

            if (changed) SaveAndNotify();
        }

        public void ForceReset(bool includeWeekly)
        {
            ClearCategory(QuestCategory.Daily);
            if (includeWeekly) ClearCategory(QuestCategory.Weekly);
            Report(QuestTriggers.Login);
            SaveAndNotify();
        }

        public void ResetAll()
        {
            _storage?.Delete(SaveKey);
            _save = NewSave();
            CheckResets();
            Report(QuestTriggers.Login);
            SaveAndNotify();
        }

        /// <summary>Most recent daily reset moment at or before <paramref name="utc"/>.</summary>
        public DateTime LastDailyBoundary(DateTime utc)
        {
            var b = new DateTime(utc.Year, utc.Month, utc.Day, _catalog.ResetHourUtc, 0, 0, DateTimeKind.Utc);
            return b > utc ? b.AddDays(-1) : b;
        }

        /// <summary>Most recent Monday reset moment at or before <paramref name="utc"/>.</summary>
        public DateTime LastWeeklyBoundary(DateTime utc)
        {
            var d = LastDailyBoundary(utc);
            int sinceMonday = ((int)d.DayOfWeek + 6) % 7;
            return d.AddDays(-sinceMonday);
        }

        private void ClearCategory(QuestCategory category)
        {
            foreach (var def in _catalog.Quests)
            {
                if (def == null || def.Category != category) continue;
                var e = Find(def.Id, create: false);
                if (e != null) { e.Progress = 0; e.Claimed = false; }
            }
            _events?.Publish(new QuestsResetEvent(category));
        }

        private QuestProgressEntry Find(string id, bool create)
        {
            var list = _save.Quests;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Id == id) return list[i];
            if (!create) return null;
            var e = new QuestProgressEntry { Id = id };
            list.Add(e);
            return e;
        }

        private QuestSaveData NewSave() => new() { Coins = _catalog.StartingCoins };

        private void Load()
        {
            _save = null;
            if (_storage != null)
            {
                try { if (_storage.TryLoad(SaveKey, out QuestSaveData loaded)) _save = loaded; }
                catch (Exception ex) { UnityEngine.Debug.LogWarning($"[QuestDemo] Could not read quest save, starting fresh: {ex.Message}"); }
            }
            _save ??= NewSave();
            _save.Quests ??= new List<QuestProgressEntry>();
        }

        private void SaveAndNotify()
        {
            _storage?.Save(SaveKey, _save);
            Changed?.Invoke();
        }
    }
}
