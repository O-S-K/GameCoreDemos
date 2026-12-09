using System;
using System.Collections.Generic;
using GameCore.UIAnimation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace GameCore.Demos.Editor
{
    /// <summary>
    /// Idempotent Editor tool that wires Zero-GC UIAnimator Show/Hide multi-track timelines
    /// onto ALL 11 Popups across MatchPuzzle, SurvivorIO, and FPSArena, and wires UIButtonJuice
    /// onto EVERY Button across all 15 UI prefabs (including HUDs and grid items).
    /// </summary>
    public static class DemoUIAnimationWiringTool
    {
        private static readonly string[] AllUiPrefabs =
        {
            // MatchPuzzle
            "Assets/Demos/MatchPuzzle/Prefabs/PF_PuzzleBoardView.prefab",
            "Assets/Demos/MatchPuzzle/Prefabs/PF_LevelGridItem.prefab",
            "Assets/Demos/MatchPuzzle/Prefabs/PF_PuzzleLevelSelectPopup.prefab",
            "Assets/Demos/MatchPuzzle/Prefabs/PF_PuzzleMilestonePopup.prefab",
            "Assets/Demos/MatchPuzzle/Prefabs/PF_PuzzleResultPopup.prefab",
            "Assets/Demos/MatchPuzzle/Prefabs/PF_PuzzleSettingsPopup.prefab",

            // SurvivorIO
            "Assets/Demos/SurvivorIO/Prefabs/UI/PF_SurvivorHudView.prefab",
            "Assets/Demos/SurvivorIO/Prefabs/UI/PF_SurvivorBannerPopup.prefab",
            "Assets/Demos/SurvivorIO/Prefabs/UI/PF_SurvivorGameOverPopup.prefab",
            "Assets/Demos/SurvivorIO/Prefabs/UI/PF_SurvivorPauseShopPopup.prefab",
            "Assets/Demos/SurvivorIO/Prefabs/UI/PF_SurvivorUpgradePopup.prefab",

            // FPSArena
            "Assets/Demos/FPSArena/Prefabs/PF_FpsHudView.prefab",
            "Assets/Demos/FPSArena/Prefabs/PF_FpsBuyMenuView.prefab",
            "Assets/Demos/FPSArena/Prefabs/PF_FpsPauseView.prefab",
            "Assets/Demos/FPSArena/Prefabs/PF_FpsScoreboardView.prefab"
        };

        [MenuItem("GameCore/UI Animation/Wire All Demo Popups & Buttons", false, 310)]
        public static string WireAllDemoPopupsAndButtons()
        {
            int popupsWired = 0;
            int buttonsWired = 0;
            int layoutWarnings = 0;

            foreach (string path in AllUiPrefabs)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                    continue;

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    // 1. Wire UIAnimator onto all 11 Popup prefabs
                    if (ConfigurePopupAnimator(path, root, out int warnings))
                    {
                        popupsWired++;
                        layoutWarnings += warnings;
                    }

                    // 2. Wire UIButtonJuice onto EVERY Button inside every UI prefab
                    buttonsWired += WireAllButtons(root);

                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary = $"[DemoUIAnimationWiringTool] Wired {popupsWired} Popup UIAnimators and {buttonsWired} UIButtonJuice components across {AllUiPrefabs.Length} UI prefabs. Layout-Rebuild warnings: {layoutWarnings}.";
            Debug.Log(summary);
            return summary;
        }

        private static bool ConfigurePopupAnimator(string path, GameObject root, out int layoutWarnings)
        {
            layoutWarnings = 0;
            string file = System.IO.Path.GetFileNameWithoutExtension(path);

            switch (file)
            {
                // ========================
                // DEMO 3: MATCH PUZZLE
                // ========================
                case "PF_PuzzleLevelSelectPopup":
                    SetupPopup(root, anim =>
                    {
                        GameObject panel = FindChild(root, "Panel");
                        GameObject title = FindChild(root, "Panel/Title");
                        GameObject jumpBtn = FindChild(root, "Panel/JumpCurrentBtn");
                        GameObject closeBtn = FindChild(root, "Panel/CloseBtn");

                        var show = CreateClip("Show", interactableAtEnd: true);
                        AddFade(show, null, 0f, 1f, 0f, 0.20f, EaseType.OutQuad);
                        AddMoveRelative(show, panel, new Vector3(0f, -110f, 0f), Vector3.zero, 0f, 0.30f, EaseType.OutCubic);
                        AddScaleRelative(show, panel, new Vector3(0.92f, 0.92f, 1f), Vector3.one, 0f, 0.28f, EaseType.OutCubic);
                        AddScaleRelative(show, title, new Vector3(0.85f, 0.85f, 1f), Vector3.one, 0.08f, 0.22f, EaseType.OutBack);
                        AddStaggeredPop(show, new[] { jumpBtn, closeBtn }, 0.14f, 0.05f);

                        var hide = CreateClip("Hide", interactableAtEnd: false);
                        AddFade(hide, null, 1f, 0f, 0.04f, 0.16f, EaseType.InQuad);
                        AddMoveRelative(hide, panel, Vector3.zero, new Vector3(0f, -80f, 0f), 0f, 0.20f, EaseType.InCubic);
                        AddScaleRelative(hide, panel, Vector3.one, new Vector3(0.92f, 0.92f, 1f), 0f, 0.18f, EaseType.InQuad);

                        anim.Clips.Add(show);
                        anim.Clips.Add(hide);
                    }, out layoutWarnings);
                    return true;

                case "PF_PuzzleMilestonePopup":
                    SetupPopup(root, anim =>
                    {
                        GameObject panel = FindChild(root, "Panel");
                        GameObject title = FindChild(root, "Panel/Title");
                        GameObject rewards = FindChild(root, "Panel/Rewards");
                        GameObject claimBtn = FindChild(root, "Panel/ClaimBtn");

                        var show = CreateClip("Show", interactableAtEnd: true);
                        AddFade(show, null, 0f, 1f, 0f, 0.18f, EaseType.OutQuad);
                        AddScaleRelative(show, panel, new Vector3(0.55f, 0.55f, 1f), Vector3.one, 0f, 0.38f, EaseType.OutBack);
                        AddPunch(show, title, 0.18f, 0.18f, 0.30f);
                        AddScaleRelative(show, rewards, new Vector3(0.80f, 0.80f, 1f), Vector3.one, 0.12f, 0.26f, EaseType.OutBack);
                        AddScaleRelative(show, claimBtn, new Vector3(0.70f, 0.70f, 1f), Vector3.one, 0.20f, 0.28f, EaseType.OutBack);

                        var hide = CreateClip("Hide", interactableAtEnd: false);
                        AddFade(hide, null, 1f, 0f, 0.03f, 0.15f, EaseType.InQuad);
                        AddScaleRelative(hide, panel, Vector3.one, new Vector3(0.78f, 0.78f, 1f), 0f, 0.18f, EaseType.InBack);

                        anim.Clips.Add(show);
                        anim.Clips.Add(hide);
                    }, out layoutWarnings);
                    return true;

                case "PF_PuzzleResultPopup":
                    SetupPopup(root, anim =>
                    {
                        GameObject panel = FindChild(root, "Panel");
                        GameObject title = FindChild(root, "Panel/Title");
                        GameObject stars = FindChild(root, "Panel/Stars");
                        GameObject details = FindChild(root, "Panel/Details");
                        GameObject rescueBtn = FindChild(root, "Panel/RescueBtn");
                        GameObject actionBtn = FindChild(root, "Panel/ActionBtn");

                        var show = CreateClip("Show", interactableAtEnd: true);
                        AddFade(show, null, 0f, 1f, 0f, 0.20f, EaseType.OutQuad);
                        AddScaleRelative(show, panel, new Vector3(0.76f, 0.76f, 1f), Vector3.one, 0f, 0.30f, EaseType.OutBack);
                        AddMoveRelative(show, title, new Vector3(0f, 26f, 0f), Vector3.zero, 0.06f, 0.24f, EaseType.OutCubic);
                        AddScaleRelative(show, stars, new Vector3(0.35f, 0.35f, 1f), Vector3.one, 0.14f, 0.42f, EaseType.OutBounce);
                        AddScaleRelative(show, details, new Vector3(0.88f, 0.88f, 1f), Vector3.one, 0.18f, 0.22f, EaseType.OutCubic);
                        AddStaggeredPop(show, new[] { rescueBtn, actionBtn }, 0.22f, 0.06f);

                        var hide = CreateClip("Hide", interactableAtEnd: false);
                        AddFade(hide, null, 1f, 0f, 0.04f, 0.16f, EaseType.InQuad);
                        AddScaleRelative(hide, panel, Vector3.one, new Vector3(0.80f, 0.80f, 1f), 0f, 0.20f, EaseType.InBack);

                        anim.Clips.Add(show);
                        anim.Clips.Add(hide);
                    }, out layoutWarnings);
                    return true;

                case "PF_PuzzleSettingsPopup":
                    SetupPopup(root, anim =>
                    {
                        GameObject panel = FindChild(root, "Panel");
                        GameObject restartBtn = FindChild(root, "Panel/RestartBtn");
                        GameObject resetBtn = FindChild(root, "Panel/ResetSaveBtn");
                        GameObject resumeBtn = FindChild(root, "Panel/ResumeBtn");

                        var show = CreateClip("Show", interactableAtEnd: true);
                        AddFade(show, null, 0f, 1f, 0f, 0.18f, EaseType.OutQuad);
                        AddScaleRelative(show, panel, new Vector3(0.80f, 0.80f, 1f), Vector3.one, 0f, 0.26f, EaseType.OutBack);
                        AddStaggeredPop(show, new[] { restartBtn, resetBtn, resumeBtn }, 0.10f, 0.045f);

                        var hide = CreateClip("Hide", interactableAtEnd: false);
                        AddFade(hide, null, 1f, 0f, 0.03f, 0.15f, EaseType.InQuad);
                        AddScaleRelative(hide, panel, Vector3.one, new Vector3(0.84f, 0.84f, 1f), 0f, 0.18f, EaseType.InBack);

                        anim.Clips.Add(show);
                        anim.Clips.Add(hide);
                    }, out layoutWarnings);
                    return true;

                // ========================
                // DEMO 2: SURVIVOR.IO
                // ========================
                case "PF_SurvivorBannerPopup":
                    SetupPopup(root, anim =>
                    {
                        GameObject stripe = FindChild(root, "TopStripe");
                        GameObject title = FindChild(root, "Title");
                        GameObject okBtn = FindChild(root, "OkBtn");

                        var show = CreateClip("Show", interactableAtEnd: true);
                        AddFade(show, null, 0f, 1f, 0f, 0.20f, EaseType.OutQuad);
                        AddScaleRelative(show, null, new Vector3(0.74f, 0.74f, 1f), Vector3.one, 0f, 0.30f, EaseType.OutBack);
                        AddScaleRelative(show, stripe, new Vector3(0.15f, 1f, 1f), Vector3.one, 0.06f, 0.26f, EaseType.OutExpo);
                        AddPunch(show, title, 0.12f, 0.14f, 0.26f);
                        AddScaleRelative(show, okBtn, new Vector3(0.75f, 0.75f, 1f), Vector3.one, 0.16f, 0.24f, EaseType.OutBack);

                        var hide = CreateClip("Hide", interactableAtEnd: false);
                        AddFade(hide, null, 1f, 0f, 0.03f, 0.15f, EaseType.InQuad);
                        AddScaleRelative(hide, null, Vector3.one, new Vector3(0.82f, 0.82f, 1f), 0f, 0.18f, EaseType.InBack);

                        anim.Clips.Add(show);
                        anim.Clips.Add(hide);
                    }, out layoutWarnings);
                    return true;

                case "PF_SurvivorGameOverPopup":
                    SetupPopup(root, anim =>
                    {
                        GameObject card = FindChild(root, "SummaryCard");
                        GameObject header = FindChild(root, "SummaryCard/Header");
                        GameObject badge = FindChild(root, "SummaryCard/RecordBadge");
                        GameObject retryBtn = FindChild(root, "SummaryCard/RetryBtn");

                        var show = CreateClip("Show", interactableAtEnd: true);
                        AddFade(show, null, 0f, 1f, 0f, 0.22f, EaseType.OutQuad);
                        AddScaleRelative(show, card, new Vector3(0.78f, 0.78f, 1f), Vector3.one, 0f, 0.32f, EaseType.OutBack);
                        AddMoveRelative(show, header, new Vector3(0f, 24f, 0f), Vector3.zero, 0.08f, 0.22f, EaseType.OutCubic);
                        AddScaleRelative(show, badge, new Vector3(0.4f, 0.4f, 1f), Vector3.one, 0.16f, 0.38f, EaseType.OutBounce);
                        AddScaleRelative(show, retryBtn, new Vector3(0.72f, 0.72f, 1f), Vector3.one, 0.22f, 0.26f, EaseType.OutBack);

                        var hide = CreateClip("Hide", interactableAtEnd: false);
                        AddFade(hide, null, 1f, 0f, 0.03f, 0.16f, EaseType.InQuad);
                        AddScaleRelative(hide, card, Vector3.one, new Vector3(0.82f, 0.82f, 1f), 0f, 0.19f, EaseType.InBack);

                        anim.Clips.Add(show);
                        anim.Clips.Add(hide);
                    }, out layoutWarnings);
                    return true;

                case "PF_SurvivorPauseShopPopup":
                    SetupPopup(root, anim =>
                    {
                        GameObject modal = FindChild(root, "PauseModal");
                        GameObject pauseCol = FindChild(root, "PauseModal/PauseColumn");
                        GameObject talentCol = FindChild(root, "PauseModal/TalentColumn");

                        var show = CreateClip("Show", interactableAtEnd: true);
                        AddFade(show, null, 0f, 1f, 0f, 0.18f, EaseType.OutQuad);
                        AddScaleRelative(show, modal, new Vector3(0.82f, 0.82f, 1f), Vector3.one, 0f, 0.26f, EaseType.OutBack);
                        AddMoveRelative(show, pauseCol, new Vector3(-36f, 0f, 0f), Vector3.zero, 0.04f, 0.24f, EaseType.OutCubic);
                        AddMoveRelative(show, talentCol, new Vector3(36f, 0f, 0f), Vector3.zero, 0.08f, 0.24f, EaseType.OutCubic);

                        var hide = CreateClip("Hide", interactableAtEnd: false);
                        AddFade(hide, null, 1f, 0f, 0.03f, 0.14f, EaseType.InQuad);
                        AddScaleRelative(hide, modal, Vector3.one, new Vector3(0.85f, 0.85f, 1f), 0f, 0.17f, EaseType.InBack);

                        anim.Clips.Add(show);
                        anim.Clips.Add(hide);
                    }, out layoutWarnings);
                    return true;

                case "PF_SurvivorUpgradePopup":
                    SetupPopup(root, anim =>
                    {
                        GameObject title = FindChild(root, "Title");
                        GameObject card0 = FindChild(root, "Card_0");
                        GameObject card1 = FindChild(root, "Card_1");
                        GameObject card2 = FindChild(root, "Card_2");
                        GameObject rerollBtn = FindChild(root, "RerollBtn");

                        var show = CreateClip("Show", interactableAtEnd: true);
                        AddFade(show, null, 0f, 1f, 0f, 0.18f, EaseType.OutQuad);
                        AddMoveRelative(show, title, new Vector3(0f, 32f, 0f), Vector3.zero, 0f, 0.24f, EaseType.OutCubic);

                        GameObject[] cards = { card0, card1, card2 };
                        for (int i = 0; i < cards.Length; i++)
                        {
                            if (cards[i] == null) continue;
                            float d = 0.05f + i * 0.06f;
                            AddMoveRelative(show, cards[i], new Vector3(0f, -70f, 0f), Vector3.zero, d, 0.30f, EaseType.OutCubic);
                            AddScaleRelative(show, cards[i], new Vector3(0.76f, 0.76f, 1f), Vector3.one, d, 0.32f, EaseType.OutBack);
                        }
                        AddScaleRelative(show, rerollBtn, new Vector3(0.75f, 0.75f, 1f), Vector3.one, 0.22f, 0.24f, EaseType.OutBack);

                        var hide = CreateClip("Hide", interactableAtEnd: false);
                        AddFade(hide, null, 1f, 0f, 0.02f, 0.15f, EaseType.InQuad);
                        AddScaleRelative(hide, null, Vector3.one, new Vector3(0.90f, 0.90f, 1f), 0f, 0.17f, EaseType.InCubic);

                        anim.Clips.Add(show);
                        anim.Clips.Add(hide);
                    }, out layoutWarnings);
                    return true;

                // ========================
                // DEMO 1: FPS ARENA
                // ========================
                case "PF_FpsBuyMenuView":
                    SetupPopup(root, anim =>
                    {
                        GameObject card = FindChild(root, "Backdrop/BuyCard");
                        GameObject[] btns =
                        {
                            FindChild(root, "Backdrop/BuyCard/WeaponBtn_0"),
                            FindChild(root, "Backdrop/BuyCard/WeaponBtn_1"),
                            FindChild(root, "Backdrop/BuyCard/WeaponBtn_2"),
                            FindChild(root, "Backdrop/BuyCard/WeaponBtn_3"),
                            FindChild(root, "Backdrop/BuyCard/BtnArmor"),
                            FindChild(root, "Backdrop/BuyCard/BtnClose")
                        };

                        var show = CreateClip("Show", interactableAtEnd: true);
                        AddFade(show, null, 0f, 1f, 0f, 0.16f, EaseType.OutQuad);
                        AddMoveRelative(show, card, new Vector3(-80f, 0f, 0f), Vector3.zero, 0f, 0.24f, EaseType.OutCubic);
                        AddStaggeredPop(show, btns, 0.06f, 0.03f, duration: 0.20f);

                        var hide = CreateClip("Hide", interactableAtEnd: false);
                        AddFade(hide, null, 1f, 0f, 0f, 0.14f, EaseType.InQuad);
                        AddMoveRelative(hide, card, Vector3.zero, new Vector3(-60f, 0f, 0f), 0f, 0.15f, EaseType.InCubic);

                        anim.Clips.Add(show);
                        anim.Clips.Add(hide);
                    }, out layoutWarnings);
                    return true;

                case "PF_FpsPauseView":
                    SetupPopup(root, anim =>
                    {
                        GameObject card = FindChild(root, "Backdrop/PauseCard");
                        GameObject[] btns =
                        {
                            FindChild(root, "Backdrop/PauseCard/BtnResume"),
                            FindChild(root, "Backdrop/PauseCard/BtnResetCareer"),
                            FindChild(root, "Backdrop/PauseCard/BtnQuit")
                        };

                        var show = CreateClip("Show", interactableAtEnd: true);
                        AddFade(show, null, 0f, 1f, 0f, 0.16f, EaseType.OutQuad);
                        AddScaleRelative(show, card, new Vector3(0.86f, 0.86f, 1f), Vector3.one, 0f, 0.22f, EaseType.OutCubic);
                        AddStaggeredPop(show, btns, 0.07f, 0.04f, duration: 0.20f);

                        var hide = CreateClip("Hide", interactableAtEnd: false);
                        AddFade(hide, null, 1f, 0f, 0f, 0.13f, EaseType.InQuad);
                        AddScaleRelative(hide, card, Vector3.one, new Vector3(0.90f, 0.90f, 1f), 0f, 0.14f, EaseType.InQuad);

                        anim.Clips.Add(show);
                        anim.Clips.Add(hide);
                    }, out layoutWarnings);
                    return true;

                case "PF_FpsScoreboardView":
                    SetupPopup(root, anim =>
                    {
                        GameObject card = FindChild(root, "ScoreboardCard");

                        var show = CreateClip("Show", interactableAtEnd: true);
                        AddFade(show, null, 0f, 1f, 0f, 0.14f, EaseType.OutQuad);
                        AddScaleRelative(show, card, new Vector3(0.94f, 0.94f, 1f), Vector3.one, 0f, 0.18f, EaseType.OutCubic);

                        var hide = CreateClip("Hide", interactableAtEnd: false);
                        AddFade(hide, null, 1f, 0f, 0f, 0.11f, EaseType.InQuad);
                        AddScaleRelative(hide, card, Vector3.one, new Vector3(0.96f, 0.96f, 1f), 0f, 0.11f, EaseType.InQuad);

                        anim.Clips.Add(show);
                        anim.Clips.Add(hide);
                    }, out layoutWarnings);
                    return true;
            }

            return false;
        }

        private static void SetupPopup(GameObject root, Action<UIAnimator> configure, out int layoutWarnings)
        {
            if (root.GetComponent<CanvasGroup>() == null)
                root.AddComponent<CanvasGroup>();

            var anim = root.GetComponent<UIAnimator>();
            if (anim == null) anim = root.AddComponent<UIAnimator>();

            anim.PlayOnEnable = false; // Driven by Core.UI UIAnimationTransition!
            anim.Clips.Clear();
            configure(anim);

            layoutWarnings = 0;
            foreach (var clip in anim.Clips)
            {
                foreach (var track in clip.Tracks)
                {
                    if (track != null && track.Enabled && track.EvaluatePerformanceRisk(root, out string reason) == UIPerfRating.LayoutRebuildRisk)
                    {
                        layoutWarnings++;
                        Debug.LogWarning($"[DemoUIAnimationWiringTool] Layout warning on '{root.name}' ({clip.Name}/{track.GetDisplayLabel(root)}): {reason}");
                    }
                }
            }
        }

        private static int WireAllButtons(GameObject root)
        {
            var buttons = root.GetComponentsInChildren<Button>(includeInactive: true);
            int count = 0;

            foreach (var btn in buttons)
            {
                if (btn == null) continue;
                var juice = btn.GetComponent<UIButtonJuice>();
                if (juice == null) juice = btn.gameObject.AddComponent<UIButtonJuice>();

                string n = btn.name;
                bool isPrimaryCta =
                    n.IndexOf("Action", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Claim", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Retry", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Resume", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Card_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Hammer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Shuffle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("ExtraMoves", StringComparison.OrdinalIgnoreCase) >= 0;

                bool isSubtleUtility =
                    n.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Quit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Reset", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Export", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Import", StringComparison.OrdinalIgnoreCase) >= 0;

                if (isPrimaryCta)
                {
                    // Arcade / Bouncy primary CTA feel
                    juice.ApplyStylePreset(hoverScale: 1.05f, pressScale: 0.90f, releaseEase: EaseType.OutBack, punchOnClick: true);
                }
                else if (isSubtleUtility)
                {
                    // Clean subtle secondary feel
                    juice.ApplyStylePreset(hoverScale: 1.03f, pressScale: 0.95f, releaseEase: EaseType.OutQuad, punchOnClick: false);
                }
                else
                {
                    // Crisp mobile bouncy feel for standard buttons & level grid items
                    juice.ApplyStylePreset(hoverScale: 1.04f, pressScale: 0.92f, releaseEase: EaseType.OutBack, punchOnClick: false);
                }

                count++;
            }

            return count;
        }

        private static UIAnimationClip CreateClip(string name, bool interactableAtEnd)
        {
            return new UIAnimationClip
            {
                Name = name,
                UseUnscaledTime = true,
                ManageCanvasGroupInteraction = true,
                InteractableAtEnd = interactableAtEnd
            };
        }

        private static void AddFade(UIAnimationClip clip, GameObject target, float from, float to, float delay, float duration, EaseType ease)
        {
            clip.Tracks.Add(new UIAnimationTrack
            {
                Target = target,
                Kind = UITrackKind.CanvasGroupAlpha,
                Delay = delay,
                Duration = duration,
                Ease = ease,
                ValueMode = UIValueMode.Absolute,
                FromFloat = from,
                ToFloat = to,
                ApplyStartStateOnInit = true
            });
        }

        private static void AddScaleRelative(UIAnimationClip clip, GameObject target, Vector3 fromMult, Vector3 toMult, float delay, float duration, EaseType ease)
        {
            clip.Tracks.Add(new UIAnimationTrack
            {
                Target = target,
                Kind = UITrackKind.LocalScale,
                Delay = delay,
                Duration = duration,
                Ease = ease,
                ValueMode = UIValueMode.RelativeFromCurrent,
                FromVector = fromMult,
                ToVector = toMult,
                ApplyStartStateOnInit = true
            });
        }

        private static void AddMoveRelative(UIAnimationClip clip, GameObject target, Vector3 fromOffset, Vector3 toOffset, float delay, float duration, EaseType ease)
        {
            if (target == null) return;
            clip.Tracks.Add(new UIAnimationTrack
            {
                Target = target,
                Kind = UITrackKind.AnchoredPosition,
                Delay = delay,
                Duration = duration,
                Ease = ease,
                ValueMode = UIValueMode.RelativeFromCurrent,
                FromVector = fromOffset,
                ToVector = toOffset,
                ApplyStartStateOnInit = true
            });
        }

        private static void AddPunch(UIAnimationClip clip, GameObject target, float amplitude, float delay, float duration)
        {
            if (target == null) return;
            clip.Tracks.Add(new UIAnimationTrack
            {
                Target = target,
                Kind = UITrackKind.PunchScale,
                Delay = delay,
                Duration = duration,
                Ease = EaseType.Linear,
                ValueMode = UIValueMode.RelativeFromCurrent,
                PunchStrength = new Vector3(amplitude, amplitude, 0f),
                Vibrato = 3,
                Elasticity = 0.5f,
                ApplyStartStateOnInit = false
            });
        }

        private static void AddStaggeredPop(UIAnimationClip clip, GameObject[] targets, float baseDelay, float step, float duration = 0.24f)
        {
            int idx = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] == null) continue;
                AddScaleRelative(clip, targets[i], new Vector3(0.75f, 0.75f, 1f), Vector3.one, baseDelay + idx * step, duration, EaseType.OutBack);
                idx++;
            }
        }

        private static GameObject FindChild(GameObject root, string relativePath)
        {
            Transform t = root.transform.Find(relativePath);
            return t != null ? t.gameObject : null;
        }
    }
}
