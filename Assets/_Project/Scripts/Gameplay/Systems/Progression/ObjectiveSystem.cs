using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;

namespace CultivationGame.Systems
{
    /// <summary>Records evidence for each objective, including actions completed out of order.</summary>
    [DefaultExecutionOrder(-50)]
    public class ObjectiveSystem : MonoBehaviour
    {
        private static ObjectiveSystem _instance;

        /// <summary>Live instance, or null once destroyed. A plain auto-property here is unsafe:
        /// callers use Instance?.Foo(), and ?. is reference equality, so a torn-down object
        /// from the previous scene would still be called. See CraftingSystem.</summary>
        public static ObjectiveSystem Instance => _instance != null ? _instance : null;
        [SerializeField] private ObjectiveSequence sequence;
        [SerializeField] private float pollInterval = .3f;
        private readonly Dictionary<string, int> _counts = new();
        private int _index;
        private float _pollTimer;
        private PlayerInventory _inventory;
        private PlayerStats _stats;
        public ObjectiveSequence Sequence => sequence;
        public int CurrentIndex => _index;
        public int StepCount => sequence != null ? sequence.steps.Count : 0;
        public bool IsComplete => sequence != null && _index >= StepCount;
        public ObjectiveStep CurrentStep => _index < StepCount ? sequence.steps[_index] : null;
        public int CurrentProgress => CurrentStep != null ? Count(_index) : 0;

        private string Key(int i) => !string.IsNullOrEmpty(sequence.steps[i].id)
            ? sequence.steps[i].id : sequence.name + "/" + i;
        private int Count(int i) => _counts.TryGetValue(Key(i), out int n) ? n : 0;
        private int Need(int i) => Mathf.Max(1, sequence.steps[i].amount);
        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(this); return; }
            _instance = this;
        }
        private void OnDestroy() { if (_instance == this) _instance = null; }
        private void OnEnable()
        {
            EventBus<InventoryChangedEvent>.Subscribe(ReceiveInventoryChanged);
            EventBus<MachinePlacedEvent>.Subscribe(ReceiveMachinePlaced);
            EventBus<MachineProcessingCompletedEvent>.Subscribe(ReceiveMachineProcessingCompleted);
            EventBus<CraftingCompletedEvent>.Subscribe(ReceiveCraftingCompleted);
            EventBus<PillConsumedEvent>.Subscribe(ReceivePillConsumed);
            EventBus<RealmBreakthroughEvent>.Subscribe(ReceiveRealmBreakthrough);
            EventBus<WorldTriggerReachedEvent>.Subscribe(ReceiveWorldTriggerReached);
            EventBus<MeditationToggledEvent>.Subscribe(ReceiveMeditationToggled);
        }
        private void OnDisable()
        {
            EventBus<InventoryChangedEvent>.Unsubscribe(ReceiveInventoryChanged);
            EventBus<MachinePlacedEvent>.Unsubscribe(ReceiveMachinePlaced);
            EventBus<MachineProcessingCompletedEvent>.Unsubscribe(ReceiveMachineProcessingCompleted);
            EventBus<CraftingCompletedEvent>.Unsubscribe(ReceiveCraftingCompleted);
            EventBus<PillConsumedEvent>.Unsubscribe(ReceivePillConsumed);
            EventBus<RealmBreakthroughEvent>.Unsubscribe(ReceiveRealmBreakthrough);
            EventBus<WorldTriggerReachedEvent>.Unsubscribe(ReceiveWorldTriggerReached);
            EventBus<MeditationToggledEvent>.Unsubscribe(ReceiveMeditationToggled);
        }
        private void Start() { ResolvePlayer(); Announce(); }
        private void ResolvePlayer()
        {
            if (_inventory != null && _stats != null) return;
            var player = PlayerPersistence.Current != null ? PlayerPersistence.Current.gameObject : GameObject.FindWithTag("Player");
            if (player == null) return;
            _inventory = player.GetComponent<PlayerInventory>();
            _stats = player.GetComponent<PlayerStats>();
        }
        private void Update()
        {
            _pollTimer -= Time.deltaTime;
            if (_pollTimer > 0) return;
            _pollTimer = pollInterval;
            PollState();
        }
        private void Record(int i, int amount, bool cumulative)
        {
            int value = cumulative ? (int)System.Math.Min((long)Count(i) + amount, Need(i)) : Mathf.Max(Count(i), amount);
            _counts[Key(i)] = Mathf.Clamp(value, 0, Need(i));
        }
        private void ReceiveInventoryChanged(InventoryChangedEvent value) => PollState();

        private void PollState()
        {
            if (sequence == null || IsComplete) return;
            ResolvePlayer();
            // Scan machines only when an unfinished placement/power objective needs it.
            IEnumerable<MachineGuid> machines = null;
            for (int i = _index; i < StepCount; i++)
            {
                if (Count(i) >= Need(i)) continue;
                var step = sequence.steps[i];
                if (step.condition == ObjectiveConditionType.HaveItems && _inventory != null && step.item != null)
                {
                    _inventory.GetItems().TryGetValue(step.item, out int have);
                    Record(i, have, false);
                }
                else if (step.condition == ObjectiveConditionType.Breakthrough && step.realm != null &&
                    _stats != null && _stats.currentRealm != null && _stats.currentRealm.realmIndex >= step.realm.realmIndex)
                    Record(i, Need(i), false);
                else if (step.condition == ObjectiveConditionType.MachinePlaced && step.machine != null)
                {
                    machines ??= MachineGuid.Active;
                    int count = 0;
                    foreach (var guid in machines)
                    {
                        if (!guid) continue;
                        var data = guid.GetComponent<IMachineConnectable>()?.MachineData ?? guid.GetComponent<SpiritPipe>()?.MachineData;
                        if (data == step.machine) count++;
                    }
                    Record(i, count, false);
                }
                else if (step.condition == ObjectiveConditionType.MachinePowered && step.machine != null && QiNetwork.Instance != null)
                    foreach (var machine in QiNetwork.Instance.RegisteredMachines)
                        if (machine != null && machine.MachineData == step.machine && machine.IsPowered) { Record(i, Need(i), false); break; }
            }
            AdvanceReady();
        }
        private void AdvanceReady()
        {
            while (CurrentStep != null && Count(_index) >= Need(_index))
            {
                string title = CurrentStep.title;
                ObjectiveCompletedEvent.Publish(title, _index);
                NotificationEvent.Publish("Objective complete: " + title, NotificationKind.Success);
                _index++;
                Announce();
            }
        }
        public List<ObjectiveProgressSaveEntry> CaptureProgress()
        {
            PollState();
            var entries = new List<ObjectiveProgressSaveEntry>();
            for (int i = 0; i < StepCount; i++) entries.Add(new ObjectiveProgressSaveEntry { id = Key(i), count = Count(i) });
            return entries;
        }
        public void RestoreProgress(List<ObjectiveProgressSaveEntry> entries)
        {
            _counts.Clear();
            _index = 0;
            if (entries == null || entries.Count == 0) { SetIndex(0); return; }
            foreach (var entry in entries) if (entry != null && !string.IsNullOrEmpty(entry.id)) _counts[entry.id] = Mathf.Max(0, entry.count);
            while (CurrentStep != null && Count(_index) >= Need(_index)) _index++;
            Announce();
        }
        public void SetIndex(int index)
        {
            _counts.Clear();
            _index = Mathf.Clamp(index, 0, StepCount);
            for (int i = 0; i < _index; i++) Record(i, Need(i), false);
            Announce();
        }
        private void Announce()
        {
            if (sequence == null) return;
            ObjectiveChangedEvent.Publish(CurrentStep != null ? CurrentStep.title : sequence.completionMessage,
                CurrentStep != null ? CurrentStep.hint : "", _index, StepCount);
        }
        private void RecordMatching(System.Func<ObjectiveStep, bool> matches, System.Func<ObjectiveStep, int> amount)
        {
            for (int i = _index; i < StepCount; i++) if (Count(i) < Need(i) && matches(sequence.steps[i])) Record(i, amount(sequence.steps[i]), true);
            AdvanceReady();
        }
        private void ReceiveMachinePlaced(MachinePlacedEvent value) => HandleMachinePlaced(value.Machine, value.Position, value.Rotation);

        private void HandleMachinePlaced(MachineData machine, Vector3 position, Quaternion rotation) =>
            RecordMatching(s => s.condition == ObjectiveConditionType.MachinePlaced && (s.machine == null || s.machine == machine), s => 1);
        private void ReceiveMachineProcessingCompleted(MachineProcessingCompletedEvent value) => HandleProcessingCompleted(value.Machine.Resolve<UnityEngine.MonoBehaviour>(), value.Recipe);

        private void HandleProcessingCompleted(MonoBehaviour machine, RecipeData recipe)
        {
            if (recipe?.outputs == null) return;
            RecordMatching(s => s.condition == ObjectiveConditionType.MachineProduced &&
                (s.machine == null || machine.GetComponent<IMachineConnectable>()?.MachineData == s.machine),
                s => { int n = 0; foreach (var o in recipe.outputs) if (s.item == null || s.item == o.item) n += o.amount; return n; });
        }
        private void ReceiveCraftingCompleted(CraftingCompletedEvent value) => HandleCraftingCompleted(value.Recipe);

        private void HandleCraftingCompleted(RecipeData recipe) =>
            RecordMatching(s => s.condition == ObjectiveConditionType.RecipeCrafted && (s.recipe == null || s.recipe == recipe), s => 1);
        private void ReceivePillConsumed(PillConsumedEvent value) => HandlePillConsumed(value.Pill);

        private void HandlePillConsumed(PillData pill) =>
            RecordMatching(s => s.condition == ObjectiveConditionType.PillConsumed && (s.item == null || s.item == pill), s => 1);
        private void ReceiveRealmBreakthrough(RealmBreakthroughEvent value) => HandleBreakthrough(value.Success, value.RealmName);

        private void HandleBreakthrough(bool success, string realm)
        {
            if (!success) return;
            PollState();
            RecordMatching(s => s.condition == ObjectiveConditionType.Breakthrough && s.realm == null, s => 1);
        }
        private void ReceiveWorldTriggerReached(WorldTriggerReachedEvent value) => HandleTrigger(value.TriggerId);

        private void HandleTrigger(string id) =>
            RecordMatching(s => s.condition == ObjectiveConditionType.WorldTrigger && (string.IsNullOrEmpty(s.triggerId) || s.triggerId == id), s => 1);
        private void ReceiveMeditationToggled(MeditationToggledEvent value) => HandleMeditation(value.IsMeditating);

        private void HandleMeditation(bool meditating)
        {
            if (meditating) RecordMatching(s => s.condition == ObjectiveConditionType.Meditated, s => 1);
        }
    }
}
