using System;
using UnityEngine;
using UnityEngine.UI;

namespace GameCore.Demo.Quest
{
    /// <summary>One quest row: title, description, progress bar, reward and a GO / CLAIM / DONE button.</summary>
    public sealed class QuestCardView : MonoBehaviour
    {
        public string QuestId { get; private set; }
        public RectTransform ButtonRect => (RectTransform)_button.transform;
        public bool IsClaimable { get; private set; }

        private QuestCardSettings _look;
        private Image _bg;
        private Text _title;
        private Text _desc;
        private Text _progressText;
        private Text _reward;
        private Image _fill;
        private Button _button;
        private Text _buttonLabel;
        private Image _buttonImage;
        private float _shownFraction = -1f;

        internal static QuestCardView Create(Transform parent, QuestCardSettings look, string questId, Sprite coinSprite, Action<QuestCardView> onButton)
        {
            var bg = QuestUIKit.Panel("Quest_" + questId, parent, look.CardColor);
            var le = bg.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = 176f;
            var view = bg.gameObject.AddComponent<QuestCardView>();
            view.QuestId = questId;
            view._look = look;
            view._bg = bg;

            var t = bg.transform;
            view._title = QuestUIKit.Label("Title", t, "", 38, Color.white, TextAnchor.UpperLeft, FontStyle.Bold);
            Set(view._title.rectTransform, new Vector2(0f, 1f), new Vector2(0.66f, 1f), new Vector2(32f, -68f), new Vector2(0f, -16f));
            view._desc = QuestUIKit.Label("Description", t, "", 27, new Color(0.75f, 0.79f, 0.9f), TextAnchor.UpperLeft);
            Set(view._desc.rectTransform, new Vector2(0f, 1f), new Vector2(0.66f, 1f), new Vector2(32f, -108f), new Vector2(0f, -66f));

            // Progress bar
            var track = QuestUIKit.Panel("Progress", t, new Color(0f, 0f, 0f, 0.35f));
            Set(track.rectTransform, new Vector2(0f, 0f), new Vector2(0.66f, 0f), new Vector2(32f, 22f), new Vector2(-8f, 58f));
            view._fill = QuestUIKit.Panel("Fill", track.transform, look.ProgressFill);
            view._fill.rectTransform.anchorMin = Vector2.zero;
            view._fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            view._fill.rectTransform.offsetMin = new Vector2(3f, 3f);
            view._fill.rectTransform.offsetMax = new Vector2(-3f, -3f);
            view._progressText = QuestUIKit.Label("Count", track.transform, "", 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            QuestUIKit.Stretch(view._progressText.rectTransform);
            view._progressText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);

            // Reward (coin + amount) above the button
            var reward = QuestUIKit.Rect("Reward", t);
            Set(reward, new Vector2(0.66f, 1f), new Vector2(1f, 1f), new Vector2(10f, -74f), new Vector2(-24f, -18f));
            var coin = QuestUIKit.Rect("Coin", reward).gameObject.AddComponent<Image>();
            coin.sprite = coinSprite != null ? coinSprite : QuestUIKit.Circle;
            coin.color = coinSprite != null ? Color.white : new Color(1f, 0.8f, 0.2f);
            coin.preserveAspect = true;
            QuestUIKit.Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(40f, 40f));
            view._reward = QuestUIKit.Label("Amount", reward, "", 32, new Color(1f, 0.86f, 0.35f), TextAnchor.MiddleLeft, FontStyle.Bold);
            QuestUIKit.Stretch(view._reward.rectTransform, 58, 0, 0, 0);

            view._button = QuestUIKit.Button("Button", t, look.GoLabel, look.GoButton, 32, out view._buttonLabel);
            view._buttonImage = view._button.GetComponent<Image>();
            Set((RectTransform)view._button.transform, new Vector2(0.66f, 0f), new Vector2(1f, 0f), new Vector2(10f, 20f), new Vector2(-24f, 92f));
            view._button.onClick.AddListener(() => onButton(view));
#if GAMECORE_TUTORIAL
            view._button.gameObject.AddComponent<GameCore.Tutorials.TutorialAnchor>().SetId("quest.button." + questId);
#endif
            return view;
        }

        private static void Set(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin; rt.offsetMax = offsetMax;
        }

        public void Bind(QuestView q)
        {
            var d = q.Definition;
            _title.text = d.Title;
            _desc.text = d.Description;
            _reward.text = "+" + d.RewardCoins.ToString("N0");
            _progressText.text = $"{Mathf.Min(q.Progress, d.Goal):N0} / {d.Goal:N0}";
            IsClaimable = q.CanClaim;

            if (q.Claimed)
            {
                _buttonLabel.text = _look.DoneLabel;
                _buttonImage.color = _look.DoneButton;
                _button.interactable = false;
                _bg.color = Color.Lerp(_look.CardColor, _look.Background, 0.45f);
                _fill.color = _look.DoneButton;
            }
            else if (q.IsComplete)
            {
                _buttonLabel.text = _look.ClaimLabel;
                _buttonImage.color = _look.ClaimButton;
                _button.interactable = true;
                _bg.color = _look.CardReadyColor;
                _fill.color = _look.ProgressFillDone;
            }
            else
            {
                _buttonLabel.text = _look.GoLabel;
                _buttonImage.color = _look.GoButton;
                _button.interactable = true;
                _bg.color = _look.CardColor;
                _fill.color = _look.ProgressFill;
            }

            float target = q.Fraction;
            if (_shownFraction < 0f) SetFill(target);
            _targetFraction = target;
        }

        private float _targetFraction;

        private void SetFill(float f)
        {
            _shownFraction = f;
            _fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.0001f, f), 1f);
            _fill.enabled = f > 0.001f;
        }

        private void Update()
        {
            if (!Mathf.Approximately(_shownFraction, _targetFraction))
                SetFill(Mathf.MoveTowards(_shownFraction, _targetFraction, Time.unscaledDeltaTime * 2.5f));

            var bt = _button.transform;
            if (IsClaimable && _look.PulseClaimButtons)
            {
                float s = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 7f);
                bt.localScale = new Vector3(s, s, 1f);
            }
            else if (bt.localScale != Vector3.one) bt.localScale = Vector3.one;
        }
    }
}
