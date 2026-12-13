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

        public QuestScreenView Screen { get; private set; }

        protected override void ConfigureRoot(ServiceContainer container)
        {
            var catalog = _catalog != null ? _catalog : QuestCatalogSettings.CreateDefault();
            container.Install(new StorageModuleInstaller(encryptionPassphrase: LocalSaveKey));
#if GAMECORE_UIPARTICLE
            container.Install(new UIParticleModuleInstaller(_fxSettings));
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
            Screen = QuestScreenView.Build(Core.Get<IQuestService>(), _cardLook, fx);
            return UniTask.CompletedTask;
        }

        private static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }
}
