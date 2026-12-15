using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>
    /// World-space status feedback for a placed machine: a lamp above the machine
    /// whose colour tells the state at a glance (green = running, red = no Qi,
    /// amber = output full, grey = idle / no vein), a slow pulse while working, and a
    /// particle stream while processing. Added automatically by MachineWiring.
    /// </summary>
    public class MachineFeedback : MonoBehaviour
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
        private Material _ownedLampMaterial;
        private bool _statusDirty = true;
        private float _nextPoll;

        private const float StatusPollInterval = 0.25f;

        private void OnDestroy()
        {
            if (_ownedLampMaterial != null) Destroy(_ownedLampMaterial);
        }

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
            BuildParticles();
            Apply(Evaluate(), true);
        }

        private void OnDisable()
        {
            if (_machine != null) _machine.StateChanged -= MarkDirty;
        }

        private void OnEnable()
        {
            if (_machine != null) _machine.StateChanged += MarkDirty;
            _statusDirty = true;
        }

        private void MarkDirty() => _statusDirty = true;

        private void Update()
        {
            // A production machine announces every change that can alter its status,
            // so re-deriving it (a full recipe/inventory scan) only happens on those.
            // The other kinds have no such signal, but their status is a couple of
            // boolean reads, so a slow sample is cheaper than plumbing events.
            if (_machine != null)
            {
                if (_statusDirty) { _statusDirty = false; Apply(Evaluate(), false); }
            }
            else if (Time.time >= _nextPoll)
            {
                _nextPoll = Time.time + StatusPollInterval;
                Apply(Evaluate(), false);
            }

            // Only two statuses animate. The rest hold a constant colour, so writing
            // the property block again every frame would change nothing.
            if (_status != Status.Running && _status != Status.Unpowered) return;
            _pulse += Time.deltaTime * (_status == Status.Running ? 3f : 1f);
            ApplyLamp(_status);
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
                case Status.RealmLocked: return machine != null && machine.CurrentRecipe?.requiredRealm != null
                    ? $"Requires {machine.CurrentRecipe.requiredRealm.realmName}" : "Recipe locked";
                default: return machine != null && machine.CurrentRecipe == null ? "No recipe selected" : "Ready";
            }
        }

        private void Apply(Status status, bool force)
        {
            bool changed = status != _status;
            _status = status;
            ApplyLamp(status);
            if (_particles != null && (changed || force))
            {
                bool run = status == Status.Running && _machine != null;
                if (run && !_particles.isPlaying) _particles.Play();
                else if (!run && _particles.isPlaying) _particles.Stop();
            }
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
            Bounds b = ComputeBounds();
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = "StatusLamp";
            Destroy(lamp.GetComponent<Collider>());
            lamp.transform.SetParent(transform, true);
            lamp.transform.position = new Vector3(b.center.x, b.max.y + 0.25f, b.center.z);
            lamp.transform.localRotation = Quaternion.identity;
            float size = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 0.12f, 0.18f, 0.35f);
            lamp.transform.localScale = Vector3.one * size / Mathf.Max(0.01f, transform.lossyScale.x);
            lamp.layer = gameObject.layer;
            _lamp = lamp.GetComponent<Renderer>();
            _lamp.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null)
            {
                var mat = new Material(shader);
                _ownedLampMaterial = mat;
                mat.EnableKeyword("_EMISSION");
                mat.SetFloat(ShaderIds.Smoothness, 0.7f);
                _lamp.sharedMaterial = mat;
            }
        }

        private void BuildParticles()
        {
            if (_machine == null) return;
            Bounds b = ComputeBounds();
            var go = new GameObject("WorkParticles");
            go.transform.SetParent(transform, true);
            go.transform.position = new Vector3(b.center.x, b.max.y - 0.05f, b.center.z);
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            go.layer = gameObject.layer;
            _particles = go.AddComponent<ParticleSystem>();
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 1.4f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 1f, 0.75f, 0.9f), new Color(1f, 0.85f, 0.5f, 0.9f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;
            main.cullingMode = ParticleSystemCullingMode.Pause;
            var emission = _particles.emission; emission.rateOverTime = 7f;
            var shape = _particles.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12f; shape.radius = Mathf.Max(0.15f, b.extents.x * 0.4f);
            var col = _particles.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = _particles.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = EffectFactory.AdditiveMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ConfigureWorkEffect(b, renderer);
            _particles.Stop();
        }

        private void ConfigureWorkEffect(Bounds bounds, ParticleSystemRenderer renderer)
        {
            var main = _particles.main;
            var shape = _particles.shape;
            var emission = _particles.emission;
            var size = _particles.sizeOverLifetime;
            var noise = _particles.noise;
            var type = _machine.MachineData != null ? _machine.MachineData.machineType : MachineType.None;
            shape.radius = Mathf.Clamp(bounds.extents.x * .2f, .08f, .3f);
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.frequency = .7f;
            noise.strength = .12f;
            noise.scrollSpeed = .25f;

            switch (type)
            {
                case MachineType.Furnace:
                    _particles.gameObject.name = "Furnace_Embers";
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .24f, .035f), new Color(1f, .73f, .18f));
                    main.startSize = new ParticleSystem.MinMaxCurve(.025f, .055f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 1.5f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(.7f, 1.4f);
                    main.gravityModifier = -.035f;
                    emission.rateOverTime = 10f;
                    shape.angle = 9f;
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.lengthScale = 1.3f;
                    renderer.velocityScale = .045f;
                    break;
                case MachineType.Crusher:
                    _particles.gameObject.name = "Crusher_MineralSparks";
                    _particles.transform.position = new Vector3(bounds.center.x, bounds.max.y - .16f, bounds.center.z);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .55f, .19f, .6f), new Color(.68f, .85f, .8f, .55f));
                    main.startSize = new ParticleSystem.MinMaxCurve(.02f, .045f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(.9f, 1.7f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(.2f, .45f);
                    main.gravityModifier = .6f;
                    shape.angle = 65f;
                    emission.rateOverTime = 8f;
                    break;
                case MachineType.Distiller:
                case MachineType.Condenser:
                    _particles.gameObject.name = "Refining_SpiritVapour";
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(.36f, .8f, .85f, .18f), new Color(.65f, .95f, .82f, .25f));
                    main.startSize = new ParticleSystem.MinMaxCurve(.12f, .22f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(.25f, .45f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2f);
                    size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .3f, 1f, 1.4f));
                    emission.rateOverTime = 4f;
                    shape.angle = 16f;
                    noise.strength = .22f;
                    break;
                case MachineType.PillPress:
                    _particles.gameObject.name = "PillPress_JadeMotes";
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(.35f, 1f, .67f, .65f), new Color(1f, .83f, .35f, .7f));
                    main.startSize = new ParticleSystem.MinMaxCurve(.035f, .075f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(.2f, .45f);
                    emission.rateOverTime = 4f;
                    break;
                default:
                    main.startSize = new ParticleSystem.MinMaxCurve(.04f, .08f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(.25f, .6f);
                    break;
            }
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
