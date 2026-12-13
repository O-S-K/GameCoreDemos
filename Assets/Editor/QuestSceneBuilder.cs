using System.IO;
using GameCore.Demo.Quest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Builds Demo 4 (Quests): the two settings assets shown on Hub page GAME > Quest, and the scene.</summary>
public static class QuestSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/Demo4_Quest.unity";
    public const string CatalogPath = "Assets/Demos/Quest/Configs/QuestCatalogSettings.asset";
    public const string CardPath = "Assets/Demos/Quest/Configs/QuestCardSettings.asset";

    [MenuItem("GameCore Demos/Rebuild Demo 4 - Quests", false, 5)]
    public static void BuildAllAssetsAndScene()
    {
        var catalog = LoadOrCreate<QuestCatalogSettings>(CatalogPath, s => s.FillDemoQuests());
        var card = LoadOrCreate<QuestCardSettings>(CardPath, null);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        cam.tag = "MainCamera";
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = card.Background;
        cam.orthographic = true;

        var boot = new GameObject("QuestDemoBootstrapper").AddComponent<QuestDemoBootstrapper>();
        var so = new SerializedObject(boot);
        so.FindProperty("_catalog").objectReferenceValue = catalog;
        so.FindProperty("_cardLook").objectReferenceValue = card;
        so.ApplyModifiedPropertiesWithoutUndo();

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings(ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[QuestSceneBuilder] Built Demo 4 - Quests. Settings: Hub > GAME > Quest.");
    }

    [MenuItem("GameCore Demos/Open Demo 4 - Quests", false, 23)]
    public static void Open()
    {
        if (!File.Exists(ScenePath)) BuildAllAssetsAndScene();
        else EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    private static T LoadOrCreate<T>(string path, System.Action<T> init) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        asset = ScriptableObject.CreateInstance<T>();
        init?.Invoke(asset);
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    internal static void AddToBuildSettings(string path)
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var s in scenes) if (s.path == path) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
