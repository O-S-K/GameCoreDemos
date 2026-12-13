#if GAMECORE_UIPARTICLE
using GameCore.UIParticles;
using UnityEngine;

namespace GameCore.Demo.MatchPuzzle
{
    /// <summary>
    /// Reward juice for the puzzle board, built on com.gamecore.uiparticle: coins fly into the HUD coin counter when the
    /// player earns coins, a confetti burst celebrates big rewards, and a ring of sparks marks combos of 3+.
    /// Lives on its own nested Canvas (sorting order 5000) so it draws above the result and chest popups.
    /// Compiled only when the package is installed (GAMECORE_UIPARTICLE via asmdef versionDefines).
    /// </summary>
    public sealed class PuzzleParticleFx : MonoBehaviour
    {
        private const int SortingOrder = 5000;

        private RectTransform _coinTarget;
        private RectTransform _comboAnchor;
        private UIParticleEmitter _coins;
        private UIParticleEmitter _confetti;
        private UIParticleEmitter _combo;

        /// <summary>Creates the effect layer under <paramref name="host"/>, stretched over it.</summary>
        public static PuzzleParticleFx Create(RectTransform host, RectTransform coinTarget, RectTransform comboAnchor)
        {
            var go = new GameObject("PuzzleParticleFx", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(host, false);
            Stretch(rect);

            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;

            var fx = go.AddComponent<PuzzleParticleFx>();
            fx._coinTarget = coinTarget;
            fx._comboAnchor = comboAnchor;
            fx.Build(rect);
            return fx;
        }

        private void Build(RectTransform root)
        {
            _coins = CreateEmitter(root, "Coins", UIParticlePresets.Preset.CoinCollect);
            _coins.Emission.Enabled = false; // FlyTo emits the exact count
            _coins.Main.StartColor = UIParticleColor.Solid(new Color(1f, 0.82f, 0.25f));

            _confetti = CreateEmitter(root, "Confetti", UIParticlePresets.Preset.ConfettiBurst);
            _confetti.Main.PlayOnEnable = false;
            _confetti.Main.Looping = false;

            _combo = CreateEmitter(root, "ComboRing", UIParticlePresets.Preset.RingPulse);
            _combo.Main.PlayOnEnable = false;
            _combo.Main.Looping = false;
            _combo.Emission.Enabled = false;
        }

        private static UIParticleEmitter CreateEmitter(RectTransform parent, string name, UIParticlePresets.Preset preset)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(100f, 100f);
            var emitter = go.AddComponent<UIParticleEmitter>();
            UIParticlePresets.Apply(emitter, preset);
            emitter.Sprite = UIParticleSprites.ForPreset(preset);
            emitter.Main.PlayOnEnable = false;
            emitter.raycastTarget = false;
            return emitter;
        }

        /// <summary>Coins pop at the screen center and fly into the HUD counter; big rewards add confetti.</summary>
        public void PlayCoins(int amount)
        {
            if (amount <= 0 || _coinTarget == null) return;
            int count = Mathf.Clamp(amount / 10, 6, 24);
            _coins.rectTransform.anchoredPosition = Vector2.zero;
            _coins.FlyTo(_coinTarget, count);
            if (amount >= 50) _confetti.Play();
        }

        /// <summary>A ring of sparks over the board; bigger for bigger combos.</summary>
        public void PlayCombo(int combo)
        {
            if (combo < 3) return;
            if (_comboAnchor != null)
            {
                Vector3 world = _comboAnchor.TransformPoint(_comboAnchor.rect.center);
                _combo.rectTransform.position = world;
            }
            if (!_combo.IsPlaying) _combo.Play();
            _combo.Emit(Mathf.Clamp(combo * 6, 18, 48));
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
#endif
