using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Audio
{
    /// <summary>
    /// Bridges game events to the AudioService.
    /// Assign SoundClip assets in the Inspector for each event category
    /// (Tools → Cultivation → Slice → Bake Placeholder Audio fills them in).
    /// </summary>
    public class SoundEventTrigger : MonoBehaviour
    {
        [Header("Machine Sounds")]
        [SerializeField] [Tooltip("Sound played when a crafting recipe starts processing.")] private SoundClip machineStartClip;
        [SerializeField] [Tooltip("Sound played when a machine finishes processing a recipe.")] private SoundClip machineCompleteClip;
        [SerializeField] [Tooltip("Sound played when a machine stalls due to insufficient power.")] private SoundClip machineStalledClip;
        [SerializeField] [Tooltip("Sound played when a machine is placed.")] private SoundClip machinePlacedClip;
        [SerializeField] [Tooltip("Sound played when placement is rejected.")] private SoundClip placementDeniedClip;

        [Header("Item Sounds")]
        [SerializeField] [Tooltip("Sound played when a resource is extracted or picked up.")] private SoundClip itemPickupClip;
        [SerializeField] [Tooltip("Sound played when a pill is consumed.")] private SoundClip pillClip;

        [Header("Cultivation Sounds")]
        [SerializeField] [Tooltip("Sound played when the player successfully breaks through to the next realm.")]
        private SoundClip breakthroughClip;
        [SerializeField] [Tooltip("Sound played when meditation starts.")] private SoundClip meditateClip;
        [SerializeField] [Tooltip("Sound played on a Qi Leap.")] private SoundClip qiLeapClip;
        [SerializeField] [Tooltip("Sound played when an objective completes.")] private SoundClip objectiveClip;

        [Header("Combat Sounds")]
        [SerializeField] [Tooltip("Sound played when the player swings (whiff).")] private SoundClip combatSwingClip;
        [SerializeField] [Tooltip("Sound played when the player's attack connects.")] private SoundClip combatHitClip;
        [SerializeField] [Tooltip("Sound played when the player takes damage.")] private SoundClip playerHurtClip;
        [SerializeField] [Tooltip("Sound played when the player dodges.")] private SoundClip dodgeClip;
        [SerializeField] [Tooltip("Sound played when an enemy winds up an attack.")] private SoundClip enemyTelegraphClip;
        [SerializeField] [Tooltip("Sound played when the player or an enemy dies.")] private SoundClip combatDeathClip;

        [Header("Movement Sounds")]
        [SerializeField] private SoundClip footstepClip;
        [SerializeField] private SoundClip landClip;
        [SerializeField] private SoundClip hardLandClip;

        [Header("UI Sounds")]
        [SerializeField] [Tooltip("Sound played on UI button clicks.")] private SoundClip uiClickClip;
        [SerializeField] [Tooltip("Sound played for warning toasts.")] private SoundClip uiWarningClip;

        [Header("Dialogue Sounds")]
        [SerializeField] [Tooltip("Sound played as each dialogue character types.")] private SoundClip dialogueTypeClip;

        private float _lastFootstep;

        private void OnEnable()
        {
            EventBus<CraftingStartedEvent>.Subscribe(ReceiveCraftingStarted);
            EventBus<MachineProcessingCompletedEvent>.Subscribe(ReceiveMachineProcessingCompleted);
            EventBus<MachineStalledEvent>.Subscribe(ReceiveMachineStalled);
            EventBus<MachinePlacedEvent>.Subscribe(ReceiveMachinePlaced);
            EventBus<ResourceExtractedEvent>.Subscribe(ReceiveResourceExtracted);
            EventBus<PillConsumedEvent>.Subscribe(ReceivePillConsumed);
            EventBus<EnemySpawnedEvent>.Subscribe(ReceiveEnemySpawned);
            EventBus<AfterRealmBreakthroughEvent>.Subscribe(HandleBreakthrough);
            EventBus<MeditationToggledEvent>.Subscribe(ReceiveMeditationToggled);
            EventBus<QiLeapEvent>.Subscribe(ReceiveQiLeap);
            EventBus<ObjectiveCompletedEvent>.Subscribe(ReceiveObjectiveCompleted);
            EventBus<PlayerAttackEvent>.Subscribe(HandlePlayerAttack);
            EventBus<PlayerAttackHitEvent>.Subscribe(ReceivePlayerAttackHit);
            EventBus<PlayerDamagedEvent>.Subscribe(ReceivePlayerDamaged);
            EventBus<PlayerDodgeEvent>.Subscribe(HandleDodge);
            EventBus<PlayerDiedEvent>.Subscribe(HandlePlayerDied);
            EventBus<PlayerFootstepEvent>.Subscribe(ReceivePlayerFootstep);
            EventBus<PlayerLandedEvent>.Subscribe(ReceivePlayerLanded);
            EventBus<NotificationEvent>.Subscribe(ReceiveNotification);
            EventBus<EnemyDiedEvent>.Subscribe(ReceiveEnemyDied);
        }

        private void OnDisable()
        {
            EventBus<CraftingStartedEvent>.Unsubscribe(ReceiveCraftingStarted);
            EventBus<MachineProcessingCompletedEvent>.Unsubscribe(ReceiveMachineProcessingCompleted);
            EventBus<MachineStalledEvent>.Unsubscribe(ReceiveMachineStalled);
            EventBus<MachinePlacedEvent>.Unsubscribe(ReceiveMachinePlaced);
            EventBus<ResourceExtractedEvent>.Unsubscribe(ReceiveResourceExtracted);
            EventBus<PillConsumedEvent>.Unsubscribe(ReceivePillConsumed);
            EventBus<EnemySpawnedEvent>.Unsubscribe(ReceiveEnemySpawned);
            EventBus<AfterRealmBreakthroughEvent>.Unsubscribe(HandleBreakthrough);
            EventBus<MeditationToggledEvent>.Unsubscribe(ReceiveMeditationToggled);
            EventBus<QiLeapEvent>.Unsubscribe(ReceiveQiLeap);
            EventBus<ObjectiveCompletedEvent>.Unsubscribe(ReceiveObjectiveCompleted);
            EventBus<PlayerAttackEvent>.Unsubscribe(HandlePlayerAttack);
            EventBus<PlayerAttackHitEvent>.Unsubscribe(ReceivePlayerAttackHit);
            EventBus<PlayerDamagedEvent>.Unsubscribe(ReceivePlayerDamaged);
            EventBus<PlayerDodgeEvent>.Unsubscribe(HandleDodge);
            EventBus<PlayerDiedEvent>.Unsubscribe(HandlePlayerDied);
            EventBus<PlayerFootstepEvent>.Unsubscribe(ReceivePlayerFootstep);
            EventBus<PlayerLandedEvent>.Unsubscribe(ReceivePlayerLanded);
            EventBus<NotificationEvent>.Unsubscribe(ReceiveNotification);
            EventBus<EnemyDiedEvent>.Unsubscribe(ReceiveEnemyDied);
        }

        // --- Machine events ---
        private void ReceiveCraftingStarted(CraftingStartedEvent value) => HandleCraftingStarted(value.Recipe);

        private void HandleCraftingStarted(RecipeData recipe) => Play2D(machineStartClip);
        private void ReceiveMachineProcessingCompleted(MachineProcessingCompletedEvent value) =>
            HandleMachineCompleted(value.Machine.Resolve<UnityEngine.MonoBehaviour>(), value.Recipe);

        private void HandleMachineCompleted(MonoBehaviour machine, RecipeData recipe) =>
            Play3D(machineCompleteClip, machine.transform.position);
        private void ReceiveMachineStalled(MachineStalledEvent value) =>
            HandleMachineStalled(value.Machine.Resolve<UnityEngine.MonoBehaviour>());

        private void HandleMachineStalled(MonoBehaviour machine) => Play3D(machineStalledClip, machine.transform.position);
        private void ReceiveMachinePlaced(MachinePlacedEvent value) => HandleMachinePlaced(value.Machine, value.Position, value.Rotation);

        private void HandleMachinePlaced(MachineData machine, Vector3 position, Quaternion rotation) => Play3D(machinePlacedClip, position);

        // --- Item events ---
        private void ReceiveResourceExtracted(ResourceExtractedEvent value) => HandleResourceExtracted(value.Resource, value.Amount);

        private void HandleResourceExtracted(ItemData resource, int amount) => Play2D(itemPickupClip);
        private void ReceivePillConsumed(PillConsumedEvent value) => HandlePill(value.Pill);

        private void HandlePill(PillData pill) => Play2D(pillClip);

        // --- Cultivation events ---
        private void HandleBreakthrough(AfterRealmBreakthroughEvent _) => Play2D(breakthroughClip);
        private void ReceiveMeditationToggled(MeditationToggledEvent value) => HandleMeditation(value.IsMeditating);

        private void HandleMeditation(bool on) { if (on) Play2D(meditateClip); }
        private void ReceiveQiLeap(QiLeapEvent value) => HandleQiLeap(value.Position);

        private void HandleQiLeap(Vector3 pos) => Play2D(qiLeapClip);
        private void ReceiveObjectiveCompleted(ObjectiveCompletedEvent value) => HandleObjective(value.Title, value.Index);

        private void HandleObjective(string title, int index) => Play2D(objectiveClip);

        // --- Combat events ---
        private void HandlePlayerAttack(PlayerAttackEvent _) => Play2D(combatSwingClip);
        private void ReceivePlayerAttackHit(PlayerAttackHitEvent value) => HandleAttackHit(value.Point, value.Hits);

        private void HandleAttackHit(Vector3 point, int hits) { if (hits > 0) Play3D(combatHitClip, point); }
        private void ReceivePlayerDamaged(PlayerDamagedEvent value) => HandlePlayerDamaged(value.Damage, value.SourcePosition);

        private void HandlePlayerDamaged(float damage, Vector3 source) => Play2D(playerHurtClip);
        private void HandleDodge(PlayerDodgeEvent _) => Play2D(dodgeClip);
        private void HandlePlayerDied(PlayerDiedEvent _) => Play2D(combatDeathClip);
        private void ReceiveEnemyDied(EnemyDiedEvent value) => HandleEnemyDied(value.Enemy.Resolve<UnityEngine.MonoBehaviour>());

        private void HandleEnemyDied(MonoBehaviour enemy) => Play3D(combatDeathClip, enemy.transform.position);
        private void ReceiveEnemySpawned(EnemySpawnedEvent value) => HandleEnemySpawned(value.Enemy.Resolve<UnityEngine.MonoBehaviour>());

        private void HandleEnemySpawned(MonoBehaviour enemy)
        {
            if (enemy is EnemyAI ai) ai.OnTelegraph += seconds => { if (ai != null) Play3D(enemyTelegraphClip, ai.transform.position); };
        }

        // --- Movement events ---
        private void ReceivePlayerFootstep(PlayerFootstepEvent value) => HandleFootstep(value.Position);

        private void HandleFootstep(Vector3 pos)
        {
            if (Time.time - _lastFootstep < 0.18f) return;
            _lastFootstep = Time.time;
            if (Services.Get<AudioService>()) Services.Get<AudioService>().Step(footstepClip, pos);
        }
        private void ReceivePlayerLanded(PlayerLandedEvent value) => HandleLanded(value.Position, value.Strength);

        private void HandleLanded(Vector3 pos, float strength) => Play2D(strength > 0.55f ? hardLandClip : landClip);

        // --- UI ---
        private void ReceiveNotification(NotificationEvent value) => HandleNotification(value.Message, value.Kind);

        private void HandleNotification(string message, NotificationKind kind)
        {
            if (kind == NotificationKind.Warning) Play2D(uiWarningClip);
        }
        public void PlayUIClick() => Play2D(uiClickClip);
        public void PlayDialogueType() => Play2D(dialogueTypeClip);
        public void PlayPlacementDenied() => Play2D(placementDeniedClip);

        // --- Internals ---
        private void Play2D(SoundClip clip)
        {
            if (Services.Get<AudioService>() != null)
                Services.Get<AudioService>().PlaySFX(clip);
        }

        private void Play3D(SoundClip clip, Vector3 position)
        {
            if (Services.Get<AudioService>() != null)
                Services.Get<AudioService>().PlaySFX(clip, position);
        }
    }
}
