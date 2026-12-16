using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>
    /// A machine centered on an OreVein that automatically extracts resources.
    /// Extracted items go into the output inventory, which can be connected via Spirit Pipes.
    /// </summary>
    public class ResourceExtractor : MonoBehaviour, IFactoryNode, IInteractable, IMachineConnectable, IMachineDataReceiver, IInteractPrompt
    {
        public string InteractPrompt
        {
            get
            {
                string name = machineData != null ? machineData.machineName : "Extractor";
                if (!HasTarget) return $"{name} — Requires a vein beneath the drill";
                int stored = _outputInventory != null ? _outputInventory.TotalCount() : 0;
                string vein = _targetVein.VeinData?.veinName ?? "vein";
                // Say when the feed is permanent: it is the difference between a line
                // worth wiring up properly and one that will strand itself in an hour.
                string life = _targetVein.IsUnlimited ? ", inexhaustible" : $", {_targetVein.RemainingYield} left";
                return $"{name} — Mining {vein}{life} ({stored} stored)";
            }
        }

        [Header("Machine Configuration")]
        [SerializeField] [Tooltip("ScriptableObject containing the machine's name, icon, and build cost.")] private MachineData machineData;

        [Header("Extraction Settings")]
        [SerializeField] [Tooltip("Seconds between extraction attempts.")] private float extractionInterval = 3f;
        [SerializeField] [Tooltip("Number of items extracted per interval.")] private int amountPerExtraction = 1;

        [Header("Output")]
        [SerializeField] [Tooltip("Maximum number of items the output inventory can hold.")] private int outputCapacity = 50;

        private MachineInventory _outputInventory;
        private OreVein _targetVein;
        private readonly TransportModel _interval = new();
        private void OnEnable() => FactoryTicker.Register(this);
        private void OnDisable() => FactoryTicker.Unregister(this);
        private float _baseExtractionInterval;

        // --- Public API ---
        public MachineData MachineData => machineData;
        public IItemBuffer InputInventory => null; // output-only machine
        public IItemBuffer OutputInventory => _outputInventory;
        public double Elapsed { get => _interval.Elapsed; set => _interval.Elapsed = value; }
        public float Interval => extractionInterval;
        public int ExtractionCount => amountPerExtraction;
        public OreVein TargetVein => _targetVein;
        public bool HasTarget => _targetVein != null && !_targetVein.IsDepleted && OreVeinMount.IsCentered(transform.position, _targetVein);

        private void Awake()
        {
            _outputInventory = new MachineInventory(outputCapacity);
            _baseExtractionInterval = extractionInterval;
        }

        private void Start()
        {
            FindNearestVein();
        }

        public void FactoryTick(float delta)
        {
            if (!_interval.Due(delta, extractionInterval)) return;
            if (HasTarget) TryExtract();
            else FindNearestVein();
        }

        public void SetMachineData(MachineData data)
        {
            machineData = data;
            // Derive from the base value so repeated calls don't compound the speedup.
            if (data != null && data.processingSpeed > 0f)
                extractionInterval = Mathf.Max(0.5f, _baseExtractionInterval / data.processingSpeed);
            else
                extractionInterval = _baseExtractionInterval;
        }

        public void Interact(GameObject user)
        {
            MachineInteractedEvent.Publish(this);
        }

        private void FindNearestVein()
        {
            _targetVein = OreVeinMount.Find(transform.position, OreVeinMount.CenterTolerance);
        }

        private void TryExtract()
        {
            if (_targetVein == null || _targetVein.VeinData == null) return;
            int amount = ExtractionModel.Available(amountPerExtraction, _targetVein.IsUnlimited, _targetVein.RemainingYield);
            if (amount <= 0 || !_outputInventory.HasSpace(amount)) return;

            int extracted = _targetVein.Extract(amount);
            if (extracted > 0 && _targetVein.VeinData.resource != null)
            {
                // No ResourceExtracted event: that is the player's "+N item" pickup feedback,
                // and a machine filling its own buffer is not something the player collected.
                _outputInventory.TryAdd(_targetVein.VeinData.resource, extracted);
            }
        }
    }
}
