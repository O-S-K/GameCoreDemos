#if UNITY_EDITOR
using System.IO;
using GameCore.Data;
using GameCore.DebugTools;
using GameCore.Demo.MatchPuzzle;
using GameCore.Editor.Build;
using GameCore.Editor.Data;
using GameCore.Performance;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameCore.Demos.Editor
{
    /// <summary>
    /// 1-Click setup tool that creates and wires ALL real Studio Production assets into GameCoreDemos:
    /// 1. PerformanceProfileSO (Low/Mid/High/Ultra + Adaptive Thermal Guard)
    /// 2. BuildProfileSO x3 (Dev / Staging / Prod)
    /// 3. PuzzleLevelBalanceTableSO baked from Assets/Data/Tables/PuzzleLevelBalance.csv + DataCatalogSO
    /// 4. Resources/GameCoreDebugWebhookConfig.asset (Telegram Bot template, disabled by default)
    /// 5. Wires PerformanceProfileSO + DataCatalogSO onto GameCoreRoot in Demo3_MatchPuzzle.unity
    /// </summary>
    public static class DemoStudioAssetsSetupTool
    {
        private const string ConfigRoot = "Assets/Configs/GameCore";
        private const string PerfProfilePath = ConfigRoot + "/PerformanceProfileSO.asset";
        private const string DataCatalogPath = ConfigRoot + "/DataCatalogSO.asset";
        private const string PuzzleTablePath = ConfigRoot + "/PuzzleLevelBalanceTableSO.asset";
        private const string PuzzleCsvPath = "Assets/Data/Tables/PuzzleLevelBalance.csv";
        private const string WebhookConfigPath = "Assets/Resources/" + DebugWebhookConfigSO.DefaultResourceName + ".asset";
        private const string Demo3ScenePath = "Assets/Scenes/Demo3_MatchPuzzle.unity";

        [MenuItem("GameCore/Demos/Wire Studio Production Assets (Perf, Build, Data, Webhook)", false, 50)]
        public static string WireAllStudioAssets()
        {
            if (!Directory.Exists(ConfigRoot))
                Directory.CreateDirectory(ConfigRoot);
            if (!Directory.Exists("Assets/Resources"))
                Directory.CreateDirectory("Assets/Resources");

            // 1. PerformanceProfileSO
            var perfProfile = AssetDatabase.LoadAssetAtPath<PerformanceProfileSO>(PerfProfilePath);
            if (perfProfile == null)
            {
                perfProfile = ScriptableObject.CreateInstance<PerformanceProfileSO>();
                AssetDatabase.CreateAsset(perfProfile, PerfProfilePath);
            }

            // 2. Build Profiles (Dev / Staging / Prod)
            var profiles = GameCoreBuildRunner.CreateDefaultProfiles(ConfigRoot + "/BuildProfiles");

            // 3. PuzzleLevelBalanceTableSO + Bake CSV + DataCatalogSO
            var puzzleTable = AssetDatabase.LoadAssetAtPath<PuzzleLevelBalanceTableSO>(PuzzleTablePath);
            if (puzzleTable == null)
            {
                puzzleTable = ScriptableObject.CreateInstance<PuzzleLevelBalanceTableSO>();
                AssetDatabase.CreateAsset(puzzleTable, PuzzleTablePath);
            }
            puzzleTable.SourceCsvPath = PuzzleCsvPath;
            EditorUtility.SetDirty(puzzleTable);

            DataBakeReport bakeReport = DataTableBaker.BakeFromLocalCsv(puzzleTable, saveAsset: true);
            if (!bakeReport.Success)
                Debug.LogError($"[DemoStudioSetup] CSV Bake failed:\n{string.Join("\n", bakeReport.Errors)}");

            var dataCatalog = AssetDatabase.LoadAssetAtPath<DataCatalogSO>(DataCatalogPath);
            if (dataCatalog == null)
            {
                dataCatalog = ScriptableObject.CreateInstance<DataCatalogSO>();
                AssetDatabase.CreateAsset(dataCatalog, DataCatalogPath);
            }
            if (!dataCatalog.Tables.Contains(puzzleTable))
                dataCatalog.Tables.Add(puzzleTable);
            EditorUtility.SetDirty(dataCatalog);

            // 4. QA Webhook Config (Telegram default template, disabled until user enters token + chat_id)
            var webhookCfg = AssetDatabase.LoadAssetAtPath<DebugWebhookConfigSO>(WebhookConfigPath);
            if (webhookCfg == null)
            {
                webhookCfg = ScriptableObject.CreateInstance<DebugWebhookConfigSO>();
                webhookCfg.Enabled = false;
                webhookCfg.Provider = DebugWebhookProvider.Telegram;
                webhookCfg.ChannelLabel = "MatchPuzzle-QA";
                AssetDatabase.CreateAsset(webhookCfg, WebhookConfigPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string bakedTableName = puzzleTable != null ? puzzleTable.name : "PuzzleLevelBalanceTableSO";
            int catalogTableCount = dataCatalog != null ? dataCatalog.Tables.Count : 0;

            // 5. Wire PerformanceProfileSO + DataCatalogSO into Demo3_MatchPuzzle.unity GameCoreRoot
            bool wiredScene = false;
            if (File.Exists(Demo3ScenePath))
            {
                var scene = EditorSceneManager.OpenScene(Demo3ScenePath, OpenSceneMode.Single);
                perfProfile = AssetDatabase.LoadAssetAtPath<PerformanceProfileSO>(PerfProfilePath);
                dataCatalog = AssetDatabase.LoadAssetAtPath<DataCatalogSO>(DataCatalogPath);
                var roots = Object.FindObjectsByType<GameCoreRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < roots.Length; i++)
                {
                    var so = new SerializedObject(roots[i]);
                    var enablePerf = so.FindProperty("_enablePerformance");
                    var perfProp = so.FindProperty("_performanceProfile");
                    var enableData = so.FindProperty("_enableDataTables");
                    var dataProp = so.FindProperty("_dataCatalog");

                    if (enablePerf != null) enablePerf.boolValue = true;
                    if (perfProp != null) perfProp.objectReferenceValue = perfProfile;
                    if (enableData != null) enableData.boolValue = true;
                    if (dataProp != null) dataProp.objectReferenceValue = dataCatalog;

                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(roots[i]);
                    wiredScene = true;
                }

                if (wiredScene)
                    EditorSceneManager.SaveScene(scene);
            }

            string summary =
                $"Studio Assets Wired!\n" +
                $"- PerformanceProfileSO: {PerfProfilePath}\n" +
                $"- BuildProfiles: {profiles.Length} (Dev, Staging, Prod)\n" +
                $"- DataTable Baked: {bakedTableName} ({bakeReport.RowCount} rows, Success={bakeReport.Success}, Hash={bakeReport.ContentHash})\n" +
                $"- DataCatalogSO: {DataCatalogPath} ({catalogTableCount} table)\n" +
                $"- QA Webhook Config (Telegram Template): {WebhookConfigPath}\n" +
                $"- Demo3_MatchPuzzle GameCoreRoot wired: {wiredScene}";

            Debug.Log("[DemoStudioSetup] " + summary);
            return summary;
        }
    }
}
#endif
