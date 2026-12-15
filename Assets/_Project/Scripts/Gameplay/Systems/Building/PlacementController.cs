using CultivationGame.UI;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Manages the ghost-build placement flow:
    ///   1. Player selects a machine from the Build Menu → StartPlacement()
    ///   2. A semi-transparent ghost follows the aim point (screen centre in third
    ///      person, the mouse cursor in Spirit Sense), snapped to the grid
    ///   3. Left-click confirms placement; right-click / Escape cancels
    ///   4. R key rotates the ghost in 90° steps
    /// Validity is evaluated every frame with an explicit reason (grid, obstruction,
    /// slope, range, realm, resources) that the HUD displays, plus a non-blocking
    /// power note (will this spot have Qi?).
    ///
    /// Spirit Pipes use a separate tool: select the pipe, click the source machine,
    /// a preview run follows the aim, click the destination machine. Pipes are
    /// charged per length and never occupy grid cells.
    ///
    /// Also handles machine removal (refunding the build cost and stored items).
    /// </summary>
    public class PlacementController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] [Tooltip("Reference to the build grid that snaps machine positions and tracks occupied cells.")] private BuildGrid buildGrid;
        [SerializeField] [Tooltip("Player inventory used to check and deduct machine build costs.")] private PlayerInventory playerInventory;
        [SerializeField] [Tooltip("Layer mask for terrain raycasts to determine valid placement positions.")] private LayerMask terrainLayer;
        [SerializeField] [Tooltip("Camera used for placement raycasts; falls back to Camera.main if unassigned.")] private Camera buildCamera;

        [Header("Rules")]
        [SerializeField] [Tooltip("Layers that block placement when any collider on them intersects the footprint (rocks, the player, enemies, other machines).")]
        private LayerMask obstructionLayers = ~0;
        [SerializeField] [Tooltip("Steepest terrain angle (degrees) a machine can stand on.")] private float maxSlopeAngle = 14f;
        [SerializeField] [Tooltip("Largest height difference (m) between footprint corners.")] private float maxHeightSpread = 0.6f;
        [SerializeField] [Tooltip("Furthest distance from the player a machine can be placed.")] private float maxBuildDistance = 14f;
        [SerializeField] [Tooltip("Build distance while the Spirit Sense camera is active (the view is not tied to the body).")] private float spiritSenseBuildDistance = 40f;
        [SerializeField] [Tooltip("Vertical size of the obstruction check volume above the ground.")] private float obstructionHeight = 2.2f;
        [SerializeField] [Tooltip("Fraction of the build cost refunded when a machine is dismantled.")] [Range(0f, 1f)] private float dismantleRefund = 1f;

        [Header("Spirit Pipes")]
        [SerializeField] [Tooltip("Longest run a single Spirit Pipe may span.")] private float maxPipeLength = 24f;
        [SerializeField] [Tooltip("The pipe's build cost is paid once per started segment of this length.")] private float pipeCostSegment = 4f;
        [SerializeField] [Tooltip("Initial route shape for a newly selected Spirit Pipe. Press R while laying pipes to cycle it.")] private PipeRoutingMode defaultPipeRoutingMode = PipeRoutingMode.Rounded;

        [Header("Ghost Settings")]
        [SerializeField] [Tooltip("Material applied to the placement ghost when the current position is valid.")] private Material ghostValidMaterial;
        [SerializeField] [Tooltip("Material applied to the placement ghost when the current position is invalid.")] private Material ghostInvalidMaterial;

        [Header("World Grid")]
        [SerializeField] [Tooltip("Show a world-aligned placement grid while a machine ghost is active.")] private bool showGridOnPlacement = true;

        [Header("Input")]
        [SerializeField] [Tooltip("Input action that confirms machine placement (left mouse button).")] private InputActionReference placeAction;
        [SerializeField] [Tooltip("Input action that cancels the current placement (right mouse button; Escape is routed by the game state manager).")] private InputActionReference cancelAction;
        [SerializeField] [Tooltip("Input action that rotates the ghost 90° clockwise (R key).")] private InputActionReference rotateAction;
        [SerializeField] [Tooltip("Input action that removes the machine under the aim point.")] private InputActionReference removeAction;

        [Header("Removal")]
        [SerializeField] [Tooltip("Layer mask used to detect placed machines for removal raycasts.")] private LayerMask machineLayer;

        private static readonly Color HoverTint = new Color(0.55f, 1f, 0.8f);
        private static readonly Color SourceTint = new Color(0.45f, 0.75f, 1f);
        private static readonly Color ConduitRingGood = new Color(0.35f, 1f, 0.6f, 0.75f);
        private static readonly Color ConduitRingBad = new Color(1f, 0.35f, 0.3f, 0.8f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MachineData _selectedMachine;
        private GameObject _ghostInstance;
        private Renderer[] _ghostRenderers;
        private Material[][] _cachedMaterialArrays;
        private LineRenderer _ghostRing;
        private bool _isPlacing;
        private bool _canPlace;
        private PlacementBlock _block;
        private string _blockDetail = "";
        private bool _lastRaisedValid = true;
        private PlacementBlock _lastRaisedBlock = PlacementBlock.None;
        private string _lastRaisedDetail;
        private int _rotation; // 0, 1, 2, 3 → 0°, 90°, 180°, 270°
        private int _interactableLayerIndex;
        private float _pivotYOffset; // distance from pivot to bottom of mesh
        private Material _lastGhostMaterial;
        private Transform _player;
        private PlayerStats _playerStats;
        private readonly Collider[] _overlapBuffer = new Collider[24];
        private readonly StringBuilder _sb = new StringBuilder();
        private readonly HashSet<ItemData> _costItemsSeen = new();
        private float _selectedConduitMachineRadius = 8f;
        private float _selectedConduitConnectionRadius = 12f;

        // Pipe tool
        private bool _pipeMode;
        private IMachineConnectable _pipeSource;
        private MonoBehaviour _pipeSourceMono;
        private IMachineConnectable _pipeHover;
        private MonoBehaviour _pipeHoverMono;
        private SpiritPipeVisual _pipePreview;
        private MonoBehaviour _tinted;
        private readonly List<Renderer> _tintedRenderers = new();
        private MaterialPropertyBlock _tintBlock;
        private float _pipeLength;
        private int _pipeUnits;
        private Vector3 _pipeOpenEnd;
        private bool _pipeOpenEndValid;
        private PipeRoutingMode _pipeRoutingMode = PipeRoutingMode.Rounded;
        private BuildGridOverlay _gridOverlay;
        private bool _showPlacementGrid;
        private const string GridVisibilityKey = "Cultivation.PlacementGrid.Visible";

        public bool IsPlacing => _isPlacing;
        private bool _buildModeActive, _hoverPaused;
        private readonly HashSet<string> _hoverPanels = new();
        private readonly MachineHoverVisual _hoverVisual = new();
        public MonoBehaviour HoveredMachine => _hoverVisual.Target;
        public bool IsPipeMode => _pipeMode;
        public IMachineConnectable PipeSource => _pipeSource;
        public IMachineConnectable PipeHoverTarget => _pipeHover;
        public bool CanPlace => _canPlace;
        public PlacementBlock CurrentBlock => _block;
        public string CurrentBlockDetail => _blockDetail;
        public MachineData SelectedMachine => _selectedMachine;
        public int Rotation => _rotation;
        public Vector3 GhostPosition => _ghostInstance != null ? _ghostInstance.transform.position : Vector3.zero;
        public float MaxPipeLength => maxPipeLength;
        public float PipeCostSegment => pipeCostSegment;
        public PipeRoutingMode CurrentPipeRoutingMode => _pipeRoutingMode;
        public string CurrentPipeRoutingModeLabel => SpiritPipeRoute.ModeLabel(_pipeRoutingMode);

        private static Vector3 ScreenCenter => new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);

        /// <summary>Build range from the player: wider while the Spirit Sense camera is active.</summary>
        private float BuildRange => GameStateMachine.FreeCursorMode ? Mathf.Max(maxBuildDistance, spiritSenseBuildDistance) : maxBuildDistance;

        // ------------------------------------------------------------------ //
        //  Initialization
        // ------------------------------------------------------------------ //

        private void Awake()
        {
            _showPlacementGrid = PlayerPrefs.GetInt(GridVisibilityKey, showGridOnPlacement ? 1 : 0) != 0;
            _interactableLayerIndex = LayerMask.NameToLayer("Interactable");
            if (_interactableLayerIndex < 0)
            {
                Debug.LogWarning("[PlacementController] 'Interactable' layer not found — falling back to machineLayer.");
                _interactableLayerIndex = LayerHelper.GetLayerFromMask(machineLayer);
            }
        }

        private void Start()
        {
            ResolvePlayer();
        }

        private void ResolvePlayer()
        {
            if (PlayerPersistence.Current != null)
                playerInventory = PlayerPersistence.Current.GetComponent<PlayerInventory>();
            if (playerInventory == null) playerInventory = FindFirstObjectByType<PlayerInventory>();
            if (playerInventory != null)
            {
                _player = playerInventory.transform;
                _playerStats = playerInventory.GetComponent<PlayerStats>();
            }
            else
            {
                var tagged = GameObject.FindWithTag("Player");
                if (tagged != null) { _player = tagged.transform; _playerStats = tagged.GetComponent<PlayerStats>(); }
            }
        }

        // ------------------------------------------------------------------ //
        //  Input wiring
        // ------------------------------------------------------------------ //

        private void OnEnable()
        {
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
            if (_isPlacing) CancelPlacement();
        }

        // ------------------------------------------------------------------ //
        //  Update loop – move the ghost / pipe preview every frame
        // ------------------------------------------------------------------ //

        private void Update()
        {
            UpdateMachineHover();
            if (!_isPlacing) return;
            if (_hoverPaused || _hoverPanels.Count > 0 || UiPointerGuard.IsBlocked)
            {
                _gridOverlay?.SetVisible(false);
                return;
            }
            if (!_pipeMode && SessionInput.Pressed("Build/Grid") && !GameStateMachine.IsTextInputFocused())
                TogglePlacementGrid();
            if (_pipeMode) { UpdatePipeMode(); return; }
            if (_ghostInstance == null) return;
            UpdateGhostPosition();
        }

        /// <summary>Where the player is aiming: the mouse when the cursor is free, else the screen centre.</summary>
        private Ray AimRay(Camera cam)
        {
            // Cursor.lockState is not a reliable signal (in the editor it stays None until the
            // Game view is clicked), so use the explicit mode: Spirit Sense aims with the mouse.
            if (GameStateMachine.FreeCursorMode && SessionInput.HasPointer)
                return cam.ScreenPointToRay(SessionInput.Pointer);
            return cam.ScreenPointToRay(ScreenCenter);
        }

        private Camera _mainCamera;
        private Camera AimCamera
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

        // ------------------------------------------------------------------ //
        //  Public API
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Called from the Build Menu UI when a machine is selected.
        /// Spawns the ghost preview and enters placement mode (or the pipe tool).
        /// </summary>
        public void StartPlacement(MachineData machine)
        {
            if (machine == null) return;

            // Cancel any existing placement first
            if (_isPlacing) CancelPlacement();
            if (_player == null) ResolvePlayer();

            if (machine.machineType == MachineType.SpiritPipe)
            {
                StartPipeMode(machine);
                return;
            }

            if (machine.prefab == null)
            {
                Debug.LogWarning($"[PlacementController] '{machine.machineName}' has no prefab assigned — cannot place.");
                NotificationEvent.Publish($"{machine.machineName} has no prefab and cannot be built", NotificationKind.Warning);
                return;
            }

            _selectedMachine = machine;
            (_selectedConduitMachineRadius, _selectedConduitConnectionRadius) = ReadConduit(machine);
            _rotation = 0;
            _canPlace = false;
            _block = PlacementBlock.NoTerrain;
            _blockDetail = "";
            _lastGhostMaterial = null;
            _lastRaisedValid = true;
            _lastRaisedBlock = PlacementBlock.None;
            _lastRaisedDetail = null;
            _isPlacing = true;
            EnsureGridOverlay();

            // The ghost is the real prefab in the ghost material: a stand-in "proto" mesh
            // has a different pivot and left placed machines floating above the ground.
            _ghostInstance = Instantiate(machine.prefab);
            _ghostInstance.name = $"Ghost_{machine.machineName}";
            // The ghost must never count as an obstruction for its own footprint.
            LayerHelper.SetLayerRecursive(_ghostInstance, LayerMask.NameToLayer("Ignore Raycast"));

            // Disable all colliders on the ghost so it doesn't interfere with raycasts
            foreach (var col in _ghostInstance.GetComponentsInChildren<Collider>())
                col.enabled = false;

            // Disable all MonoBehaviours on the ghost so it doesn't run game logic
            foreach (var mb in _ghostInstance.GetComponentsInChildren<MonoBehaviour>())
                mb.enabled = false;

            // Cache renderers for material swapping
            _ghostRenderers = _ghostInstance.GetComponentsInChildren<Renderer>();

            // Y offset so the bottom of the placement volume (collider) sits on the terrain
            _pivotYOffset = _ghostInstance.transform.position.y - MachineWiring.BottomY(_ghostInstance);

            // Pre-allocate material arrays to avoid per-frame heap allocations
            _cachedMaterialArrays = new Material[_ghostRenderers.Length][];
            for (int i = 0; i < _ghostRenderers.Length; i++)
                _cachedMaterialArrays[i] = new Material[_ghostRenderers[i].sharedMaterials.Length];

            SetGhostMaterial(ghostValidMaterial);

            // Conduits preview their power radius so the player can see what they will cover.
            if (machine.machineType == MachineType.QiConduit)
            {
                float radius = ConduitMachineRadius(machine);
                _ghostRing = RangeRing.CreateCircle(_ghostInstance.transform, "GhostPowerRange", radius, ConduitRingBad);
            }

            BuildModeGhostStartedEvent.Publish(_selectedMachine);

            string missing = DescribeMissingResources(machine);
            if (missing != null)
                NotificationEvent.Publish($"{machine.machineName}: need {missing}", NotificationKind.Warning);
        }

        /// <summary>
        /// Destroys the ghost / pipe preview and exits placement mode.
        /// </summary>
        public void CancelPlacement()
        {
            if (_ghostInstance != null)
                Destroy(_ghostInstance);
            if (_pipePreview != null)
                Destroy(_pipePreview.gameObject);
            ClearTint();

            _ghostInstance = null;
            _ghostRing = null;
            _ghostRenderers = null;
            _cachedMaterialArrays = null;
            _pipePreview = null;
            _pipeMode = false;
            _gridOverlay?.SetVisible(false);
            _pipeSource = null;
            _pipeSourceMono = null;
            _pipeHover = null;
            _pipeHoverMono = null;
            _selectedMachine = null;
            _isPlacing = false;
            _rotation = 0;
            _canPlace = false;
            _block = PlacementBlock.None;
            _blockDetail = "";
            RaiseValidity(true, PlacementBlock.None, "");

            BuildModeGhostCancelledEvent.Publish();
        }

        private void EnsureGridOverlay()
        {
            if (_gridOverlay == null) _gridOverlay = GetComponent<BuildGridOverlay>();
            if (_gridOverlay == null) _gridOverlay = gameObject.AddComponent<BuildGridOverlay>();
            _gridOverlay.Configure(buildGrid);
        }

        private void TogglePlacementGrid()
        {
            _showPlacementGrid = !_showPlacementGrid;
            PlayerPrefs.SetInt(GridVisibilityKey, _showPlacementGrid ? 1 : 0);
            PlayerPrefs.Save();
            EnsureGridOverlay();
            if (!_showPlacementGrid) _gridOverlay.SetVisible(false);
            NotificationEvent.Publish(_showPlacementGrid
                ? "World placement grid shown (V to hide)"
                : "World placement grid hidden (V to show)", NotificationKind.Info);
        }

        private void ReceiveBuildModeToggled(BuildModeToggledEvent value) => HandleBuildMode(value.IsBuildMode);

        private void HandleBuildMode(bool enabled)
        {
            _buildModeActive = enabled;
            if (!enabled) _hoverVisual.Clear();
            if (!enabled && _isPlacing) CancelPlacement();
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
            if (!_buildModeActive || _isPlacing || _hoverPaused || _hoverPanels.Count > 0 || UiPointerGuard.IsBlocked)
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
            if (!_isPlacing) return false;
            if (_pipeMode && _pipeSource != null) { ClearPipeSource(); return true; }
            CancelPlacement();
            return true;
        }

        // ------------------------------------------------------------------ //
        //  Ghost position & validity
        // ------------------------------------------------------------------ //

        private void UpdateGhostPosition()
        {
            Camera cam = AimCamera;
            if (cam == null) { _gridOverlay?.SetVisible(false); return; }

            Ray ray = AimRay(cam);
            if (!Physics.Raycast(ray, out RaycastHit hit, 500f, terrainLayer, QueryTriggerInteraction.Ignore))
            {
                SetValidity(false, PlacementBlock.NoTerrain, "Aim at the ground");
                _ghostInstance.SetActive(false);
                _gridOverlay?.SetVisible(false);
                return;
            }

            _ghostInstance.SetActive(true);

            // Footprint-centred snap: a 2x2 machine lands on a cell corner, centred on its cells.
            Vector3 snapped = buildGrid.SnapToGrid(hit.point, _selectedMachine.gridSize, _rotation);
            if (_selectedMachine.machineType == MachineType.ResourceExtractor && OreVeinMount.TrySnap(hit.point, buildGrid, out var anchor))
                snapped = anchor;
            Vector3 ghostPos = snapped;
            ghostPos.y += _pivotYOffset;
            _ghostInstance.transform.position = ghostPos;
            _ghostInstance.transform.rotation = Quaternion.Euler(0f, _rotation * 90f, 0f);

            Evaluate(snapped, _selectedMachine, _rotation, out var block, out var detail);
            bool valid = block == PlacementBlock.None || block == PlacementBlock.Warning;
            SetValidity(valid, block, detail);
            SetGhostMaterial(_canPlace ? ghostValidMaterial : ghostInvalidMaterial);
            if (_gridOverlay != null)
            {
                _gridOverlay.SetVisible(_showPlacementGrid);
                _gridOverlay.SetFocus(snapped);
                _gridOverlay.SetFootprint(buildGrid.GetFootprint(snapped, _selectedMachine.gridSize, _rotation), valid);
            }

            if (_ghostRing != null)
            {
                RangeRing.LayoutCircle(_ghostRing, snapped, ConduitMachineRadius(_selectedMachine));
                bool links = QiNetwork.GetOrCreate().WouldConduitConnect(snapped, ConduitConnectionRadius(_selectedMachine));
                RangeRing.SetColor(_ghostRing, links ? ConduitRingGood : ConduitRingBad);
            }
        }

        /// <summary>
        /// Full placement rule set. Returns the first failing rule in priority order so
        /// the player always sees the most relevant reason. <see cref="PlacementBlock.Warning"/>
        /// means the spot is buildable but the machine will not have Qi there.
        /// </summary>
        public void Evaluate(Vector3 snappedGround, MachineData machine, int rotation, out PlacementBlock block, out string detail)
        {
            detail = "";
            block = PlacementBlock.None;
            if (machine == null || buildGrid == null) { block = PlacementBlock.NoTerrain; return; }
            // Callers may pass any nearby point; the rules always judge the footprint centre.
            bool isExtractor = machine.machineType == MachineType.ResourceExtractor;
            if (isExtractor)
            {
                if (!OreVeinMount.TrySnap(snappedGround, buildGrid, out snappedGround))
                { block = PlacementBlock.NoVein; detail = "Requires an ore vein beneath the drill"; return; }
            }
            else snappedGround = buildGrid.SnapToGrid(snappedGround, machine.gridSize, rotation);

            // Range from the player
            if (_player != null)
            {
                float range = BuildRange;
                float dist = Vector3.Distance(new Vector3(_player.position.x, 0, _player.position.z), new Vector3(snappedGround.x, 0, snappedGround.z));
                if (dist > range) { block = PlacementBlock.TooFar; detail = $"Too far away ({dist:F0} m, max {range:F0} m)"; return; }
            }

            // Realm requirement
            if (machine.requiredCultivationRealm != null && _playerStats != null &&
                (_playerStats.currentRealm == null || _playerStats.currentRealm.realmIndex < machine.requiredCultivationRealm.realmIndex))
            {
                block = PlacementBlock.RealmTooLow;
                detail = $"Requires {machine.requiredCultivationRealm.realmName}";
                return;
            }

            // Grid cells
            if (!buildGrid.CanPlace(snappedGround, machine.gridSize, rotation))
            {
                block = PlacementBlock.Occupied; detail = "Another machine occupies these cells"; return;
            }

            // Terrain slope / height spread under the footprint
            float slope = buildGrid.GetFootprintSlope(snappedGround, machine.gridSize, rotation, out float spread, out bool submerged);
            if (submerged)
            {
                block = PlacementBlock.Obstructed; detail = "Requires dry ground — the footprint is underwater"; return;
            }
            if (slope > maxSlopeAngle || spread > maxHeightSpread)
            {
                block = PlacementBlock.TooSteep; detail = $"Ground too uneven ({slope:F0}°, max {maxSlopeAngle:F0}°)"; return;
            }

            // Obstruction: trees (terrain instances), rocks, player, enemies, machines.
            // An extractor is meant to sit on its vein, so vein colliders never block it.
            Bounds fp = buildGrid.GetFootprint(snappedGround, machine.gridSize, rotation);
            if (isExtractor) fp.center = snappedGround;
            if (TerrainObstacleIndex.OverlapsTree(fp))
            {
                block = PlacementBlock.Obstructed; detail = "Blocked by a tree"; return;
            }
            Vector3 center = new Vector3(fp.center.x, snappedGround.y + obstructionHeight * 0.5f + 0.05f, fp.center.z);
            Vector3 half = new Vector3(fp.extents.x - 0.05f, obstructionHeight * 0.5f, fp.extents.z - 0.05f);
            int mask = (obstructionLayers | (1 << PhysicsLayers.Machine) | (1 << PhysicsLayers.Player)) & ~terrainLayer.value & ~(1 << LayerMask.NameToLayer("Ignore Raycast"));
            int count = Physics.OverlapBoxNonAlloc(center, half, _overlapBuffer, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var col = _overlapBuffer[i];
                if (col == null || (_ghostInstance != null && col.transform.IsChildOf(_ghostInstance.transform))) continue;
                if (col.GetComponentInParent<SpiritPipeVisual>() != null) continue; // pipes are laid over the ground, not on cells
                if (isExtractor && col.GetComponentInParent<OreVein>() != null) continue;
                block = PlacementBlock.Obstructed;
                detail = col.GetComponentInParent<PlayerStats>() != null ? "You are standing in the way"
                    : col.GetComponentInParent<IMachineConnectable>() != null ? "Blocked by another machine"
                    : col.GetComponentInParent<OreVein>() != null ? "Blocked by an ore vein (only Extractors go on veins)"
                    : $"Blocked by {col.transform.root.name}";
                return;
            }

            // Resources last: the ghost still shows where it would go
            string missing = DescribeMissingResources(machine);
            if (missing != null) { block = PlacementBlock.MissingResources; detail = $"Need {missing}"; return; }

            // Non-blocking power note
            var network = QiNetwork.GetOrCreate();
            if (machine.machineType == MachineType.QiConduit)
            {
                if (network.WouldConduitConnect(snappedGround, ConduitConnectionRadius(machine)))
                    detail = "Links to the Qi source — machines inside the ring get Qi";
                else
                {
                    block = PlacementBlock.Warning;
                    detail = $"No link here — place within {network.SourceRadius:F0} m of the Alchemy Table or {ConduitConnectionRadius(machine):F0} m of a linked conduit";
                }
            }
            else if (machine.qiConsumptionRate > 0f)
            {
                if (network.IsPositionPowered(fp.center))
                    detail = "Inside a conduit's power ring";
                else
                {
                    block = PlacementBlock.Warning;
                    detail = "No Qi here — it will not run until a linked Qi Conduit's ring covers it";
                }
            }
        }

        // Read off the prefab, so they are fixed for the whole placement. Resolving
        // them per frame meant a GetComponent against a prefab asset every frame.
        private float ConduitMachineRadius(MachineData machine) =>
            machine == _selectedMachine ? _selectedConduitMachineRadius : ReadConduit(machine).machineRadius;

        private float ConduitConnectionRadius(MachineData machine) =>
            machine == _selectedMachine ? _selectedConduitConnectionRadius : ReadConduit(machine).connectionRadius;

        private static (float machineRadius, float connectionRadius) ReadConduit(MachineData machine)
        {
            var c = machine != null && machine.prefab != null ? machine.prefab.GetComponent<QiConduit>() : null;
            return c != null ? (c.MachineRadius, c.ConnectionRadius) : (8f, 12f);
        }

        private void SetValidity(bool valid, PlacementBlock block, string detail)
        {
            _canPlace = valid;
            _block = block;
            _blockDetail = detail;
            RaiseValidity(valid, block, detail);
        }

        private void RaiseValidity(bool valid, PlacementBlock block, string detail)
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
            bool repeat = SessionInput.Held("Build/Repeat");
            if (!UiPointerGuard.IsBlocked && !_hoverPaused && _hoverPanels.Count == 0) ConfirmPlacement(repeat);
        }

        /// <summary>The left-click of the tool: place the ghost, or advance the pipe tool.</summary>
        public void ConfirmPlacement(bool keepPlacing = false)
        {
            if (!_isPlacing || _selectedMachine == null) return;
            if (_pipeMode) { PipeClick(); return; }

            // Input can arrive before Update; validate current resources and cells again.
            if (_ghostInstance != null) UpdateGhostPosition();
            if (!_canPlace)
            {
                NotificationEvent.Publish(string.IsNullOrEmpty(_blockDetail) ? "Cannot build here" : _blockDetail, NotificationKind.Warning);
                return;
            }
            if (_ghostInstance == null || !_ghostInstance.activeSelf) return;

            Vector3 position = _ghostInstance.transform.position;
            Quaternion rotation = _ghostInstance.transform.rotation;
            TryPlaceAt(_selectedMachine, position, _rotation, rotation, !keepPlacing);
            if (_isPlacing) UpdateGhostPosition();
        }

        /// <summary>
        /// Places a machine at an already-validated position. Shared by the input path
        /// and scripted playtests. Returns the placed GameObject or null.
        /// </summary>
        public GameObject TryPlaceAt(MachineData machine, Vector3 position, int rotationIndex, Quaternion rotation, bool endPlacement)
        {
            if (machine == null || machine.prefab == null) return null;

            if (machine.machineType == MachineType.ResourceExtractor)
            {
                if (!OreVeinMount.TrySnap(position, buildGrid, out position)) return null;
                Evaluate(position, machine, rotationIndex, out var block, out _);
                if (block != PlacementBlock.None && block != PlacementBlock.Warning) return null;
            }
            else position = buildGrid.SnapToGrid(position, machine.gridSize, rotationIndex);

            // Deduct build cost from inventory
            DeductBuildResources(machine);

            // Footprint centre on the ground; the machine's placement volume is settled onto it.

            // Instantiate the real machine prefab
            GameObject placed = Instantiate(machine.prefab, position, rotation);
            placed.name = machine.machineName;
            MachineWiring.SettleOnGround(placed, position.y);

            // Assign persistent GUID for save/load identification
            var machineGuid = placed.GetComponent<MachineGuid>();
            if (machineGuid == null) machineGuid = placed.AddComponent<MachineGuid>();
            machineGuid.AssignNewGuid();

            // Wire machine data to the placed component (shared with SaveService)
            if (!MachineWiring.Wire(placed, machine))
            {
                Debug.LogWarning($"[PlacementController] Prefab '{machine.machineName}' has NO recognized machine component! " +
                    $"Components: {string.Join(", ", placed.GetComponents<Component>().Select(c => c.GetType().Name))}");
            }

            // Set the layer so the machine is detectable for interaction and removal
            // Must use the Interactable layer so PlayerInteractor's OverlapSphere finds it
            LayerHelper.SetLayerRecursive(placed, _interactableLayerIndex);

            if (placed.GetComponentInChildren<Collider>() == null)
                Debug.LogWarning($"[PlacementController] Placed machine '{placed.name}' has NO collider — interaction will not work!");

            // Mark grid cells as occupied
            buildGrid.OccupyCells(position, machine.gridSize, rotationIndex);

            // Notify the rest of the game
            MachinePlacedEvent.Publish(machine, placed.transform.position, rotation);
            AnnouncePower(machine, position);

            if (endPlacement) CancelPlacement();
            return placed;
        }

        /// <summary>Tells the player right away whether the new machine has (or gives) Qi.</summary>
        private void AnnouncePower(MachineData machine, Vector3 position)
        {
            var network = QiNetwork.GetOrCreate();
            if (machine.machineType == MachineType.QiConduit)
            {
                if (network.WouldConduitConnect(position, ConduitConnectionRadius(machine)))
                    NotificationEvent.Publish($"{machine.machineName} linked — machines within {ConduitMachineRadius(machine):F0} m get Qi", NotificationKind.Success);
                else
                    NotificationEvent.Publish($"{machine.machineName} is NOT linked: place it within {network.SourceRadius:F0} m of the Alchemy Table or {ConduitConnectionRadius(machine):F0} m of a linked conduit", NotificationKind.Warning);
            }
            else if (machine.qiConsumptionRate > 0f && !network.IsPositionPowered(position))
            {
                NotificationEvent.Publish($"{machine.machineName} has no Qi here — build a Qi Conduit so its ring covers the machine", NotificationKind.Warning);
            }
        }

        private void OnCancel(InputAction.CallbackContext ctx)
        {
            HandleEscape();
        }

        private void OnRotate(InputAction.CallbackContext ctx)
        {
            if (!_isPlacing || _hoverPaused || _hoverPanels.Count > 0 || UiPointerGuard.IsBlocked) return;
            if (_pipeMode)
            {
                CyclePipeRoutingMode();
                return;
            }
            _rotation = (_rotation + 1) % 4;
        }

        public void CyclePipeRoutingMode()
        {
            if (!_pipeMode) return;
            _pipeRoutingMode = (PipeRoutingMode)(((int)_pipeRoutingMode + 1) % 4);
            NotificationEvent.Publish($"Pipe mode: {CurrentPipeRoutingModeLabel}", NotificationKind.Info);
            UpdatePipeMode();
        }

        /// <summary>
        /// Removes a placed machine or pipe under the aim point (when not in placement mode).
        /// Frees the grid cells, refunds the cost and stored items, and destroys the machine.
        /// </summary>
        private void OnRemove(InputAction.CallbackContext ctx)
        {
            if (_isPlacing) return;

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
            Dismantle(connectable, pipe);
        }

        /// <summary>Dismantles a machine or pipe: refund, item return, grid free, destroy.</summary>
        public void Dismantle(IMachineConnectable connectable, SpiritPipe pipe)
        {
            MachineData data;
            MonoBehaviour mb;
            int costUnits = 1;

            if (connectable != null)
            {
                mb = connectable as MonoBehaviour;
                data = connectable.MachineData;
            }
            else
            {
                if (pipe == null) return;
                mb = pipe;
                data = pipe.MachineData;
                costUnits = pipe.CostUnits;
                ReturnStoredItems(pipe);      // cargo still inside the run goes back to the player
                DetachChainNeighbours(pipe);
                pipe.Disconnect();
            }

            if (mb == null || data == null) return;

            Vector3 position = mb.transform.position;

            // Disconnect any pipes attached to the removed machine so they don't
            // keep transferring items into the destroyed machine's orphaned inventory.
            if (connectable != null)
            {
                // Backwards: dismantling a pipe removes it from the shared registry.
                var pipes = SpiritPipe.All;
                for (int i = pipes.Count - 1; i >= 0; i--)
                {
                    var attachedPipe = pipes[i];
                    if (attachedPipe == null) continue;
                    if (ReferenceEquals(attachedPipe.Source, connectable) ||
                        ReferenceEquals(attachedPipe.Destination, connectable))
                        Dismantle(null, attachedPipe); // a dangling pipe is useless: refund it too
                }
                ReturnStoredItems(connectable);

                // Free the grid cells (pipes never occupy any)
                int rot = Mathf.RoundToInt(mb.transform.eulerAngles.y / 90f) % 4;
                buildGrid.FreeCells(position, data.gridSize, rot);
            }

            RefundBuildResources(data, costUnits);

            // Notify the rest of the game
            MachineRemovedEvent.Publish(data, position);
            NotificationEvent.Publish($"{data.machineName} dismantled" + (costUnits > 1 ? $" ({CostText(data, costUnits)} refunded)" : ""), NotificationKind.Info);

            // Destroy the machine
            Destroy(mb.gameObject);
        }

        // ------------------------------------------------------------------ //
        //  Spirit Pipe tool
        // ------------------------------------------------------------------ //

        private void StartPipeMode(MachineData pipeData)
        {
            _selectedMachine = pipeData;
            (_selectedConduitMachineRadius, _selectedConduitConnectionRadius) = ReadConduit(pipeData);
            _isPlacing = true;
            _pipeMode = true;
            _pipeRoutingMode = defaultPipeRoutingMode;
            _pipeSource = null;
            _pipeSourceMono = null;
            _canPlace = false;
            _block = PlacementBlock.Warning;
            _blockDetail = "";
            _lastRaisedValid = true;
            _lastRaisedBlock = PlacementBlock.None;
            _lastRaisedDetail = null;

            var go = new GameObject("PipePreview");
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            _pipePreview = go.AddComponent<SpiritPipeVisual>();
            _pipePreview.SetPreviewMaterials(ghostValidMaterial, ghostInvalidMaterial);
            go.SetActive(false);

            BuildModeGhostStartedEvent.Publish(pipeData);
            SetValidity(false, PlacementBlock.Warning, "Source required");
        }

        private void ClearPipeSource()
        {
            _pipeSource = null;
            _pipeSourceMono = null;
            if (_pipePreview != null) _pipePreview.gameObject.SetActive(false);
            ClearTint();
        }

        private void UpdatePipeMode()
        {
            Camera cam = AimCamera;
            if (cam == null || _pipePreview == null) return;

            Ray ray = AimRay(cam);
            int mask = Physics.DefaultRaycastLayers | terrainLayer.value;
            bool hit = PipeTargetPicker.TryPick(ray, mask, _player, out RaycastHit h, out IMachineConnectable target);
            Vector3 aimPoint = hit ? h.point : ray.GetPoint(25f);

            MonoBehaviour targetMono = null;
            if (hit)
            {
                targetMono = target as MonoBehaviour;
                if (target is QiConduit || targetMono == null) { target = null; targetMono = null; }
            }
            _pipeHover = target;
            _pipeHoverMono = targetMono;
            ApplyTint(targetMono, HoverTint);

            string pipeName = _selectedMachine != null ? _selectedMachine.machineName : "Spirit Pipe";

            if (_pipeSource == null)
            {
                _pipePreview.gameObject.SetActive(false);
                if (target == null) { SetValidity(false, PlacementBlock.Warning, "Source required"); return; }
                string refusal = DescribeUnusableSource(target);
                if (refusal != null) { SetValidity(false, PlacementBlock.Obstructed, refusal); return; }
                SetValidity(true, PlacementBlock.None, target is SpiritPipe
                    ? $"Source: open pipe end — carry the run onward · {CurrentPipeRoutingModeLabel}"
                    : $"Source: {Name(target)} · {CurrentPipeRoutingModeLabel} (R cycles)");
                return;
            }

            // Source chosen: preview the run to the aim point / hovered machine.
            Vector3 a = SpiritPipeVisual.AnchorFor(_pipeSourceMono, aimPoint);
            Vector3 b;
            bool hoveringOther = target != null && targetMono != _pipeSourceMono;
            if (hoveringOther) b = SpiritPipeVisual.AnchorFor(targetMono, a);
            else b = new Vector3(aimPoint.x, a.y, aimPoint.z);
            var route = hoveringOther ? SpiritPipeRoute.Between(_pipeSourceMono, targetMono, _pipeRoutingMode) :
                SpiritPipeRoute.Build(SpiritPipeRoute.Endpoint(_pipeSourceMono, b, true),new SpiritPipeRoute.Socket(b,(a-b).normalized),SpiritPipeVisual.MachineBounds(_pipeSourceMono),null,_pipeRoutingMode);
            _pipeLength = SpiritPipeRoute.Length(route);
            _pipeUnits = CostUnitsFor(_pipeLength);
            _pipePreview.gameObject.SetActive(true);
            _pipePreview.Layout(route);
            string cost = CostText(_selectedMachine, _pipeUnits);
            string run = $"{_pipeLength:F1} m · {cost}";

            if (target == null)
            {
                // Ending on open ground lays the run to a free end, which the next pipe
                // continues from. That is how a delivery reaches past one run's length
                // without a chest parked in the middle as a relay.
                _pipeOpenEnd = b;
                _pipeOpenEndValid = _pipeLength <= maxPipeLength;
                _pipePreview.SetPreviewValid(_pipeOpenEndValid);
                if (!_pipeOpenEndValid) { SetValidity(false, PlacementBlock.TooLong, $"Too long ({_pipeLength:F0} m, max {maxPipeLength:F0} m)"); return; }
                string shortfall = DescribeMissingResources(_selectedMachine, _pipeUnits);
                if (shortfall != null) { _pipePreview.SetPreviewValid(false); SetValidity(false, PlacementBlock.MissingResources, $"Need {shortfall}"); return; }
                SetValidity(true, PlacementBlock.None, $"{CurrentPipeRoutingModeLabel} · {Name(_pipeSource)} → open end · {run} · continue from here or click a machine");
                return;
            }
            _pipeOpenEndValid = false;
            if (!hoveringOther) { _pipePreview.SetPreviewValid(false); SetValidity(false, PlacementBlock.Obstructed, "Pick a different machine as the destination"); return; }
            if (target is SpiritPipe) { _pipePreview.SetPreviewValid(false); SetValidity(false, PlacementBlock.Obstructed, "Pipes join end to end — start the next run from that pipe's open end"); return; }
            if (target.InputInventory == null) { _pipePreview.SetPreviewValid(false); SetValidity(false, PlacementBlock.Obstructed, $"{Name(target)} takes no input — pick a Crusher, Furnace or Storage"); return; }
            if (_pipeLength > maxPipeLength) { _pipePreview.SetPreviewValid(false); SetValidity(false, PlacementBlock.TooLong, $"Too long ({_pipeLength:F0} m, max {maxPipeLength:F0} m)"); return; }
            if (IsAlreadyConnected(_pipeSource, target)) { _pipePreview.SetPreviewValid(false); SetValidity(false, PlacementBlock.Obstructed, $"{Name(_pipeSource)} already feeds {Name(target)}"); return; }
            string missing = DescribeMissingResources(_selectedMachine, _pipeUnits);
            if (missing != null) { _pipePreview.SetPreviewValid(false); SetValidity(false, PlacementBlock.MissingResources, $"Need {missing}"); return; }

            _pipePreview.SetPreviewValid(true);
            SetValidity(true, PlacementBlock.None, $"{CurrentPipeRoutingModeLabel} · {Name(_pipeSource)} → {Name(target)} · {run}");
        }

        private void PipeClick()
        {
            UpdatePipeMode();
            if (_pipeSource == null)
            {
                if (_pipeHover == null || !_canPlace)
                {
                    NotificationEvent.Publish(string.IsNullOrEmpty(_blockDetail) ? "Click a machine or an open pipe end first" : _blockDetail, NotificationKind.Warning);
                    return;
                }
                _pipeSource = _pipeHover;
                _pipeSourceMono = _pipeHoverMono;
                ApplyTint(_pipeSourceMono, SourceTint);
                return;
            }
            if (!_canPlace)
            {
                NotificationEvent.Publish(string.IsNullOrEmpty(_blockDetail) ? "Cannot lay the pipe here" : _blockDetail, NotificationKind.Warning);
                return;
            }
            var pipe = _pipeHover == null && _pipeOpenEndValid
                ? TryPlacePipeToOpenEnd(_selectedMachine, _pipeSource, _pipeOpenEnd)
                : TryPlacePipe(_selectedMachine, _pipeSource, _pipeHover, false);
            if (pipe != null) ClearPipeSource(); // stay in the tool for the next run
        }

        /// <summary>
        /// Lays a Spirit Pipe from <paramref name="source"/>'s output to <paramref name="destination"/>'s
        /// input, charging the build cost per started segment. Shared by the pipe tool and
        /// scripted playtests. Returns the pipe or null (with a toast saying why).
        /// </summary>
        public SpiritPipe TryPlacePipe(MachineData pipeData, IMachineConnectable source, IMachineConnectable destination, bool endPlacement = false)
        {
            if (pipeData == null || source == null || destination == null) return null;
            var sm = source as MonoBehaviour;
            var dm = destination as MonoBehaviour;
            if (sm == null || dm == null || sm == dm) return null;
            string refusal = DescribeUnusableSource(source);
            if (refusal != null) { NotificationEvent.Publish(refusal, NotificationKind.Warning); return null; }
            if (destination is SpiritPipe) { NotificationEvent.Publish("Pipes join end to end — start the next run from that pipe's open end", NotificationKind.Warning); return null; }
            if (destination.InputInventory == null) { NotificationEvent.Publish($"{Name(destination)} takes no input", NotificationKind.Warning); return null; }
            if (IsAlreadyConnected(source, destination)) { NotificationEvent.Publish($"{Name(source)} already feeds {Name(destination)}", NotificationKind.Warning); return null; }

            var route = SpiritPipeRoute.Between(sm, dm, _pipeRoutingMode);
            return BuildPipe(pipeData, source, destination, route, endPlacement);
        }

        /// <summary>
        /// Lays a run from <paramref name="source"/> to a free-standing end. The run carries
        /// nothing yet; the next run starts from this end, and the chain only flows once its
        /// last pipe reaches a machine. This is what carries items past one run's reach.
        /// </summary>
        public SpiritPipe TryPlacePipeToOpenEnd(MachineData pipeData, IMachineConnectable source, Vector3 endPoint)
        {
            if (pipeData == null || source == null) return null;
            if (source is not MonoBehaviour sm || sm == null) return null;
            string refusal = DescribeUnusableSource(source);
            if (refusal != null) { NotificationEvent.Publish(refusal, NotificationKind.Warning); return null; }

            var socket = SpiritPipeRoute.Endpoint(sm, endPoint, true);
            var route = SpiritPipeRoute.Build(socket, new SpiritPipeRoute.Socket(endPoint, (socket.point - endPoint).normalized),
                SpiritPipeVisual.MachineBounds(sm), null, _pipeRoutingMode);
            return BuildPipe(pipeData, source, null, route, false);
        }

        /// <summary>Why this endpoint cannot feed a new run, or null when it can.</summary>
        private static string DescribeUnusableSource(IMachineConnectable source)
        {
            if (source == null) return "Source required";
            if (source is SpiritPipe pipe)
            {
                if (pipe.IsOpenEnded) return null;
                return pipe.IsConnected
                    ? $"That pipe already delivers to {Name(pipe.Destination)} — a pipe feeds one destination"
                    : "That pipe has no source yet";
            }
            return source.OutputInventory == null
                ? $"{Name(source)} has no output — start from a machine that produces items"
                : null;
        }

        private SpiritPipe BuildPipe(MachineData pipeData, IMachineConnectable source, IMachineConnectable destination,
            List<Vector3> route, bool endPlacement)
        {
            var sm = source as MonoBehaviour;
            Vector3 a = route[0], b = route[route.Count - 1];
            float length = SpiritPipeRoute.Length(route);
            if (length > maxPipeLength) { NotificationEvent.Publish($"Too long ({length:F0} m, max {maxPipeLength:F0} m)", NotificationKind.Warning); return null; }
            int units = CostUnitsFor(length);
            string missing = DescribeMissingResources(pipeData, units);
            if (missing != null) { NotificationEvent.Publish($"{pipeData.machineName}: need {missing}", NotificationKind.Warning); return null; }

            DeductBuildResources(pipeData, units);

            Vector3 mid = (a + b) * 0.5f;
            GameObject placed = pipeData.prefab != null ? Instantiate(pipeData.prefab, mid, Quaternion.identity) : new GameObject();
            placed.name = pipeData.machineName;
            var machineGuid = placed.GetComponent<MachineGuid>();
            if (machineGuid == null) machineGuid = placed.AddComponent<MachineGuid>();
            machineGuid.AssignNewGuid();
            MachineWiring.Wire(placed, pipeData);
            LayerHelper.SetLayerRecursive(placed, _interactableLayerIndex);

            var pipe = placed.GetComponent<SpiritPipe>();
            pipe.SetCostUnits(units);
            pipe.SetRoutingMode(_pipeRoutingMode);
            if (destination != null) pipe.Connect(source, destination);
            else pipe.OpenEnd(source, b);

            // Continuing from an open end couples the upstream run to this one, which is
            // what turns two runs into a single delivery.
            if (source is SpiritPipe upstream) upstream.Connect(upstream.Source, pipe);
            LayerHelper.SetLayerRecursive(placed, _interactableLayerIndex); // the run parts are created on Connect

            MachinePlacedEvent.Publish(pipeData, placed.transform.position, Quaternion.identity);
            string ending = destination != null ? Name(destination) : "open end";
            NotificationEvent.Publish($"{pipeData.machineName} laid: {Name(source)} → {ending} ({length:F0} m, {CostText(pipeData, units)})", NotificationKind.Success);

            if (endPlacement) CancelPlacement();
            return pipe;
        }

        /// <summary>
        /// Takes a run out of a chain. The run feeding it is left open-ended, so the player can
        /// simply lay a replacement from that end; runs it fed have lost their supply and are
        /// refunded, the same treatment a pipe left dangling by a removed machine gets.
        /// </summary>
        private void DetachChainNeighbours(SpiritPipe removed)
        {
            var pipes = SpiritPipe.All;
            for (int i = pipes.Count - 1; i >= 0; i--)
            {
                var other = pipes[i];
                if (other == null || other == removed) continue;
                if (ReferenceEquals(other.Destination, removed)) other.OpenEndHere();
                else if (ReferenceEquals(other.Source, removed)) Dismantle(null, other);
            }
        }

        public int CostUnitsFor(float length) => Mathf.Max(1, Mathf.CeilToInt(length / Mathf.Max(0.5f, pipeCostSegment) - 0.001f));

        private static bool IsAlreadyConnected(IMachineConnectable source, IMachineConnectable destination)
        {
            var pipes = SpiritPipe.All;
            for (int i = 0; i < pipes.Count; i++)
            {
                var pipe = pipes[i];
                if (pipe.IsConnected && ReferenceEquals(pipe.Source, source) && ReferenceEquals(pipe.Destination, destination))
                    return true;
            }
            return false;
        }

        private static string Name(IMachineConnectable m)
        {
            if (m == null) return "?";
            if (m.MachineData != null && !string.IsNullOrEmpty(m.MachineData.machineName)) return m.MachineData.machineName;
            return m is MonoBehaviour mb ? mb.name : "machine";
        }

        private void ApplyTint(MonoBehaviour target, Color tint)
        {
            if (target == _tinted && target != null) { return; }
            ClearTint();
            if (target == null) return;
            _tinted = target;
            _tintBlock ??= new MaterialPropertyBlock();
            foreach (var r in target.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r.name == "StatusLamp") continue;
                r.GetPropertyBlock(_tintBlock);
                _tintBlock.SetColor(BaseColorId, tint);
                r.SetPropertyBlock(_tintBlock);
                _tintedRenderers.Add(r);
            }
        }

        private void ClearTint()
        {
            foreach (var r in _tintedRenderers)
                if (r != null) r.SetPropertyBlock(null);
            _tintedRenderers.Clear();
            _tinted = null;
        }

        // ------------------------------------------------------------------ //
        //  Helpers
        // ------------------------------------------------------------------ //

        private void SetGhostMaterial(Material mat)
        {
            if (_ghostRenderers == null || mat == null || mat == _lastGhostMaterial) return;
            _lastGhostMaterial = mat;
            for (int i = 0; i < _ghostRenderers.Length; i++)
            {
                if (_ghostRenderers[i] is LineRenderer) continue;
                var mats = _cachedMaterialArrays[i];
                for (int j = 0; j < mats.Length; j++)
                    mats[j] = mat;
                _ghostRenderers[i].materials = mats;
            }
        }

        /// <summary>Human-readable list of missing build resources, or null when affordable.</summary>
        public string DescribeMissingResources(MachineData machine, int units = 1)
        {
            if (machine.buildCost == null || machine.buildCost.Length == 0) return null;
            if (playerInventory == null) ResolvePlayer();
            if (playerInventory == null) return "an inventory";
            units = Mathf.Max(1, units);

            _sb.Clear();
            _costItemsSeen.Clear();
            foreach (var cost in machine.buildCost)
            {
                if (cost.item == null || !_costItemsSeen.Add(cost.item)) continue;
                long total = 0;
                foreach (var other in machine.buildCost)
                    if (other.item == cost.item) total += (long)other.amount * units;
                int have = 0;
                playerInventory.GetItems().TryGetValue(cost.item, out have);
                if (total > int.MaxValue || have < total)
                {
                    if (_sb.Length > 0) _sb.Append(", ");
                    _sb.Append(total).Append(' ').Append(cost.item.DisplayName).Append(" (have ").Append(have).Append(')');
                }
            }
            return _sb.Length > 0 ? _sb.ToString() : null;
        }

        /// <summary>"2 Iron Ore" style cost text, scaled by <paramref name="units"/>.</summary>
        public static string CostText(MachineData machine, int units = 1)
        {
            if (machine == null || machine.buildCost == null || machine.buildCost.Length == 0) return "free";
            units = Mathf.Max(1, units);
            var parts = new List<string>();
            foreach (var cost in machine.buildCost)
                if (cost.item != null) parts.Add($"{cost.amount * units} {cost.item.DisplayName}");
            return parts.Count == 0 ? "free" : string.Join(", ", parts);
        }

        private void DeductBuildResources(MachineData machine, int units = 1)
        {
            if (machine.buildCost == null || playerInventory == null) return;
            units = Mathf.Max(1, units);

            foreach (var cost in machine.buildCost)
            {
                if (cost.item == null) continue;
                playerInventory.RemoveItem(cost.item, cost.amount * units);
            }
        }

        private void RefundBuildResources(MachineData machine, int units = 1)
        {
            if (machine.buildCost == null || playerInventory == null || dismantleRefund <= 0f) return;
            units = Mathf.Max(1, units);
            foreach (var cost in machine.buildCost)
            {
                if (cost.item == null) continue;
                int amount = Mathf.FloorToInt(cost.amount * units * dismantleRefund);
                if (amount > 0) playerInventory.AddItem(cost.item, amount);
            }
        }

        private void ReturnStoredItems(IMachineConnectable connectable)
        {
            if (playerInventory == null) return;
            Return(connectable.InputInventory);
            if (!ReferenceEquals(connectable.InputInventory, connectable.OutputInventory))
                Return(connectable.OutputInventory);

            void Return(IItemBuffer inv)
            {
                if (inv == null) return;
                foreach (var kv in inv.GetSnapshot())
                {
                    int removed = inv.TryRemove(kv.Key, kv.Value);
                    if (removed > 0) playerInventory.AddItem(kv.Key, removed);
                }
            }
        }
    }
}
