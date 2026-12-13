#if GAMECORE_UIPARTICLE
using GameCore.UIParticles;
using UnityEngine;

namespace GameCore.Demo.SurvivorIO
{
    /// <summary>
    /// Confetti burst behind the "LEVEL UP" popup, built on com.gamecore.uiparticle. Uses unscaled time, so it animates
    /// while the game is paused for the upgrade choice. Compiled only when the package is installed (GAMECORE_UIPARTICLE).
    /// </summary>
    public static class SurvivorLevelUpFx
    {
        private const string EmitterName = "LevelUpConfetti";

        /// <summary>Plays the burst on <paramref name="popup"/>, creating the emitter the first time.</summary>
        public static void Play(RectTransform popup)
        {
            if (popup == null) return;
            Transform existing = popup.Find(EmitterName);
            UIParticleEmitter emitter = existing != null ? existing.GetComponent<UIParticleEmitter>() : Create(popup);
            emitter.Play();
        }

        private static UIParticleEmitter Create(RectTransform popup)
        {
            var go = new GameObject(EmitterName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(popup, false);
            rect.SetAsFirstSibling(); // behind the cards
            rect.anchoredPosition = new Vector2(0f, -200f);
            rect.sizeDelta = new Vector2(100f, 100f);

            var emitter = go.AddComponent<UIParticleEmitter>();
            UIParticlePresets.Apply(emitter, UIParticlePresets.Preset.ConfettiBurst);
            emitter.Sprite = UIParticleSprites.Square;
            emitter.Main.PlayOnEnable = false;
            emitter.Main.Looping = false;
            emitter.Main.TimeMode = UIParticleTimeMode.Unscaled;
            emitter.raycastTarget = false;
            return emitter;
        }
    }
}
#endif
