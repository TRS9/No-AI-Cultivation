using CultivationGame.Gameplay;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Gameplay.Building;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Systems
{
    public enum BuildModeState
    {
        Inactive, SelectingMachine, PlacingMachine, PlacingPipeStart, PlacingPipeEnd, Dismantling
    }

    /// <summary>Routes build input to the currently active tool.</summary>
    public class BuildModeController : MonoBehaviour, IPlacementCommands
    {
        string IPlacementCommands.CostText(MachineData machine) => CostText(machine);
        [Header("References")]
        [SerializeField]
        [Tooltip("Reference to the build grid that snaps machine positions and tracks occupied cells.")]
        internal BuildGrid buildGrid;
        [SerializeField]
        [Tooltip("Player inventory used to check and deduct machine build costs.")]
        internal PlayerInventory playerInventory;
        [SerializeField]
        [Tooltip("Layer mask for terrain raycasts to determine valid placement positions.")]
        internal LayerMask terrainLayer;
        [SerializeField]
        [Tooltip("Camera used for placement raycasts; falls back to Camera.main if unassigned.")]
        private Camera buildCamera;

        [Header("Rules")]
        [SerializeField]
        [Tooltip(
            "Layers that block placement when any collider on them intersects the footprint (rocks, the player, enemies, other machines).")]
        internal LayerMask obstructionLayers = ~0;
        [SerializeField] [Tooltip("Steepest terrain angle (degrees) a machine can stand on.")] internal float maxSlopeAngle = 14f;
        [SerializeField] [Tooltip("Largest height difference (m) between footprint corners.")] internal float maxHeightSpread = 0.6f;
        [SerializeField] [Tooltip("Furthest distance from the player a machine can be placed.")] private float maxBuildDistance = 14f;
        [SerializeField]
        [Tooltip("Build distance while the Spirit Sense camera is active (the view is not tied to the body).")]
        private float spiritSenseBuildDistance = 40f;
        [SerializeField]
        [Tooltip("Vertical size of the obstruction check volume above the ground.")]
        internal float obstructionHeight = 2.2f;
        [SerializeField]
        [Tooltip("Fraction of the build cost refunded when a machine is dismantled.")]
        [Range(0f, 1f)]
        internal float dismantleRefund = 1f;

        [Header("Spirit Pipes")]
        [SerializeField] [Tooltip("Longest run a single Spirit Pipe may span.")] internal float maxPipeLength = 24f;
        [SerializeField]
        [Tooltip("The pipe's build cost is paid once per started segment of this length.")]
        internal float pipeCostSegment = 4f;
        [SerializeField]
        [Tooltip("Initial route shape for a newly selected Spirit Pipe. Press R while laying pipes to cycle it.")]
        internal PipeRoutingMode defaultPipeRoutingMode = PipeRoutingMode.Rounded;

        [Header("Ghost Settings")]
        [SerializeField]
        [Tooltip("Material applied to the placement ghost when the current position is valid.")]
        internal Material ghostValidMaterial;
        [SerializeField]
        [Tooltip("Material applied to the placement ghost when the current position is invalid.")]
        internal Material ghostInvalidMaterial;

        [Header("World Grid")]
        [SerializeField]
        [Tooltip("Show a world-aligned placement grid while a machine ghost is active.")]
        private bool showGridOnPlacement = true;

        [Header("Input")]
        [SerializeField]
        [Tooltip("Input action that confirms machine placement (left mouse button).")]
        private InputActionReference placeAction;
        [SerializeField]
        [Tooltip("Input action that cancels the current placement (right mouse button; Escape is routed by the game state manager).")]
        private InputActionReference cancelAction;
        [SerializeField] [Tooltip("Input action that rotates the ghost 90° clockwise (R key).")] private InputActionReference rotateAction;
        [SerializeField] [Tooltip("Input action that removes the machine under the aim point.")] private InputActionReference removeAction;

        [Header("Removal")]
        [SerializeField] [Tooltip("Layer mask used to detect placed machines for removal raycasts.")] private LayerMask machineLayer;

        internal MachineData _selectedMachine;
        internal bool _canPlace;
        internal PlacementBlock _block;
        internal string _blockDetail = "";
        internal bool _lastRaisedValid = true;
        internal PlacementBlock _lastRaisedBlock = PlacementBlock.None;
        internal string _lastRaisedDetail;
        internal int _rotation; // 0, 1, 2, 3 → 0°, 90°, 180°, 270°
        private int _interactableLayerIndex;
        internal Transform _player;
        internal PlayerStats _playerStats;
        private bool _buildModeActive, _hoverPaused;
        private readonly HashSet<string> _hoverPanels = new();
        private readonly MachineHoverVisual _hoverVisual = new();
        public MonoBehaviour HoveredMachine => _hoverVisual.Target;
        public bool CanPlace => _canPlace;
        public PlacementBlock CurrentBlock => _block;
        public string CurrentBlockDetail => _blockDetail;
        public MachineData SelectedMachine => _selectedMachine;
        public int Rotation => _rotation;
        public float MaxPipeLength => EffectivePipeLength;

        private CultivationGame.Data.RealmDefinition PerkRealm => _playerStats != null ? _playerStats.currentRealm : null;
        /// <summary>Longest single run, with the sub-stage pipe-reach perk.</summary>
        internal float EffectivePipeLength => maxPipeLength + (PerkRealm != null ? Mathf.Max(0f, PerkRealm.perkPipeReach) : 0f);
        public float PipeCostSegment => pipeCostSegment;
        private static Vector3 ScreenCenter => new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);

        /// <summary>Build range from the player: wider while the Spirit Sense camera is active.</summary>
        internal float BuildRange => (GameStateMachine.FreeCursorMode ? Mathf.Max(maxBuildDistance, spiritSenseBuildDistance)
            : maxBuildDistance) + (PerkRealm != null ? Mathf.Max(0f, PerkRealm.perkBuildReach) : 0f);

        // ------------------------------------------------------------------ //
        //  Initialization
        // ------------------------------------------------------------------ //


        private MachinePlacer _placer;
        private PipeRouter _pipes;
        private PlacementValidator _validator;
        private BuildCostService _costs;
        private MachinePlacer Placer => _placer ??= new MachinePlacer(this);
        internal PipeRouter Pipes => _pipes ??= new PipeRouter(this);
        internal BuildCostService Costs => _costs ??= new BuildCostService(this);
        private PlacementValidator Validator => _validator ??= new PlacementValidator(this);
        public BuildModeState State { get; internal set; }
        internal BuildModeState SelectionState => _buildModeActive ? BuildModeState.SelectingMachine : BuildModeState.Inactive;
        public bool IsPlacing => State == BuildModeState.PlacingMachine || IsPipeMode;
        public bool IsPipeMode => State is BuildModeState.PlacingPipeStart or BuildModeState.PlacingPipeEnd;
        public IMachineConnectable PipeSource => Pipes.PipeSource;
        public IMachineConnectable PipeHoverTarget => Pipes.PipeHoverTarget;
        public Vector3 GhostPosition => Placer.GhostPosition;
        public PipeRoutingMode CurrentPipeRoutingMode => Pipes.CurrentPipeRoutingMode;
        public string CurrentPipeRoutingModeLabel => Pipes.CurrentPipeRoutingModeLabel;
        public void StartPlacement(MachineData machine) => Placer.StartPlacement(machine);
        public void CancelPlacement() => Placer.CancelPlacement();
        public void ConfirmPlacement(bool keepPlacing = false) => Placer.ConfirmPlacement(keepPlacing);
        public GameObject TryPlaceAt(MachineData machine, Vector3 position, int rotationIndex, Quaternion rotation, bool endPlacement)
            => Placer.TryPlaceAt(machine, position, rotationIndex, rotation, endPlacement);
        public void CyclePipeRoutingMode() => Pipes.CyclePipeRoutingMode();
        public int CostUnitsFor(float length) => Pipes.CostUnitsFor(length);
        public SpiritPipe TryPlacePipe(MachineData pipeData, IMachineConnectable source, IMachineConnectable destination,
            bool endPlacement = false)
            => Pipes.TryPlacePipe(pipeData, source, destination, endPlacement);
        public SpiritPipe TryPlacePipeToOpenEnd(MachineData pipeData, IMachineConnectable source, Vector3 endPoint)
            => Pipes.TryPlacePipeToOpenEnd(pipeData, source, endPoint);
        public void Evaluate(Vector3 snappedGround, MachineData machine, int rotation, out PlacementBlock block, out string detail)
            => Validator.Evaluate(snappedGround, machine, rotation, out block, out detail);
        internal float ConduitConnectionRadius(MachineData machine) => Placer.ConduitConnectionRadius(machine);
        public string DescribeMissingResources(MachineData machine, int units = 1) => Costs.DescribeMissingResources(machine, units);
        public static string CostText(MachineData machine, int units = 1) => BuildCostService.CostText(machine, units);

        private void Rebind(PlayerSpawnedEvent value)
        {
            _player = value.Player ? value.Player.transform : null;
            playerInventory = _player ? _player.GetComponent<PlayerInventory>() : null;
            _playerStats = _player ? _player.GetComponent<PlayerStats>() : null;
        }
        private void Awake()
        {
            Placer.Initialize(showGridOnPlacement);
            _interactableLayerIndex = LayerMask.NameToLayer("Interactable");
            if (_interactableLayerIndex < 0)
            {
                Debug.LogWarning("[BuildModeController] 'Interactable' layer not found — falling back to machineLayer.");
                _interactableLayerIndex = LayerHelper.GetLayerFromMask(machineLayer);
            }
        }

        private void Start()
        {
            ResolvePlayer();
        }

        internal void ResolvePlayer()
        {
            if (PlayerPersistence.Current != null)
                playerInventory = PlayerPersistence.Current.GetComponent<PlayerInventory>();
            if (playerInventory == null) playerInventory = Services.Get<PlayerInventory>();
            if (playerInventory != null)
            {
                _player = playerInventory.transform;
                _playerStats = playerInventory.GetComponent<PlayerStats>();
            }
            else
            {
                var tagged = Services.PlayerObject;
                if (tagged != null) { _player = tagged.transform; _playerStats = tagged.GetComponent<PlayerStats>(); }
            }
        }

        // ------------------------------------------------------------------ //
        //  Input wiring
        // ------------------------------------------------------------------ //

        private void OnEnable()
        {
            Services.Register(this);
            Services.Register<IPlacementCommands>(this);
            EventBus<PlayerSpawnedEvent>.Subscribe(Rebind);
            EventBus<BuildModeToggledEvent>.Subscribe(ReceiveBuildModeToggled);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
            EventBus<PauseStateChangedEvent>.Subscribe(ReceivePauseStateChanged);
            GameStateMachine.Register(HandleEscape);
            if (placeAction != null)
                placeAction.action.performed += OnPlace;
            if (cancelAction != null)
                cancelAction.action.performed += OnCancel;
            if (rotateAction != null)
                rotateAction.action.performed += OnRotate;
            if (removeAction != null)
                removeAction.action.performed += OnRemove;
        }

        private void OnDisable()
        {
            Services.Unregister(this);
            Services.Unregister<IPlacementCommands>(this);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(Rebind);
            EventBus<BuildModeToggledEvent>.Unsubscribe(ReceiveBuildModeToggled);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<PauseStateChangedEvent>.Unsubscribe(ReceivePauseStateChanged);
            _hoverVisual.Clear(); _hoverPanels.Clear(); _buildModeActive = false;
            GameStateMachine.Unregister(HandleEscape);
            if (placeAction != null)
                placeAction.action.performed -= OnPlace;
            if (cancelAction != null)
                cancelAction.action.performed -= OnCancel;
            if (rotateAction != null)
                rotateAction.action.performed -= OnRotate;
            if (removeAction != null)
                removeAction.action.performed -= OnRemove;

            // Clean up ghost if we get disabled mid-placement
            if (IsPlacing) CancelPlacement();
            State = BuildModeState.Inactive;
        }

        // ------------------------------------------------------------------ //
        //  Update loop – move the ghost / pipe preview every frame
        // ------------------------------------------------------------------ //

        private void Update()
        {
            UpdateMachineHover();
            if (!IsPlacing) return;
            if (_hoverPaused || _hoverPanels.Count > 0 || UiPointerGuard.IsBlocked)
            {
                Placer.HideGrid();
                return;
            }
            if (!IsPipeMode && SessionInput.Pressed("Build/Grid") && !GameStateMachine.IsTextInputFocused())
                Placer.TogglePlacementGrid();
            if (IsPipeMode) { Pipes.UpdatePipeMode(); return; }
            Placer.UpdateGhostPosition();
        }

        /// <summary>Where the player is aiming: the mouse when the cursor is free, else the screen centre.</summary>
        internal Ray AimRay(Camera cam)
        {
            // Cursor.lockState is not a reliable signal (in the editor it stays None until the
            // Game view is clicked), so use the explicit mode: Spirit Sense aims with the mouse.
            if (GameStateMachine.FreeCursorMode && SessionInput.HasPointer)
                return cam.ScreenPointToRay(SessionInput.Pointer);
            return cam.ScreenPointToRay(ScreenCenter);
        }

        private Camera _mainCamera;
        internal Camera AimCamera
        {
            get
            {
                if (buildCamera != null) return buildCamera;
                // Null again if the camera was destroyed on a scene change, so this
                // re-resolves rather than holding a dead reference.
                if (_mainCamera == null) _mainCamera = Camera.main;
                return _mainCamera;
            }
        }

        private void ReceiveBuildModeToggled(BuildModeToggledEvent value) => HandleBuildMode(value.IsBuildMode);

        private void HandleBuildMode(bool enabled)
        {
            _buildModeActive = enabled;
            if (!IsPlacing) State = SelectionState;
            if (!enabled) _hoverVisual.Clear();
            if (!enabled && IsPlacing) CancelPlacement();
        }

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => HandleHoverPanel(value.PanelId, value.IsOpen);

        private void HandleHoverPanel(string id, bool open)
        {
            if (open) _hoverPanels.Add(id); else _hoverPanels.Remove(id);
            if (open) _hoverVisual.Clear();
        }

        private void ReceivePauseStateChanged(PauseStateChangedEvent value) => HandleHoverPause(value.IsPaused);

        private void HandleHoverPause(bool paused) { _hoverPaused = paused; if (paused) _hoverVisual.Clear(); }

        private void UpdateMachineHover()
        {
            if (!_buildModeActive || IsPlacing || _hoverPaused || _hoverPanels.Count > 0 || UiPointerGuard.IsBlocked)
            { _hoverVisual.Clear(); return; }
            var cam = AimCamera;
            if (!cam) { _hoverVisual.Clear(); return; }
            if (!_player) ResolvePlayer();
            // Include world blockers so a machine behind a wall cannot be highlighted.
            int mask = Physics.DefaultRaycastLayers & ~(1 << 4);
            MonoBehaviour target = null;
            if (Physics.Raycast(AimRay(cam), out var hit, 500f, mask, QueryTriggerInteraction.Ignore) &&
                (!_player || Vector3.Distance(_player.position, hit.point) <= BuildRange + 4f))
            {
                target = hit.collider.GetComponentInParent<SpiritPipe>();
                if (!target) target = hit.collider.GetComponentInParent<IMachineConnectable>() as MonoBehaviour;
            }
            _hoverVisual.SetTarget(target);
        }

        /// <summary>Escape: step back in the pipe tool, otherwise cancel the placement. Consumes the key.</summary>
        private bool HandleEscape()
        {
            if (!IsPlacing) return false;
            if (IsPipeMode && PipeSource != null) { Pipes.ClearPipeSource(); return true; }
            CancelPlacement();
            return true;
        }
        internal void SetValidity(bool valid, PlacementBlock block, string detail)
        {
            _canPlace = valid;
            _block = block;
            _blockDetail = detail;
            RaiseValidity(valid, block, detail);
        }

        internal void RaiseValidity(bool valid, PlacementBlock block, string detail)
        {
            if (valid == _lastRaisedValid && block == _lastRaisedBlock && detail == _lastRaisedDetail) return;
            _lastRaisedValid = valid; _lastRaisedBlock = block; _lastRaisedDetail = detail;
            PlacementValidityChangedEvent.Publish(valid, block, detail);
        }

        // ------------------------------------------------------------------ //
        //  Input callbacks
        // ------------------------------------------------------------------ //

        private void OnPlace(InputAction.CallbackContext ctx)
        {
            if (GameStateMachine.IsTextInputFocused()) return;
            bool repeat = SessionInput.Held("Build/Repeat");
            if (!UiPointerGuard.IsBlocked && !_hoverPaused && _hoverPanels.Count == 0) ConfirmPlacement(repeat);
        }

        private void OnCancel(InputAction.CallbackContext ctx)
        {
            if (GameStateMachine.IsTextInputFocused()) return;
            HandleEscape();
        }

        private void OnRotate(InputAction.CallbackContext ctx)
        {
            if (GameStateMachine.IsTextInputFocused()) return;
            if (!IsPlacing || _hoverPaused || _hoverPanels.Count > 0 || UiPointerGuard.IsBlocked) return;
            if (IsPipeMode)
            {
                CyclePipeRoutingMode();
                return;
            }
            _rotation = (_rotation + 1) % 4;
        }

        /// <summary>
        /// Removes a placed machine or pipe under the aim point (when not in placement mode).
        /// Frees the grid cells, refunds the cost and stored items, and destroys the machine.
        /// </summary>
        private void OnRemove(InputAction.CallbackContext ctx)
        {
            if (GameStateMachine.IsTextInputFocused()) return;
            if (IsPlacing) return;

            Camera cam = AimCamera;
            if (cam == null) return;

            // Raycast from the aim point — check both Interactable and Machine layers
            int removalMask = machineLayer | (1 << _interactableLayerIndex) | (1 << PhysicsLayers.Machine);
            Ray ray = AimRay(cam);
            if (!Physics.Raycast(ray, out RaycastHit hit, 500f, removalMask, QueryTriggerInteraction.Collide)) return;
            if (_player != null && Vector3.Distance(_player.position, hit.point) > BuildRange + 4f)
            {
                NotificationEvent.Publish("Too far away to dismantle", NotificationKind.Warning);
                return;
            }

            var pipe = hit.collider.GetComponentInParent<SpiritPipe>();
            var connectable = pipe == null ? hit.collider.GetComponentInParent<IMachineConnectable>() : null;
            if (connectable == null && pipe == null) return;
            State = BuildModeState.Dismantling;
            try { Dismantle(connectable, pipe); }
            finally { if (State == BuildModeState.Dismantling) State = SelectionState; }
        }

        private MachineDismantler _dismantler;
        public void Dismantle(IMachineConnectable connectable, SpiritPipe pipe)
            => (_dismantler ??= new MachineDismantler(this)).Dismantle(connectable, pipe);

    }
}
