using System.IO;
using GameCore.Abstractions;
using GameCore.Audio;
using GameCore.Demo.SurvivorIO;
using GameCore.Pooling;
using GameCore.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

public static class SurvivorSceneBuilder
{
    private const string RootDir = "Assets/Demos/SurvivorIO";
    private const string MatDir = RootDir + "/Materials";
    private const string PrefabDir = RootDir + "/Prefabs";
    private const string UiPrefabDir = PrefabDir + "/UI";
    private const string ConfigDir = RootDir + "/Configs";
    private const string SharedArtDir = "Assets/Demos/Shared/Art";
    private const string SharedAudioDir = "Assets/Demos/Shared/Audio";
    private const string ScenePath = "Assets/Scenes/Demo2_SurvivorIO.unity";

    [MenuItem("GameCore Demos/Build Demo 2 - Survivor.io Assets & Scene", false, 12)]
    public static void BuildAllAssetsAndScene()
    {
        EnsureFolder("Assets/Scenes");
        EnsureFolder("Assets/Demos");
        EnsureFolder(RootDir);
        EnsureFolder(MatDir);
        EnsureFolder(PrefabDir);
        EnsureFolder(UiPrefabDir);
        EnsureFolder(ConfigDir);

        ConfigureSharedTextures();

        // 1. Materials
        var groundTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SharedArtDir + "/tex_survivor_ground.png");
        var telegraphTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SharedArtDir + "/tex_telegraph_ring.png");
        var particleGlowTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SharedArtDir + "/tex_particle_glow.png");
        var uiPanelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SharedArtDir + "/spr_ui_panel_rounded.png");

        var matGround = CreateLitMaterial(MatDir + "/Mat_SurvivorGround.mat", new Color(0.85f, 0.90f, 0.86f), 0.05f, 0.18f, groundTex, new Vector2(14f, 14f));
        var matHero = CreateLitMaterial(MatDir + "/Mat_Hero.mat", new Color(0.16f, 0.72f, 0.98f), 0.35f, 0.65f, null, Vector2.one, new Color(0.04f, 0.16f, 0.28f));
        var matHeroVisor = CreateLitMaterial(MatDir + "/Mat_HeroVisor.mat", new Color(0.70f, 0.98f, 1.0f), 0.1f, 0.9f, null, Vector2.one, new Color(0.35f, 0.85f, 1.0f));
        var matHeroCape = CreateLitMaterial(MatDir + "/Mat_HeroCape.mat", new Color(0.10f, 0.24f, 0.44f), 0.1f, 0.3f);

        var matSwarmer = CreateLitMaterial(MatDir + "/Mat_Swarmer.mat", new Color(0.90f, 0.24f, 0.22f), 0.15f, 0.45f);
        var matCharger = CreateLitMaterial(MatDir + "/Mat_Charger.mat", new Color(0.98f, 0.48f, 0.12f), 0.35f, 0.55f);
        var matSpitter = CreateLitMaterial(MatDir + "/Mat_Spitter.mat", new Color(0.24f, 0.80f, 0.34f), 0.15f, 0.55f);
        var matBoss = CreateLitMaterial(MatDir + "/Mat_Boss.mat", new Color(0.62f, 0.16f, 0.86f), 0.45f, 0.65f, null, Vector2.one, new Color(0.20f, 0.04f, 0.32f));

        var matKunai = CreateLitMaterial(MatDir + "/Mat_Kunai.mat", new Color(1.0f, 0.92f, 0.34f), 0.5f, 0.85f, null, Vector2.one, new Color(0.45f, 0.38f, 0.08f));
        var matEnemyOrb = CreateLitMaterial(MatDir + "/Mat_EnemyOrb.mat", new Color(0.84f, 0.24f, 1.0f), 0.1f, 0.8f, null, Vector2.one, new Color(0.55f, 0.10f, 0.72f));
        var matSawblade = CreateLitMaterial(MatDir + "/Mat_Sawblade.mat", new Color(1.0f, 0.60f, 0.14f), 0.7f, 0.85f, null, Vector2.one, new Color(0.38f, 0.18f, 0.04f));
        var matLightning = CreateAdditiveMaterial(MatDir + "/Mat_Lightning.mat", new Color(0.48f, 0.92f, 1.0f, 0.92f), particleGlowTex);
        var matFireball = CreateLitMaterial(MatDir + "/Mat_Fireball.mat", new Color(1.0f, 0.38f, 0.08f), 0.1f, 0.8f, null, Vector2.one, new Color(0.85f, 0.28f, 0.04f));
        var matTelegraph = CreateAlphaBlendedMaterial(MatDir + "/Mat_TelegraphRing.mat", new Color(1.0f, 0.14f, 0.20f, 0.90f), telegraphTex);
        var matParticleGlow = CreateAdditiveMaterial(MatDir + "/Mat_ParticleGlow.mat", new Color(1.0f, 0.72f, 0.24f, 0.95f), particleGlowTex);
        var matXpGem = CreateLitMaterial(MatDir + "/Mat_XpGem.mat", new Color(0.26f, 0.96f, 0.44f), 0.25f, 0.85f, null, Vector2.one, new Color(0.08f, 0.38f, 0.16f));
        var matPickupOrb = CreateLitMaterial(MatDir + "/Mat_PickupOrb.mat", new Color(0.24f, 0.88f, 1.0f), 0.25f, 0.88f, null, Vector2.one, new Color(0.10f, 0.36f, 0.48f));
        var matPillar = CreateLitMaterial(MatDir + "/Mat_BoundaryPillar.mat", new Color(0.26f, 0.30f, 0.34f), 0.15f, 0.25f);
        var matTorchFlame = CreateLitMaterial(MatDir + "/Mat_TorchFlame.mat", new Color(1.0f, 0.62f, 0.14f), 0.0f, 0.8f, null, Vector2.one, new Color(0.95f, 0.45f, 0.08f));
        var matBarrier = CreateAlphaBlendedMaterial(MatDir + "/Mat_BarrierWall.mat", new Color(0.96f, 0.24f, 0.18f, 0.28f), null);

        // Keep references so unused warnings cannot occur
        if (matCharger == null || matSpitter == null || matBoss == null)
            Debug.LogWarning("[SurvivorSceneBuilder] Archetype material missing.");

        // 2. Gameplay Prefabs
        var pfHero = BuildHeroPrefab(matHero, matHeroVisor, matHeroCape, matTelegraph);
        var pfEnemy = BuildEnemyPrefab(matSwarmer, matHeroVisor);
        var pfBullet = BuildBulletPrefab(matKunai);
        var pfEnemyOrb = BuildEnemyOrbPrefab(matEnemyOrb);
        var pfSawblade = BuildSawbladePrefab(matSawblade);
        var pfLightning = BuildLightningPrefab(matLightning);
        var pfFireball = BuildFireballPrefab(matFireball, matTorchFlame);
        var pfTelegraph = BuildBossTelegraphPrefab(matTelegraph);
        var pfXpGem = BuildXpGemPrefab(matXpGem);
        var pfPickup = BuildPickupPrefab(matPickupOrb);
        var pfHitBurst = BuildHitBurstVfxPrefab(matParticleGlow);

        // 3. UI Prefabs
        var pfHud = BuildUiPrefab<SurvivorHudView>(UiPrefabDir + "/PF_SurvivorHudView.prefab", UILayer.Screen, ViewClosePolicy.CanvasToggle, true, v => v.BuildProceduralLayout(uiPanelSprite));
        var pfUpgrade = BuildUiPrefab<SurvivorUpgradePopupView>(UiPrefabDir + "/PF_SurvivorUpgradePopup.prefab", UILayer.Popup, ViewClosePolicy.HideAndCache, true, v => v.BuildProceduralLayout(uiPanelSprite));
        var pfBanner = BuildUiPrefab<SurvivorBannerPopupView>(UiPrefabDir + "/PF_SurvivorBannerPopup.prefab", UILayer.Popup, ViewClosePolicy.HideAndCache, true, v => v.BuildProceduralLayout(uiPanelSprite));
        var pfPause = BuildUiPrefab<SurvivorPauseTalentPopupView>(UiPrefabDir + "/PF_SurvivorPauseShopPopup.prefab", UILayer.Popup, ViewClosePolicy.HideAndCache, true, v => v.BuildProceduralLayout(uiPanelSprite));
        var pfGameOver = BuildUiPrefab<SurvivorGameOverPopupView>(UiPrefabDir + "/PF_SurvivorGameOverPopup.prefab", UILayer.Popup, ViewClosePolicy.HideAndCache, true, v => v.BuildProceduralLayout(uiPanelSprite));

        // 4. ScriptableObjects (AudioLibrarySO, UICatalogSO, PoolCatalogSO)
        var audioLib = BuildAudioLibraryAsset();
        var uiCatalog = BuildUiCatalogAsset(pfHud, pfUpgrade, pfBanner, pfPause, pfGameOver);
        var poolCatalog = BuildPoolCatalogAsset(pfEnemy, pfBullet, pfEnemyOrb, pfSawblade, pfLightning, pfFireball, pfTelegraph, pfXpGem, pfPickup, pfHitBurst);

        // 5. Real Lit Top-Down Arena Scene
        BuildScene(
            matGround, matPillar, matTorchFlame, matBarrier,
            pfHero, pfEnemy, pfBullet, pfEnemyOrb, pfSawblade, pfLightning, pfFireball, pfTelegraph, pfXpGem, pfPickup, pfHitBurst,
            audioLib, uiCatalog, poolCatalog);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SurvivorSceneBuilder] Built all Survivor.io Materials, Prefabs, ScriptableObjects, and Assets/Scenes/Demo2_SurvivorIO.unity!");
    }

    private static void ConfigureSharedTextures()
    {
        bool changed = false;

        if (AssetImporter.GetAtPath(SharedArtDir + "/tex_survivor_ground.png") is TextureImporter groundImp)
        {
            if (groundImp.wrapMode != TextureWrapMode.Repeat)
            {
                groundImp.wrapMode = TextureWrapMode.Repeat;
                groundImp.SaveAndReimport();
                changed = true;
            }
        }

        string[] alphaTextures = { SharedArtDir + "/tex_telegraph_ring.png", SharedArtDir + "/tex_particle_glow.png" };
        for (int i = 0; i < alphaTextures.Length; i++)
        {
            if (AssetImporter.GetAtPath(alphaTextures[i]) is TextureImporter alphaImp)
            {
                if (!alphaImp.alphaIsTransparency)
                {
                    alphaImp.alphaIsTransparency = true;
                    alphaImp.wrapMode = TextureWrapMode.Clamp;
                    alphaImp.SaveAndReimport();
                    changed = true;
                }
            }
        }

        if (AssetImporter.GetAtPath(SharedArtDir + "/spr_ui_panel_rounded.png") is TextureImporter uiImp)
        {
            if (uiImp.textureType != TextureImporterType.Sprite)
            {
                uiImp.textureType = TextureImporterType.Sprite;
                uiImp.spriteImportMode = SpriteImportMode.Single;
                uiImp.spriteBorder = new Vector4(16f, 16f, 16f, 16f);
                uiImp.alphaIsTransparency = true;
                uiImp.SaveAndReimport();
                changed = true;
            }
        }

        if (changed) AssetDatabase.Refresh();
    }

    private static Material CreateLitMaterial(string assetPath, Color color, float metallic, float smoothness, Texture2D mainTex = null, Vector2? tiling = null, Color? emission = null)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else
        {
            mat.shader = shader;
        }

        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (mainTex != null)
        {
            mat.mainTexture = mainTex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (tiling.HasValue)
            {
                mat.mainTextureScale = tiling.Value;
                if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling.Value);
            }
        }

        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateAlphaBlendedMaterial(string assetPath, Color color, Texture2D mainTex)
    {
        Shader shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Standard");

        var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mainTex != null) mat.mainTexture = mainTex;
        mat.renderQueue = 3000;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateAdditiveMaterial(string assetPath, Color color, Texture2D mainTex)
    {
        Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Standard");

        var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mainTex != null) mat.mainTexture = mainTex;
        mat.renderQueue = 3100;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ===========================
    // PREFAB BUILDERS
    // ===========================
    private static GameObject BuildHeroPrefab(Material matBody, Material matVisor, Material matCape, Material matRing)
    {
        var root = new GameObject("PF_SurvivorHero");

        // Armored torso capsule
        var torso = CreatePrimitiveChild(root.transform, "Torso", PrimitiveType.Capsule, Vector3.zero, Quaternion.identity, new Vector3(0.90f, 0.85f, 0.90f), matBody);
        torso.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;

        // Glowing cyan helmet visor facing +Z
        CreatePrimitiveChild(root.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 0.38f, 0.36f), Quaternion.identity, new Vector3(0.62f, 0.22f, 0.24f), matVisor);

        // Tactical backpack / cape behind -Z
        CreatePrimitiveChild(root.transform, "Backpack", PrimitiveType.Cube, new Vector3(0f, 0.10f, -0.45f), Quaternion.Euler(8f, 0f, 0f), new Vector3(0.58f, 0.72f, 0.28f), matCape);

        // Shoulder pads
        CreatePrimitiveChild(root.transform, "ShoulderL", PrimitiveType.Sphere, new Vector3(-0.48f, 0.24f, 0f), Quaternion.identity, new Vector3(0.32f, 0.28f, 0.36f), matCape);
        CreatePrimitiveChild(root.transform, "ShoulderR", PrimitiveType.Sphere, new Vector3(0.48f, 0.24f, 0f), Quaternion.identity, new Vector3(0.32f, 0.28f, 0.36f), matCape);

        // Weapon orbit anchor
        var orbitAnchor = new GameObject("WeaponOrbitAnchor");
        orbitAnchor.transform.SetParent(root.transform, false);
        orbitAnchor.transform.localPosition = new Vector3(0f, 0.1f, 0f);

        // Subtle foot halo ring
        var footRing = CreatePrimitiveChild(root.transform, "FootRing", PrimitiveType.Quad, new Vector3(0f, -0.74f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1.85f, 1.85f, 1f), matRing);
        var r = footRing.GetComponent<Renderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;

        return SavePrefabAndDestroy(root, PrefabDir + "/PF_SurvivorHero.prefab");
    }

    private static SurvivorEnemyVisual BuildEnemyPrefab(Material matBody, Material matEye)
    {
        var root = new GameObject("PF_SurvivorEnemy");
        root.AddComponent<SurvivorEnemyVisual>();

        var body = CreatePrimitiveChild(root.transform, "Body", PrimitiveType.Cube, Vector3.zero, Quaternion.identity, new Vector3(0.92f, 1.05f, 0.92f), matBody);
        body.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // Menacing visor strip
        var eye = CreatePrimitiveChild(root.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 0.22f, 0.44f), Quaternion.identity, new Vector3(0.66f, 0.16f, 0.12f), matEye);
        eye.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var prefabGo = SavePrefabAndDestroy(root, PrefabDir + "/PF_SurvivorEnemy.prefab");
        return prefabGo.GetComponent<SurvivorEnemyVisual>();
    }

    private static SurvivorBulletVisual BuildBulletPrefab(Material matKunai)
    {
        var root = new GameObject("PF_SurvivorBullet");
        root.AddComponent<SurvivorBulletVisual>();

        var blade = CreatePrimitiveChild(root.transform, "Blade", PrimitiveType.Cube, Vector3.zero, Quaternion.Euler(0f, 0f, 45f), new Vector3(0.18f, 0.18f, 0.82f), matKunai);
        blade.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var prefabGo = SavePrefabAndDestroy(root, PrefabDir + "/PF_SurvivorBullet.prefab");
        return prefabGo.GetComponent<SurvivorBulletVisual>();
    }

    private static SurvivorBulletVisual BuildEnemyOrbPrefab(Material matOrb)
    {
        var root = new GameObject("PF_EnemyOrb");
        root.AddComponent<SurvivorBulletVisual>();

        var core = CreatePrimitiveChild(root.transform, "Core", PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, Vector3.one * 0.56f, matOrb);
        core.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var prefabGo = SavePrefabAndDestroy(root, PrefabDir + "/PF_EnemyOrb.prefab");
        return prefabGo.GetComponent<SurvivorBulletVisual>();
    }

    private static SurvivorSawbladeVisual BuildSawbladePrefab(Material matSaw)
    {
        var root = new GameObject("PF_OrbitSawblade");
        root.AddComponent<SurvivorSawbladeVisual>();

        var disc = CreatePrimitiveChild(root.transform, "Disc", PrimitiveType.Cylinder, Vector3.zero, Quaternion.identity, new Vector3(1.05f, 0.08f, 1.05f), matSaw);
        disc.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var toothA = CreatePrimitiveChild(root.transform, "BladeA", PrimitiveType.Cube, Vector3.zero, Quaternion.identity, new Vector3(1.38f, 0.10f, 0.24f), matSaw);
        toothA.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var toothB = CreatePrimitiveChild(root.transform, "BladeB", PrimitiveType.Cube, Vector3.zero, Quaternion.Euler(0f, 90f, 0f), new Vector3(1.38f, 0.10f, 0.24f), matSaw);
        toothB.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var prefabGo = SavePrefabAndDestroy(root, PrefabDir + "/PF_OrbitSawblade.prefab");
        return prefabGo.GetComponent<SurvivorSawbladeVisual>();
    }

    private static SurvivorTransientVfxVisual BuildLightningPrefab(Material matLightning)
    {
        var root = new GameObject("PF_LightningBeam");
        root.AddComponent<SurvivorTransientVfxVisual>();

        var bolt = CreatePrimitiveChild(root.transform, "SkyBolt", PrimitiveType.Cylinder, new Vector3(0f, 6.0f, 0f), Quaternion.identity, new Vector3(0.45f, 6.0f, 0.45f), matLightning);
        bolt.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var groundFlash = CreatePrimitiveChild(root.transform, "ImpactDisc", PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), Quaternion.identity, new Vector3(2.2f, 0.06f, 2.2f), matLightning);
        groundFlash.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var prefabGo = SavePrefabAndDestroy(root, PrefabDir + "/PF_LightningBeam.prefab");
        return prefabGo.GetComponent<SurvivorTransientVfxVisual>();
    }

    private static SurvivorBulletVisual BuildFireballPrefab(Material matFireball, Material matFlame)
    {
        var root = new GameObject("PF_Fireball");
        root.AddComponent<SurvivorBulletVisual>();

        var core = CreatePrimitiveChild(root.transform, "Core", PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, Vector3.one * 0.72f, matFireball);
        core.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var tail = CreatePrimitiveChild(root.transform, "Tail", PrimitiveType.Sphere, new Vector3(0f, 0f, -0.35f), Quaternion.identity, new Vector3(0.48f, 0.48f, 0.78f), matFlame);
        tail.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var prefabGo = SavePrefabAndDestroy(root, PrefabDir + "/PF_Fireball.prefab");
        return prefabGo.GetComponent<SurvivorBulletVisual>();
    }

    private static SurvivorBossTelegraphVisual BuildBossTelegraphPrefab(Material matTelegraph)
    {
        var root = new GameObject("PF_BossTelegraph");
        var visual = root.AddComponent<SurvivorBossTelegraphVisual>();

        var outer = CreatePrimitiveChild(root.transform, "OuterRing", PrimitiveType.Quad, new Vector3(0f, 0.04f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, matTelegraph);
        outer.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        outer.GetComponent<Renderer>().receiveShadows = false;

        var inner = CreatePrimitiveChild(root.transform, "InnerFill", PrimitiveType.Quad, new Vector3(0f, 0.06f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.1f, 0.1f, 1f), matTelegraph);
        inner.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        inner.GetComponent<Renderer>().receiveShadows = false;

        visual.BindParts(outer.transform, inner.transform);

        var prefabGo = SavePrefabAndDestroy(root, PrefabDir + "/PF_BossTelegraph.prefab");
        return prefabGo.GetComponent<SurvivorBossTelegraphVisual>();
    }

    private static SurvivorXpGemVisual BuildXpGemPrefab(Material matGem)
    {
        var root = new GameObject("PF_XpGem");
        root.AddComponent<SurvivorXpGemVisual>();

        var crystal = CreatePrimitiveChild(root.transform, "Crystal", PrimitiveType.Cube, Vector3.zero, Quaternion.Euler(45f, 45f, 0f), new Vector3(0.42f, 0.62f, 0.42f), matGem);
        crystal.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var prefabGo = SavePrefabAndDestroy(root, PrefabDir + "/PF_XpGem.prefab");
        return prefabGo.GetComponent<SurvivorXpGemVisual>();
    }

    private static SurvivorPickupVisual BuildPickupPrefab(Material matPickup)
    {
        var root = new GameObject("PF_PickupOrb");
        root.AddComponent<SurvivorPickupVisual>();

        var orb = CreatePrimitiveChild(root.transform, "Orb", PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, Vector3.one * 0.68f, matPickup);
        orb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var ring = CreatePrimitiveChild(root.transform, "Halo", PrimitiveType.Cylinder, Vector3.zero, Quaternion.identity, new Vector3(1.15f, 0.05f, 1.15f), matPickup);
        ring.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var prefabGo = SavePrefabAndDestroy(root, PrefabDir + "/PF_PickupOrb.prefab");
        return prefabGo.GetComponent<SurvivorPickupVisual>();
    }

    private static GameObject BuildHitBurstVfxPrefab(Material matParticleGlow)
    {
        var root = new GameObject("PF_HitBurstVfx");
        root.AddComponent<SurvivorTransientVfxVisual>();

        var ps = root.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 0.25f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 6.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.90f, 0.32f, 1f), new Color(1.0f, 0.42f, 0.12f, 1f));
        main.maxParticles = 20;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.2f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var psRenderer = root.GetComponent<ParticleSystemRenderer>();
        if (psRenderer != null)
        {
            psRenderer.material = matParticleGlow;
            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            psRenderer.shadowCastingMode = ShadowCastingMode.Off;
            psRenderer.receiveShadows = false;
        }

        return SavePrefabAndDestroy(root, PrefabDir + "/PF_HitBurstVfx.prefab");
    }

    private static TView BuildUiPrefab<TView>(string prefabPath, UILayer layer, ViewClosePolicy closePolicy, bool isSceneBound, System.Action<TView> buildAction)
        where TView : UIViewBase
    {
        var go = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
        var view = go.AddComponent<TView>();
        buildAction?.Invoke(view);

        var so = new SerializedObject(view);
        var layerProp = so.FindProperty("_layer");
        if (layerProp != null) layerProp.enumValueIndex = (int)layer;
        var closeProp = so.FindProperty("_closePolicy");
        if (closeProp != null) closeProp.enumValueIndex = (int)closePolicy;
        var sceneProp = so.FindProperty("_isSceneBound");
        if (sceneProp != null) sceneProp.boolValue = isSceneBound;
        so.ApplyModifiedPropertiesWithoutUndo();

        var saved = SavePrefabAndDestroy(go, prefabPath);
        if (saved == null) saved = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        return saved != null ? saved.GetComponent<TView>() : null;
    }

    // ===========================
    // SCRIPTABLE OBJECT CATALOGS
    // ===========================
    private static AudioLibrarySO BuildAudioLibraryAsset()
    {
        const string path = ConfigDir + "/Survivor_AudioLibrary.asset";
        var lib = AssetDatabase.LoadAssetAtPath<AudioLibrarySO>(path);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<AudioLibrarySO>();
            AssetDatabase.CreateAsset(lib, path);
        }

        lib.Entries.Clear();
        AddAudioEntry(lib, "sfx_surv_kunai", SharedAudioDir + "/sfx_surv_kunai.wav", AudioChannel.Sfx, 0.32f, 0.05f, 4, 0.10f);
        AddAudioEntry(lib, "sfx_surv_lightning", SharedAudioDir + "/sfx_surv_lightning.wav", AudioChannel.Sfx, 0.45f, 0.10f, 3, 0.08f);
        AddAudioEntry(lib, "sfx_surv_fireball", SharedAudioDir + "/sfx_surv_fireball.wav", AudioChannel.Sfx, 0.50f, 0.10f, 3, 0.09f);
        AddAudioEntry(lib, "sfx_surv_gem", SharedAudioDir + "/sfx_surv_gem.wav", AudioChannel.Sfx, 0.28f, 0.04f, 5, 0.12f);
        AddAudioEntry(lib, "sfx_surv_levelup", SharedAudioDir + "/sfx_surv_levelup.wav", AudioChannel.Ui, 0.60f, 0.12f, 2, 0.0f);
        AddAudioEntry(lib, "sfx_surv_boss", SharedAudioDir + "/sfx_surv_boss.wav", AudioChannel.Ui, 0.65f, 0.35f, 2, 0.0f);
        AddAudioEntry(lib, "sfx_ui_click", SharedAudioDir + "/sfx_ui_click.wav", AudioChannel.Ui, 0.45f, 0.03f, 3, 0.04f);
        AddAudioEntry(lib, "bgm_survivor_action", SharedAudioDir + "/bgm_survivor_action.wav", AudioChannel.Music, 0.45f, 0.0f, 1, 0.0f, loop: true);

        // Legacy key aliases for compatibility
        AddAudioEntry(lib, "surv_shoot", SharedAudioDir + "/sfx_surv_kunai.wav", AudioChannel.Sfx, 0.30f, 0.05f, 4, 0.10f);
        AddAudioEntry(lib, "surv_pop", SharedAudioDir + "/sfx_surv_gem.wav", AudioChannel.Sfx, 0.28f, 0.04f, 4, 0.12f);
        AddAudioEntry(lib, "surv_levelup", SharedAudioDir + "/sfx_surv_levelup.wav", AudioChannel.Ui, 0.55f, 0.12f, 2, 0.0f);

        EditorUtility.SetDirty(lib);
        return lib;
    }

    private static void AddAudioEntry(AudioLibrarySO lib, string id, string clipPath, AudioChannel channel, float vol, float cd, int poly, float pitchVar, bool loop = false)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
        lib.Entries.Add(new AudioClipEntry
        {
            Id = id,
            DirectClip = clip,
            Channel = channel,
            DefaultVolume = vol,
            CooldownSeconds = cd,
            MaxPolyphony = poly,
            PitchVariance = pitchVar,
            Loop = loop
        });
    }

    private static UICatalogSO BuildUiCatalogAsset(
        SurvivorHudView hud,
        SurvivorUpgradePopupView upgrade,
        SurvivorBannerPopupView banner,
        SurvivorPauseTalentPopupView pause,
        SurvivorGameOverPopupView gameOver)
    {
        const string path = ConfigDir + "/Survivor_UICatalog.asset";
        var catalog = AssetDatabase.LoadAssetAtPath<UICatalogSO>(path);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<UICatalogSO>();
            AssetDatabase.CreateAsset(catalog, path);
        }

        if (catalog.Entries == null) catalog.Entries = new System.Collections.Generic.List<UIViewCatalogEntry>();
        catalog.Entries.Clear();
        AddUiEntry(catalog, typeof(SurvivorHudView).Name, hud != null ? hud.gameObject : AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabDir + "/PF_SurvivorHudView.prefab"), true);
        AddUiEntry(catalog, typeof(SurvivorUpgradePopupView).Name, upgrade != null ? upgrade.gameObject : AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabDir + "/PF_SurvivorUpgradePopup.prefab"), true);
        AddUiEntry(catalog, typeof(SurvivorBannerPopupView).Name, banner != null ? banner.gameObject : AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabDir + "/PF_SurvivorBannerPopup.prefab"), true);
        AddUiEntry(catalog, typeof(SurvivorPauseTalentPopupView).Name, pause != null ? pause.gameObject : AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabDir + "/PF_SurvivorPauseShopPopup.prefab"), false);
        AddUiEntry(catalog, typeof(SurvivorGameOverPopupView).Name, gameOver != null ? gameOver.gameObject : AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabDir + "/PF_SurvivorGameOverPopup.prefab"), false);

        EditorUtility.SetDirty(catalog);
        return catalog;
    }

    private static void AddUiEntry(UICatalogSO catalog, string viewTypeName, GameObject prefab, bool preload)
    {
        catalog.Entries.Add(new UIViewCatalogEntry
        {
            ViewTypeName = viewTypeName,
            AssetKey = viewTypeName,
            Prefab = prefab,
            PreloadOnInit = preload
        });
    }

    private static PoolCatalogSO BuildPoolCatalogAsset(
        SurvivorEnemyVisual enemy,
        SurvivorBulletVisual bullet,
        SurvivorBulletVisual enemyOrb,
        SurvivorSawbladeVisual sawblade,
        SurvivorTransientVfxVisual lightning,
        SurvivorBulletVisual fireball,
        SurvivorBossTelegraphVisual telegraph,
        SurvivorXpGemVisual gem,
        SurvivorPickupVisual pickup,
        GameObject hitBurst)
    {
        const string path = ConfigDir + "/Survivor_PoolCatalog.asset";
        var catalog = AssetDatabase.LoadAssetAtPath<PoolCatalogSO>(path);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<PoolCatalogSO>();
            AssetDatabase.CreateAsset(catalog, path);
        }

        if (catalog.Entries == null) catalog.Entries = new System.Collections.Generic.List<PoolCatalogEntry>();
        catalog.Entries.Clear();
        if (enemy != null) AddPoolEntry(catalog, SurvivorSimulationSystem.GroupEnemies, enemy.gameObject, 32, 130, PoolLimitMode.RecycleOldest);
        if (bullet != null) AddPoolEntry(catalog, SurvivorSimulationSystem.GroupBullets, bullet.gameObject, 36, 160, PoolLimitMode.RecycleOldest);
        if (enemyOrb != null) AddPoolEntry(catalog, SurvivorSimulationSystem.GroupEnemyOrbs, enemyOrb.gameObject, 16, 60, PoolLimitMode.RecycleOldest);
        if (sawblade != null) AddPoolEntry(catalog, SurvivorSimulationSystem.GroupSawblades, sawblade.gameObject, 6, 8, PoolLimitMode.Expand);
        if (lightning != null) AddPoolEntry(catalog, SurvivorSimulationSystem.GroupVfx, lightning.gameObject, 8, 28, PoolLimitMode.RecycleOldest);
        if (fireball != null) AddPoolEntry(catalog, SurvivorSimulationSystem.GroupBullets, fireball.gameObject, 8, 24, PoolLimitMode.RecycleOldest);
        if (telegraph != null) AddPoolEntry(catalog, SurvivorSimulationSystem.GroupTelegraphs, telegraph.gameObject, 2, 4, PoolLimitMode.Expand);
        if (gem != null) AddPoolEntry(catalog, SurvivorSimulationSystem.GroupGems, gem.gameObject, 48, 180, PoolLimitMode.RecycleOldest);
        if (pickup != null) AddPoolEntry(catalog, SurvivorSimulationSystem.GroupPickups, pickup.gameObject, 6, 20, PoolLimitMode.RecycleOldest);
        if (hitBurst != null) AddPoolEntry(catalog, SurvivorSimulationSystem.GroupVfx, hitBurst, 20, 60, PoolLimitMode.RecycleOldest);

        EditorUtility.SetDirty(catalog);
        return catalog;
    }

    private static void AddPoolEntry(PoolCatalogSO catalog, string group, GameObject prefab, int prewarm, int maxSize, PoolLimitMode mode)
    {
        catalog.Entries.Add(new PoolCatalogEntry
        {
            Group = group,
            Prefab = prefab,
            PrewarmCount = prewarm,
            MaxSize = maxSize,
            LimitMode = mode,
            SceneBound = true
        });
    }

    // ===========================
    // LIT TOP-DOWN ARENA SCENE BUILDER
    // ===========================
    private static void BuildScene(
        Material matGround,
        Material matPillar,
        Material matTorchFlame,
        Material matBarrier,
        GameObject pfHero,
        SurvivorEnemyVisual pfEnemy,
        SurvivorBulletVisual pfBullet,
        SurvivorBulletVisual pfEnemyOrb,
        SurvivorSawbladeVisual pfSawblade,
        SurvivorTransientVfxVisual pfLightning,
        SurvivorBulletVisual pfFireball,
        SurvivorBossTelegraphVisual pfTelegraph,
        SurvivorXpGemVisual pfXpGem,
        SurvivorPickupVisual pfPickup,
        GameObject pfHitBurst,
        AudioLibrarySO audioLib,
        UICatalogSO uiCatalog,
        PoolCatalogSO poolCatalog)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Ambient Lighting
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.28f, 0.34f, 0.42f);
        RenderSettings.ambientEquatorColor = new Color(0.18f, 0.22f, 0.24f);
        RenderSettings.ambientGroundColor = new Color(0.10f, 0.12f, 0.14f);

        // Crisp Directional Key Light
        var lightGo = new GameObject("SunLight");
        var dirLight = lightGo.AddComponent<Light>();
        dirLight.type = LightType.Directional;
        dirLight.color = new Color(1.0f, 0.96f, 0.90f);
        dirLight.intensity = 1.2f;
        dirLight.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

        // Arena Environment Root (120m x 120m textured battleground)
        var arenaRoot = new GameObject("ArenaEnvironment");
        var ground = CreatePrimitiveChild(arenaRoot.transform, "BattlegroundPlane_120x120", PrimitiveType.Plane, Vector3.zero, Quaternion.identity, new Vector3(12f, 1f, 12f), matGround);
        ground.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        ground.GetComponent<Renderer>().receiveShadows = true;

        // 4 Perimeter Energy Barriers at +-58m
        CreatePrimitiveChild(arenaRoot.transform, "Barrier_North", PrimitiveType.Cube, new Vector3(0f, 0.8f, 58f), Quaternion.identity, new Vector3(116f, 1.6f, 0.25f), matBarrier);
        CreatePrimitiveChild(arenaRoot.transform, "Barrier_South", PrimitiveType.Cube, new Vector3(0f, 0.8f, -58f), Quaternion.identity, new Vector3(116f, 1.6f, 0.25f), matBarrier);
        CreatePrimitiveChild(arenaRoot.transform, "Barrier_East", PrimitiveType.Cube, new Vector3(58f, 0.8f, 0f), Quaternion.identity, new Vector3(0.25f, 1.6f, 116f), matBarrier);
        CreatePrimitiveChild(arenaRoot.transform, "Barrier_West", PrimitiveType.Cube, new Vector3(-58f, 0.8f, 0f), Quaternion.identity, new Vector3(0.25f, 1.6f, 116f), matBarrier);

        // Perimeter Stone Pillars + Corner Torches
        var propsRoot = new GameObject("PerimeterProps");
        propsRoot.transform.SetParent(arenaRoot.transform, false);
        for (int s = -56; s <= 56; s += 16)
        {
            PlaceBoundaryPillar(propsRoot.transform, new Vector3(s, 0f, 58.5f), matPillar, matTorchFlame, isTorch: Mathf.Abs(s) == 56 || s == 0);
            PlaceBoundaryPillar(propsRoot.transform, new Vector3(s, 0f, -58.5f), matPillar, matTorchFlame, isTorch: Mathf.Abs(s) == 56 || s == 0);
            if (Mathf.Abs(s) < 56)
            {
                PlaceBoundaryPillar(propsRoot.transform, new Vector3(58.5f, 0f, s), matPillar, matTorchFlame, isTorch: s == 0);
                PlaceBoundaryPillar(propsRoot.transform, new Vector3(-58.5f, 0f, s), matPillar, matTorchFlame, isTorch: s == 0);
            }
        }

        // Non-colliding decorative rocks & battlefield landmarks (deterministic ring)
        var landmarksRoot = new GameObject("ArenaLandmarks");
        landmarksRoot.transform.SetParent(arenaRoot.transform, false);
        for (int i = 0; i < 24; i++)
        {
            float a = i * (Mathf.PI * 2f / 24f) + 0.17f;
            float r = (i % 3 == 0) ? 18f : ((i % 3 == 1) ? 32f : 46f);
            Vector3 p = new Vector3(Mathf.Cos(a) * r, 0.08f, Mathf.Sin(a) * r);
            var slab = CreatePrimitiveChild(landmarksRoot.transform, $"LandmarkSlab_{i}", PrimitiveType.Cube, p, Quaternion.Euler(0f, i * 37f, 0f), new Vector3(1.6f, 0.16f, 1.1f), matPillar);
            slab.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // Visible Hero Rig in Scene
        var heroInstance = (GameObject)PrefabUtility.InstantiatePrefab(pfHero);
        heroInstance.name = "Survivor_Hero";
        heroInstance.transform.position = new Vector3(0f, 0.8f, 0f);

        // Crisp Top-Down Camera
        var camGo = new GameObject("TopDownCamera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 42f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.06f, 0.08f, 0.10f);
        camGo.AddComponent<AudioListener>();
        camGo.transform.position = new Vector3(0f, 20f, -11.5f);
        camGo.transform.LookAt(heroInstance.transform.position);

        // EventSystem
        var esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
        esGo.AddComponent<StandaloneInputModule>();

        // SurvivorDemoBootstrapper fully wired to all real assets
        var bootGo = new GameObject("Survivor_IO_Bootstrapper");
        var boot = bootGo.AddComponent<SurvivorDemoBootstrapper>();
        var so = new SerializedObject(boot);
        so.FindProperty("_audioLibrary").objectReferenceValue = audioLib;
        so.FindProperty("_uiCatalog").objectReferenceValue = uiCatalog;
        so.FindProperty("_poolCatalog").objectReferenceValue = poolCatalog;
        AssignIfPresent(so, "_inputSettings", "Survivor_InputSettings");
        AssignIfPresent(so, "_platformSettings", "Survivor_PlatformSettings");
        so.FindProperty("_arenaRoot").objectReferenceValue = arenaRoot.transform;
        so.FindProperty("_playerRig").objectReferenceValue = heroInstance.transform;
        so.FindProperty("_topDownCamera").objectReferenceValue = cam;
        so.FindProperty("_enemyPrefab").objectReferenceValue = pfEnemy;
        so.FindProperty("_bulletPrefab").objectReferenceValue = pfBullet;
        so.FindProperty("_enemyOrbPrefab").objectReferenceValue = pfEnemyOrb;
        so.FindProperty("_sawbladePrefab").objectReferenceValue = pfSawblade;
        so.FindProperty("_lightningBeamPrefab").objectReferenceValue = pfLightning;
        so.FindProperty("_fireballPrefab").objectReferenceValue = pfFireball;
        so.FindProperty("_bossTelegraphPrefab").objectReferenceValue = pfTelegraph;
        so.FindProperty("_xpGemPrefab").objectReferenceValue = pfXpGem;
        so.FindProperty("_pickupOrbPrefab").objectReferenceValue = pfPickup;
        so.FindProperty("_hitBurstVfxPrefab").objectReferenceValue = pfHitBurst;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Build transparent Scene Hierarchy: 6 visible Core Module Installers + Scene UIRoot (0/1 + iPad) + pre-placed SurvivorHudView!
        var hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabDir + "/PF_SurvivorHudView.prefab");
        GameCoreSceneHierarchyHelper.BuildVisibleSystemsAndUIRoot(
            bootGo,
            UIRootConfig.LandscapeOverlay,
            uiCatalog,
            audioLib,
            poolCatalog,
            storagePassphrase: "survivor-demo-key",
            storageSubFolder: "Survivor_Meta",
            useFadeTransition: true,
            primaryScreenPrefab: hudPrefab,
            out _);

        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    // The fields exist only while com.gamecore.input / com.gamecore.platform are installed.
    private static void AssignIfPresent(SerializedObject so, string field, string asset)
    {
        var property = so.FindProperty(field);
        if (property != null)
            property.objectReferenceValue = AssetDatabase.LoadAssetAtPath<ScriptableObject>($"Assets/Demos/SurvivorIO/Configs/{asset}.asset");
    }

    private static void PlaceBoundaryPillar(Transform parent, Vector3 pos, Material matPillar, Material matFlame, bool isTorch)
    {
        var pillar = CreatePrimitiveChild(parent, isTorch ? "TorchPillar" : "BoundaryPillar", PrimitiveType.Cube, pos + new Vector3(0f, 2.0f, 0f), Quaternion.identity, new Vector3(1.8f, 4.0f, 1.8f), matPillar);
        pillar.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        if (isTorch)
        {
            var flame = CreatePrimitiveChild(pillar.transform, "TorchFlame", PrimitiveType.Sphere, new Vector3(0f, 0.62f, 0f), Quaternion.identity, new Vector3(0.45f, 0.35f, 0.45f), matFlame);
            flame.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private static GameObject CreatePrimitiveChild(Transform parent, string name, PrimitiveType type, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        if (mat != null)
        {
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }
        return go;
    }

    private static GameObject SavePrefabAndDestroy(GameObject instance, string prefabPath)
    {
        var saved = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        Object.DestroyImmediate(instance);
        return saved;
    }

    private static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath)) return;
        string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
        string name = Path.GetFileName(assetPath);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
