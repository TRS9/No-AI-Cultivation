using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>
    /// A Qi power conduit (like a power pole in Satisfactory).
    /// Placed on the build grid. Forms a chain from the player's Qi source
    /// to power machines within its radius.
    ///
    /// connectionRadius: max distance to connect to another conduit (or the source).
    /// machineRadius: max distance to power nearby machines.
    ///
    /// Shows its state in the world: a ground ring marking the machine radius
    /// (green = connected, red = no link to the Qi source) and a beam to whatever it
    /// draws Qi from (the Qi source or the conduit that links it).
    /// </summary>
    public class QiConduit : MonoBehaviour, IFactoryNode, IInteractable, IMachineConnectable, IMachineDataReceiver, IInteractPrompt
    {
        public string InteractPrompt =>
            $"{(machineData != null ? machineData.machineName : "Qi Conduit")} — " +
            (IsConnected
                ? $"Connected, powers machines within {machineRadius:F0} m"
                : $"NOT connected — needs the Qi source or a linked conduit within {connectionRadius:F0} m");

        [Header("Machine Configuration")]
        [SerializeField] [Tooltip("ScriptableObject containing the conduit's name, icon, and build cost.")] private MachineData machineData;

        [Header("Conduit Settings")]
        [SerializeField]
        [Tooltip("Maximum distance to another conduit (or the Qi source) for Qi network chaining.")]
        private float connectionRadius = 12f;
        [SerializeField] [Tooltip("Maximum distance to power nearby machines from this conduit.")] private float machineRadius = 8f;

        private static readonly Color ConnectedRing = new Color(0.35f, 1f, 0.6f, 0.75f);
        private static readonly Color DisconnectedRing = new Color(1f, 0.35f, 0.3f, 0.8f);
        private static readonly Color LinkColor = new Color(0.45f, 0.95f, 1f, 0.7f);

        private LineRenderer _ring;
        private LineRenderer _link;
        private bool _lastConnected;
        private bool _showing;
        private static bool ShowNetwork => GameStateMachine.Phase is GamePhase.Building or GamePhase.SpiritSense;
        private bool _visualsBuilt;
        private float _refreshTimer;
        private Collider _linkCollider;

        /// <summary>Set by QiNetwork. True if this conduit is reachable from the Qi source.</summary>
        public bool IsConnected { get; set; }

        public float ConnectionRadius => connectionRadius;
        public float MachineRadius => machineRadius;

        /// <summary>World point the link beam starts from (top of the pole).</summary>
        public Vector3 LinkPoint
        {
            get
            {
                if (!_linkCollider) _linkCollider = GetComponentInChildren<Collider>();
                var col = _linkCollider;
                float top = col != null ? col.bounds.max.y : transform.position.y + 3f;
                return new Vector3(transform.position.x, top - 0.2f, transform.position.z);
            }
        }

        // --- IMachineConnectable (conduits don't transport items) ---
        public MachineData MachineData => machineData;
        public IItemBuffer InputInventory => null;
        public IItemBuffer OutputInventory => null;

        private void Start()
        {
            QiNetwork.GetOrCreate().RegisterConduit(this);
            BuildVisuals();
            _refreshTimer = Mathf.Repeat(transform.position.x * .113f + transform.position.z * .173f, .3f);
        }

        private void OnDestroy()
        {
            if (Services.Get<QiNetwork>() != null)
                Services.Get<QiNetwork>().UnregisterConduit(this);
        }

        private void OnEnable() => FactoryTicker.Register(this);
        private void OnDisable() => FactoryTicker.Unregister(this);

        public void FactoryTick(float delta)
        {
            _refreshTimer -= delta;
            if (_showing == ShowNetwork && (!ShowNetwork || (_refreshTimer > 0f && _lastConnected == IsConnected))) return;
            _refreshTimer = 0.3f;
            RefreshVisuals();
        }

        public void SetMachineData(MachineData data)
        {
            machineData = data;
        }

        public void Interact(GameObject user)
        {
            MachineInteractedEvent.Publish(this);
        }

        private void BuildVisuals()
        {
            if (_visualsBuilt) return;
            _visualsBuilt = true;
            _ring = RangeRing.CreateCircle(transform, "PowerRange", machineRadius, DisconnectedRing);
            _link = RangeRing.CreateLine(transform, "QiLink", LinkColor, 0.07f);
            _link.enabled = false;
            RefreshVisuals();
        }

        private void RefreshVisuals()
        {
            if (!_visualsBuilt) return;
            _showing = ShowNetwork;
            _ring.enabled = _showing;
            if (!_showing)
            {
                _link.enabled = false;
                return;
            }
            if (_lastConnected != IsConnected) RangeRing.SetColor(_ring, IsConnected ? ConnectedRing : DisconnectedRing);
            _lastConnected = IsConnected;

            var network = Services.Get<QiNetwork>();
            if (IsConnected && network != null && network.TryGetLink(this, out Vector3 target))
            {
                _link.enabled = true;
                _link.SetPosition(0, LinkPoint);
                _link.SetPosition(1, target);
            }
            else
            {
                _link.enabled = false;
            }
        }

        private void OnDrawGizmosSelected()
        {
            // Visualize connection radius (conduit-to-conduit)
            Gizmos.color = IsConnected ? new Color(0.2f, 0.6f, 1f, 0.3f) : new Color(1f, 0.3f, 0.3f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, connectionRadius);

            // Visualize machine radius (powers machines in range)
            Gizmos.color = IsConnected ? new Color(0.2f, 1f, 0.4f, 0.2f) : new Color(0.5f, 0.5f, 0.5f, 0.2f);
            Gizmos.DrawWireSphere(transform.position, machineRadius);
        }
    }
}
