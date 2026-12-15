namespace CultivationGame.Core
{
    public static class GameEvents
    {
        // --- Qi / Cultivation ---
        public delegate void QiChanged(double currentQi, double maxQi);
        public static event QiChanged OnQiChanged;
        public static void RaiseQiChanged(double current, double max)
            => OnQiChanged?.Invoke(current, max);

        public static event System.Action<double, double> OnCultivationChanged;
        public static void RaiseCultivationChanged(double current, double required)
            => OnCultivationChanged?.Invoke(current, required);

        public delegate void AddQi(double amount);
        public static event AddQi OnAddQi;
        public static void RaiseAddQi(double amount)
            => OnAddQi?.Invoke(amount);

        public delegate void BreakthroughConfirmRequested();
        public static event BreakthroughConfirmRequested OnBreakthroughConfirmRequested;
        public static void RaiseBreakthroughConfirmRequested()
            => OnBreakthroughConfirmRequested?.Invoke();

        public delegate void AttemptBreakthrough();
        public static event AttemptBreakthrough OnAttemptBreakthrough;
        public static void RaiseAttemptBreakthrough()
            => OnAttemptBreakthrough?.Invoke();

        public delegate void RealmBreakthrough(bool success, string realmName);
        public static event RealmBreakthrough OnRealmBreakthrough;
        public static void RaiseRealmBreakthrough(bool success, string realmName)
            => OnRealmBreakthrough?.Invoke(success, realmName);

        public delegate void AfterRealmBreakthrough();
        public static event AfterRealmBreakthrough OnAfterRealmBreakthrough;
        public static void RaiseAfterRealmBreakthrough()
            => OnAfterRealmBreakthrough?.Invoke();

        public delegate void MeditationToggled(bool isMeditating);
        public static event MeditationToggled OnMeditationToggled;
        public static void RaiseMeditationToggled(bool isMeditating)
            => OnMeditationToggled?.Invoke(isMeditating);

        // --- Realm ---
        public delegate void RealmChanged(string realmName, string subStage);
        public static event RealmChanged OnRealmChanged;
        public static void RaiseRealmChanged(string realmName, string subStage)
            => OnRealmChanged?.Invoke(realmName, subStage);

        // --- Stamina ---
        public delegate void StaminaChanged(float current, float max);
        public static event StaminaChanged OnStaminaChanged;
        public static void RaiseStaminaChanged(float current, float max)
            => OnStaminaChanged?.Invoke(current, max);

        // --- Inventory ---
        public delegate void InventoryChanged();
        public static event InventoryChanged OnInventoryChanged;
        public static void RaiseInventoryChanged()
            => OnInventoryChanged?.Invoke();

        public delegate void MeditationBonusApplied(float multiplier);
        public static event MeditationBonusApplied OnMeditationBonusApplied;
        public static void RaiseMeditationBonusApplied(float multiplier)
            => OnMeditationBonusApplied?.Invoke(multiplier);

        // --- Crafting UI ---
        public delegate void CraftingStationInteracted();
        public static event CraftingStationInteracted OnCraftingStationInteracted;
        public static void RaiseCraftingStationInteracted()
            => OnCraftingStationInteracted?.Invoke();

        // --- Interact Prompt ---
        public delegate void InteractPromptChanged(bool visible);
        public static event InteractPromptChanged OnInteractPromptChanged;
        public static void RaiseInteractPromptChanged(bool visible)
            => OnInteractPromptChanged?.Invoke(visible);

        /// <summary>Label of the closest interactable ("Iron Vein — Mine"); empty when none.</summary>
        public delegate void InteractTargetChanged(string label);
        public static event InteractTargetChanged OnInteractTargetChanged;
        public static void RaiseInteractTargetChanged(string label)
            => OnInteractTargetChanged?.Invoke(label);

        // --- Objectives ---
        public delegate void ObjectiveChanged(string title, string hint, int index, int total);
        public static event ObjectiveChanged OnObjectiveChanged;
        public static event ObjectiveChanged OnWorkshopObjectiveChanged;
        public static void RaiseWorkshopObjectiveChanged(string title, string hint, int index, int total)
            => OnWorkshopObjectiveChanged?.Invoke(title, hint, index, total);
        public static void RaiseObjectiveChanged(string title, string hint, int index, int total)
            => OnObjectiveChanged?.Invoke(title, hint, index, total);

        public delegate void ObjectiveCompleted(string title, int index);
        public static event ObjectiveCompleted OnObjectiveCompleted;
        public static void RaiseObjectiveCompleted(string title, int index)
            => OnObjectiveCompleted?.Invoke(title, index);

        /// <summary>A named world trigger (gate passed, area entered) was reached by the player.</summary>
        public delegate void WorldTriggerReached(string triggerId);
        public static event WorldTriggerReached OnWorldTriggerReached;
        public static void RaiseWorldTriggerReached(string triggerId)
            => OnWorldTriggerReached?.Invoke(triggerId);

        // --- Placement feedback ---
        public delegate void PlacementValidityChanged(bool valid, PlacementBlock block, string detail);
        public static event PlacementValidityChanged OnPlacementValidityChanged;
        public static void RaisePlacementValidityChanged(bool valid, PlacementBlock block, string detail)
            => OnPlacementValidityChanged?.Invoke(valid, block, detail);

        // --- Build Mode ---
        public delegate void BuildModeToggled(bool isBuildMode);
        public static event BuildModeToggled OnBuildModeToggled;
        public static void RaiseBuildModeToggled(bool isBuildMode)
            => OnBuildModeToggled?.Invoke(isBuildMode);

        // --- Build Elevation ---
        public delegate void BuildLayerChanged(int layer, float worldY);
        public static event BuildLayerChanged OnBuildLayerChanged;
        public static void RaiseBuildLayerChanged(int layer, float worldY)
            => OnBuildLayerChanged?.Invoke(layer, worldY);

        // --- Combat (Phase 8) ---
        public delegate void PlayerHealthChanged(float currentHealth, float maxHealth);
        public static event PlayerHealthChanged OnPlayerHealthChanged;
        public static void RaisePlayerHealthChanged(float current, float max)
            => OnPlayerHealthChanged?.Invoke(current, max);

        public delegate void PlayerDied();
        public static event PlayerDied OnPlayerDied;
        public static void RaisePlayerDied()
            => OnPlayerDied?.Invoke();

        public delegate void PlayerRespawned();
        public static event PlayerRespawned OnPlayerRespawned;
        public static void RaisePlayerRespawned()
            => OnPlayerRespawned?.Invoke();

        /// <summary>
        /// A new player object became the live one (first load, New Game, scene reload).
        /// Persistent UI rebinds its player/scene references here — the old ones are dead.
        /// </summary>
        public delegate void PlayerSpawned(UnityEngine.GameObject player);
        public static event PlayerSpawned OnPlayerSpawned;
        public static void RaisePlayerSpawned(UnityEngine.GameObject player)
            => OnPlayerSpawned?.Invoke(player);

        public delegate void PlayerAttack();
        public static event PlayerAttack OnPlayerAttack;
        public static void RaisePlayerAttack()
            => OnPlayerAttack?.Invoke();

        public delegate void PlayerDodge();
        public static event PlayerDodge OnPlayerDodge;
        public static void RaisePlayerDodge()
            => OnPlayerDodge?.Invoke();

        /// <summary>Raised on the attack's contact frame. hits = damageable targets struck (0 = whiff).</summary>
        public delegate void PlayerAttackHit(UnityEngine.Vector3 point, int hits);
        public static event PlayerAttackHit OnPlayerAttackHit;
        public static void RaisePlayerAttackHit(UnityEngine.Vector3 point, int hits)
            => OnPlayerAttackHit?.Invoke(point, hits);

        public delegate void PlayerDamaged(float damage, UnityEngine.Vector3 sourcePosition);
        public static event PlayerDamaged OnPlayerDamaged;
        public static void RaisePlayerDamaged(float damage, UnityEngine.Vector3 sourcePosition)
            => OnPlayerDamaged?.Invoke(damage, sourcePosition);

        // --- Locomotion feedback ---
        public delegate void PlayerFootstep(UnityEngine.Vector3 position);
        public static event PlayerFootstep OnPlayerFootstep;
        public static void RaisePlayerFootstep(UnityEngine.Vector3 position)
            => OnPlayerFootstep?.Invoke(position);

        public delegate void PlayerLanded(UnityEngine.Vector3 position, float strength);
        public static event PlayerLanded OnPlayerLanded;
        public static void RaisePlayerLanded(UnityEngine.Vector3 position, float strength)
            => OnPlayerLanded?.Invoke(position, strength);

        public delegate void QiLeap(UnityEngine.Vector3 position);
        public static event QiLeap OnQiLeap;
        public static void RaiseQiLeap(UnityEngine.Vector3 position)
            => OnQiLeap?.Invoke(position);

        // --- Combat momentum (kill streak) ---
        /// <summary>Stacks reached 0 when the streak breaks or expires; multiplier is 1 + bonus.</summary>
        public delegate void MomentumChanged(int stacks, float multiplier);
        public static event MomentumChanged OnMomentumChanged;
        public static void RaiseMomentumChanged(int stacks, float multiplier)
            => OnMomentumChanged?.Invoke(stacks, multiplier);

        // --- Player-facing notifications (toasts) ---
        public delegate void Notification(string message, NotificationKind kind);
        public static event Notification OnNotification;
        public static void RaiseNotification(string message, NotificationKind kind = NotificationKind.Info)
            => OnNotification?.Invoke(message, kind);

        // --- Buff Tracking (HUD) ---
        public delegate void BuffStarted(string buffName, string pillName, float duration);
        public static event BuffStarted OnBuffStarted;
        public static void RaiseBuffStarted(string buffName, string pillName, float duration)
            => OnBuffStarted?.Invoke(buffName, pillName, duration);

        public delegate void BuffExpired(string buffName, string pillName);
        public static event BuffExpired OnBuffExpired;
        public static void RaiseBuffExpired(string buffName, string pillName)
            => OnBuffExpired?.Invoke(buffName, pillName);

        // --- Game State ---
        public delegate void PauseStateChanged(bool isPaused);
        public static event PauseStateChanged OnPauseStateChanged;
        public static void RaisePauseStateChanged(bool isPaused)
            => OnPauseStateChanged?.Invoke(isPaused);

        public delegate void PanelStateChanged(string panelId, bool isOpen);
        public static event PanelStateChanged OnPanelStateChanged;
        public static void RaisePanelStateChanged(string panelId, bool isOpen)
            => OnPanelStateChanged?.Invoke(panelId, isOpen);

        // --- Dialogue (Phase 7) ---
        public delegate void DialogueStateChanged(bool isActive);
        public static event DialogueStateChanged OnDialogueStateChanged;
        public static void RaiseDialogueStateChanged(bool isActive)
            => OnDialogueStateChanged?.Invoke(isActive);
    }
}
