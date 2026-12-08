using GameCore;
using GameCore.Abstractions;
using GameCore.Audio;
using GameCore.Pooling;
using GameCore.UI;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds a clean, 1-glance Unity Scene Hierarchy:
/// - === [01] GAMECORE (...) ===  (Single GameCoreRoot Inspector + Demo Bootstrapper)
/// - === [02] UI ROOT (0-1 Adaptive + iPad) ===  (6 Layer Canvases + pre-placed Screen View visible in EditMode)
/// </summary>
public static class GameCoreSceneHierarchyHelper
{
    public static UIRoot BuildVisibleSystemsAndUIRoot(
        GameObject bootstrapperGo,
        UIRootConfig uiRootConfig,
        UICatalogSO uiCatalog,
        AudioLibrarySO audioLibrary,
        PoolCatalogSO poolCatalog,
        string storagePassphrase,
        string storageSubFolder,
        bool useFadeTransition,
        GameObject primaryScreenPrefab,
        out GameObject prePlacedScreenView)
    {
        // 1. Visible UIRoot in Scene (strictly 0 or 1 CanvasScaler + iPad 4:3 detection)
        var uiRootGo = new GameObject("=== [02] UI ROOT (0-1 Adaptive + iPad) ===");
        var uiRoot = uiRootGo.AddComponent<UIRoot>();
        uiRoot.Configure(uiRootConfig, dontDestroyOnLoad: false);

        // Pre-place primary Screen View inside Canvas_Screen so developers see & edit UI directly in EditMode
        prePlacedScreenView = null;
        if (primaryScreenPrefab != null)
        {
            var screenRoot = uiRoot.GetLayerRoot(UILayer.Screen);
            prePlacedScreenView = (GameObject)PrefabUtility.InstantiatePrefab(primaryScreenPrefab, screenRoot);
            if (prePlacedScreenView != null)
            {
                prePlacedScreenView.name = primaryScreenPrefab.name.Replace("PF_", "");
                prePlacedScreenView.SetActive(true);
            }
        }

        // 2. Single clean GameCoreRoot component directly on the Bootstrapper object (all 6 modules in 1 Inspector!)
        bootstrapperGo.name = $"=== [01] GAMECORE ({bootstrapperGo.name}) ===";
        var coreRoot = bootstrapperGo.GetComponent<GameCoreRoot>();
        if (coreRoot == null) coreRoot = bootstrapperGo.AddComponent<GameCoreRoot>();
        coreRoot.ConfigureAll(
            sceneUIRoot: uiRoot,
            uiCatalog: uiCatalog,
            audioLibrary: audioLibrary,
            poolCatalog: poolCatalog,
            encryptionKey: storagePassphrase,
            saveSubFolder: storageSubFolder,
            useFadeTransition: useFadeTransition,
            useAddressables: false);

        bootstrapperGo.transform.SetSiblingIndex(0);
        uiRootGo.transform.SetSiblingIndex(1);

        return uiRoot;
    }
}
