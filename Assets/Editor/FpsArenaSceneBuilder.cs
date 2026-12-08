using System.IO;
using GameCore.Abstractions;
using GameCore.Audio;
using GameCore.Demo.FPSArena;
using GameCore.Pooling;
using GameCore.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

public static class FpsArenaSceneBuilder
{
    private const string RootDir = "Assets/Demos/FPSArena";
    private const string MatDir = RootDir + "/Materials";
    private const string PrefabDir = RootDir + "/Prefabs";
    private const string DataDir = RootDir + "/Data";
    private const string ScenePath = "Assets/Scenes/Demo1_FPSArena.unity";
    private const string SharedArtDir = "Assets/Demos/Shared/Art";
    private const string SharedAudioDir = "Assets/Demos/Shared/Audio";

    [MenuItem("GameCore Demos/Build Demo 1 - FPS Arena Assets & Scene", false, 10)]
    public static void BuildAllAssetsAndScene()
    {
        EnsureFolder("Assets/Scenes");
        EnsureFolder(RootDir);
        EnsureFolder(MatDir);
        EnsureFolder(PrefabDir);
        EnsureFolder(DataDir);

        // 1. Create real PBR & Particle Materials
        var matFloor = CreateLitMaterial(MatDir + "/Mat_FpsFloor.mat", new Color(0.72f, 0.75f, 0.78f), 0.06f, 0.30f, SharedArtDir + "/tex_fps_floor.png", new Vector2(8f, 8f));
        var matWall = CreateLitMaterial(MatDir + "/Mat_FpsWall.mat", new Color(0.46f, 0.50f, 0.56f), 0.14f, 0.36f, null, Vector2.one);
        var matWallTrim = CreateLitMaterial(MatDir + "/Mat_FpsWallTrim.mat", new Color(0.18f, 0.21f, 0.26f), 0.42f, 0.52f, null, Vector2.one);
        var matHazardStripe = CreateLitMaterial(MatDir + "/Mat_FpsHazardStripe.mat", new Color(0.86f, 0.54f, 0.14f), 0.18f, 0.45f, null, Vector2.one);
        var matCrate = CreateLitMaterial(MatDir + "/Mat_FpsCrate.mat", new Color(0.92f, 0.84f, 0.72f), 0.14f, 0.40f, SharedArtDir + "/tex_tactical_crate.png", Vector2.one);
        var matBotBody = CreateLitMaterial(MatDir + "/Mat_BotBody.mat", new Color(0.80f, 0.20f, 0.22f), 0.35f, 0.55f, null, Vector2.one);
        var matBotLimb = CreateLitMaterial(MatDir + "/Mat_BotArmorDark.mat", new Color(0.16f, 0.18f, 0.22f), 0.48f, 0.50f, null, Vector2.one);
        var matBotHead = CreateEmissiveMaterial(MatDir + "/Mat_BotHead.mat", new Color(1.0f, 0.82f, 0.22f), new Color(1.0f, 0.72f, 0.12f) * 1.35f, 0.58f, 0.84f);
        var matWeaponMetal = CreateLitMaterial(MatDir + "/Mat_WeaponMetal.mat", new Color(0.15f, 0.17f, 0.21f), 0.78f, 0.65f, null, Vector2.one);
        var matWeaponAccent = CreateEmissiveMaterial(MatDir + "/Mat_WeaponAccent.mat", new Color(0.22f, 0.85f, 1.0f), new Color(0.15f, 0.72f, 0.95f) * 1.1f, 0.4f, 0.8f);
        var matTracer = CreateTracerMaterial(MatDir + "/Mat_Tracer.mat");
        var matParticleGlow = CreateParticleMaterial(MatDir + "/Mat_ParticleGlow.mat", SharedArtDir + "/tex_particle_glow.png");

        // 2. Build Real Prefabs on Disk
        var botPrefab = BuildBotPrefab(PrefabDir + "/PF_FpsBot.prefab", matBotBody, matBotLimb, matBotHead, matWeaponMetal, matParticleGlow);
        var tracerPrefab = BuildTracerPrefab(PrefabDir + "/PF_FpsTracer.prefab", matTracer);
        var impactPrefab = BuildImpactVfxPrefab(PrefabDir + "/PF_FpsImpactVFX.prefab", matParticleGlow);

        Sprite roundedPanel = AssetDatabase.LoadAssetAtPath<Sprite>(SharedArtDir + "/spr_ui_panel_rounded.png");
        var hudPrefab = BuildUiPrefab<FpsHudView>(PrefabDir + "/PF_FpsHudView.prefab", UILayer.Screen, ViewClosePolicy.CanvasToggle, true, v => v.BuildProceduralLayout(roundedPanel));
        var pausePrefab = BuildUiPrefab<FpsPauseSettingsView>(PrefabDir + "/PF_FpsPauseView.prefab", UILayer.Popup, ViewClosePolicy.HideAndCache, false, v => v.BuildProceduralLayout(roundedPanel));
        var buyPrefab = BuildUiPrefab<FpsBuyMenuView>(PrefabDir + "/PF_FpsBuyMenuView.prefab", UILayer.Popup, ViewClosePolicy.HideAndCache, true, v => v.BuildProceduralLayout(roundedPanel));
        var scorePrefab = BuildUiPrefab<FpsScoreboardView>(PrefabDir + "/PF_FpsScoreboardView.prefab", UILayer.Overlay, ViewClosePolicy.CanvasToggle, true, v => v.BuildProceduralLayout(roundedPanel));

        // 3. Build Real ScriptableObjects
        var audioLib = BuildAudioLibrary(DataDir + "/FPS_AudioLibrary.asset");
        var uiCatalog = BuildUiCatalog(DataDir + "/FPS_UICatalog.asset", hudPrefab, pausePrefab, buyPrefab, scorePrefab);
        var poolCatalog = BuildPoolCatalog(DataDir + "/FPS_PoolCatalog.asset", tracerPrefab, impactPrefab, botPrefab);

        // 4. Build Real Lit 3D Tactical Arena Scene
        BuildArenaScene(
            audioLib,
            uiCatalog,
            poolCatalog,
            tracerPrefab,
            impactPrefab,
            botPrefab,
            matFloor,
            matWall,
            matWallTrim,
            matHazardStripe,
            matCrate,
            matWeaponMetal,
            matWeaponAccent,
            matParticleGlow);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[FpsArenaSceneBuilder] Successfully built all Demo 1 Tactical FPS Arena assets, prefabs, catalogs, and lit 3D scene!");
    }

    // ===========================
    // MATERIALS
    // ===========================
    private static Shader FindLitShader()
    {
        var s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        return s;
    }

    private static Material CreateLitMaterial(string path, Color color, float metallic, float smoothness, string texturePath, Vector2 tiling)
    {
        var mat = LoadOrCreateMaterial(path, FindLitShader());
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (!string.IsNullOrEmpty(texturePath))
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.mainTextureScale = tiling;
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", tex);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
            }
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateEmissiveMaterial(string path, Color albedo, Color emission, float metallic, float smoothness)
    {
        var mat = CreateLitMaterial(path, albedo, metallic, smoothness, null, Vector2.one);
        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_EmissionColor"))
            mat.SetColor("_EmissionColor", emission);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateTracerMaterial(string path)
    {
        var shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var mat = LoadOrCreateMaterial(path, shader);
        mat.color = Color.white;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateParticleMaterial(string path, string texPath)
    {
        var shader = Shader.Find("Legacy Shaders/Particles/Additive");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        var mat = LoadOrCreateMaterial(path, shader);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex != null)
            mat.mainTexture = tex;
        mat.color = new Color(1f, 0.85f, 0.45f, 1f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material LoadOrCreateMaterial(string path, Shader shader)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            if (shader != null) existing.shader = shader;
            return existing;
        }
        var mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // ===========================
    // PREFAB BUILDERS
    // ===========================
    private static GameObject BuildBotPrefab(
        string path,
        Material matBody,
        Material matLimb,
        Material matHead,
        Material matWeapon,
        Material matGlow)
    {
        var root = new GameObject("PF_FpsBot");
        var visualRoot = new GameObject("VisualRoot");
        visualRoot.transform.SetParent(root.transform, false);

        // Legs
        CreatePart(PrimitiveType.Cube, "Leg_L", visualRoot.transform, new Vector3(-0.16f, 0.40f, 0f), new Vector3(0.20f, 0.80f, 0.22f), matLimb, removeCollider: true);
        CreatePart(PrimitiveType.Cube, "Leg_R", visualRoot.transform, new Vector3(0.16f, 0.40f, 0f), new Vector3(0.20f, 0.80f, 0.22f), matLimb, removeCollider: true);

        // Torso (Body Hitbox)
        var torso = CreatePart(PrimitiveType.Cube, "Torso_Hitbox", visualRoot.transform, new Vector3(0f, 1.12f, 0f), new Vector3(0.56f, 0.68f, 0.34f), matBody, removeCollider: false);
        var bodyHb = torso.AddComponent<FpsHitbox>();
        bodyHb.IsHead = false;

        // Tactical Shoulder Pads & Arms
        CreatePart(PrimitiveType.Cube, "Shoulder_L", visualRoot.transform, new Vector3(-0.36f, 1.30f, 0f), new Vector3(0.20f, 0.24f, 0.28f), matBody, removeCollider: true);
        CreatePart(PrimitiveType.Cube, "Shoulder_R", visualRoot.transform, new Vector3(0.36f, 1.30f, 0f), new Vector3(0.20f, 0.24f, 0.28f), matBody, removeCollider: true);
        CreatePart(PrimitiveType.Cube, "Arm_L", visualRoot.transform, new Vector3(-0.36f, 1.05f, 0.14f), new Vector3(0.16f, 0.42f, 0.18f), matLimb, removeCollider: true);
        CreatePart(PrimitiveType.Cube, "Arm_R", visualRoot.transform, new Vector3(0.34f, 1.14f, 0.24f), new Vector3(0.16f, 0.18f, 0.42f), matLimb, removeCollider: true);

        // Head (Headshot 2.0x Hitbox!) + Bright Visor
        var head = CreatePart(PrimitiveType.Sphere, "Head_Hitbox", visualRoot.transform, new Vector3(0f, 1.66f, 0f), new Vector3(0.36f, 0.38f, 0.36f), matLimb, removeCollider: false);
        var headHb = head.AddComponent<FpsHitbox>();
        headHb.IsHead = true;

        var visor = CreatePart(PrimitiveType.Cube, "Visor", head.transform, new Vector3(0f, 0.04f, 0.38f), new Vector3(0.76f, 0.32f, 0.35f), matHead, removeCollider: true);
        visor.name = "GlowingVisor";

        // Bot Weapon Barrel + Muzzle Flash
        CreatePart(PrimitiveType.Cube, "BotCarbine", visualRoot.transform, new Vector3(0.34f, 1.18f, 0.54f), new Vector3(0.09f, 0.11f, 0.68f), matWeapon, removeCollider: true);
        var muzzleGo = new GameObject("MuzzlePoint");
        muzzleGo.transform.SetParent(visualRoot.transform, false);
        muzzleGo.transform.localPosition = new Vector3(0.34f, 1.18f, 0.92f);

        var muzzleLight = muzzleGo.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.color = new Color(1f, 0.48f, 0.18f);
        muzzleLight.range = 5.5f;
        muzzleLight.intensity = 2.6f;
        muzzleLight.enabled = false;

        var muzzleQuad = CreatePart(PrimitiveType.Quad, "MuzzleFlashQuad", muzzleGo.transform, Vector3.zero, new Vector3(0.35f, 0.35f, 1f), matGlow, removeCollider: true);
        muzzleQuad.SetActive(false);

        // Floating Overhead HP Bar
        var hpRoot = new GameObject("OverheadHpBar").transform;
        hpRoot.SetParent(root.transform, false);
        hpRoot.localPosition = new Vector3(0f, 2.08f, 0f);

        CreatePart(PrimitiveType.Quad, "HpBg", hpRoot, Vector3.zero, new Vector3(0.92f, 0.13f, 1f), matLimb, removeCollider: true);
        var hpFill = CreatePart(PrimitiveType.Quad, "HpFill", hpRoot, new Vector3(0f, 0f, -0.01f), new Vector3(0.86f, 0.085f, 1f), matHead, removeCollider: true);

        var botComp = root.AddComponent<FpsBotVisual>();
        botComp.BindReferences(
            muzzleGo.transform,
            muzzleLight,
            muzzleQuad,
            hpRoot,
            hpFill.transform,
            hpFill.GetComponent<Renderer>(),
            torso.GetComponent<Renderer>(),
            visor.GetComponent<Renderer>(),
            visualRoot);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildTracerPrefab(string path, Material matTracer)
    {
        var go = new GameObject("PF_FpsTracer");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.startWidth = 0.048f;
        lr.endWidth = 0.016f;
        lr.sharedMaterial = matTracer;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        var vis = go.AddComponent<FpsTracerVisual>();
        vis.EnsureLineRenderer();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static GameObject BuildImpactVfxPrefab(string path, Material matGlow)
    {
        var go = new GameObject("PF_FpsImpactVFX");
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.38f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 8.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.gravityModifier = 1.25f;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.5f), new Color(1f, 0.45f, 0.12f));

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.08f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        var curve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = matGlow;
        rend.renderMode = ParticleSystemRenderMode.Billboard;

        go.AddComponent<FpsImpactVfxVisual>();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static GameObject BuildUiPrefab<TView>(
        string path,
        UILayer layer,
        ViewClosePolicy closePolicy,
        bool isSceneBound,
        System.Action<TView> buildLayout) where TView : UIViewBase
    {
        var go = new GameObject(typeof(TView).Name);
        var view = go.AddComponent<TView>();
        buildLayout(view);

        var so = new SerializedObject(view);
        so.FindProperty("_layer").enumValueIndex = (int)layer;
        so.FindProperty("_closePolicy").enumValueIndex = (int)closePolicy;
        so.FindProperty("_isSceneBound").boolValue = isSceneBound;
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // ===========================
    // SCRIPTABLE OBJECT CATALOGS
    // ===========================
    private static AudioLibrarySO BuildAudioLibrary(string path)
    {
        var lib = LoadOrCreateSO<AudioLibrarySO>(path);
        lib.Entries.Clear();

        AddAudioEntry(lib, "sfx_fps_rifle", SharedAudioDir + "/sfx_fps_rifle.wav", AudioChannel.Sfx, 0.78f, 0.07f, 0.04f, 6, false);
        AddAudioEntry(lib, "sfx_fps_smg", SharedAudioDir + "/sfx_fps_smg.wav", AudioChannel.Sfx, 0.72f, 0.09f, 0.03f, 6, false);
        AddAudioEntry(lib, "sfx_fps_sniper", SharedAudioDir + "/sfx_fps_sniper.wav", AudioChannel.Sfx, 0.92f, 0.04f, 0.06f, 4, false);
        AddAudioEntry(lib, "sfx_fps_shotgun", SharedAudioDir + "/sfx_fps_shotgun.wav", AudioChannel.Sfx, 0.90f, 0.06f, 0.06f, 4, false);
        AddAudioEntry(lib, "sfx_fps_reload", SharedAudioDir + "/sfx_fps_reload.wav", AudioChannel.Sfx, 0.75f, 0.03f, 0.1f, 3, false);
        AddAudioEntry(lib, "sfx_fps_hitmarker", SharedAudioDir + "/sfx_fps_hitmarker.wav", AudioChannel.Ui, 0.72f, 0.05f, 0.03f, 4, false);
        AddAudioEntry(lib, "sfx_fps_headshot", SharedAudioDir + "/sfx_fps_headshot.wav", AudioChannel.Ui, 0.92f, 0.03f, 0.03f, 4, false);
        AddAudioEntry(lib, "sfx_ui_click", SharedAudioDir + "/sfx_ui_click.wav", AudioChannel.Ui, 0.65f, 0.04f, 0.04f, 3, false);
        AddAudioEntry(lib, "bgm_fps_arena", SharedAudioDir + "/bgm_fps_arena.wav", AudioChannel.Music, 0.45f, 0f, 0f, 2, true);

        EditorUtility.SetDirty(lib);
        return lib;
    }

    private static void AddAudioEntry(
        AudioLibrarySO lib,
        string id,
        string wavPath,
        AudioChannel channel,
        float volume,
        float pitchVar,
        float cooldown,
        int polyphony,
        bool loop)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(wavPath);
        lib.Entries.Add(new AudioClipEntry
        {
            Id = id,
            DirectClip = clip,
            Channel = channel,
            DefaultVolume = volume,
            Pitch = 1f,
            PitchVariance = pitchVar,
            CooldownSeconds = cooldown,
            MaxPolyphony = polyphony,
            Loop = loop
        });
    }

    private static UICatalogSO BuildUiCatalog(string path, GameObject hud, GameObject pause, GameObject buy, GameObject score)
    {
        var cat = LoadOrCreateSO<UICatalogSO>(path);
        cat.Entries.Clear();
        cat.Entries.Add(new UIViewCatalogEntry { ViewTypeName = nameof(FpsHudView), Prefab = hud, PreloadOnInit = true });
        cat.Entries.Add(new UIViewCatalogEntry { ViewTypeName = nameof(FpsPauseSettingsView), Prefab = pause, PreloadOnInit = false });
        cat.Entries.Add(new UIViewCatalogEntry { ViewTypeName = nameof(FpsBuyMenuView), Prefab = buy, PreloadOnInit = false });
        cat.Entries.Add(new UIViewCatalogEntry { ViewTypeName = nameof(FpsScoreboardView), Prefab = score, PreloadOnInit = false });
        EditorUtility.SetDirty(cat);
        return cat;
    }

    private static PoolCatalogSO BuildPoolCatalog(string path, GameObject tracer, GameObject impact, GameObject bot)
    {
        var cat = LoadOrCreateSO<PoolCatalogSO>(path);
        cat.Entries.Clear();
        cat.Entries.Add(new PoolCatalogEntry
        {
            Group = FpsCombatSystem.GroupTracers,
            Prefab = tracer,
            PrewarmCount = 24,
            MaxSize = 64,
            LimitMode = PoolLimitMode.RecycleOldest,
            SceneBound = true
        });
        cat.Entries.Add(new PoolCatalogEntry
        {
            Group = FpsCombatSystem.GroupVfx,
            Prefab = impact,
            PrewarmCount = 16,
            MaxSize = 40,
            LimitMode = PoolLimitMode.RecycleOldest,
            SceneBound = true
        });
        cat.Entries.Add(new PoolCatalogEntry
        {
            Group = FpsCombatSystem.GroupBots,
            Prefab = bot,
            PrewarmCount = 4,
            MaxSize = 8,
            LimitMode = PoolLimitMode.Expand,
            SceneBound = true
        });
        EditorUtility.SetDirty(cat);
        return cat;
    }

    private static T LoadOrCreateSO<T>(string path) where T : ScriptableObject
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null) return existing;
        var asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    // ===========================
    // LIT 3D TACTICAL ARENA SCENE
    // ===========================
    private static void BuildArenaScene(
        AudioLibrarySO audioLib,
        UICatalogSO uiCatalog,
        PoolCatalogSO poolCatalog,
        GameObject tracerPrefab,
        GameObject impactPrefab,
        GameObject botPrefab,
        Material matFloor,
        Material matWall,
        Material matWallTrim,
        Material matHazard,
        Material matCrate,
        Material matWeaponMetal,
        Material matWeaponAccent,
        Material matGlow)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Lighting & Atmosphere (Tri-Light Ambient + Tactical Fog)
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.43f, 0.55f, 0.66f);
        RenderSettings.ambientEquatorColor = new Color(0.28f, 0.33f, 0.38f);
        RenderSettings.ambientGroundColor = new Color(0.15f, 0.17f, 0.20f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.16f, 0.20f, 0.25f);
        RenderSettings.fogDensity = 0.0085f;

        var lightingRoot = new GameObject("Lighting");
        var sunGo = new GameObject("DirectionalSun");
        sunGo.transform.SetParent(lightingRoot.transform, false);
        sunGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1.0f, 0.95f, 0.86f);
        sun.intensity = 1.35f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.72f;

        var fillGo = new GameObject("CoolFillLight");
        fillGo.transform.SetParent(lightingRoot.transform, false);
        fillGo.transform.rotation = Quaternion.Euler(28f, 145f, 0f);
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(0.48f, 0.68f, 0.94f);
        fill.intensity = 0.42f;
        fill.shadows = LightShadows.None;

        // Arena Root (44m x 36m 3-Lane Sector-09 Foundry)
        var arenaRoot = new GameObject("Arena_Sector09").transform;

        // Textured Floor (44m x 36m)
        CreatePart(PrimitiveType.Cube, "Floor_Concrete", arenaRoot, new Vector3(0f, -0.5f, 0f), new Vector3(44f, 1f, 36f), matFloor, false);

        // Perimeter Walls (6m high + trim bands)
        CreateWallWithTrim(arenaRoot, "Wall_North", new Vector3(0f, 3f, 18.5f), new Vector3(45f, 6f, 1f), matWall, matWallTrim, matHazard);
        CreateWallWithTrim(arenaRoot, "Wall_South", new Vector3(0f, 3f, -18.5f), new Vector3(45f, 6f, 1f), matWall, matWallTrim, matHazard);
        CreateWallWithTrim(arenaRoot, "Wall_West", new Vector3(-22.5f, 3f, 0f), new Vector3(1f, 6f, 36f), matWall, matWallTrim, matHazard);
        CreateWallWithTrim(arenaRoot, "Wall_East", new Vector3(22.5f, 3f, 0f), new Vector3(1f, 6f, 36f), matWall, matWallTrim, matHazard);

        // Spawn Protective L-Bunkers (No direct spawn-to-spawn sightline!)
        CreatePart(PrimitiveType.Cube, "SouthBunker_Main", arenaRoot, new Vector3(0f, 1.3f, -11.2f), new Vector3(7.5f, 2.6f, 1.2f), matWall, false);
        CreatePart(PrimitiveType.Cube, "SouthBunker_Trim", arenaRoot, new Vector3(0f, 2.7f, -11.2f), new Vector3(7.7f, 0.25f, 1.35f), matHazard, true);
        CreatePart(PrimitiveType.Cube, "NorthBunker_Main", arenaRoot, new Vector3(0f, 1.3f, 11.2f), new Vector3(7.5f, 2.6f, 1.2f), matWall, false);
        CreatePart(PrimitiveType.Cube, "NorthBunker_Trim", arenaRoot, new Vector3(0f, 2.7f, 11.2f), new Vector3(7.7f, 0.25f, 1.35f), matHazard, true);

        // MID PLAZA: Central Bunker Pillar + Overhead Archway + 4 Crouch-Cover Crates (1.15m)
        CreatePart(PrimitiveType.Cube, "Mid_CentralPillar", arenaRoot, new Vector3(0f, 1.65f, 0f), new Vector3(3.4f, 3.3f, 3.4f), matWallTrim, false);
        CreatePart(PrimitiveType.Cube, "Mid_PillarStripe", arenaRoot, new Vector3(0f, 2.95f, 0f), new Vector3(3.55f, 0.28f, 3.55f), matHazard, true);
        CreatePart(PrimitiveType.Cube, "Mid_OverheadGantry", arenaRoot, new Vector3(0f, 5.2f, 0f), new Vector3(42f, 0.65f, 1.4f), matWallTrim, true);

        CreatePart(PrimitiveType.Cube, "Mid_Crate_SW", arenaRoot, new Vector3(-4.8f, 0.58f, -4.6f), new Vector3(2.2f, 1.16f, 1.6f), matCrate, false);
        CreatePart(PrimitiveType.Cube, "Mid_Crate_SE", arenaRoot, new Vector3(4.8f, 0.58f, -4.6f), new Vector3(2.2f, 1.16f, 1.6f), matCrate, false);
        CreatePart(PrimitiveType.Cube, "Mid_Crate_NW", arenaRoot, new Vector3(-4.8f, 0.58f, 4.6f), new Vector3(2.2f, 1.16f, 1.6f), matCrate, false);
        CreatePart(PrimitiveType.Cube, "Mid_Crate_NE", arenaRoot, new Vector3(4.8f, 0.58f, 4.6f), new Vector3(2.2f, 1.16f, 1.6f), matCrate, false);

        // WEST LANE (B-Warehouse: CQB Crates & High Partition Walls)
        CreatePart(PrimitiveType.Cube, "West_Divider_S", arenaRoot, new Vector3(-10.5f, 1.4f, -6.2f), new Vector3(1.2f, 2.8f, 6.2f), matWall, false);
        CreatePart(PrimitiveType.Cube, "West_Divider_N", arenaRoot, new Vector3(-10.5f, 1.4f, 6.2f), new Vector3(1.2f, 2.8f, 6.2f), matWall, false);
        CreatePart(PrimitiveType.Cube, "West_CrateStack_Base", arenaRoot, new Vector3(-16.5f, 0.65f, -1.5f), new Vector3(2.6f, 1.3f, 2.6f), matCrate, false);
        CreatePart(PrimitiveType.Cube, "West_CrateStack_Top", arenaRoot, new Vector3(-16.8f, 1.85f, -1.2f), new Vector3(1.5f, 1.1f, 1.5f), matCrate, false);
        CreatePart(PrimitiveType.Cube, "West_LowCover_N", arenaRoot, new Vector3(-16.2f, 0.58f, 7.5f), new Vector3(2.8f, 1.16f, 1.4f), matCrate, false);
        CreatePart(PrimitiveType.Cube, "West_LowCover_S", arenaRoot, new Vector3(-16.2f, 0.58f, -7.5f), new Vector3(2.8f, 1.16f, 1.4f), matCrate, false);

        // EAST LANE (A-Connector: Long Sniper Alley + Alcoves + Tactical Ramp)
        CreatePart(PrimitiveType.Cube, "East_Divider_S", arenaRoot, new Vector3(10.5f, 1.4f, -6.2f), new Vector3(1.2f, 2.8f, 6.2f), matWall, false);
        CreatePart(PrimitiveType.Cube, "East_Divider_N", arenaRoot, new Vector3(10.5f, 1.4f, 6.2f), new Vector3(1.2f, 2.8f, 6.2f), matWall, false);
        CreatePart(PrimitiveType.Cube, "East_Alcove_M", arenaRoot, new Vector3(18.5f, 1.25f, 0f), new Vector3(3.2f, 2.5f, 1.4f), matWall, false);
        CreatePart(PrimitiveType.Cube, "East_SniperDeck", arenaRoot, new Vector3(17.5f, 0.55f, 10.5f), new Vector3(5.0f, 1.1f, 4.0f), matWallTrim, false);
        var ramp = CreatePart(PrimitiveType.Cube, "East_Ramp", arenaRoot, new Vector3(17.5f, 0.45f, 6.8f), new Vector3(3.4f, 0.35f, 4.2f), matWallTrim, false);
        ramp.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);
        CreatePart(PrimitiveType.Cube, "East_Crate_S", arenaRoot, new Vector3(16.0f, 0.58f, -8.5f), new Vector3(2.4f, 1.16f, 1.6f), matCrate, false);

        // Tactical Spawn & Cover Marker Points
        var pointsRoot = new GameObject("TacticalPoints").transform;
        var playerSpawn = CreateMarker(pointsRoot, "PlayerSpawn", new Vector3(0f, 0.1f, -14.8f));

        Vector3[] botSpawnCoords =
        {
            new(-14f, 0.05f, 14.2f),
            new(-5f, 0.05f, 14.8f),
            new(5f, 0.05f, 14.8f),
            new(14f, 0.05f, 14.2f)
        };
        var botSpawns = new Transform[botSpawnCoords.Length];
        for (int i = 0; i < botSpawnCoords.Length; i++)
            botSpawns[i] = CreateMarker(pointsRoot, $"BotSpawn_{i + 1}", botSpawnCoords[i]);

        Vector3[] coverCoords =
        {
            new(-15f, 0.05f, -5.5f), new(-15f, 0.05f, 5.5f), new(-13f, 0.05f, 0f),
            new(-7f, 0.05f, -6.5f), new(-7f, 0.05f, 6.5f), new(-4.5f, 0.05f, 0f),
            new(4.5f, 0.05f, 0f), new(7f, 0.05f, -6.5f), new(7f, 0.05f, 6.5f),
            new(14.5f, 0.05f, -6f), new(14.5f, 0.05f, 2.5f), new(14.5f, 0.05f, 8.5f)
        };
        var coverPoints = new Transform[coverCoords.Length];
        for (int i = 0; i < coverCoords.Length; i++)
            coverPoints[i] = CreateMarker(pointsRoot, $"CoverPoint_{i + 1}", coverCoords[i]);

        // Player Rig + FPS Camera + Detailed 3D Weapon Viewmodel
        var playerRigGo = new GameObject("FPS_PlayerRig");
        playerRigGo.transform.position = playerSpawn.position;
        var cc = playerRigGo.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.42f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.stepOffset = 0.35f;

        var camGo = new GameObject("FPSCamera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(playerRigGo.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
        var fpsCam = camGo.AddComponent<Camera>();
        fpsCam.fieldOfView = 70f;
        fpsCam.nearClipPlane = 0.08f;
        fpsCam.farClipPlane = 180f;
        fpsCam.backgroundColor = new Color(0.14f, 0.18f, 0.24f);
        fpsCam.clearFlags = CameraClearFlags.SolidColor;
        camGo.AddComponent<AudioListener>();

        var viewmodelRig = BuildSceneWeaponViewmodel(camGo.transform, matWeaponMetal, matWeaponAccent, matGlow);

        // EventSystem for UGUI buttons & sliders
        var esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
        esGo.AddComponent<StandaloneInputModule>();

        // Wire FpsArenaDemoBootstrapper with all real assets & scene refs!
        var bootGo = new GameObject("FPS_Arena_Bootstrapper");
        var boot = bootGo.AddComponent<FpsArenaDemoBootstrapper>();

        var so = new SerializedObject(boot);
        so.FindProperty("_audioLibrary").objectReferenceValue = audioLib;
        so.FindProperty("_uiCatalog").objectReferenceValue = uiCatalog;
        so.FindProperty("_poolCatalog").objectReferenceValue = poolCatalog;
        so.FindProperty("_tracerPrefab").objectReferenceValue = tracerPrefab;
        so.FindProperty("_impactVfxPrefab").objectReferenceValue = impactPrefab;
        so.FindProperty("_botPrefab").objectReferenceValue = botPrefab;
        so.FindProperty("_arenaRoot").objectReferenceValue = arenaRoot;
        so.FindProperty("_playerSpawn").objectReferenceValue = playerSpawn;
        so.FindProperty("_playerRig").objectReferenceValue = playerRigGo.transform;
        so.FindProperty("_fpsCamera").objectReferenceValue = fpsCam;
        so.FindProperty("_viewmodelRig").objectReferenceValue = viewmodelRig;

        AssignTransformArray(so.FindProperty("_botSpawns"), botSpawns);
        AssignTransformArray(so.FindProperty("_coverPoints"), coverPoints);
        so.ApplyModifiedPropertiesWithoutUndo();

        // Build transparent Scene Hierarchy: 6 visible Core Module Installers + Scene UIRoot (0/1 + iPad) + pre-placed FpsHudView!
        var hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/PF_FpsHudView.prefab");
        GameCoreSceneHierarchyHelper.BuildVisibleSystemsAndUIRoot(
            bootGo,
            UIRootConfig.LandscapeOverlay,
            uiCatalog,
            audioLib,
            poolCatalog,
            storagePassphrase: "fps-demo-key",
            storageSubFolder: "FPS_Career",
            useFadeTransition: false,
            primaryScreenPrefab: hudPrefab,
            out _);

        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    private static FpsWeaponViewmodelRig BuildSceneWeaponViewmodel(
        Transform cameraTransform,
        Material matMetal,
        Material matAccent,
        Material matGlow)
    {
        var rigGo = new GameObject("WeaponViewmodelRig");
        rigGo.transform.SetParent(cameraTransform, false);
        var rig = rigGo.AddComponent<FpsWeaponViewmodelRig>();

        var pivot = new GameObject("WeaponPivot").transform;
        pivot.SetParent(rigGo.transform, false);
        pivot.localPosition = new Vector3(0.24f, -0.22f, 0.44f);

        // Stylized multi-part tactical rifle viewmodel
        CreatePart(PrimitiveType.Cube, "Receiver", pivot, Vector3.zero, new Vector3(0.075f, 0.095f, 0.38f), matMetal, true);
        CreatePart(PrimitiveType.Cube, "Handguard", pivot, new Vector3(0f, 0.01f, 0.25f), new Vector3(0.068f, 0.072f, 0.26f), matMetal, true);
        var barrel = CreatePart(PrimitiveType.Cube, "Barrel", pivot, new Vector3(0f, 0.02f, 0.42f), new Vector3(0.048f, 0.048f, 0.52f), matMetal, true);
        CreatePart(PrimitiveType.Cube, "Magazine", pivot, new Vector3(0f, -0.10f, 0.05f), new Vector3(0.045f, 0.14f, 0.09f), matMetal, true);
        var scope = CreatePart(PrimitiveType.Cube, "OpticSight", pivot, new Vector3(0f, 0.078f, -0.02f), new Vector3(0.042f, 0.046f, 0.17f), matMetal, true);
        var accent = CreatePart(PrimitiveType.Cube, "RailAccent", pivot, new Vector3(0f, 0.052f, 0.15f), new Vector3(0.054f, 0.014f, 0.28f), matAccent, true);

        var muzzleGo = new GameObject("MuzzlePoint");
        muzzleGo.transform.SetParent(pivot, false);
        muzzleGo.transform.localPosition = new Vector3(0f, 0.02f, 0.72f);

        var muzzleLight = muzzleGo.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.color = new Color(1f, 0.78f, 0.34f);
        muzzleLight.range = 6.5f;
        muzzleLight.intensity = 3.2f;
        muzzleLight.enabled = false;

        var muzzleQuad = CreatePart(PrimitiveType.Quad, "MuzzleFlashQuad", muzzleGo.transform, Vector3.zero, new Vector3(0.24f, 0.24f, 1f), matGlow, true);
        muzzleQuad.SetActive(false);

        rig.BindParts(pivot, muzzleGo.transform, muzzleLight, muzzleQuad, barrel.transform, scope.transform, accent.GetComponent<Renderer>());
        return rig;
    }

    private static void CreateWallWithTrim(Transform parent, string name, Vector3 pos, Vector3 scale, Material wallMat, Material trimMat, Material stripeMat)
    {
        var wall = CreatePart(PrimitiveType.Cube, name, parent, pos, scale, wallMat, false);
        var trim = CreatePart(PrimitiveType.Cube, name + "_BaseTrim", wall.transform, new Vector3(0f, -0.44f, 0f), new Vector3(1.005f, 0.14f, 1.005f), trimMat, true);
        trim.name = name + "_BaseTrim";
        CreatePart(PrimitiveType.Cube, name + "_Stripe", wall.transform, new Vector3(0f, 0.32f, 0f), new Vector3(1.006f, 0.045f, 1.006f), stripeMat, true);
    }

    private static GameObject CreatePart(
        PrimitiveType type,
        string name,
        Transform parent,
        Vector3 localPos,
        Vector3 localScale,
        Material mat,
        bool removeCollider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        if (removeCollider)
        {
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
        }
        var rend = go.GetComponent<Renderer>();
        if (rend != null && mat != null)
            rend.sharedMaterial = mat;
        return go;
    }

    private static Transform CreateMarker(Transform parent, string name, Vector3 worldPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        return go.transform;
    }

    private static void AssignTransformArray(SerializedProperty prop, Transform[] values)
    {
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static void EnsureFolder(string assetPath)
    {
        if (!Directory.Exists(assetPath))
            Directory.CreateDirectory(assetPath);
    }
}
