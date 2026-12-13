using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if GAMECORE_UIPARTICLE
using GameCore.UIParticles;
#endif

namespace GameCore.Demo.Quest
{
    /// <summary>
    /// The quest screen: wallet, Daily / Weekly / Achievements tabs with badges and reset timers, quest cards, and a
    /// "simulate gameplay" bar that reports triggers the way real gameplay would. Built in code, no prefabs.
    /// With com.gamecore.uiparticle, claiming flies coins from the button into the wallet (IUIParticleFx.FlyToCounter).
    /// </summary>
    public sealed class QuestScreenView : MonoBehaviour
    {
        private IQuestService _quests;
        private QuestCardSettings _look;
        private QuestCategory _tab = QuestCategory.Daily;
        private readonly List<QuestCardView> _cards = new();
        private readonly Dictionary<QuestCategory, (Image bg, Text label, Text badge)> _tabs = new();
        private RectTransform _listContent;
        private Text _timer;
        private Text _wallet;
        private RectTransform _walletIcon;
        private Text _toast;
        private float _toastUntil;
        private float _nextTimerUpdate;
        private Sprite _coinSprite;
#if GAMECORE_UIPARTICLE
        private IUIParticleFx _fx;
        private UIParticleCounter _counter;
#endif

        public RectTransform ListContent => _listContent;
        public IReadOnlyList<QuestCardView> Cards => _cards;
        public QuestCategory ActiveTab => _tab;

        /// <summary>Builds the whole screen under a new overlay canvas.</summary>
        public static QuestScreenView Build(IQuestService quests, QuestCardSettings look, object fx = null)
        {
            var canvasGo = new GameObject("QuestScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = 5;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 1f;

            var view = canvasGo.AddComponent<QuestScreenView>();
            view._quests = quests;
            view._look = look != null ? look : QuestCardSettings.CreateDefault();
#if GAMECORE_UIPARTICLE
            view._fx = fx as IUIParticleFx;
            view._coinSprite = UIParticleSprites.Coin;
#endif
            view.BuildLayout((RectTransform)canvasGo.transform);
            quests.Changed += view.Refresh;
            view.ShowTab(QuestCategory.Daily);
            return view;
        }

        private void OnDestroy()
        {
            if (_quests != null) _quests.Changed -= Refresh;
        }

        // ------------------------------------------------------------------ layout

        private void BuildLayout(RectTransform root)
        {
            var bg = QuestUIKit.Panel("Background", root, _look.Background, rounded: false);
            QuestUIKit.Stretch(bg.rectTransform);

            // Centered column, phone-width even on a wide Game view.
            var column = QuestUIKit.Rect("Column", root);
            column.anchorMin = new Vector2(0.5f, 0f); column.anchorMax = new Vector2(0.5f, 1f);
            column.pivot = new Vector2(0.5f, 0.5f);
            column.sizeDelta = new Vector2(1000f, 0f);
            column.anchoredPosition = Vector2.zero;

            BuildHeader(column);
            BuildTabs(column);
            BuildList(column);
            BuildSimulateBar(column);

            _toast = QuestUIKit.Label("Toast", column, "", 34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            QuestUIKit.Place(_toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 440f), new Vector2(900f, 60f));
            _toast.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
        }

        private void BuildHeader(RectTransform column)
        {
            var title = QuestUIKit.Label("Title", column, "QUESTS", 64, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            QuestUIKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -40f), new Vector2(500f, 100f));

            var pill = QuestUIKit.Panel("Wallet", column, new Color(0f, 0f, 0f, 0.4f));
            QuestUIKit.Place(pill.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -50f), new Vector2(330f, 84f));
            var icon = QuestUIKit.Rect("CoinIcon", pill.transform).gameObject.AddComponent<Image>();
            icon.sprite = _coinSprite != null ? _coinSprite : QuestUIKit.Circle;
            icon.color = _coinSprite != null ? Color.white : new Color(1f, 0.8f, 0.2f);
            icon.preserveAspect = true;
            QuestUIKit.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 0f), new Vector2(70f, 70f));
            _walletIcon = icon.rectTransform;
            AnchorFor(pill.gameObject, "quest.wallet");
            _wallet = QuestUIKit.Label("Coins", pill.transform, "", 44, new Color(1f, 0.9f, 0.5f), TextAnchor.MiddleRight, FontStyle.Bold);
            QuestUIKit.Stretch(_wallet.rectTransform, 90, 0, 26, 0);
#if GAMECORE_UIPARTICLE
            _counter = pill.gameObject.AddComponent<UIParticleCounter>();
            _counter.Configure(_wallet, _walletIcon, _quests.Coins);
#else
            _wallet.text = _quests.Coins.ToString("N0");
#endif
        }

        private void BuildTabs(RectTransform column)
        {
            var row = QuestUIKit.Rect("Tabs", column);
            QuestUIKit.Place(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(960f, 96f));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f; layout.childForceExpandWidth = true; layout.childForceExpandHeight = true;

            foreach (QuestCategory c in Enum.GetValues(typeof(QuestCategory)))
            {
                var cat = c;
                var btn = QuestUIKit.Button("Tab_" + c, row, TabTitle(c), _look.CardColor, 34, out var label);
                btn.onClick.AddListener(() => ShowTab(cat));
                var badge = QuestUIKit.Panel("Badge", btn.transform, new Color(0.93f, 0.25f, 0.3f));
                badge.sprite = QuestUIKit.Circle; badge.type = Image.Type.Simple;
                QuestUIKit.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-14f, -12f), new Vector2(44f, 44f));
                var badgeText = QuestUIKit.Label("Count", badge.transform, "", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                QuestUIKit.Stretch(badgeText.rectTransform);
                _tabs[c] = (btn.GetComponent<Image>(), label, badgeText);
                AnchorFor(btn.gameObject, "quest.tab." + c.ToString().ToLowerInvariant());
            }

            _timer = QuestUIKit.Label("ResetTimer", column, "", 28, new Color(0.7f, 0.75f, 0.88f), TextAnchor.MiddleCenter);
            QuestUIKit.Place(_timer.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -276f), new Vector2(960f, 44f));
        }

        private void BuildList(RectTransform column)
        {
            var viewport = QuestUIKit.Rect("List", column);
            viewport.anchorMin = new Vector2(0f, 0f); viewport.anchorMax = new Vector2(1f, 1f);
            viewport.offsetMin = new Vector2(20f, 380f); viewport.offsetMax = new Vector2(-20f, -330f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);

            _listContent = QuestUIKit.Rect("Content", viewport);
            _listContent.anchorMin = new Vector2(0f, 1f); _listContent.anchorMax = new Vector2(1f, 1f);
            _listContent.pivot = new Vector2(0.5f, 1f);
            _listContent.offsetMin = Vector2.zero; _listContent.offsetMax = Vector2.zero;
            var vl = _listContent.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 18f; vl.childForceExpandHeight = false; vl.childControlHeight = true; vl.childControlWidth = true;
            vl.padding = new RectOffset(0, 0, 4, 24);
            _listContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = _listContent; scroll.viewport = viewport;
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
        }

        private void BuildSimulateBar(RectTransform column)
        {
            var panel = QuestUIKit.Panel("SimulateGameplay", column, new Color(0f, 0f, 0f, 0.3f));
            panel.rectTransform.anchorMin = new Vector2(0f, 0f); panel.rectTransform.anchorMax = new Vector2(1f, 0f);
            panel.rectTransform.pivot = new Vector2(0.5f, 0f);
            panel.rectTransform.offsetMin = new Vector2(20f, 30f); panel.rectTransform.offsetMax = new Vector2(-20f, 360f);

            var caption = QuestUIKit.Label("Caption", panel.transform, "SIMULATE GAMEPLAY  (reports quest triggers)", 26, new Color(0.7f, 0.75f, 0.88f), TextAnchor.MiddleCenter);
            QuestUIKit.Place(caption.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(940f, 44f));

            var grid = QuestUIKit.Rect("Buttons", panel.transform);
            QuestUIKit.Stretch(grid, 20, 20, 20, 64);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(298f, 112f); gl.spacing = new Vector2(14f, 18f);
            gl.childAlignment = TextAnchor.MiddleCenter;

            var sim = new Color(0.23f, 0.29f, 0.45f);
            AnchorFor(AddSim(grid, "Win match", sim, () => Report(QuestTriggers.MatchWin, 1, "Match won")).gameObject, "quest.sim.win");
            AddSim(grid, "+10 gems", sim, () => Report(QuestTriggers.GemsCollected, 10, "+10 gems"));
            AddSim(grid, "Watch ad", sim, () => Report(QuestTriggers.AdWatched, 1, "Ad watched"));
            AddSim(grid, "Level up", sim, () => Report(QuestTriggers.LevelUp, 1, "Level up!"));
            AddSim(grid, "New day", new Color(0.36f, 0.27f, 0.5f), () => { _quests.ForceReset(includeWeekly: false); Toast("A new day: daily quests reset"); });
            AddSim(grid, "Reset save", new Color(0.5f, 0.24f, 0.28f), ResetSave);
        }

        private static Button AddSim(RectTransform grid, string label, Color color, Action onClick)
        {
            var b = QuestUIKit.Button(label, grid, label, color, 32, out _);
            b.onClick.AddListener(() => onClick());
            return b;
        }

        /// <summary>Names a UI element for the tutorial (only when com.gamecore.tutorial is installed).</summary>
        private static void AnchorFor(GameObject go, string id)
        {
#if GAMECORE_TUTORIAL
            go.AddComponent<GameCore.Tutorials.TutorialAnchor>().SetId(id);
#endif
        }

        // ------------------------------------------------------------------ behaviour

        public void ShowTab(QuestCategory category)
        {
            _tab = category;
            foreach (var card in _cards) if (card != null) Destroy(card.gameObject);
            _cards.Clear();

            foreach (var def in _quests.Definitions)
            {
                if (def == null || def.Category != category) continue;
                var card = QuestCardView.Create(_listContent, _look, def.Id, _coinSprite, OnCardButton);
                _cards.Add(card);
            }
            _listContent.anchoredPosition = Vector2.zero;
            Refresh();
        }

        private void Refresh()
        {
            // Claimable quests first, claimed last, then catalog order — what players expect.
            for (int i = 0; i < _cards.Count; i++) _cards[i].Bind(_quests.Get(_cards[i].QuestId));
            _cards.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            for (int i = 0; i < _cards.Count; i++) _cards[i].transform.SetSiblingIndex(i);

            foreach (var kv in _tabs)
            {
                int n = 0;
                foreach (var def in _quests.Definitions)
                    if (def != null && def.Category == kv.Key && _quests.Get(def.Id).CanClaim) n++;
                kv.Value.badge.transform.parent.gameObject.SetActive(n > 0);
                kv.Value.badge.text = n.ToString();
                kv.Value.bg.color = kv.Key == _tab ? _look.GoButton : _look.CardColor;
            }
            UpdateTimer();
        }

        private int Rank(QuestCardView c)
        {
            var q = _quests.Get(c.QuestId);
            int group = q.CanClaim ? 0 : (q.Claimed ? 2 : 1);
            int order = 0;
            var defs = _quests.Definitions;
            for (int i = 0; i < defs.Count; i++) if (defs[i] != null && defs[i].Id == c.QuestId) { order = i; break; }
            return group * 1000 + order;
        }

        private void OnCardButton(QuestCardView card)
        {
            var q = _quests.Get(card.QuestId);
            if (q.CanClaim) { Claim(card); return; }
            if (q.Claimed) return;
            // "GO" would open the activity in a real game; here it plays one step of it.
            int amount = q.Definition.Trigger == QuestTriggers.GemsCollected ? 10 : 1;
            Report(q.Definition.Trigger, amount, null);
        }

        /// <summary>Claims a quest's reward and flies coins into the wallet.</summary>
        public int Claim(QuestCardView card)
        {
            // Claiming re-sorts the list, so fly from a fixed copy of the button's rect, not the moving button.
            var from = FreezeRect(card.ButtonRect);
            int reward = _quests.Claim(card.QuestId);
            if (reward <= 0) return 0;
#if GAMECORE_UIPARTICLE
            if (_fx != null && _counter != null)
            {
                string styleName = reward >= _look.BigRewardThreshold ? _look.BigRewardFlightStyle : _look.ClaimFlightStyle;
                if (!Enum.TryParse(styleName, true, out UIParticleCoinStyles.Style style)) style = UIParticleCoinStyles.Style.Fountain;
                _fx.FlyToCounter(style, from, _counter, reward);
                return reward;
            }
            if (_counter != null) { _counter.SetValue(_quests.Coins, animate: true); return reward; }
#endif
            _wallet.text = _quests.Coins.ToString("N0");
            Toast("+" + reward.ToString("N0") + " coins");
            return reward;
        }

        private RectTransform FreezeRect(RectTransform source)
        {
            var anchor = QuestUIKit.Rect("ClaimFrom", transform);
            anchor.position = source.TransformPoint(source.rect.center);
            anchor.sizeDelta = source.rect.size;
            Destroy(anchor.gameObject, 4f);
            return anchor;
        }

        private void Report(string trigger, int amount, string toast)
        {
            int before = _quests.ClaimableCount;
            _quests.Report(trigger, amount);
            int ready = _quests.ClaimableCount - before;
            if (ready > 0) Toast(ready == 1 ? "Quest complete! Claim your reward" : ready + " quests complete!");
            else if (toast != null) Toast(toast);
        }

        private void ResetSave()
        {
#if GAMECORE_UIPARTICLE
            _fx?.ClearAll();
#endif
            _quests.ResetAll();
#if GAMECORE_TUTORIAL
            QuestTutorial.ResetProgress(); // a fresh save is a new player: show the tutorial again next launch
#endif
#if GAMECORE_UIPARTICLE
            if (_counter != null) _counter.SetValue(_quests.Coins);
#endif
            _wallet.text = _quests.Coins.ToString("N0");
            Toast("Save deleted: fresh start");
        }

        private void Toast(string text)
        {
            _toast.text = text;
            _toastUntil = Time.unscaledTime + 1.8f;
        }

        private void Update()
        {
            if (_toast != null)
            {
                float left = _toastUntil - Time.unscaledTime;
                var c = _toast.color; c.a = Mathf.Clamp01(left / 0.4f); _toast.color = c;
            }
            if (Time.unscaledTime >= _nextTimerUpdate) UpdateTimer();
        }

        private void UpdateTimer()
        {
            _nextTimerUpdate = Time.unscaledTime + 1f;
            if (_timer == null || _quests is not QuestService svc) return;
            var now = DateTime.UtcNow;
            DateTime next = _tab switch
            {
                QuestCategory.Daily => svc.LastDailyBoundary(now).AddDays(1),
                QuestCategory.Weekly => svc.LastWeeklyBoundary(now).AddDays(7),
                _ => DateTime.MinValue
            };
            if (next == DateTime.MinValue) { _timer.text = "Achievements never reset"; return; }
            var left = next - now;
            _timer.text = left.TotalHours >= 24
                ? $"Resets in {(int)left.TotalDays}d {left.Hours}h"
                : $"Resets in {left.Hours}h {left.Minutes:00}m {left.Seconds:00}s";
        }

        private static string TabTitle(QuestCategory c) => c switch
        {
            QuestCategory.Daily => "DAILY",
            QuestCategory.Weekly => "WEEKLY",
            _ => "ACHIEVEMENTS"
        };
    }
}
