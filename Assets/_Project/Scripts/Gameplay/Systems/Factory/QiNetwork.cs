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
        private static QiNetwork _instance;

        /// <summary>Live instance, or null once destroyed. A plain auto-property here is unsafe:
        /// callers use Instance?.Foo(), and ?. is reference equality, so a torn-down object
        /// from the previous scene would still be called. See CraftingSystem.</summary>
        public static QiNetwork Instance => _instance != null ? _instance : null;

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
        private readonly Queue<QiConduit> _connectivityQueue = new();
        private ReadOnlyCollection<BaseMachine> _registeredMachines;

        private bool _networkDirty = true;
        private float _totalDemand;
        private float _powerUpdateTimer;
        private float _sinceLastDrain;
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
            if (_instance != null) return _instance;

            var existing = FindFirstObjectByType<QiNetwork>();
            if (existing != null)
            {
                _instance = existing;
                return existing;
            }

            var go = new GameObject("QiNetwork (Runtime)");
            return go.AddComponent<QiNetwork>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;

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
            if (_instance == this)
                _instance = null;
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

            var station = FindFirstObjectByType<CraftingStation>();
            if (station != null)
            {
                qiSourcePoint = station.transform;
                return;
            }

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                qiSourcePoint = player.transform;
                _sourceIsMobile = true;
            }
        }

        private void LateUpdate()
        {
            _sinceLastDrain += Time.deltaTime;
            _powerUpdateTimer -= Time.deltaTime;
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
                // Drain on the same cadence as the power state it depends on. Billing
                // the accumulated interval keeps the total identical to per-frame
                // deduction without broadcasting qi changes 60 times a second.
                ConsumeQi(_sinceLastDrain);
                _sinceLastDrain = 0f;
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
            _linkParent.Clear();

            Vector3 sourcePos = qiSourcePoint != null
                ? qiSourcePoint.position
                : transform.position;

            // Seed: conduits within range of the Qi source
            var queue = _connectivityQueue;
            queue.Clear();
            float sourceRadiusSq = qiSourceRadius * qiSourceRadius;
            foreach (var conduit in _conduits)
            {
                if (conduit == null) continue;
                if ((conduit.transform.position - sourcePos).sqrMagnitude <= sourceRadiusSq)
                {
                    _connectedConduits.Add(conduit);
                    _linkParent[conduit] = null;
                    queue.Enqueue(conduit);
                }
            }

            // BFS: spread connectivity through conduit chain
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                float connectRadiusSq = current.ConnectionRadius * current.ConnectionRadius;
                foreach (var other in _conduits)
                {
                    if (other == null || _connectedConduits.Contains(other)) continue;

                    float distSq = (current.transform.position - other.transform.position).sqrMagnitude;
                    if (distSq <= connectRadiusSq)
                    {
                        _connectedConduits.Add(other);
                        _linkParent[other] = current;
                        queue.Enqueue(other);
                    }
                }
            }

            // Update conduit connected state
            _conduits.RemoveAll(c => c == null);
            foreach (var conduit in _conduits)
                conduit.IsConnected = _connectedConduits.Contains(conduit);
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
            foreach (var conduit in _connectedConduits)
            {
                float radiusSq = conduit.MachineRadius * conduit.MachineRadius;
                if ((machinePos - conduit.transform.position).sqrMagnitude <= radiusSq)
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ //
        //  Qi consumption
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Sum up Qi demand from all active, powered machines and deduct from player.
        /// When the player runs dry, HandleQiChanged flips _playerHasQi and the next
        /// power update stalls all consuming machines.
        /// </summary>
        /// <param name="elapsed">Seconds of production to bill for.</param>
        private void ConsumeQi(float elapsed)
        {
            float demand = 0f;

            foreach (var machine in _machines)
            {
                if (machine == null || !machine.IsPowered || machine.IsStandby) continue;
                if (!machine.IsProcessing) continue;
                if (machine.IsWaitingForOutput) continue;
                if (machine.MachineData == null) continue;

                demand += machine.MachineData.qiConsumptionRate;
            }

            // Deduct Qi from the player via the existing AddQi event (negative value).
            // PlayerStats clamps at 0 — it can never go negative.
            if (demand > 0f && elapsed > 0f)
                AddQiEvent.Publish(-demand * elapsed);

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
