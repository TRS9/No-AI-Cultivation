using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    internal sealed class PlacementValidator
    {
        private readonly BuildModeController build;
        internal PlacementValidator(BuildModeController build) => this.build = build;

        private readonly Collider[] _overlapBuffer = new Collider[24];
        /// <summary>
        /// Full placement rule set. Returns the first failing rule in priority order so
        /// the player always sees the most relevant reason. <see cref="PlacementBlock.Warning"/>
        /// means the spot is buildable but the machine will not have Qi there.
        /// </summary>
        public void Evaluate(Vector3 snappedGround, MachineData machine, int rotation, out PlacementBlock block, out string detail)
        {
            detail = "";
            block = PlacementBlock.None;
            // Minor realms are crash sites: the rule outranks every other, grid or not.
            if (CultivationGame.Gameplay.Save.SceneTransitionData.IsMinorRealm)
            { block = PlacementBlock.NoBuildZone; detail = "Nothing can be built in a minor realm"; return; }
            if (machine == null || build.buildGrid == null) { block = PlacementBlock.NoTerrain; return; }
            // Callers may pass any nearby point; the rules always judge the footprint centre.
            bool isExtractor = machine.machineType == MachineType.ResourceExtractor;
            if (isExtractor)
            {
                if (!OreVeinMount.TrySnap(snappedGround, build.buildGrid, out snappedGround))
                { block = PlacementBlock.NoVein; detail = "Requires an ore vein beneath the drill"; return; }
            }
            else snappedGround = build.buildGrid.SnapToGrid(snappedGround, machine.gridSize, rotation);

            // Range from the player
            if (build._player != null)
            {
                float range = build.BuildRange;
                float dist = Vector3.Distance(new Vector3(build._player.position.x, 0, build._player.position.z),
                    new Vector3(snappedGround.x, 0, snappedGround.z));
                if (dist > range) { block = PlacementBlock.TooFar; detail = $"Too far away ({dist:F0} m, max {range:F0} m)"; return; }
            }

            // Realm requirement
            if (machine.requiredCultivationRealm != null && build._playerStats != null &&
                (build._playerStats.currentRealm == null ||
                    build._playerStats.currentRealm.realmIndex < machine.requiredCultivationRealm.realmIndex))
            {
                block = PlacementBlock.RealmTooLow;
                detail = $"Requires {machine.requiredCultivationRealm.realmName}";
                return;
            }

            // Grid cells
            if (!build.buildGrid.CanPlace(snappedGround, machine.gridSize, rotation))
            {
                block = PlacementBlock.Occupied; detail = "Another machine occupies these cells"; return;
            }

            // Terrain slope / height spread under the footprint
            float slope = build.buildGrid.GetFootprintSlope(snappedGround, machine.gridSize, rotation, out float spread,
                out bool submerged);
            if (submerged)
            {
                block = PlacementBlock.Obstructed; detail = "Requires dry ground — the footprint is underwater"; return;
            }
            if (slope > build.maxSlopeAngle || spread > build.maxHeightSpread)
            {
                block = PlacementBlock.TooSteep; detail = $"Ground too uneven ({slope:F0}°, max {build.maxSlopeAngle:F0}°)"; return;
            }

            // Obstruction: trees (terrain instances), rocks, player, enemies, machines.
            // An extractor is meant to sit on its vein, so vein colliders never block it.
            Bounds fp = build.buildGrid.GetFootprint(snappedGround, machine.gridSize, rotation);
            if (isExtractor) fp.center = snappedGround;
            if (TerrainObstacleIndex.OverlapsTree(fp))
            {
                block = PlacementBlock.Obstructed; detail = "Blocked by a tree"; return;
            }
            Vector3 center = new Vector3(fp.center.x, snappedGround.y + build.obstructionHeight * 0.5f + 0.05f, fp.center.z);
            Vector3 half = new Vector3(fp.extents.x - 0.05f, build.obstructionHeight * 0.5f, fp.extents.z - 0.05f);
            int mask = (build.obstructionLayers | (1 << PhysicsLayers.Machine) | (1 << PhysicsLayers.Player) | (1 << PhysicsLayers
                .Environment)) & ~build.terrainLayer.value & ~(1 << LayerMask.NameToLayer("Ignore Raycast"));
            int count = Physics.OverlapBoxNonAlloc(center, half, _overlapBuffer, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var col = _overlapBuffer[i];
                if (col == null) continue;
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
            string missing = build.DescribeMissingResources(machine);
            if (missing != null) { block = PlacementBlock.MissingResources; detail = $"Need {missing}"; return; }

            // Non-blocking power note
            var network = QiNetwork.GetOrCreate();
            if (machine.machineType == MachineType.QiConduit)
            {
                if (network.WouldConduitConnect(snappedGround, build.ConduitConnectionRadius(machine)))
                    detail = "Links to the Qi source — machines inside the ring get Qi";
                else
                {
                    block = PlacementBlock.Warning;
                    detail = $"No link here — place within " +
                        $"{network.SourceRadius:F0} m of the Alchemy Table or " +
                        $"{build.ConduitConnectionRadius(machine):F0} m of a linked conduit";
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
    }
}
