using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Manages the Qi power grid. Tracks all QiConduits and machines,
    /// determines which machines are powered (within range of a connected conduit),
    /// and deducts Qi from the player pool each frame.
    ///
    /// Like power lines in Satisfactory: conduits form a chain from the Qi source
    /// outward. Machines near a connected conduit receive power.
    ///
    /// If no QiNetwork exists in the scene, one is created on demand the first
    /// time a machine or conduit registers (GetOrCreate). The Qi source falls
    /// back to the first CraftingStation, then the player, then this transform.
    /// </summary>
    public class QiNetwork : MonoBehaviour
    {
        private static QiNetwork CurrentService => Services.Get<QiNetwork>();


        [Header("Qi Source")]
        [Tooltip("Position of the Qi source (player base / meditation spot). " +
                 "Conduits within range of this point are automatically connected. " +
                 "Falls back to the first CraftingStation, then the player.")]
        [SerializeField] private Transform qiSourcePoint;
        [SerializeField] private float qiSourceRadius = 10f;

        private const float PowerUpdateInterval = 0.25f;

        private readonly List<QiConduit> _conduits = new();
        private readonly List<BaseMachine> _machines = new();
        private readonly HashSet<QiConduit> _connectedConduits = new();
        private readonly Dictionary<QiConduit, QiConduit> _linkParent = new(); // conduit → conduit it draws from (null = the source)
        private readonly QiGridModel _grid = new();
        private readonly List<(Vector3 center, float radiusSq)> _coverage = new();
        private ReadOnlyCollection<BaseMachine> _registeredMachines;

        private bool _networkDirty = true;
        private float _totalDemand;
        private float _powerUpdateTimer;
        private double _charge;
        private double _budget;
        internal double RemainingQi => System.Math.Max(0, _budget - _charge);
        private bool _sourceIsMobile;
        private bool _playerHasQi = true;

        // --- Public API ---
        public float TotalDemand => _totalDemand;
        public Vector3 SourcePosition => qiSourcePoint != null ? qiSourcePoint.position : transform.position;
        public float SourceRadius => qiSourceRadius;
        /// <summary>World point conduit beams attach to at the Qi source.</summary>
        public Vector3 SourceLinkPoint
        {
            get
            {
                var p = SourcePosition;
                var col = qiSourcePoint != null ? qiSourcePoint.GetComponentInChildren<Collider>() : null;
                return new Vector3(p.x, col != null ? col.bounds.max.y + 0.3f : p.y + 2.2f, p.z);
            }
        }

        /// <summary>Would a conduit at this position link to the source or a connected conduit?</summary>
        public bool WouldConduitConnect(Vector3 position, float connectionRadius)
        {
            if ((position - SourcePosition).sqrMagnitude <= qiSourceRadius * qiSourceRadius) return true;
            float r2 = connectionRadius * connectionRadius;
            foreach (var c in _connectedConduits)
                if (c != null && (c.transform.position - position).sqrMagnitude <= r2) return true;
            return false;
        }

        /// <summary>Is this world position inside the machine radius of a connected conduit?</summary>
        public void PrepareForSave() => RefreshPower(0);

        public bool IsPositionPowered(Vector3 position)
        {
            foreach (var c in _connectedConduits)
            {
                if (c == null) continue;
                float r2 = c.MachineRadius * c.MachineRadius;
                if ((c.transform.position - position).sqrMagnitude <= r2) return true;
            }
            return false;
        }

        /// <summary>The point a connected conduit draws its Qi from (source or parent conduit).</summary>
        public bool TryGetLink(QiConduit conduit, out Vector3 point)
        {
            point = default;
            if (conduit == null || !_connectedConduits.Contains(conduit)) return false;
            if (_linkParent.TryGetValue(conduit, out var parent) && parent != null)
            {
                point = parent.LinkPoint;
                return true;
            }
            point = SourceLinkPoint;
            return true;
        }
        public int ConnectedConduitCount => _connectedConduits.Count;
        public ReadOnlyCollection<BaseMachine> RegisteredMachines =>
            _registeredMachines ??= _machines.AsReadOnly();

        /// <summary>
        /// Returns the active QiNetwork, creating one at runtime if no scene object
        /// provides it. Keeps machines functional in scenes without manual setup.
        /// </summary>
        public static QiNetwork GetOrCreate()
        {
            if (CurrentService != null) return CurrentService;

            var go = new GameObject("QiNetwork (Runtime)");
            return go.AddComponent<QiNetwork>();
        }

        private void Awake()
        {
            if (CurrentService != null && CurrentService != this)
            {
                Destroy(gameObject);
                return;
            }
            Services.Register(this);
            FactoryTicker.Ensure();

            ResolveQiSource();
        }

        private void OnEnable()
        {
            EventBus<QiChangedEvent>.Subscribe(ReceiveQiChanged);
        }

        private void OnDisable()
        {
            EventBus<QiChangedEvent>.Unsubscribe(ReceiveQiChanged);
        }

        private void OnDestroy()
        {
            if (CurrentService == this)
                Services.Unregister(this);
        }

        private void ReceiveQiChanged(QiChangedEvent value) => HandleQiChanged(value.Current, value.Max);

        private void HandleQiChanged(double current, double max)
        {
            bool hasQi = current > 0.0;
            if (hasQi != _playerHasQi)
            {
                _playerHasQi = hasQi;
                _networkDirty = true; // re-evaluate power immediately
            }
        }

        private void ResolveQiSource()
        {
            if (qiSourcePoint != null) return;

            var station = SceneRegistry<CraftingStation>.First;
            if (station != null)
            {
                qiSourcePoint = station.transform;
                return;
            }

            var player = Services.PlayerObject;
            if (player != null)
            {
                qiSourcePoint = player.transform;
                _sourceIsMobile = true;
            }
        }

        internal void BeginStep(float delta)
        {
            _charge = 0;
            var vitals = Services.Get<CultivationGame.Gameplay.IPlayerVitals>();
            _budget = vitals == null ? 0 : vitals.currentQi;
            if (vitals != null) HandleQiChanged(_budget, vitals.MaxQi);
            RefreshPower(delta);
        }

        // Placement previews need updated coverage in the frame that a conduit was built.
        // Never bill here. Work is accounted for only by the simulation clock.
        internal void RefreshIfDirty()
        {
            if (_networkDirty) RefreshPower(0);
        }

        private void RefreshPower(float delta)
        {
            _powerUpdateTimer -= delta;
            bool powerTick = _powerUpdateTimer <= 0f;

            bool rebuilt = false;
            if (_networkDirty || (powerTick && _sourceIsMobile))
            {
                RebuildConnectivity();
                _networkDirty = false;
                rebuilt = true;
            }

            if (powerTick || rebuilt)
            {
                _powerUpdateTimer = PowerUpdateInterval;
                UpdatePowerState();
            }
        }

        // ------------------------------------------------------------------ //
        //  Registration
        // ------------------------------------------------------------------ //

        public void RegisterConduit(QiConduit conduit)
        {
            if (!_conduits.Contains(conduit))
            {
                _conduits.Add(conduit);
                _networkDirty = true;
            }
        }

        public void UnregisterConduit(QiConduit conduit)
        {
            if (_conduits.Remove(conduit))
            {
                _connectedConduits.Remove(conduit);
                _networkDirty = true;
            }
        }

        public void RegisterMachine(BaseMachine machine)
        {
            if (!_machines.Contains(machine))
            {
                _machines.Add(machine);
                _networkDirty = true;
            }
        }

        public void UnregisterMachine(BaseMachine machine)
        {
            _machines.Remove(machine);
        }

        /// <summary>Call when a conduit is placed or removed to trigger connectivity rebuild.</summary>
        public void SetDirty()
        {
            _networkDirty = true;
        }

        // ------------------------------------------------------------------ //
        //  Connectivity (BFS from Qi source)
        // ------------------------------------------------------------------ //

        /// <summary>
        /// BFS/flood-fill from the Qi source position through conduits.
        /// A conduit is "connected" if it's within range of the source OR
        /// within connectionRadius of another connected conduit.
        /// </summary>
        private void RebuildConnectivity()
        {
            _connectedConduits.Clear();
            _coverage.Clear();
            _linkParent.Clear();

            Vector3 sourcePos = qiSourcePoint != null
                ? qiSourcePoint.position
                : transform.position;

            _conduits.RemoveAll(c => c == null);
            for (int i = 0; i < _conduits.Count; i++)
                _grid.Set(i, _conduits[i].transform.position, _conduits[i].ConnectionRadius);

            _grid.Connect(_conduits.Count, sourcePos, qiSourceRadius);
            for (int i = 0; i < _conduits.Count; i++)
            {
                var conduit = _conduits[i];
                conduit.IsConnected = _grid.Connected(i);
                if (!conduit.IsConnected) continue;
                _connectedConduits.Add(conduit);
                _coverage.Add((conduit.transform.position, conduit.MachineRadius * conduit.MachineRadius));
                int parent = _grid.Link(i);
                _linkParent[conduit] = parent < 0 ? null : _conduits[parent];
            }
        }

        // ------------------------------------------------------------------ //
        //  Power state
        // ------------------------------------------------------------------ //

        /// <summary>
        /// A machine is powered if it's within machineRadius of any connected conduit.
        /// </summary>
        private void UpdatePowerState()
        {
            for (int i = _machines.Count - 1; i >= 0; i--)
            {
                if (_machines[i] == null)
                {
                    _machines.RemoveAt(i);
                    continue;
                }

                _machines[i].IsPowered = IsMachinePowered(_machines[i]);
            }
        }

        private bool IsMachinePowered(BaseMachine machine)
        {
            // Machines with 0 qiConsumptionRate are always powered (passive machines)
            if (machine.MachineData != null && machine.MachineData.qiConsumptionRate <= 0f)
                return true;

            // Power is cut for consuming machines when the player has no Qi left.
            if (!_playerHasQi)
                return false;

            Vector3 machinePos = machine.transform.position;
            // Never cross the engine boundary once for each machine/conduit pair.
            for (int i = 0; i < _coverage.Count; i++)
            {
                var cell = _coverage[i];
                if ((machinePos - cell.center).sqrMagnitude <= cell.radiusSq) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ //
        //  Qi consumption
        // ------------------------------------------------------------------ //

        // A complete batch may fit inside one step. Charge only the time it worked,
        // including a partial last step, independently of the connectivity refresh.
        internal void RecordWork(double cost)
        {
            if (cost > 0) _charge += cost;
        }

        internal void EndStep(float delta)
        {
            float demand = delta > 0 ? (float)(_charge / delta) : 0;
            if (_charge > 0) AddQiEvent.Publish(-_charge);

            // Publish every change, including the drop back to zero: skipping that
            // left the dashboard showing the last non-zero demand after the factory
            // went idle.
            if (!Mathf.Approximately(demand, _totalDemand))
            {
                _totalDemand = demand;
                QiNetworkChangedEvent.Publish(_totalDemand, 0f);
            }
        }
    }
}
