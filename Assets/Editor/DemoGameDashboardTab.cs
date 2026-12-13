#if UNITY_EDITOR
using System.IO;
using Cysharp.Threading.Tasks;
using GameCore.Abstractions;
using GameCore.Demo.MatchPuzzle;
using GameCore.Demo.Quest;
using GameCore.Editor.Dashboard;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameCore.Demos.Editor
{
    /// <summary>
    /// Example game-specific tab registered automatically in GameCore Studio Hub.
    /// Showcases live A/B Variant switching (Core.Data), BootReport inspection,
    /// 1-click Studio Asset wiring, and quick demo scene switching.
    /// </summary>
    public sealed class DemoGameDashboardTab : IGameCoreDashboardTab
    {
        public string Id => "game.demos";
        public string Title => "GameCore Demos";
        public GameCoreDashboardCategory Category => GameCoreDashboardCategory.Game;
        public int Order => 0;
        public string BadgeText => Application.isPlaying ? "LIVE" : "GAME";

        public void OnEnable() { }
        public void OnDisable() { }
        public void OnInspectorUpdate() { }

        public void OnGUI()
        {
            GameCoreDashboardStyles.BeginCard(
                "Quick Demo Scene Switcher",
                "Open any of the 4 reference demos built on GameCoreFramework + Security + Debug + UIAnimation + UIParticle.");

            EditorGUILayout.BeginHorizontal();
            DrawOpenSceneButton("Demo 1: FPS Arena", "Assets/Scenes/Demo1_FPSArena.unity");
            DrawOpenSceneButton("Demo 2: Survivor.io", "Assets/Scenes/Demo2_SurvivorIO.unity");
            DrawOpenSceneButton("Demo 3: Match-3 Puzzle", "Assets/Scenes/Demo3_MatchPuzzle.unity");
            if (File.Exists(QuestSceneBuilder.ScenePath))
                DrawOpenSceneButton("Demo 4: Quests", QuestSceneBuilder.ScenePath);
            else if (GUILayout.Button(new GUIContent("Demo 4: Quests (Build)", "Creates the quest settings assets and Demo4_Quest.unity"), GUILayout.Height(28f)))
                QuestSceneBuilder.BuildAllAssetsAndScene();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            if (GUILayout.Button("1-Click Wire & Re-Bake All Studio Assets (Perf, Build, CSV Data, Webhook)", GUILayout.Height(26f)))
                DemoStudioAssetsSetupTool.WireAllStudioAssets();

            GameCoreDashboardStyles.EndCard();

            DrawLiveABVariantCard();
            DrawLiveBootReportCard();
            DrawLiveQuestCard();

            GameCoreDashboardStyles.BeginCard(
                "Project Shortcuts",
                "Quick access to Builds output and local persistent save data.");

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Reveal Builds Folder", GUILayout.Height(26f)))
            {
                string builds = Path.GetFullPath("Builds");
                if (!Directory.Exists(builds)) Directory.CreateDirectory(builds);
                EditorUtility.RevealInFinder(builds);
            }
            if (GUILayout.Button("Reveal Persistent Data (Saves)", GUILayout.Height(26f)))
            {
                EditorUtility.RevealInFinder(Application.persistentDataPath);
            }
            EditorGUILayout.EndHorizontal();

            GameCoreDashboardStyles.EndCard();
        }

        private static void DrawLiveABVariantCard()
        {
            GameCoreDashboardStyles.BeginCard(
                "Live A/B Variant Tester (Core.Data -> PuzzleLevelBalanceTableSO)",
                "Switches between Base CSV rows and 'hard_mode' A/B override rows in real time with 0 GC.");

            if (!Application.isPlaying || !Core.IsReady || !Core.TryGet<IDataTableService>(out var dataSvc))
            {
                EditorGUILayout.HelpBox("Enter PlayMode in Demo3_MatchPuzzle to test live CSV A/B Variant overrides.", MessageType.Info);
                GameCoreDashboardStyles.EndCard();
                return;
            }

            string active = string.IsNullOrEmpty(dataSvc.ActiveVariant) ? "(Base)" : dataSvc.ActiveVariant;
            EditorGUILayout.LabelField("Active Variant", active, EditorStyles.boldLabel);

            if (Core.TryGet<IConfigRepository<int, PuzzleLevelConfig>>(out var repo) && repo.TryGet(1, out var lv1))
            {
                EditorGUILayout.LabelField(
                    "Level 1 Live Config",
                    $"Chapter='{lv1.ChapterName}' | TargetScore={lv1.TargetScore} | MaxMoves={lv1.MaxMoves} | Colors={lv1.ColorCount}");
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Switch to Base (Default)", GUILayout.Height(26f)))
            {
                dataSvc.SetActiveVariant(string.Empty);
                ReloadPuzzleLevelIfRunning();
            }
            if (GUILayout.Button("Switch to 'hard_mode' (A/B Override)", GUILayout.Height(26f)))
            {
                dataSvc.SetActiveVariant("hard_mode");
                ReloadPuzzleLevelIfRunning();
            }
            EditorGUILayout.EndHorizontal();

            GameCoreDashboardStyles.EndCard();
        }

        private static void DrawLiveBootReportCard()
        {
            GameCoreDashboardStyles.BeginCard(
                "Last Cold-Start BootReport (AsyncBootPipeline)",
                "Profiles sequential + parallel boot steps, timeout protection, and optional fail-soft steps.");

            var report = PuzzleDemoBootstrapper.LastBootReport;
            if (report == null)
            {
                EditorGUILayout.HelpBox("Enter PlayMode in Demo3_MatchPuzzle to inspect BootReport timings.", MessageType.None);
            }
            else
            {
                EditorGUILayout.HelpBox(report.ToSummaryString(), report.HasWarnings ? MessageType.Warning : MessageType.Info);
            }

            GameCoreDashboardStyles.EndCard();
        }

        private static void DrawLiveQuestCard()
        {
            GameCoreDashboardStyles.BeginCard(
                "Live Quest Tester (Demo 4)",
                "Quests and the screen's look are edited on the page GAME > Quest (two [GameCoreSettings(\"Game/Quest\")] assets). In Play Mode, push progress from here.");

            if (!Application.isPlaying || !Core.IsReady || !Core.TryGet<IQuestService>(out var quests))
            {
                EditorGUILayout.HelpBox("Enter Play Mode in Demo4_Quest to report triggers and watch quests complete live.", MessageType.Info);
                GameCoreDashboardStyles.EndCard();
                return;
            }

            EditorGUILayout.LabelField("Coins", quests.Coins.ToString("N0"), EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Ready to claim", quests.ClaimableCount.ToString());
            foreach (var def in quests.Definitions)
            {
                if (def == null) continue;
                var q = quests.Get(def.Id);
                string state = q.Claimed ? "claimed" : (q.CanClaim ? "READY" : $"{q.Progress}/{def.Goal}");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"[{def.Category}] {def.Title}", state);
                using (new EditorGUI.DisabledScope(q.Claimed || q.IsComplete))
                    if (GUILayout.Button("Complete", GUILayout.Width(80f))) quests.Report(def.Trigger, def.Goal - q.Progress);
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Win match", GUILayout.Height(24f))) quests.Report(QuestTriggers.MatchWin);
            if (GUILayout.Button("+10 gems", GUILayout.Height(24f))) quests.Report(QuestTriggers.GemsCollected, 10);
            if (GUILayout.Button("New day", GUILayout.Height(24f))) quests.ForceReset(includeWeekly: false);
            if (GUILayout.Button("New week", GUILayout.Height(24f))) quests.ForceReset(includeWeekly: true);
            EditorGUILayout.EndHorizontal();

            using (new EditorGUI.DisabledScope(!QuestDemoBootstrapper.HasTutorial))
            {
                if (GUILayout.Button(new GUIContent(QuestDemoBootstrapper.HasTutorial ? "Replay quest tutorial" : "Replay quest tutorial (needs com.gamecore.tutorial)",
                        "Plays the first-session tutorial again (GameCore Tutorial package)."), GUILayout.Height(24f)))
                    QuestDemoBootstrapper.ReplayTutorial();
            }

            GameCoreDashboardStyles.EndCard();
        }

        private static void ReloadPuzzleLevelIfRunning()
        {
            if (Core.TryGet<PuzzleGameController>(out var ctrl))
                ctrl.StartLevelAsync(1).Forget();
        }

        private static void DrawOpenSceneButton(string label, string scenePath)
        {
            bool exists = File.Exists(scenePath);
            using (new EditorGUI.DisabledScope(!exists))
            {
                if (GUILayout.Button(label, GUILayout.Height(28f)))
                {
                    if (!Application.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                }
            }
        }
    }
}
#endif
