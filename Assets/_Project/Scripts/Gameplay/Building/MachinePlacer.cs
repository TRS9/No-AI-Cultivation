using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    internal sealed class MachinePlacer
    {
        private readonly BuildModeController build;
        internal MachinePlacer(BuildModeController build) => this.build = build;

        private static readonly Color ConduitRingGood = new Color(0.35f, 1f, 0.6f, 0.75f);
        private static readonly Color ConduitRingBad = new Color(1f, 0.35f, 0.3f, 0.8f);
        private GameObject _ghostInstance;
        private Renderer[] _ghostRenderers;
        private Material[][] _cachedMaterialArrays;
        private LineRenderer _ghostRing;
        private float _pivotYOffset; // distance from pivot to bottom of mesh
        private Material _lastGhostMaterial;
        private float _selectedConduitMachineRadius = 8f;
        private float _selectedConduitConnectionRadius = 12f;
        private BuildGridOverlay _gridOverlay;
        private bool _showPlacementGrid;
        private const string GridVisibilityKey = "Cultivation.PlacementGrid.Visible";
        public void StartPlacement(MachineData machine)
        {
            if (machine == null) return;

            // Cancel any existing placement first
            if (build.IsPlacing) CancelPlacement();
            if (build._player == null) build.ResolvePlayer();

            if (machine.machineType == MachineType.SpiritPipe)
            {
                build.Pipes.StartPipeMode(machine);
                return;
            }

            if (machine.prefab == null)
            {
                Debug.LogWarning($"[BuildModeController] '{machine.machineName}' has no prefab assigned — cannot place.");
                NotificationEvent.Publish($"{machine.machineName} has no prefab and cannot be built", NotificationKind.Warning);
                return;
            }

            build._selectedMachine = machine;
            (_selectedConduitMachineRadius, _selectedConduitConnectionRadius) = ReadConduit(machine);
            build._rotation = 0;
            build._canPlace = false;
            build._block = PlacementBlock.NoTerrain;
            build._blockDetail = "";
            _lastGhostMaterial = null;
            build._lastRaisedValid = true;
            build._lastRaisedBlock = PlacementBlock.None;
            build._lastRaisedDetail = null;
            build.State = BuildModeState.PlacingMachine;
            EnsureGridOverlay();

            _ghostInstance = PlacementGhost.Create(machine, out _pivotYOffset);
            _ghostRenderers = _ghostInstance.GetComponentsInChildren<Renderer>();

            // Pre-allocate material arrays to avoid per-frame heap allocations
            _cachedMaterialArrays = new Material[_ghostRenderers.Length][];
            for (int i = 0; i < _ghostRenderers.Length; i++)
                _cachedMaterialArrays[i] = new Material[_ghostRenderers[i].sharedMaterials.Length];

            SetGhostMaterial(build.ghostValidMaterial);

            // Conduits preview their power radius so the player can see what they will cover.
            if (machine.machineType == MachineType.QiConduit)
            {
                float radius = ConduitMachineRadius(machine);
                _ghostRing = RangeRing.CreateCircle(_ghostInstance.transform, "GhostPowerRange", radius, ConduitRingBad);
            }

            BuildModeGhostStartedEvent.Publish(build._selectedMachine);

            string missing = build.DescribeMissingResources(machine);
            if (missing != null)
                NotificationEvent.Publish($"{machine.machineName}: need {missing}", NotificationKind.Warning);
        }

        /// <summary>
        /// Destroys the ghost / pipe preview and exits placement mode.
        /// </summary>
        public void CancelPlacement()
        {
            if (_ghostInstance != null)
                Object.Destroy(_ghostInstance);
            build.Pipes.Reset();

            _ghostInstance = null;
            _ghostRing = null;
            _ghostRenderers = null;
            _cachedMaterialArrays = null;
            _gridOverlay?.SetVisible(false);
            build._selectedMachine = null;
            build.State = build.SelectionState;
            build._rotation = 0;
            build._canPlace = false;
            build._block = PlacementBlock.None;
            build._blockDetail = "";
            build.RaiseValidity(true, PlacementBlock.None, "");

            BuildModeGhostCancelledEvent.Publish();
        }

        internal void EnsureGridOverlay()
        {
            if (_gridOverlay == null) _gridOverlay = build.GetComponent<BuildGridOverlay>();
            if (_gridOverlay == null) _gridOverlay = build.gameObject.AddComponent<BuildGridOverlay>();
            _gridOverlay.Configure(build.buildGrid);
        }

        internal void TogglePlacementGrid()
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

        internal void UpdateGhostPosition()
        {
            Camera cam = build.AimCamera;
            if (cam == null) { _gridOverlay?.SetVisible(false); return; }

            Ray ray = build.AimRay(cam);
            if (!Physics.Raycast(ray, out RaycastHit hit, 500f, build.terrainLayer, QueryTriggerInteraction.Ignore))
            {
                build.SetValidity(false, PlacementBlock.NoTerrain, "Aim at the ground");
                _ghostInstance.SetActive(false);
                _gridOverlay?.SetVisible(false);
                return;
            }

            _ghostInstance.SetActive(true);

            // Footprint-centred snap: a 2x2 machine lands on a cell corner, centred on its cells.
            Vector3 snapped = build.buildGrid.SnapToGrid(hit.point, build._selectedMachine.gridSize, build._rotation);
            if (build._selectedMachine.machineType == MachineType.ResourceExtractor && OreVeinMount.TrySnap(hit.point, build.buildGrid,
                out var anchor))
                snapped = anchor;
            Vector3 ghostPos = snapped;
            ghostPos.y += _pivotYOffset;
            _ghostInstance.transform.position = ghostPos;
            _ghostInstance.transform.rotation = Quaternion.Euler(0f, build._rotation * 90f, 0f);

            build.Evaluate(snapped, build._selectedMachine, build._rotation, out var block, out var detail);
            bool valid = block == PlacementBlock.None || block == PlacementBlock.Warning;
            build.SetValidity(valid, block, detail);
            SetGhostMaterial(build._canPlace ? build.ghostValidMaterial : build.ghostInvalidMaterial);
            if (_gridOverlay != null)
            {
                _gridOverlay.SetVisible(_showPlacementGrid);
                _gridOverlay.SetFocus(snapped);
                _gridOverlay.SetFootprint(build.buildGrid.GetFootprint(snapped, build._selectedMachine.gridSize, build._rotation), valid);
            }

            if (_ghostRing != null)
            {
                RangeRing.LayoutCircle(_ghostRing, snapped, ConduitMachineRadius(build._selectedMachine));
                bool links = QiNetwork.GetOrCreate().WouldConduitConnect(snapped, ConduitConnectionRadius(build._selectedMachine));
                RangeRing.SetColor(_ghostRing, links ? ConduitRingGood : ConduitRingBad);
            }
        }
        // Read off the prefab, so they are fixed for the whole placement. Resolving
        // them per frame meant a GetComponent against a prefab asset every frame.
        private float ConduitMachineRadius(MachineData machine) =>
            machine == build._selectedMachine ? _selectedConduitMachineRadius : ReadConduit(machine).machineRadius;

        internal float ConduitConnectionRadius(MachineData machine) =>
            machine == build._selectedMachine ? _selectedConduitConnectionRadius : ReadConduit(machine).connectionRadius;

        private static (float machineRadius, float connectionRadius) ReadConduit(MachineData machine)
        {
            var c = machine != null && machine.prefab != null ? machine.prefab.GetComponent<QiConduit>() : null;
            return c != null ? (c.MachineRadius, c.ConnectionRadius) : (8f, 12f);
        }

        /// <summary>The left-click of the tool: place the ghost, or advance the pipe tool.</summary>
        public void ConfirmPlacement(bool keepPlacing = false)
        {
            if (!build.IsPlacing || build._selectedMachine == null) return;
            if (build.IsPipeMode) { build.Pipes.PipeClick(); return; }

            // Input can arrive before Update; validate current resources and cells again.
            if (_ghostInstance != null) UpdateGhostPosition();
            if (!build._canPlace)
            {
                NotificationEvent.Publish(string.IsNullOrEmpty(build._blockDetail) ? "Cannot build here"
                    : build._blockDetail, NotificationKind.Warning);
                return;
            }
            if (_ghostInstance == null || !_ghostInstance.activeSelf) return;

            Vector3 position = _ghostInstance.transform.position;
            Quaternion rotation = _ghostInstance.transform.rotation;
            TryPlaceAt(build._selectedMachine, position, build._rotation, rotation, !keepPlacing);
            if (build.IsPlacing) UpdateGhostPosition();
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
                if (!OreVeinMount.TrySnap(position, build.buildGrid, out position)) return null;
                build.Evaluate(position, machine, rotationIndex, out var block, out _);
                if (block != PlacementBlock.None && block != PlacementBlock.Warning) return null;
            }
            else position = build.buildGrid.SnapToGrid(position, machine.gridSize, rotationIndex);

            var placed = MachineBehaviour.Spawn(machine, position, rotation);
            if (!placed) return null;
            build.Costs.DeductBuildResources(machine);
            MachinePlacement.SettleOnGround(placed, position.y);

            if (placed.GetComponentInChildren<Collider>() == null)
                Debug.LogWarning($"[BuildModeController] Placed machine '{placed.name}' has NO collider — interaction will not work!");

            // Mark grid cells as occupied
            build.buildGrid.OccupyCells(position, machine.gridSize, rotationIndex);

            // Notify the rest of the game
            MachinePlacedEvent.Publish(machine, placed.transform.position, rotation);
            AnnouncePower(machine, position);

            if (endPlacement) CancelPlacement();
            return placed;
        }

        /// <summary>Tells the player right away whether the new machine has (or gives) Qi.</summary>
        internal void AnnouncePower(MachineData machine, Vector3 position)
        {
            var network = QiNetwork.GetOrCreate();
            if (machine.machineType == MachineType.QiConduit)
            {
                if (network.WouldConduitConnect(position, ConduitConnectionRadius(machine)))
                    NotificationEvent.Publish($"{machine.machineName} linked — machines within {ConduitMachineRadius(machine):F0} m get Qi",
                        NotificationKind.Success);
                else
                    NotificationEvent.Publish($"{machine.machineName} is NOT linked: " +
                        $"place it within {network.SourceRadius:F0} m of the Alchemy Table or " +
                        $"{ConduitConnectionRadius(machine):F0} m of a linked conduit", NotificationKind.Warning);
            }
            else if (machine.qiConsumptionRate > 0f && !network.IsPositionPowered(position))
            {
                NotificationEvent.Publish($"{machine.machineName} has no Qi here — build a Qi Conduit so its ring covers the machine",
                    NotificationKind.Warning);
            }
        }
        internal void SetGhostMaterial(Material mat)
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
        public Vector3 GhostPosition => _ghostInstance != null ? _ghostInstance.transform.position : Vector3.zero;
        internal void HideGrid() { if (_gridOverlay) _gridOverlay.SetVisible(false); }
        internal void Initialize(bool visible) => _showPlacementGrid = PlayerPrefs.GetInt(GridVisibilityKey, visible ? 1 : 0) != 0;
    }
}
