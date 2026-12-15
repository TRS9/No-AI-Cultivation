using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Progression
{
    public sealed class JourneyTracker : MonoBehaviour
    {
        void OnEnable()
        {
            EventBus<WorldTriggerReachedEvent>.Subscribe(ReceiveWorldTriggerReached);
            EventBus<EnemyDiedEvent>.Subscribe(ReceiveEnemyDied);
            EventBus<MachineProcessingCompletedEvent>.Subscribe(ReceiveMachineProcessingCompleted);
            EventBus<RemoteBatchEvent>.Subscribe(RemoteBatch);
        }

        void OnDisable()
        {
            EventBus<WorldTriggerReachedEvent>.Unsubscribe(ReceiveWorldTriggerReached);
            EventBus<EnemyDiedEvent>.Unsubscribe(ReceiveEnemyDied);
            EventBus<MachineProcessingCompletedEvent>.Unsubscribe(ReceiveMachineProcessingCompleted);
            EventBus<RemoteBatchEvent>.Unsubscribe(RemoteBatch);
        }

        private void ReceiveWorldTriggerReached(WorldTriggerReachedEvent value) => Visit(value.TriggerId);

        void Visit(string id)
        {
            if (!ValleyJourney.Discover(id)) return;
            var player = PlayerPersistence.Current;
            if (player && player.TryGetComponent<PlayerStats>(out var stats)) stats.AddQi(stats.MaxQi * .25);
            Announce($"Seal {ValleyJourney.Count} of {ValleyJourney.Sites.Count}   /   Qi restored   /   M  Journal");
        }

        private void ReceiveEnemyDied(EnemyDiedEvent value) => Victory(value.Enemy.Resolve<UnityEngine.MonoBehaviour>());

        void Victory(MonoBehaviour enemy)
        {
            var progress = ValleyJourney.State;
            if (progress.victories < ValleyJourney.VictoryGoal && ++progress.victories == ValleyJourney.VictoryGoal)
                Announce("Five Seals   /   Trial of courage complete");
        }

        private void RemoteBatch(RemoteBatchEvent value)
        {
            if (value.Site == "Grotto") WorkshopProgress.Produced(value.Recipe);
            Batch(value.Recipe);
        }

        private void ReceiveMachineProcessingCompleted(MachineProcessingCompletedEvent value) => Batch(value.Recipe);

        private void Batch(RecipeData recipe)
        {
            var progress = ValleyJourney.State;
            if (recipe && progress.batches < ValleyJourney.BatchGoal && ++progress.batches == ValleyJourney.BatchGoal)
                Announce("Five Seals   /   Trial of craft complete");
        }

        static void Announce(string message) => NotificationEvent.Publish(
            ValleyJourney.Ready ? "Five Seals   /   Return to Elder Shen at the outpost" : message,
            NotificationKind.Success);
    }
}
