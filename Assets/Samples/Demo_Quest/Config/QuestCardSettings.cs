using UnityEngine;

namespace GameCore.Demo.Quest
{
    /// <summary>
    /// How the quest screen looks and feels. Shares the Hub page GAME > Quest with <see cref="QuestCatalogSettings"/>
    /// (same path, higher Order = second card).
    /// </summary>
    [GameCoreSettings("Game/Quest", Order = 20, Title = "Quest Card",
        DefaultAssetPath = "Assets/Demos/Quest/Configs/QuestCardSettings.asset",
        Description = "Colors, labels and the coin flight used when a reward is claimed.")]
    [CreateAssetMenu(fileName = "QuestCardSettings", menuName = "GameCore Demos/Quest/Card Settings")]
    public sealed class QuestCardSettings : ScriptableObject
    {
        [Header("Labels")]
        public string GoLabel = "GO";
        public string ClaimLabel = "CLAIM";
        public string DoneLabel = "DONE";

        [Header("Colors")]
        public Color Background = new(0.10f, 0.12f, 0.20f, 1f);
        public Color CardColor = new(0.17f, 0.20f, 0.31f, 1f);
        public Color CardReadyColor = new(0.24f, 0.22f, 0.12f, 1f);
        public Color ProgressFill = new(0.32f, 0.78f, 1f, 1f);
        public Color ProgressFillDone = new(1f, 0.80f, 0.25f, 1f);
        public Color GoButton = new(0.27f, 0.55f, 0.95f, 1f);
        public Color ClaimButton = new(1f, 0.72f, 0.15f, 1f);
        public Color DoneButton = new(0.33f, 0.36f, 0.44f, 1f);

        [Header("Reward flight (needs com.gamecore.uiparticle)")]
        [Tooltip("UIParticleCoinStyles.Style name: BurstArc, Slingshot, Fountain, Orbit, Stream, Magnet, Wave, Supernova, Shower, SpinningCoins, Jackpot, FloatUp.")]
        public string ClaimFlightStyle = "Fountain";
        [Tooltip("Style for big rewards (at least BigRewardThreshold coins).")]
        public string BigRewardFlightStyle = "Jackpot";
        [Min(1)] public int BigRewardThreshold = 300;
        [Tooltip("Ready-to-claim buttons pulse to draw the eye.")]
        public bool PulseClaimButtons = true;

        public static QuestCardSettings CreateDefault()
        {
            var s = CreateInstance<QuestCardSettings>();
            s.name = "QuestCardSettings (default)";
            return s;
        }
    }
}
