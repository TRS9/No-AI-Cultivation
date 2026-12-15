using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;

namespace CultivationGame.Systems
{
    public sealed class JourneyTracker : MonoBehaviour
    {
        void OnEnable()
        {
            GameEvents.OnWorldTriggerReached += Visit;
            GameDataEvents.OnEnemyDied += Victory;
            GameDataEvents.OnMachineProcessingCompleted += Batch;
        }

        void OnDisable()
        {
            GameEvents.OnWorldTriggerReached -= Visit;
            GameDataEvents.OnEnemyDied -= Victory;
            GameDataEvents.OnMachineProcessingCompleted -= Batch;
        }

        void Visit(string id)
        {
            if (!ValleyJourney.Discover(id)) return;
            var player = PlayerPersistence.Current;
            if (player && player.TryGetComponent<PlayerStats>(out var stats)) stats.AddQi(stats.MaxQi * .25);
            Announce($"Seal {ValleyJourney.Count} of {ValleyJourney.Sites.Count}   /   Qi restored   /   M  Journal");
        }

        void Victory(MonoBehaviour enemy)
        {
            var progress = ValleyJourney.State;
            if (progress.victories < ValleyJourney.VictoryGoal && ++progress.victories == ValleyJourney.VictoryGoal)
                Announce("Five Seals   /   Trial of courage complete");
        }

        void Batch(MonoBehaviour machine, RecipeData recipe)
        {
            var progress = ValleyJourney.State;
            if (recipe && progress.batches < ValleyJourney.BatchGoal && ++progress.batches == ValleyJourney.BatchGoal)
                Announce("Five Seals   /   Trial of craft complete");
        }

        static void Announce(string message) => GameEvents.RaiseNotification(
            ValleyJourney.Ready ? "Five Seals   /   Return to Elder Shen at the outpost" : message,
            NotificationKind.Success);
    }
}
