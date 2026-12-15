using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Bridges game events to the SoundManager.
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
        [SerializeField] [Tooltip("Sound played when the player successfully breaks through to the next realm.")] private SoundClip breakthroughClip;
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
            GameDataEvents.OnCraftingStarted += HandleCraftingStarted;
            GameDataEvents.OnMachineProcessingCompleted += HandleMachineCompleted;
            GameDataEvents.OnMachineStalled += HandleMachineStalled;
            GameDataEvents.OnMachinePlaced += HandleMachinePlaced;
            GameDataEvents.OnResourceExtracted += HandleResourceExtracted;
            GameDataEvents.OnPillConsumed += HandlePill;
            GameDataEvents.OnEnemySpawned += HandleEnemySpawned;
            GameEvents.OnAfterRealmBreakthrough += HandleBreakthrough;
            GameEvents.OnMeditationToggled += HandleMeditation;
            GameEvents.OnQiLeap += HandleQiLeap;
            GameEvents.OnObjectiveCompleted += HandleObjective;
            GameEvents.OnPlayerAttack += HandlePlayerAttack;
            GameEvents.OnPlayerAttackHit += HandleAttackHit;
            GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
            GameEvents.OnPlayerDodge += HandleDodge;
            GameEvents.OnPlayerDied += HandlePlayerDied;
            GameEvents.OnPlayerFootstep += HandleFootstep;
            GameEvents.OnPlayerLanded += HandleLanded;
            GameEvents.OnNotification += HandleNotification;
            GameDataEvents.OnEnemyDied += HandleEnemyDied;
        }

        private void OnDisable()
        {
            GameDataEvents.OnCraftingStarted -= HandleCraftingStarted;
            GameDataEvents.OnMachineProcessingCompleted -= HandleMachineCompleted;
            GameDataEvents.OnMachineStalled -= HandleMachineStalled;
            GameDataEvents.OnMachinePlaced -= HandleMachinePlaced;
            GameDataEvents.OnResourceExtracted -= HandleResourceExtracted;
            GameDataEvents.OnPillConsumed -= HandlePill;
            GameDataEvents.OnEnemySpawned -= HandleEnemySpawned;
            GameEvents.OnAfterRealmBreakthrough -= HandleBreakthrough;
            GameEvents.OnMeditationToggled -= HandleMeditation;
            GameEvents.OnQiLeap -= HandleQiLeap;
            GameEvents.OnObjectiveCompleted -= HandleObjective;
            GameEvents.OnPlayerAttack -= HandlePlayerAttack;
            GameEvents.OnPlayerAttackHit -= HandleAttackHit;
            GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            GameEvents.OnPlayerDodge -= HandleDodge;
            GameEvents.OnPlayerDied -= HandlePlayerDied;
            GameEvents.OnPlayerFootstep -= HandleFootstep;
            GameEvents.OnPlayerLanded -= HandleLanded;
            GameEvents.OnNotification -= HandleNotification;
            GameDataEvents.OnEnemyDied -= HandleEnemyDied;
        }

        // --- Machine events ---
        private void HandleCraftingStarted(RecipeData recipe) => Play2D(machineStartClip);
        private void HandleMachineCompleted(MonoBehaviour machine, RecipeData recipe) => Play3D(machineCompleteClip, machine.transform.position);
        private void HandleMachineStalled(MonoBehaviour machine) => Play3D(machineStalledClip, machine.transform.position);
        private void HandleMachinePlaced(MachineData machine, Vector3 position, Quaternion rotation) => Play3D(machinePlacedClip, position);

        // --- Item events ---
        private void HandleResourceExtracted(ItemData resource, int amount) => Play2D(itemPickupClip);
        private void HandlePill(PillData pill) => Play2D(pillClip);

        // --- Cultivation events ---
        private void HandleBreakthrough() => Play2D(breakthroughClip);
        private void HandleMeditation(bool on) { if (on) Play2D(meditateClip); }
        private void HandleQiLeap(Vector3 pos) => Play2D(qiLeapClip);
        private void HandleObjective(string title, int index) => Play2D(objectiveClip);

        // --- Combat events ---
        private void HandlePlayerAttack() => Play2D(combatSwingClip);
        private void HandleAttackHit(Vector3 point, int hits) { if (hits > 0) Play3D(combatHitClip, point); }
        private void HandlePlayerDamaged(float damage, Vector3 source) => Play2D(playerHurtClip);
        private void HandleDodge() => Play2D(dodgeClip);
        private void HandlePlayerDied() => Play2D(combatDeathClip);
        private void HandleEnemyDied(MonoBehaviour enemy) => Play3D(combatDeathClip, enemy.transform.position);
        private void HandleEnemySpawned(MonoBehaviour enemy)
        {
            if (enemy is EnemyAI ai) ai.OnTelegraph += seconds => { if (ai != null) Play3D(enemyTelegraphClip, ai.transform.position); };
        }

        // --- Movement events ---
        private void HandleFootstep(Vector3 pos)
        {
            if (Time.time - _lastFootstep < 0.18f) return;
            _lastFootstep = Time.time;
            Play2D(footstepClip);
        }
        private void HandleLanded(Vector3 pos, float strength) => Play2D(strength > 0.55f ? hardLandClip : landClip);

        // --- UI ---
        private void HandleNotification(string message, NotificationKind kind) { if (kind == NotificationKind.Warning) Play2D(uiWarningClip); }
        public void PlayUIClick() => Play2D(uiClickClip);
        public void PlayDialogueType() => Play2D(dialogueTypeClip);
        public void PlayPlacementDenied() => Play2D(placementDeniedClip);

        // --- Internals ---
        private void Play2D(SoundClip clip)
        {
            if (SoundManager.Instance != null)
                SoundManager.Instance.PlaySFX(clip);
        }

        private void Play3D(SoundClip clip, Vector3 position)
        {
            if (SoundManager.Instance != null)
                SoundManager.Instance.PlaySFX(clip, position);
        }
    }
}
