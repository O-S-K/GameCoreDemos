#if UNITY_EDITOR
using System;
using System.IO;
using GameCore.Demo.MatchPuzzle;
using GameCore.Security;
using GameCore.Security.Editor;
using Obfuz.Settings;
using Obfuz.Unity;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PuzzleAndroidApkBuilder
{
    public static void ConfigureAndGenerateObfuz()
    {
        var settings = ObfuzSettings.Instance;
        settings.buildPipelineSettings.enable = true;
        settings.assemblySettings.assembliesToObfuscate = new[]
        {
            "Assembly-CSharp",
            "GameCore.Demo.MatchPuzzle",
            "GameCore.Security"
        };
        settings.assemblySettings.nonObfuscatedButReferencingObfuscatedAssemblies = Array.Empty<string>();
        settings.assemblySettings.obfuscateObfuzRuntime = true;
        settings.encryptionVMSettings.codeGenerationSecretKey = "GameCorePuzzleVM_2026_Key";
        settings.secretSettings.defaultStaticSecretKey = "GameCorePuzzleStatic_2026_Key";
        settings.symbolObfusSettings.detectReflectionCompatibility = true;
        ObfuzSettings.Save();

        ObfuzMenu.GenerateEncryptionVM();
        ObfuzMenu.SaveSecretFile();

        // Create ObfuzBootstrap.cs to initialize GeneratedEncryptionVirtualMachine on AfterAssembliesLoaded
        const string bootstrapPath = "Assets/Obfuz/ObfuzBootstrap.cs";
        string dir = Path.GetDirectoryName(bootstrapPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        const string bootstrapCode = @"using Obfuz;
using Obfuz.EncryptionVM;
using UnityEngine;

internal static class ObfuzBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void SetUpStaticSecretKey()
    {
        var keyAsset = Resources.Load<TextAsset>(""Obfuz/defaultStaticSecretKey"");
        if (keyAsset != null)
        {
            EncryptionService<DefaultStaticEncryptionScope>.Encryptor =
                new GeneratedEncryptionVirtualMachine(keyAsset.bytes);
        }
    }
}
";
        File.WriteAllText(bootstrapPath, bootstrapCode, new System.Text.UTF8Encoding(false));
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[GameCore.Obfuz] Configured ObfuzSettings, generated EncryptionVM, SecretKeyFile, and ObfuzBootstrap.cs!");
    }

    public static void BuildEncryptedPuzzleApk()
    {
        const string scenePath = "Assets/Scenes/Demo3_MatchPuzzle.unity";
        string outputApk = Environment.GetEnvironmentVariable("GAMECORE_APK_OUT");
        if (string.IsNullOrEmpty(outputApk))
            outputApk = Path.GetFullPath("Builds/Demo3_MatchPuzzle.apk");

        string outDir = Path.GetDirectoryName(outputApk);
        if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
            Directory.CreateDirectory(outDir);

        // 1. Configure Android IL2CPP ARM64 Portrait build settings
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        EditorUserBuildSettings.buildAppBundle = false; // Output .apk directly for easy sideloading & testing!

        var androidTarget = NamedBuildTarget.Android;
        PlayerSettings.companyName = "GameCoreStudio";
        PlayerSettings.productName = "Match3 Puzzle Demo";
        PlayerSettings.SetApplicationIdentifier(androidTarget, "com.gamecore.matchpuzzle");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.SetScriptingBackend(androidTarget, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetManagedStrippingLevel(androidTarget, ManagedStrippingLevel.Medium);
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)24;
        PlayerSettings.Android.useCustomKeystore = false; // Debug keystore for direct sideload testing

        // 2. Ensure Compiled Key & Package Vault + Clean Security Config + Encrypted Addressables + ObfuzBootstrap + link.xml + Obfuz Symbol Rules + Obfuz ON
        GameCoreSecurityWindow.SetupOrUpdateSecurityConfig(forceRegenerateKey: false);

        GameCoreSecurityWindow.EnableEncryptedAddressables();
        if (ObfuzBridge.IsObfuzInstalled)
        {
            ObfuzBridge.EnsureObfuzBootstrapScript();
            ObfuzBridge.SetObfuzEnabled(true);
        }
        string whitelistPath = GameCoreSecurityWindow.GenerateObfuzWhitelistXml();
        // Copy whitelist to Assets/link.xml so IL2CPP stripping preserves DI services, SaveData, UIViews, and EncryptedAssetBundleProvider
        File.Copy(whitelistPath, "Assets/link.xml", overwrite: true);

        // 3. Put ALL Puzzle art sprites into Encrypted_GameAssets group (so AssetRipper cannot extract them!)
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        var encGroup = settings.FindGroup("Encrypted_GameAssets");
        string[] artNames =
        {
            "spr_gem_0", "spr_gem_1", "spr_gem_2", "spr_gem_3", "spr_gem_4", "spr_gem_5",
            "spr_ice_blocker", "spr_ui_panel_rounded"
        };
        for (int i = 0; i < artNames.Length; i++)
        {
            string assetPath = $"Assets/Demos/Shared/Art/{artNames[i]}.png";
            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            if (!string.IsNullOrEmpty(guid))
            {
                var entry = settings.CreateOrMoveEntry(guid, encGroup, readOnly: false, postEvent: false);
                entry.address = artNames[i];
            }
        }
        settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, null, true);

        // 4. Strip direct gem sprite references from PF_PuzzleBoardView & Demo3_MatchPuzzle.unity (in build copy)
        //    so spr_gem_0..5 ONLY ship encrypted inside the GCSB Addressables .bundle!
        var gemSpriteSet = new System.Collections.Generic.HashSet<Sprite>();
        for (int i = 0; i < 6; i++)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Demos/Shared/Art/spr_gem_{i}.png");
            if (s != null) gemSpriteSet.Add(s);
        }

        const string boardPrefabPath = "Assets/Demos/MatchPuzzle/Prefabs/PF_PuzzleBoardView.prefab";
        var prefabRoot = PrefabUtility.LoadPrefabContents(boardPrefabPath);
        if (prefabRoot != null)
        {
            ClearGemSpriteReferences(prefabRoot, gemSpriteSet);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, boardPrefabPath);
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var boot = UnityEngine.Object.FindFirstObjectByType<PuzzleDemoBootstrapper>();
        if (boot != null)
        {
            var so = new SerializedObject(boot);
            var gemProp = so.FindProperty("_gemSprites");
            if (gemProp != null) gemProp.arraySize = 0;
            var iceProp = so.FindProperty("_iceSprite");
            if (iceProp != null) iceProp.objectReferenceValue = null;
            var panelProp = so.FindProperty("_panelSprite");
            if (panelProp != null) panelProp.objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(boot);
        }

        var sceneBoard = UnityEngine.Object.FindFirstObjectByType<PuzzleBoardView>(FindObjectsInactive.Include);
        if (sceneBoard != null)
        {
            ClearGemSpriteReferences(sceneBoard.gameObject, gemSpriteSet);
            EditorUtility.SetDirty(sceneBoard.gameObject);
        }

        // Clear plaintext Save encryption key from Scene Inspector (resolved securely at runtime via GameCoreSecurityKeyVault!)
        var coreRoot = UnityEngine.Object.FindFirstObjectByType<GameCore.GameCoreRoot>(FindObjectsInactive.Include);
        if (coreRoot != null)
        {
            var rso = new SerializedObject(coreRoot);
            var keyProp = rso.FindProperty("_encryptionKey");
            if (keyProp != null) keyProp.stringValue = string.Empty;
            var encProp = rso.FindProperty("_encryptSaves");
            if (encProp != null) encProp.boolValue = true;
            rso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(coreRoot);
        }

        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 5. Build Encrypted Addressables for Android!
        AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult addrResult);
        if (!string.IsNullOrEmpty(addrResult.Error))
            throw new Exception($"Addressables Android build failed: {addrResult.Error}");

        // 6. Build Demo3_MatchPuzzle.apk!
        var buildOptions = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = outputApk,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception($"Android APK build failed: {report.summary.result} (errors={report.summary.totalErrors})");

        Debug.Log($"[GameCore.Build] SUCCESS! Built Android IL2CPP Encrypted APK: '{outputApk}' ({report.summary.totalSize / (1024f * 1024f):0.00} MB)");
    }

    private static void ClearGemSpriteReferences(GameObject root, System.Collections.Generic.HashSet<Sprite> gemSprites)
    {
        var images = root.GetComponentsInChildren<UnityEngine.UI.Image>(includeInactive: true);
        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] != null && images[i].sprite != null && gemSprites.Contains(images[i].sprite))
            {
                images[i].sprite = null;
                EditorUtility.SetDirty(images[i]);
            }
        }

        var boardView = root.GetComponent<PuzzleBoardView>();
        if (boardView != null)
        {
            var so = new SerializedObject(boardView);
            var arr = so.FindProperty("_gemSprites");
            if (arr != null) arr.arraySize = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
