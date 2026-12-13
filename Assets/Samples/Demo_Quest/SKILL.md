# Demo 4: Quests

Daily / weekly / achievement quests with progress, claiming, resets and a coin flight into the wallet.
Shows how a game adds its **own Hub page**: two ScriptableObjects tagged `[GameCoreSettings("Game/Quest")]`
appear as one page **GAME > Quest** in GameCore Hub (Order 10 = first card, 20 = second card).

## Open it
Hub > GAME > GameCore Demos > **Demo 4: Quests** (first click builds the assets and `Assets/Scenes/Demo4_Quest.unity`),
or menu **GameCore Demos > Open Demo 4 - Quests**.

## Pieces
| File | Role |
|---|---|
| `Config/QuestCatalogSettings.cs` | Quest list (id, trigger, goal, reward, category), reset hour, starting coins. Hub card 1. |
| `Config/QuestCardSettings.cs` | Labels, colors, coin flight styles (UIParticle). Hub card 2. |
| `Services/QuestService.cs` | `IQuestService`: `Report(trigger, amount)`, `Claim(id)`, daily/weekly resets, save via `IStorageService`, events on `IEventBus`. Plain C#, unit-tested. |
| `UI/QuestScreenView.cs` | Procedural screen: wallet, tabs with badges and reset timer, cards, "simulate gameplay" bar. |
| `Bootstrap/QuestDemoBootstrapper.cs` | Composition root: storage + `UIParticleModuleInstaller` + `IQuestService`. |

## Use the pattern in a game
```csharp
Core.Get<IQuestService>().Report(QuestTriggers.MatchWin);      // from gameplay
Core.Events.Subscribe<QuestCompletedEvent>(e => ShowRedDot()); // from UI
```
Several quests can share a trigger. Never rename a shipped quest `Id` (it is the save key).
Without com.gamecore.uiparticle the demo still works; claiming just updates the wallet text.
