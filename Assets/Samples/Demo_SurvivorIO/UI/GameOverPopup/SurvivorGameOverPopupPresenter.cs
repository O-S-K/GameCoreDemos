using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameCore.Abstractions;
using GameCore.UI;
#if GAMECORE_PLATFORM
using GameCore.Platforms;
#endif

namespace GameCore.Demo.SurvivorIO
{
    public sealed class SurvivorGameOverModel
    {
        public readonly bool IsVictory;
        public readonly int Kills;
        public readonly int Wave;
        public readonly float ElapsedSeconds;
        public readonly int GoldEarned;
        public readonly int TotalGold;
        public readonly bool IsNewRecord;
        public readonly Action OnRetry;

        public SurvivorGameOverModel(bool isVictory, int kills, int wave, float elapsedSeconds, int goldEarned, int totalGold, bool isNewRecord, Action onRetry)
        {
            IsVictory = isVictory;
            Kills = kills;
            Wave = wave;
            ElapsedSeconds = elapsedSeconds;
            GoldEarned = goldEarned;
            TotalGold = totalGold;
            IsNewRecord = isNewRecord;
            OnRetry = onRetry;
        }
    }

    public sealed class SurvivorGameOverPopupPresenter : UIPresenterBase<SurvivorGameOverPopupView, SurvivorGameOverModel>
    {
        private readonly IUIService _ui;
        private SurvivorGameOverModel _model;

#if GAMECORE_PLATFORM
        private readonly IPlatformService _platform;

        public SurvivorGameOverPopupPresenter(IUIService ui, IPlatformService platform)
        {
            _ui = ui;
            _platform = platform;
        }

        // Shown when it arrives: a store can take a moment, and Retry must not wait for it.
        private async UniTaskVoid SendScoreAsync(int kills, CancellationToken ct)
        {
            await _platform.SubmitScoreAsync("SURVIVOR_KILLS", kills); // not cancelled by a quick Retry
            if (ct.IsCancellationRequested) return;
            var scores = await _platform.GetScoresAsync("SURVIVOR_KILLS", PlatformScoreRange.AroundPlayer, ct: ct);
            foreach (var score in scores)
            {
                if (score.IsPlayer && View != null && !ct.IsCancellationRequested)
                    View.ShowBestScore(_platform.Name, score.Rank, score.Score);
            }
        }
#else
        public SurvivorGameOverPopupPresenter(IUIService ui) => _ui = ui;
#endif

        protected override UniTask OnOpenAsync(SurvivorGameOverModel model, CancellationToken ct)
        {
            _model = model;
            View.Render(model);
            View.OnRetryClicked += HandleRetry;
#if GAMECORE_PLATFORM
            SendScoreAsync(model.Kills, ct).Forget();
#endif
            return UniTask.CompletedTask;
        }

        protected override void OnClose()
        {
            if (View != null) View.OnRetryClicked -= HandleRetry;
        }

        private void HandleRetry()
        {
            _ui.Close<SurvivorGameOverPopupView>();
            _model?.OnRetry?.Invoke();
        }
    }
}
