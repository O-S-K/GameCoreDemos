using System;
using System.Collections.Generic;
using GameCore.Demo.Quest;
using GameCore.Kernel;
using NUnit.Framework;
using UnityEngine;

namespace GameCore.Demo.Quest.Tests
{
    public sealed class QuestServiceTests
    {
        private QuestCatalogSettings _catalog;
        private DateTime _now;

        [SetUp]
        public void SetUp()
        {
            _catalog = ScriptableObject.CreateInstance<QuestCatalogSettings>();
            _catalog.StartingCoins = 100;
            _catalog.ResetHourUtc = 0;
            _catalog.Quests = new List<QuestDefinition>
            {
                new("d_win", "Win 3", "", QuestCategory.Daily, QuestTriggers.MatchWin, 3, 50),
                new("w_win", "Win 10", "", QuestCategory.Weekly, QuestTriggers.MatchWin, 10, 200),
                new("a_lvl", "Level", "", QuestCategory.Achievement, QuestTriggers.LevelUp, 1, 500),
                new("d_login", "Login", "", QuestCategory.Daily, QuestTriggers.Login, 1, 10),
            };
            _now = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc); // a Wednesday
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        private QuestService Make(IEventBus bus = null) => new(_catalog, null, bus, () => _now);

        [Test]
        public void Report_AddsToEveryQuestOnTheTrigger_AndCapsAtGoal()
        {
            var s = Make();
            s.Report(QuestTriggers.MatchWin, 2);
            Assert.AreEqual(2, s.Get("d_win").Progress);
            Assert.AreEqual(2, s.Get("w_win").Progress);
            s.Report(QuestTriggers.MatchWin, 5);
            Assert.AreEqual(3, s.Get("d_win").Progress, "capped at goal");
            Assert.IsTrue(s.Get("d_win").CanClaim);
            Assert.AreEqual(7, s.Get("w_win").Progress);
        }

        [Test]
        public void Login_IsReportedOnStart()
        {
            var s = Make();
            Assert.IsTrue(s.Get("d_login").CanClaim);
        }

        [Test]
        public void Claim_PaysOnce_OnlyWhenComplete()
        {
            var s = Make();
            Assert.AreEqual(0, s.Claim("d_win"), "not complete yet");
            s.Report(QuestTriggers.MatchWin, 3);
            Assert.AreEqual(50, s.Claim("d_win"));
            Assert.AreEqual(150, s.Coins);
            Assert.AreEqual(0, s.Claim("d_win"), "second claim pays nothing");
            Assert.IsTrue(s.Get("d_win").Claimed);
        }

        [Test]
        public void ClaimedQuest_StopsCounting()
        {
            var s = Make();
            s.Report(QuestTriggers.MatchWin, 3);
            s.Claim("d_win");
            s.Report(QuestTriggers.MatchWin, 1);
            Assert.AreEqual(3, s.Get("d_win").Progress);
        }

        [Test]
        public void NextDay_ResetsDailyOnly()
        {
            var s = Make();
            s.Report(QuestTriggers.MatchWin, 3);
            s.Report(QuestTriggers.LevelUp);
            s.Claim("d_win");
            _now = _now.AddDays(1);
            s.CheckResets();
            Assert.AreEqual(0, s.Get("d_win").Progress);
            Assert.IsFalse(s.Get("d_win").Claimed);
            Assert.AreEqual(3, s.Get("w_win").Progress, "weekly survives a day change");
            Assert.IsTrue(s.Get("a_lvl").IsComplete, "achievements never reset");
        }

        [Test]
        public void NextMonday_ResetsWeekly()
        {
            var s = Make();
            s.Report(QuestTriggers.MatchWin, 4);
            _now = new DateTime(2026, 12, 13, 23, 0, 0, DateTimeKind.Utc); // Sunday
            s.CheckResets();
            Assert.AreEqual(4, s.Get("w_win").Progress);
            _now = new DateTime(2026, 12, 14, 0, 30, 0, DateTimeKind.Utc); // Monday after reset hour
            s.CheckResets();
            Assert.AreEqual(0, s.Get("w_win").Progress);
        }

        [Test]
        public void ResetHour_IsRespected()
        {
            _catalog.ResetHourUtc = 12;
            var s = Make(); // 10:00, boundary = yesterday 12:00
            Assert.AreEqual(new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc), s.LastDailyBoundary(_now));
            Assert.AreEqual(new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc), s.LastWeeklyBoundary(_now));
        }

        [Test]
        public void Events_ArePublished()
        {
            using var bus = new EventBus(null);
            int progressed = 0, completed = 0, claimed = 0;
            bus.Subscribe<QuestProgressedEvent>(e => { if (e.QuestId != "d_login") progressed++; });
            bus.Subscribe<QuestCompletedEvent>(e => { if (e.QuestId != "d_login") completed++; });
            bus.Subscribe<QuestClaimedEvent>(e => { claimed++; Assert.AreEqual(50, e.Reward); });
            var s = Make(bus);
            s.Report(QuestTriggers.MatchWin, 3);
            s.Claim("d_win");
            Assert.AreEqual(2, progressed, "daily + weekly progressed");
            Assert.AreEqual(1, completed);
            Assert.AreEqual(1, claimed);
        }

        [Test]
        public void ClaimableCount_CountsReadyQuests()
        {
            var s = Make();
            Assert.AreEqual(1, s.ClaimableCount, "login");
            s.Report(QuestTriggers.MatchWin, 3);
            Assert.AreEqual(2, s.ClaimableCount);
        }

        [Test]
        public void DemoCatalog_HasUniqueIds()
        {
            var demo = QuestCatalogSettings.CreateDefault();
            var ids = new HashSet<string>();
            foreach (var q in demo.Quests) Assert.IsTrue(ids.Add(q.Id), "duplicate id " + q.Id);
            Assert.GreaterOrEqual(demo.Quests.Count, 6);
            UnityEngine.Object.DestroyImmediate(demo);
        }
    }
}
