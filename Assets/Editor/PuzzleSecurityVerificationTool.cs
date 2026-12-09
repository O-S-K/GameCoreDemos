#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using GameCore.Security;
using GameCore.Security.Editor;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

public static class PuzzleSecurityVerificationTool
{
    public static void SetupBuildAndVerifyEncryptedPuzzleBundle()
    {
        // 1. Run 1-Click Security Config + Encrypted Addressables Setup
        var cfg = GameCoreSecurityWindow.SetupOrUpdateSecurityConfig(forceRegenerateKey: false);
        GameCoreSecurityWindow.EnableEncryptedAddressables();
        string whitelistPath = GameCoreSecurityWindow.GenerateObfuzWhitelistXml();
        if (!File.Exists(whitelistPath))
            throw new Exception("Obfuz whitelist XML was not generated!");

        // 2. Add Demo 3 Puzzle gem art folder into Encrypted_GameAssets group
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        var group = settings.FindGroup("Encrypted_GameAssets");
        if (group == null)
            throw new Exception("Encrypted_GameAssets group was not created!");

        string artFolder = "Assets/Demos/Shared/Art";
        string[] guids = AssetDatabase.FindAssets("spr_gem_", new[] { artFolder });
        if (guids.Length == 0)
            throw new Exception($"No gem sprites found in '{artFolder}'!");

        for (int i = 0; i < guids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(guids[i]);
            var entry = settings.CreateOrMoveEntry(guids[i], group, readOnly: false, postEvent: false);
            entry.address = Path.GetFileNameWithoutExtension(p);
        }
        settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, null, true);
        AssetDatabase.SaveAssets();

        // 3. Build Addressables Content using EncryptedBuildScriptPackedMode!
        AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult buildResult);
        if (!string.IsNullOrEmpty(buildResult.Error))
            throw new Exception($"Addressables encrypted build failed: {buildResult.Error}");

        // 4. Find the built Encrypted_GameAssets .bundle file on disk and verify AssetRipper cannot read it!
        var schema = group.GetSchema<BundledAssetGroupSchema>();
        string buildDir = schema.BuildPath.GetValue(settings);
        var bundles = Directory.GetFiles(buildDir, "*encrypted_gameassets*.bundle", SearchOption.AllDirectories);
        if (bundles.Length == 0)
            bundles = Directory.GetFiles(buildDir, "*.bundle", SearchOption.AllDirectories);
        if (bundles.Length == 0)
            throw new Exception($"No built .bundle found in '{buildDir}'!");

        string bundlePath = bundles[0];
        byte[] rawBytes = File.ReadAllBytes(bundlePath);

        if (!EncryptedBundleCrypto.IsEncryptedHeader(rawBytes))
            throw new Exception($"Built bundle '{bundlePath}' does NOT have encrypted 'GCSB' header!");

        string headAscii = Encoding.ASCII.GetString(rawBytes, 0, Math.Min(64, rawBytes.Length));
        if (headAscii.Contains("UnityFS"))
            throw new Exception($"Built bundle '{bundlePath}' still exposes plain 'UnityFS' magic!");

        // 5. Load the REAL encrypted .bundle back into Unity via EncryptedBundleStream and extract spr_gem_0!
        string activeKey = GameCoreSecurityConfigSO.ResolveActiveBundleKey();
        using var fs = new FileStream(bundlePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var decStream = new EncryptedBundleStream(fs, activeKey);
        var ab = AssetBundle.LoadFromStream(decStream);
        if (ab == null)
            throw new Exception("AssetBundle.LoadFromStream(EncryptedBundleStream) returned null!");

        try
        {
            var allNames = ab.GetAllAssetNames();
            var gemSprite = ab.LoadAsset<Sprite>(allNames[0]);
            if (gemSprite == null)
                throw new Exception($"Failed to load '{allNames[0]}' from encrypted bundle!");

            Debug.Log($"[GameCore.Security VERIFIED] Real Encrypted Bundle '{Path.GetFileName(bundlePath)}' ({rawBytes.Length} bytes) has 'GCSB' header (NO 'UnityFS' -> AssetRipper blocked!) and successfully loaded Sprite '{gemSprite.name}' ({gemSprite.texture.width}x{gemSprite.texture.height}) via EncryptedBundleStream!");
        }
        finally
        {
            ab.Unload(true);
        }
    }
}
#endif
