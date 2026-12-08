using System.Collections.Generic;
using System.IO;
using GameCore.Abstractions;
using GameCore.Audio;
using GameCore.Demo.MatchPuzzle;
using GameCore.Pooling;
using GameCore.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

public static class PuzzleSceneBuilder
{
    private const string SharedArtDir = "Assets/Demos/Shared/Art";
    private const string SharedAudioDir = "Assets/Demos/Shared/Audio";
    private const string DemoRootDir = "Assets/Demos/MatchPuzzle";
    private const string PrefabsDir = DemoRootDir + "/Prefabs";
    private const string ConfigsDir = DemoRootDir + "/Configs";
    private const string MaterialsDir = DemoRootDir + "/Materials";
    private const string ScenePath = "Assets/Scenes/Demo3_MatchPuzzle.unity";

    [MenuItem("GameCore Demos/Build Demo 3 - Match-3 Puzzle Assets & Scene", false, 30)]
    public static void BuildAllAssetsAndScene()
    {
        EnsureDirectories();

        // 1. Configure Sprite TextureImporters & load real Sprite assets
        var gemSprites = new Sprite[6];
        for (int i = 0; i < 6; i++)
        {
            string path = $"{SharedArtDir}/spr_gem_{i}.png";
            ConfigureAsSprite(path, Vector4.zero);
            gemSprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        string icePath = $"{SharedArtDir}/spr_ice_blocker.png";
        ConfigureAsSprite(icePath, Vector4.zero);
        var iceSprite = AssetDatabase.LoadAssetAtPath<Sprite>(icePath);

        string panelPath = $"{SharedArtDir}/spr_ui_panel_rounded.png";
        ConfigureAsSprite(panelPath, new Vector4(24f, 24f, 24f, 24f));
        var panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(panelPath);

        string glowPath = $"{SharedArtDir}/tex_particle_glow.png";
        ConfigureAsSprite(glowPath, Vector4.zero);
        var glowTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(glowPath);

        // 2. Build Real Prefabs
        var particleMat = BuildParticleMaterial(glowTexture);
        var burstVfxPrefab = BuildGemBurstVfxPrefab(particleMat);
        var floatingBannerPrefab = BuildFloatingBannerPrefab();
        var levelItemPrefab = BuildLevelGridItemPrefab(panelSprite);
        var levelSelectPrefab = BuildLevelSelectPopupPrefab(levelItemPrefab, panelSprite);
        var boardPrefab = BuildBoardViewPrefab(gemSprites, iceSprite, panelSprite);
        var resultPrefab = BuildResultPopupPrefab(panelSprite);
        var settingsPrefab = BuildSettingsPopupPrefab(panelSprite);
        var milestonePrefab = BuildMilestonePopupPrefab(panelSprite);

        // 3. Build Real ScriptableObjects
        var audioLibrary = BuildAudioLibraryAsset();
        var uiCatalog = BuildUICatalogAsset(boardPrefab, levelSelectPrefab, resultPrefab, settingsPrefab, milestonePrefab);
        var poolCatalog = BuildPoolCatalogAsset(burstVfxPrefab, floatingBannerPrefab);

        // 4. Build Real Scene wired to all assets
        BuildScene(
            audioLibrary,
            uiCatalog,
            poolCatalog,
            gemSprites,
            iceSprite,
            panelSprite,
            burstVfxPrefab,
            floatingBannerPrefab);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PuzzleSceneBuilder] Built all Match-3 Puzzle Prefabs, ScriptableObjects, Sprites, and Demo3_MatchPuzzle.unity!");
    }

    private static void EnsureDirectories()
    {
        EnsureDir("Assets/Scenes");
        EnsureDir(DemoRootDir);
        EnsureDir(PrefabsDir);
        EnsureDir(ConfigsDir);
        EnsureDir(MaterialsDir);
    }

    private static void EnsureDir(string assetPath)
    {
        if (!Directory.Exists(assetPath))
            Directory.CreateDirectory(assetPath);
    }

    private static void ConfigureAsSprite(string assetPath, Vector4 border)
    {
        if (!File.Exists(assetPath))
        {
            Debug.LogWarning($"[PuzzleSceneBuilder] Texture not found at {assetPath}");
            return;
        }

        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null) return;

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            changed = true;
        }
        if (importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            changed = true;
        }
        if (!importer.alphaIsTransparency)
        {
            importer.alphaIsTransparency = true;
            changed = true;
        }
        if (importer.mipmapEnabled)
        {
            importer.mipmapEnabled = false;
            changed = true;
        }
        if (border != Vector4.zero && importer.spriteBorder != border)
        {
            importer.spriteBorder = border;
            changed = true;
        }

        if (changed)
            importer.SaveAndReimport();
    }

    private static Material BuildParticleMaterial(Texture2D glowTex)
    {
        string matPath = $"{MaterialsDir}/Mat_GemBurstParticle.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        Material mat = existing != null ? existing : new Material(shader);
        if (mat.shader != shader && shader != null) mat.shader = shader;

        if (glowTex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", glowTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", glowTex);
        }

        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);     // Additive

        if (existing == null)
            AssetDatabase.CreateAsset(mat, matPath);
        else
            EditorUtility.SetDirty(mat);

        return AssetDatabase.LoadAssetAtPath<Material>(matPath);
    }

    private static GameObject BuildGemBurstVfxPrefab(Material particleMat)
    {
        var go = new GameObject("PF_GemBurstVfx");
        var ps = go.AddComponent<ParticleSystem>();

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.45f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
        main.gravityModifier = 0.6f;
        main.maxParticles = 32;
        main.stopAction = ParticleSystemStopAction.None;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.3f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

        var psRenderer = go.GetComponent<ParticleSystemRenderer>();
        if (psRenderer != null && particleMat != null)
            psRenderer.sharedMaterial = particleMat;

        var vfx = go.AddComponent<PuzzleGemBurstVfx>();
        vfx.BindParticleSystem(ps);

        return SaveAndDestroyTempPrefab(go, $"{PrefabsDir}/PF_GemBurstVfx.prefab");
    }

    private static GameObject BuildFloatingBannerPrefab()
    {
        var go = new GameObject("PF_FloatingBanner");
        var banner = go.AddComponent<PuzzleFloatingBanner>();
        banner.BuildProceduralBanner();
        return SaveAndDestroyTempPrefab(go, $"{PrefabsDir}/PF_FloatingBanner.prefab");
    }

    private static LevelGridItemView BuildLevelGridItemPrefab(Sprite panelSprite)
    {
        var go = new GameObject("PF_LevelGridItem");
        var item = go.AddComponent<LevelGridItemView>();
        item.BuildProceduralItem(panelSprite);
        var saved = SaveAndDestroyTempPrefab(go, $"{PrefabsDir}/PF_LevelGridItem.prefab");
        return saved.GetComponent<LevelGridItemView>();
    }

    private static GameObject BuildLevelSelectPopupPrefab(LevelGridItemView itemPrefab, Sprite panelSprite)
    {
        var go = new GameObject("PF_PuzzleLevelSelectPopup");
        var view = go.AddComponent<PuzzleLevelSelectPopupView>();
        view.BuildProceduralLayout(itemPrefab, panelSprite);
        SetViewLayerAndPolicy(view, UILayer.Popup, ViewClosePolicy.HideAndCache, sceneBound: true);
        return SaveAndDestroyTempPrefab(go, $"{PrefabsDir}/PF_PuzzleLevelSelectPopup.prefab");
    }

    private static GameObject BuildBoardViewPrefab(Sprite[] gemSprites, Sprite iceSprite, Sprite panelSprite)
    {
        var go = new GameObject("PF_PuzzleBoardView");
        var view = go.AddComponent<PuzzleBoardView>();
        view.BuildProceduralLayout(gemSprites, iceSprite, panelSprite);
        SetViewLayerAndPolicy(view, UILayer.Screen, ViewClosePolicy.CanvasToggle, sceneBound: true);
        return SaveAndDestroyTempPrefab(go, $"{PrefabsDir}/PF_PuzzleBoardView.prefab");
    }

    private static GameObject BuildResultPopupPrefab(Sprite panelSprite)
    {
        var go = new GameObject("PF_PuzzleResultPopup");
        var view = go.AddComponent<PuzzleResultPopupView>();
        view.BuildProceduralLayout(panelSprite);
        SetViewLayerAndPolicy(view, UILayer.Popup, ViewClosePolicy.HideAndCache, sceneBound: true);
        return SaveAndDestroyTempPrefab(go, $"{PrefabsDir}/PF_PuzzleResultPopup.prefab");
    }

    private static GameObject BuildSettingsPopupPrefab(Sprite panelSprite)
    {
        var go = new GameObject("PF_PuzzleSettingsPopup");
        var view = go.AddComponent<PuzzleSettingsPopupView>();
        view.BuildProceduralLayout(panelSprite);
        SetViewLayerAndPolicy(view, UILayer.Popup, ViewClosePolicy.HideAndCache, sceneBound: true);
        return SaveAndDestroyTempPrefab(go, $"{PrefabsDir}/PF_PuzzleSettingsPopup.prefab");
    }

    private static GameObject BuildMilestonePopupPrefab(Sprite panelSprite)
    {
        var go = new GameObject("PF_PuzzleMilestonePopup");
        var view = go.AddComponent<PuzzleMilestonePopupView>();
        view.BuildProceduralLayout(panelSprite);
        SetViewLayerAndPolicy(view, UILayer.Popup, ViewClosePolicy.DestroyAndRelease, sceneBound: true);
        return SaveAndDestroyTempPrefab(go, $"{PrefabsDir}/PF_PuzzleMilestonePopup.prefab");
    }

    private static void SetViewLayerAndPolicy(UIViewBase view, UILayer layer, ViewClosePolicy policy, bool sceneBound)
    {
        var so = new SerializedObject(view);
        var layerProp = so.FindProperty("_layer");
        var policyProp = so.FindProperty("_closePolicy");
        var sceneProp = so.FindProperty("_isSceneBound");
        if (layerProp != null) layerProp.enumValueIndex = (int)layer;
        if (policyProp != null) policyProp.enumValueIndex = (int)policy;
        if (sceneProp != null) sceneProp.boolValue = sceneBound;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject SaveAndDestroyTempPrefab(GameObject tempGo, string assetPath)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(tempGo, assetPath);
        Object.DestroyImmediate(tempGo);
        return prefab;
    }

    private static AudioLibrarySO BuildAudioLibraryAsset()
    {
        string assetPath = $"{ConfigsDir}/Puzzle_AudioLibrary.asset";
        var lib = LoadOrCreateSO<AudioLibrarySO>(assetPath);
        lib.Entries.Clear();

        AddAudioEntry(lib, "sfx_puz_swap", $"{SharedAudioDir}/sfx_puz_swap.wav", AudioChannel.Sfx, 0.50f, 0.04f, 4, false);
        AddAudioEntry(lib, "sfx_puz_invalid", $"{SharedAudioDir}/sfx_puz_invalid.wav", AudioChannel.Sfx, 0.58f, 0.06f, 2, false);
        AddAudioEntry(lib, "sfx_puz_match", $"{SharedAudioDir}/sfx_puz_match.wav", AudioChannel.Sfx, 0.55f, 0.03f, 5, false);
        AddAudioEntry(lib, "sfx_puz_special", $"{SharedAudioDir}/sfx_puz_special.wav", AudioChannel.Sfx, 0.65f, 0.04f, 4, false);
        AddAudioEntry(lib, "sfx_puz_win", $"{SharedAudioDir}/sfx_puz_win.wav", AudioChannel.Ui, 0.70f, 0.15f, 1, false);
        AddAudioEntry(lib, "sfx_ui_click", $"{SharedAudioDir}/sfx_ui_click.wav", AudioChannel.Ui, 0.45f, 0.02f, 3, false);
        AddAudioEntry(lib, "bgm_puzzle_chill", $"{SharedAudioDir}/bgm_puzzle_chill.wav", AudioChannel.Music, 0.45f, 0.0f, 1, true);

        EditorUtility.SetDirty(lib);
        return lib;
    }

    private static void AddAudioEntry(
        AudioLibrarySO lib, string id, string clipPath, AudioChannel channel,
        float volume, float cooldown, int maxPolyphony, bool loop)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
        if (clip == null)
            Debug.LogWarning($"[PuzzleSceneBuilder] AudioClip not found at {clipPath}");

        lib.Entries.Add(new AudioClipEntry
        {
            Id = id,
            DirectClip = clip,
            Channel = channel,
            DefaultVolume = volume,
            Pitch = 1f,
            PitchVariance = 0f,
            CooldownSeconds = cooldown,
            MaxPolyphony = maxPolyphony,
            Loop = loop
        });
    }

    private static UICatalogSO BuildUICatalogAsset(
        GameObject boardPrefab,
        GameObject levelSelectPrefab,
        GameObject resultPrefab,
        GameObject settingsPrefab,
        GameObject milestonePrefab)
    {
        string assetPath = $"{ConfigsDir}/Puzzle_UICatalog.asset";
        var catalog = LoadOrCreateSO<UICatalogSO>(assetPath);
        catalog.Entries.Clear();

        catalog.Entries.Add(new UIViewCatalogEntry { ViewTypeName = nameof(PuzzleBoardView), Prefab = boardPrefab, PreloadOnInit = true });
        catalog.Entries.Add(new UIViewCatalogEntry { ViewTypeName = nameof(PuzzleLevelSelectPopupView), Prefab = levelSelectPrefab });
        catalog.Entries.Add(new UIViewCatalogEntry { ViewTypeName = nameof(PuzzleResultPopupView), Prefab = resultPrefab });
        catalog.Entries.Add(new UIViewCatalogEntry { ViewTypeName = nameof(PuzzleSettingsPopupView), Prefab = settingsPrefab });
        catalog.Entries.Add(new UIViewCatalogEntry { ViewTypeName = nameof(PuzzleMilestonePopupView), Prefab = milestonePrefab });

        EditorUtility.SetDirty(catalog);
        return catalog;
    }

    private static PoolCatalogSO BuildPoolCatalogAsset(GameObject burstVfxPrefab, GameObject floatingBannerPrefab)
    {
        string assetPath = $"{ConfigsDir}/Puzzle_PoolCatalog.asset";
        var catalog = LoadOrCreateSO<PoolCatalogSO>(assetPath);
        catalog.Entries.Clear();

        catalog.Entries.Add(new PoolCatalogEntry
        {
            Group = "PuzzleVFX",
            Prefab = burstVfxPrefab,
            PrewarmCount = 16,
            MaxSize = 48,
            LimitMode = PoolLimitMode.RecycleOldest,
            SceneBound = true
        });

        catalog.Entries.Add(new PoolCatalogEntry
        {
            Group = "PuzzleUI_FX",
            Prefab = floatingBannerPrefab,
            PrewarmCount = 8,
            MaxSize = 20,
            LimitMode = PoolLimitMode.RecycleOldest,
            SceneBound = true
        });

        EditorUtility.SetDirty(catalog);
        return catalog;
    }

    private static void BuildScene(
        AudioLibrarySO audioLib,
        UICatalogSO uiCatalog,
        PoolCatalogSO poolCatalog,
        Sprite[] gemSprites,
        Sprite iceSprite,
        Sprite panelSprite,
        GameObject burstVfxPrefab,
        GameObject floatingBannerPrefab)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Ambient lighting & jewel backdrop
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.24f, 0.28f, 0.42f, 1f);

        // Main Camera
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.09f, 0.16f, 1f);
        camGo.AddComponent<AudioListener>();

        // EventSystem
        var esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
        esGo.AddComponent<StandaloneInputModule>();

        // Bootstrapper wired to all real assets
        var bootGo = new GameObject("Match3_Puzzle_Bootstrapper");
        var boot = bootGo.AddComponent<PuzzleDemoBootstrapper>();
        var so = new SerializedObject(boot);

        so.FindProperty("_audioLibrary").objectReferenceValue = audioLib;
        so.FindProperty("_uiCatalog").objectReferenceValue = uiCatalog;
        so.FindProperty("_poolCatalog").objectReferenceValue = poolCatalog;
        so.FindProperty("_iceSprite").objectReferenceValue = iceSprite;
        so.FindProperty("_panelSprite").objectReferenceValue = panelSprite;
        so.FindProperty("_gemBurstVfxPrefab").objectReferenceValue = burstVfxPrefab;
        so.FindProperty("_floatingBannerPrefab").objectReferenceValue = floatingBannerPrefab;

        var gemsProp = so.FindProperty("_gemSprites");
        gemsProp.arraySize = 6;
        for (int i = 0; i < 6; i++)
            gemsProp.GetArrayElementAtIndex(i).objectReferenceValue = gemSprites[i];

        so.ApplyModifiedPropertiesWithoutUndo();

        // Build transparent Scene Hierarchy: 6 visible Core Module Installers + Scene UIRoot (0/1 + iPad) + pre-placed PuzzleBoardView!
        var boardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/PF_PuzzleBoardView.prefab");
        GameCoreSceneHierarchyHelper.BuildVisibleSystemsAndUIRoot(
            bootGo,
            UIRootConfig.PortraitOverlay,
            uiCatalog,
            audioLib,
            poolCatalog,
            storagePassphrase: "puzzle-demo-key",
            storageSubFolder: "Puzzle_Slot1",
            useFadeTransition: true,
            primaryScreenPrefab: boardPrefab,
            out var prePlacedBoardGo);

        // Pre-render a real 7x7 gem board preview in EditMode so the Scene & Game view show all 6 glossy gems immediately!
        if (prePlacedBoardGo != null)
        {
            var boardView = prePlacedBoardGo.GetComponent<PuzzleBoardView>();
            if (boardView != null)
            {
                var previewEngine = new PuzzleBoardEngine();
                previewEngine.GenerateBoard(7, 6);
                boardView.RenderBoard(previewEngine.Cells, previewEngine.Size, -1, -1, false, -1, -1, -1, -1);
                boardView.RenderBoosters(3, 3, 2, false);
                boardView.RenderStatus("Level 1 — Match 3+ Gems!");
            }
        }

        EditorSceneManager.SaveScene(scene, ScenePath);
        EnsureSceneInBuildSettings(ScenePath);
    }

    private static void EnsureSceneInBuildSettings(string scenePath)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == scenePath)
            {
                scenes[i].enabled = true;
                EditorBuildSettings.scenes = scenes.ToArray();
                return;
            }
        }
        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static T LoadOrCreateSO<T>(string assetPath) where T : ScriptableObject
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
        if (existing != null) return existing;
        var created = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(created, assetPath);
        return created;
    }
}
