using System.Threading;
using Cysharp.Threading.Tasks;
using GameCore.Abstractions;
using GameCore.Kernel;
using GameCore.Storage;
using UnityEngine;
using UnityEngine.EventSystems;
#if GAMECORE_UIPARTICLE
using GameCore.UIParticles;
#endif
#if GAMECORE_TUTORIAL
using GameCore.Tutorials;
#endif

namespace GameCore.Demo.Quest
{
    /// <summary>
    /// Composition root for Demo 4: Quests. Registers storage, the UI particle service (when the package is present)
    /// and <see cref="IQuestService"/>, then builds <see cref="QuestScreenView"/>.
    /// Settings come from the two assets on the Hub page GAME > Quest; without them the demo uses built-in defaults.
    /// </summary>
    public sealed class QuestDemoBootstrapper : AppBootstrapper
    {
        private const string LocalSaveKey = "GameCore.Demo.Quest.LocalSaveKey";

        [SerializeField] private QuestCatalogSettings _catalog;
        [SerializeField] private QuestCardSettings _cardLook;
#if GAMECORE_UIPARTICLE
        [SerializeField] private UIParticleFxSettings _fxSettings;
#endif
#if GAMECORE_TUTORIAL
        [SerializeField] private TutorialSettings _tutorialSettings;
#endif

        public QuestScreenView Screen { get; private set; }

        protected override void ConfigureRoot(ServiceContainer container)
        {
            var catalog = _catalog != null ? _catalog : QuestCatalogSettings.CreateDefault();
            container.Install(new StorageModuleInstaller(encryptionPassphrase: LocalSaveKey));
#if GAMECORE_UIPARTICLE
            container.Install(new UIParticleModuleInstaller(_fxSettings));
#endif
#if GAMECORE_TUTORIAL
            // Tutorial progress is saved through the same IStorageService as the quests.
            container.Install(new TutorialModuleInstaller(_tutorialSettings));
#endif
            container.RegisterSingleton<IQuestService>(c =>
            {
                c.TryResolve<IStorageService>(out var storage);
                c.TryResolve<IEventBus>(out var events);
                return new QuestService(catalog, storage, events);
            });
        }

        protected override UniTask OnBootCompletedAsync(IServiceScope root, CancellationToken ct)
        {
            EnsureEventSystem();
            object fx = null;
#if GAMECORE_UIPARTICLE
            if (Core.TryGet<IUIParticleFx>(out var particleFx)) fx = particleFx;
#endif
            var quests = Core.Get<IQuestService>();
            Screen = QuestScreenView.Build(quests, _cardLook, fx);
#if GAMECORE_TUTORIAL
            QuestTutorial.RegisterConditions(quests);
            Core.Get<ITutorialService>().Prewarm();
            QuestTutorial.Play(); // first session only (completion is saved)
#endif
            return UniTask.CompletedTask;
        }

        /// <summary>Replays the quest tutorial (Hub button). False when com.gamecore.tutorial is not installed or not in Play Mode.</summary>
        public static bool ReplayTutorial()
        {
#if GAMECORE_TUTORIAL
            return Application.isPlaying && Core.IsReady && QuestTutorial.Play(force: true);
#else
            return false;
#endif
        }

        /// <summary>True when com.gamecore.tutorial is installed (the demo then shows its first-session tutorial).</summary>
        public static bool HasTutorial =>
#if GAMECORE_TUTORIAL
            true;
#else
            false;
#endif

        private static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }
}
