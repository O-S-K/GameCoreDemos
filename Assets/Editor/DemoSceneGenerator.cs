using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DemoSceneGenerator
{
    private const string FpsScenePath = "Assets/Scenes/Demo1_FPSArena.unity";
    private const string SurvivorScenePath = "Assets/Scenes/Demo2_SurvivorIO.unity";
    private const string PuzzleScenePath = "Assets/Scenes/Demo3_MatchPuzzle.unity";

    [MenuItem("GameCore Demos/Rebuild All 4 Demos (Assets + Prefabs + Scenes)", false, 0)]
    public static void BuildAllDemosAndScenes()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        FpsArenaSceneBuilder.BuildAllAssetsAndScene();
        SurvivorSceneBuilder.BuildAllAssetsAndScene();
        PuzzleSceneBuilder.BuildAllAssetsAndScene();
        QuestSceneBuilder.BuildAllAssetsAndScene();

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(FpsScenePath, true),
            new EditorBuildSettingsScene(SurvivorScenePath, true),
            new EditorBuildSettingsScene(PuzzleScenePath, true),
            new EditorBuildSettingsScene(QuestSceneBuilder.ScenePath, true)
        };

        EditorSceneManager.OpenScene(FpsScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[GameCore Demos] Built ALL 4 studio-grade demos (Materials, Prefabs, Catalogs, Scenes)!");
    }

    [MenuItem("GameCore Demos/Open Demo 1 - FPS Arena", false, 20)]
    public static void OpenFps() => EditorSceneManager.OpenScene(FpsScenePath, OpenSceneMode.Single);

    [MenuItem("GameCore Demos/Open Demo 2 - Survivor.io", false, 21)]
    public static void OpenSurvivor() => EditorSceneManager.OpenScene(SurvivorScenePath, OpenSceneMode.Single);

    [MenuItem("GameCore Demos/Open Demo 3 - Match-3 Puzzle", false, 22)]
    public static void OpenPuzzle() => EditorSceneManager.OpenScene(PuzzleScenePath, OpenSceneMode.Single);
}
