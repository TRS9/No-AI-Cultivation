using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>Samples non-production nodes on the factory clock. Active work uses pooled effects.</summary>
    public sealed class MachineView : MonoBehaviour, IFactoryNode, IMachineStatus
    {
        public enum Status { Idle, Running, Unpowered, OutputFull, NoInput, NoVein, Passive, Standby, RealmLocked }

        private static readonly Color RunningColor = new Color(0.35f, 1f, 0.55f);
        private static readonly Color UnpoweredColor = new Color(1f, 0.25f, 0.2f);
        private static readonly Color OutputFullColor = new Color(1f, 0.7f, 0.2f);
        private static readonly Color IdleColor = new Color(0.45f, 0.55f, 0.5f);
        private static readonly Color PassiveColor = new Color(0.55f, 0.8f, 1f);
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private BaseMachine _machine;
        private ResourceExtractor _extractor;
        private StorageContainer _storage;
        private ItemBarrel _barrel;
        private QiConduit _conduit;
        private Renderer _lamp;
        private ParticleSystem _particles;
        private MaterialPropertyBlock _block;
        private Status _status = Status.Idle;
        private float _pulse;
        [SerializeField] private VfxLibrary library;
        private MachineMechanism[] mechanisms;
        private PoolService pool;
        private bool _statusDirty = true;
        private Vector3 outlet;
        private bool initialized;
        private bool sounding;

        public string Description => Describe(_status, _machine);
        public Status CurrentStatus => _status;

        private void Awake()
        {
            _machine = GetComponent<BaseMachine>();
            _extractor = GetComponent<ResourceExtractor>();
            _storage = GetComponent<StorageContainer>();
            _barrel = GetComponent<ItemBarrel>();
            _conduit = GetComponent<QiConduit>();
            _block = new MaterialPropertyBlock();
        }

        private void Start()
        {
            BuildLamp();
            mechanisms = GetComponentsInChildren<MachineMechanism>();
            var b = ComputeBounds();
            outlet = new Vector3(b.center.x, b.max.y - .06f, b.center.z);
            initialized = true;
            Apply(Evaluate(), true);
        }

        private void OnDisable()
        {
            if (_machine != null) _machine.StateChanged -= MarkDirty;
            FactoryTicker.Unregister(this);
            if (sounding && AudioService.Instance) AudioService.Instance.SetMotor(transform, MachineType.None, false);
            sounding = false;
            ReleaseEffect();
        }

        private void OnEnable()
        {
            if (_machine != null) _machine.StateChanged += MarkDirty;
            FactoryTicker.Register(this);
            _statusDirty = true;
        }

        private void MarkDirty() => _statusDirty = true;

        public void FactoryTick(float delta)
        {
            if (!initialized) return;
            if (!_machine || _statusDirty)
            {
                _statusDirty = false;
                Apply(Evaluate(), false);
            }
            var player = CultivationGame.Player.PlayerPersistence.Current;
            float distance = player ? (player.transform.position - transform.position).sqrMagnitude : 0;
            bool nearby = distance < 35 * 35;
            bool running = distance < 625 && _status == Status.Running;
            if ((running || sounding) && AudioService.Instance)
            {
                var type = _machine && _machine.MachineData ? _machine.MachineData.machineType : MachineType.ResourceExtractor;
                AudioService.Instance.SetMotor(transform, type, running);
                sounding = running;
            }
            if (nearby && _status == Status.Running && _machine && library)
                AcquireEffect();
            else ReleaseEffect();
            if (distance > 60 * 60) return;
            if (_status != Status.Running && _status != Status.Unpowered) return;
            _pulse += delta * (_status == Status.Running ? 3f : 1f);
            ApplyLamp(_status);
        }

        private void AcquireEffect()
        {
            if (_particles) return;
            var data = _machine.MachineData;
            var prefab = data ? library.WorkEffect(data.machineType) : null;
            if (!prefab) return;
            pool = Services.Get<PoolService>();
            if (!pool) return;
            var effect = pool.Spawn(prefab, outlet, Quaternion.Euler(-90, 0, 0));
            _particles = effect.GetComponent<ParticleSystem>();
            if (_particles) _particles.Play();
            else pool.Despawn(effect);
        }

        private void ReleaseEffect()
        {
            if (!_particles) return;
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (pool) pool.Despawn(_particles.gameObject);
            _particles = null;
        }

        private Status Evaluate()
        {
            if (_machine != null) return EvaluateProduction(_machine);
            if (_extractor != null)
            {
                if (!_extractor.HasTarget) return Status.NoVein;
                if (_extractor.OutputInventory != null && !_extractor.OutputInventory.HasSpace()) return Status.OutputFull;
                return Status.Running;
            }
            if (_storage != null)
                return _storage.OutputInventory != null && !_storage.OutputInventory.HasSpace()
                    ? Status.OutputFull : Status.Passive;
            if (_barrel != null)
                return _barrel.OutputInventory != null && !_barrel.OutputInventory.HasSpace()
                    ? Status.OutputFull : Status.Passive;
            if (_conduit != null) return _conduit.IsConnected ? Status.Passive : Status.Unpowered;
            return Status.Passive;
        }

        /// <summary>Short status text shared by the interact prompt and inspect panel.</summary>
        public static Status EvaluateProduction(BaseMachine machine)
        {
            if (machine == null || machine.MachineData == null) return Status.Idle;
            if (machine.IsStandby) return Status.Standby;
            if (machine.IsWaitingForOutput) return Status.OutputFull;
            if (machine.IsProcessing) return machine.IsPowered ? Status.Running : Status.Unpowered;
            var recipe = machine.CurrentRecipe;
            if (recipe == null || !recipe.IsValid || recipe.requiredMachine != machine.MachineData.machineType) return Status.Idle;
            if (!machine.IsRecipeUnlocked(recipe)) return Status.RealmLocked;
            if (!machine.HasOutputSpace(recipe)) return Status.OutputFull;
            if (!machine.IsPowered && machine.MachineData.qiConsumptionRate > 0) return Status.Unpowered;
            return machine.HasRequiredInputs(recipe) ? Status.Idle : Status.NoInput;
        }

        public static string PowerProblem(BaseMachine machine)
        {
            bool connected = machine != null && QiNetwork.Instance != null && QiNetwork.Instance.IsPositionPowered(machine.transform.position);
            return connected ? "Qi supply insufficient — recover Qi or reduce machine demand"
                : "Outside Qi network — connect a conduit to the source";
        }

        public static string Describe(Status status, BaseMachine machine = null)
        {
            switch (status)
            {
                case Status.Running: return machine != null ? $"Running {Mathf.RoundToInt(machine.ProcessingProgress * 100)}%" : "Running";
                case Status.Unpowered: return machine != null ? PowerProblem(machine) : "Outside Qi network — link to the source";
                case Status.OutputFull: return "Output full";
                case Status.NoInput: return machine != null && machine.CurrentRecipe == null ? "No recipe" : "Waiting for input";
                case Status.NoVein: return "No vein beneath the drill";
                case Status.Passive: return "Active";
                case Status.Standby: return "Standby — batch preserved, no Qi draw";
                case Status.RealmLocked: return machine != null && machine.CurrentRecipe && machine.CurrentRecipe.requiredRealm
                    ? $"Requires {machine.CurrentRecipe.requiredRealm.realmName}" : "Recipe locked";
                default: return machine != null && machine.CurrentRecipe == null ? "No recipe selected" : "Ready";
            }
        }

        private void Apply(Status status, bool force)
        {
            bool changed = status != _status;
            _status = status;
            ApplyLamp(status);
            if (changed || force)
                foreach (var m in mechanisms)
                    if (m) m.SetActivity(status);
        }

        private void ApplyLamp(Status status)
        {
            if (_lamp == null) return;
            Color c = status switch
            {
                Status.Running => RunningColor,
                Status.Unpowered => UnpoweredColor,
                Status.OutputFull => OutputFullColor,
                Status.Passive => PassiveColor,
                _ => IdleColor
            };
            float glow = status == Status.Running ? 1.6f + 0.8f * Mathf.Sin(_pulse)
                : status == Status.Unpowered ? 1.4f + 0.6f * Mathf.Sin(_pulse * 2f)
                : status == Status.OutputFull ? 1.2f : 0.5f;
            _lamp.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, c);
            _block.SetColor(ShaderIds.AccentColor, c);
            _block.SetColor(EmissionId, c * glow);
            _lamp.SetPropertyBlock(_block);
        }

        private void BuildLamp()
        {
            // Blender-authored inset sockets replace the floating prototype sphere.
            foreach (var renderer in GetComponentsInChildren<Renderer>())
                if (renderer.enabled && renderer.name.StartsWith("StatusLens")) { _lamp = renderer; return; }
            var existing = transform.Find("StatusLamp");
            if (existing != null) { _lamp = existing.GetComponent<Renderer>(); return; }
        }

        private Bounds ComputeBounds()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            Bounds b = new Bounds(transform.position, Vector3.one);
            bool first = true;
            foreach (var r in renderers)
            {
                if (!r.enabled || r is ParticleSystemRenderer || r.name == "StatusLamp") continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            if (first)
            {
                var col = GetComponentInChildren<Collider>();
                if (col != null) b = col.bounds;
            }
            return b;
        }
    }
}
