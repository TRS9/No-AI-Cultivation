using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Spirit Pipe: a laid run between the output of one machine and the input of
    /// another (Satisfactory-style: pick the source, then the destination). Periodically
    /// transfers items from source output to destination input. Works with any
    /// IMachineConnectable (BaseMachine, StorageContainer, ResourceExtractor).
    /// Geometry is rebuilt by <see cref="SpiritPipeVisual"/> whenever the pipe connects,
    /// so a loaded pipe looks the same as a freshly built one.
    ///
    /// A pipe is itself an <see cref="IMachineConnectable"/>, so runs chain end to end and
    /// carry items further than one run may span — no chest needed as a relay. A run may
    /// also be laid to an open end and extended later. Chaining is strictly one in, one out
    /// (splitting and merging stay the Splitter's and Merger's job): the upstream pipe hands
    /// its cargo to the downstream pipe's transit buffer, which that pipe then empties.
    /// </summary>
    public class SpiritPipe : MonoBehaviour, IInteractable, IMachineDataReceiver, IInteractPrompt, IMachineConnectable
    {
        public string InteractPrompt
        {
            get
            {
                if (_source == null) return "Spirit Pipe — not connected (X to dismantle)";
                string src = EndpointName(_source);
                string filter = filterItem != null ? $" · filter: {filterItem.DisplayName}" : "";
                if (IsOpenEnded)
                    return $"Spirit Pipe — {src} → open end · {SpiritPipeRoute.ModeLabel(routingMode)}{filter} · lay the next pipe from here (X to dismantle)";
                string dst = EndpointName(_destination);
                string flow = DescribeFlow();
                int held = Transit.TotalCount();
                return $"Spirit Pipe — {src} → {dst} · {SpiritPipeRoute.ModeLabel(routingMode)}{filter} · {flow}" + (held > 0 ? $" ({held} inside)" : "");
            }
        }

        [Header("Machine Identity")]
        [SerializeField] private MachineData machineData;

        [Header("Transport Settings")]
        [SerializeField] private float transferInterval = 1f;
        [SerializeField] private int itemsPerTransfer = 1;

        [Tooltip("Items a pipe can hold while relaying to the next pipe. Small on purpose: a pipe carries, it does not store.")]
        [SerializeField, Min(1)] private int transitCapacity = 8;

        [Header("Routing")]
        [Tooltip("Shape used when this run is laid or restored. Existing saves default to rounded bends.")]
        [SerializeField] private PipeRoutingMode routingMode = PipeRoutingMode.Rounded;

        [Header("Filter (optional)")]
        [Tooltip("If set, only this item type is transported. Leave null for any item.")]
        [SerializeField] private ItemData filterItem;

        private IMachineConnectable _source;
        private IMachineConnectable _destination;
        private MachineInventory _transit;
        private bool _openEnded;
        private Vector3 _openEndPoint;
        private float _transferTimer;
        private bool _isConnected;
        private int _costUnits = 1;
        private int _recentTransfers;
        private float _flowTimer;
        private string _lastItemName = "";
        private SpiritPipeVisual _visual;
        private Vector3 sourcePosition, destinationPosition;
        private Quaternion sourceRotation, destinationRotation;
        private float layoutCheck;

        private static readonly List<SpiritPipe> Registry = new();

        /// <summary>
        /// Every live pipe. The placement tool tests candidate runs against this each
        /// frame, which a scene-wide search could not sustain. Entries are added and
        /// removed with the component, so unloading a scene drains it.
        /// </summary>
        public static IReadOnlyList<SpiritPipe> All => Registry;

        internal static uint LayoutVersion { get; private set; }
        internal static void InvalidateLayout() => LayoutVersion++;

        private void OnEnable() { Registry.Add(this); InvalidateLayout(); }
        private void OnDisable() { Registry.Remove(this); InvalidateLayout(); }

        // --- Public API ---
        public MachineData MachineData => machineData;
        public IMachineConnectable Source => _source;
        public IMachineConnectable Destination => _destination;
        public bool IsConnected => _isConnected;

        /// <summary>
        /// Cargo inside this run. Only a chained pipe uses it: the upstream pipe delivers
        /// here and this pipe empties it onward, which is what keeps a chain one-directional.
        /// A pipe between two machines passes items straight through and never fills it.
        /// </summary>
        public IItemBuffer Transit => _transit ??= new MachineInventory(Mathf.Max(1, transitCapacity));
        IItemBuffer IMachineConnectable.InputInventory => Transit;
        IItemBuffer IMachineConnectable.OutputInventory => Transit;

        /// <summary>A laid run whose far end hangs free, waiting for the next pipe or a machine.</summary>
        public bool IsOpenEnded => _openEnded && _source != null;
        public Vector3 OpenEndPoint => _openEndPoint;
        /// <summary>The pipe feeding this one, if this run is part of a chain.</summary>
        public SpiritPipe UpstreamPipe => _source as SpiritPipe;
        /// <summary>The pipe this one hands its cargo to, if any.</summary>
        public SpiritPipe DownstreamPipe => _destination as SpiritPipe;
        public ItemData FilterItem => filterItem;
        public string ConnectionSummary => $"{EndpointName(_source)} → {(IsOpenEnded ? "Open end" : EndpointName(_destination))}";
        public string FlowStatus => !_isConnected
            ? (IsOpenEnded ? "Open end — extend this pipe to a destination" : "Not connected")
            : DescribeFlow();
        /// <summary>How many times the build cost was paid for this run (1 per started cost segment).</summary>
        public int CostUnits => Mathf.Max(1, _costUnits);
        public float Length => _visual != null && _visual.IsLaidOut ? _visual.Length : 0f;
        public PipeRoutingMode RoutingMode => routingMode;

        private void Update()
        {
            // An open-ended run still tracks its source machine, so the geometry follows a
            // machine that is moved; it simply carries nothing until the chain is finished.
            if (!_isConnected) { if (IsOpenEnded) FollowOpenEndLayout(); return; }

            // Restored/repositioned machines retain their fitted connections.
            layoutCheck -= Time.deltaTime;
            if (layoutCheck <= 0)
            {
                layoutCheck = .2f;
                var sm = _source as MonoBehaviour; var dm = _destination as MonoBehaviour;
                if (!sm) { Disconnect(); return; }
                if (!dm) { OpenEnd(_openEnded ? _openEndPoint : transform.position); return; }
                if (sm.transform.position != sourcePosition || dm.transform.position != destinationPosition ||
                    sm.transform.rotation != sourceRotation || dm.transform.rotation != destinationRotation)
                {
                    _visual?.Layout(sm, dm, routingMode);
                    RememberLayout(sm, dm);
                }
            }

            _flowTimer -= Time.deltaTime;
            if (_flowTimer <= 0f) { _flowTimer = 4f; _recentTransfers = 0; }

            _transferTimer += Time.deltaTime;
            if (_transferTimer >= transferInterval)
            {
                _transferTimer = 0f;
                TransferItems();
            }
        }

        /// <summary>
        /// Connect this pipe between two machines. Called on placement and when loading
        /// from save; lays out the pipe geometry between the two machines.
        /// </summary>
        public void Connect(IMachineConnectable source, IMachineConnectable destination)
        {
            _source = source;
            _destination = destination;
            _openEnded = false;
            _isConnected = source != null && destination != null
                        && SourceBuffer != null
                        && destination.InputInventory != null
                        && !ReferenceEquals(SourceBuffer, destination.InputInventory);
            InvalidateLayout();

            if (_isConnected)
            {
                var sm = source as MonoBehaviour;
                var dm = destination as MonoBehaviour;
                if (sm != null && dm != null)
                {
                    _visual ??= GetComponent<SpiritPipeVisual>() ?? gameObject.AddComponent<SpiritPipeVisual>();
                    _visual.Layout(sm, dm, routingMode);
                    RememberLayout(sm, dm);
                }
                GameDataEvents.RaisePipeConnected(this, sm, dm);
            }
        }

        /// <summary>
        /// Lays this run from its source to a free-standing end. The run carries nothing
        /// until the end is continued by another pipe or terminated at a machine — items
        /// would otherwise pour out of an unfinished pipe.
        /// </summary>
        public void OpenEnd(IMachineConnectable source, Vector3 endPoint)
        {
            _source = source;
            OpenEnd(endPoint);
        }

        public void OpenEnd(Vector3 endPoint)
        {
            _destination = null;
            _isConnected = false;
            _openEnded = _source != null;
            _openEndPoint = endPoint;
            InvalidateLayout();
            if (_source is MonoBehaviour sm && sm != null)
            {
                _visual ??= GetComponent<SpiritPipeVisual>() ?? gameObject.AddComponent<SpiritPipeVisual>();
                _visual.LayoutToPoint(sm, endPoint, routingMode);
                RememberLayout(sm, sm);
            }
        }

        /// <summary>Frees this run's far end in place — the run it fed is gone, so it can be continued again.</summary>
        public void OpenEndHere()
        {
            var visual = _visual ??= GetComponent<SpiritPipeVisual>();
            OpenEnd(visual != null && visual.IsLaidOut ? visual.PointB : transform.position);
        }

        public void SetRoutingMode(PipeRoutingMode mode)
        {
            routingMode = mode;
            if (_visual == null || _source is not MonoBehaviour source) return;
            if (_destination is MonoBehaviour destination)
                _visual.Layout(source, destination, routingMode);
            else if (_openEnded)
                _visual.LayoutToPoint(source, _openEndPoint, routingMode);
        }

        private void FollowOpenEndLayout()
        {
            layoutCheck -= Time.deltaTime;
            if (layoutCheck > 0) return;
            layoutCheck = .2f;
            var sm = _source as MonoBehaviour;
            if (!sm) { Disconnect(); return; }
            if (sm.transform.position == sourcePosition && sm.transform.rotation == sourceRotation) return;
            _visual?.LayoutToPoint(sm, _openEndPoint, routingMode);
            RememberLayout(sm, sm);
        }

        public void Disconnect()
        {
            _openEnded = false;
            var oldSource = _source as MonoBehaviour;
            _source = null;
            _destination = null;
            _isConnected = false;
            InvalidateLayout();

            if (oldSource != null)
                GameDataEvents.RaisePipeDisconnected(this);
        }

        private void RememberLayout(MonoBehaviour source, MonoBehaviour destination)
        {
            sourcePosition=source.transform.position;destinationPosition=destination.transform.position;
            sourceRotation=source.transform.rotation;destinationRotation=destination.transform.rotation;
        }

        public void SetFilter(ItemData item)
        {
            filterItem = item;
        }

        public void SetMachineData(MachineData data)
        {
            machineData = data;
        }

        public void SetCostUnits(int units)
        {
            _costUnits = Mathf.Max(1, units);
        }

        public void Interact(GameObject user)
        {
            GameDataEvents.RaiseMachineInteracted(this);
        }

        private void TransferItems()
        {
            if (_source == null || _destination == null) return;

            // Self-heal: if either endpoint machine was destroyed (removed by the
            // player), its C# inventory object would otherwise keep accepting items
            // into the void. Disconnect instead of transferring into a ghost buffer.
            if ((_source as MonoBehaviour) == null || (_destination as MonoBehaviour) == null)
            {
                Disconnect();
                return;
            }

            var sourceOutput = SourceBuffer;
            var destInput = _destination.InputInventory;

            if (sourceOutput == null || destInput == null) return;

            for (int i = 0; i < itemsPerTransfer; i++)
            {
                if (_source is Splitter splitter && !splitter.IsOutputTurn(this)) return;
                var itemToTransfer = FindTransferableItem();
                if (itemToTransfer == null) return;

                int removed = sourceOutput.TryRemove(itemToTransfer, 1);
                if (removed > 0)
                {
                    int accepted = destInput.TryAdd(itemToTransfer, removed);
                    if (accepted < removed)
                        sourceOutput.TryAdd(itemToTransfer, removed - accepted);
                    if (accepted == 0) return;
                    if (_source is Splitter routedSource) routedSource.RecordOutput(this);
                    _recentTransfers++;
                    _lastItemName = itemToTransfer.DisplayName;
                    _visual?.Pulse();
                }
            }
        }

        /// <summary>
        /// Where this run draws from. Fed by a machine it takes straight from that machine's
        /// output; fed by another pipe it takes from its OWN transit, because that is where
        /// the upstream pipe delivered. Keeping both halves on the same buffer is what makes
        /// a chain move items one way only, with no path back upstream.
        /// </summary>
        private IItemBuffer SourceBuffer => _source is SpiritPipe ? Transit
                                          : _source != null ? _source.OutputInventory : null;

        /// <summary>Checks availability without moving items or advancing routing priority.</summary>
        internal ItemData FindTransferableItem()
        {
            if (!_isConnected || (_source as MonoBehaviour) == null || (_destination as MonoBehaviour) == null)
                return null;
            var source = SourceBuffer;
            var destination = _destination.InputInventory;
            if (source == null || destination == null || ReferenceEquals(source, destination)) return null;
            if (filterItem != null)
                return source.HasItem(filterItem) && Accepts(filterItem, destination) ? filterItem : null;

            // A blocked first stack must not stall other deliverable items.
            foreach (var entry in source.Items)
                if (entry.Key != null && entry.Value > 0 && Accepts(entry.Key, destination)) return entry.Key;
            return null;
        }

        private bool Accepts(ItemData item, IItemBuffer destination) =>
            destination.HasSpaceFor(item) && AcceptsAtDestination(item);

        // Check the destination of the whole run, so unwanted items cannot clog
        // intermediate pipe buffers before the last segment reaches a machine.
        private bool AcceptsAtDestination(ItemData item)
        {
            IMachineConnectable endpoint = _destination;
            for (int depth = 0; depth < 512; depth++)
            {
                if (endpoint is not SpiritPipe pipe)
                {
                    if (endpoint is BaseMachine machine)
                        return machine.CanReceiveAutomatically(item);
                    return endpoint != null && (endpoint is not ItemBarrel barrel || barrel.AcceptsItem(item));
                }
                if (!pipe.IsConnected || (pipe.FilterItem != null && pipe.FilterItem != item)) return false;
                endpoint = pipe.Destination;
            }
            return false; // Invalid cyclic plumbing must never consume source stock.
        }

        private string DescribeFlow()
        {
            if (SourceBuffer == null || SourceBuffer.TotalCount() == 0) return "waiting for items";
            if (filterItem != null && !SourceBuffer.HasItem(filterItem)) return $"waiting for {filterItem.DisplayName}";
            if (FindTransferableItem() == null) return "blocked — check destination recipe, filter or space";
            return _recentTransfers > 0 ? $"carrying {_lastItemName}" : "ready to transfer";
        }

        private static string EndpointName(IMachineConnectable endpoint)
        {
            if (endpoint == null) return "?";
            if (endpoint is SpiritPipe) return "pipe";
            return endpoint.MachineData != null ? endpoint.MachineData.machineName : "?";
        }

        /// <summary>
        /// Walks the chain downstream from <paramref name="start"/>. Used to keep a run from
        /// being laid back into its own chain, which would loop items forever.
        /// </summary>
        public static bool FeedsInto(IMachineConnectable start, IMachineConnectable target)
        {
            var pipe = start as SpiritPipe;
            for (int guard = 0; pipe != null && guard < 512; guard++)
            {
                if (ReferenceEquals(pipe, target)) return true;
                pipe = pipe.DownstreamPipe;
            }
            return false;
        }

        private void OnDestroy()
        {
            Disconnect();
        }
    }
}
