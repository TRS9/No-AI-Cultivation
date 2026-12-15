using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    /// <summary>
    /// Cell grid for machine placement. A machine's world position is the CENTRE of
    /// its footprint: a 1x1 machine sits on a cell centre, a 2x2 machine on the corner
    /// shared by its four cells. Every query (snap, footprint, occupy, free) derives the
    /// covered cells from that centre with the same rounding, so placement, save/load
    /// and dismantling always agree on which cells a machine takes.
    /// </summary>
    public class BuildGrid : MonoBehaviour
    {
        [SerializeField] [Tooltip("Size of each grid cell in world units; all machines snap to this grid.")] private float cellSize = 2f;
        [SerializeField]
        [Tooltip("Layer mask used to determine terrain height for snapping placed machines.")]
        private LayerMask terrainLayer;

        private HashSet<Vector2Int> _occupiedCells = new();

        private void OnEnable() => CultivationGame.Core.Services.Register(this);
        private void OnDisable() => CultivationGame.Core.Services.Unregister(this);

        public float CellSize => cellSize;
        public LayerMask TerrainLayer => terrainLayer;

        /// <summary>Snaps a 1x1 footprint (a cell centre) and samples the terrain height there.</summary>
        public Vector3 SnapToGrid(Vector3 worldPosition) => SnapToGrid(worldPosition, Vector2Int.one, 0);

        /// <summary>
        /// Snaps the centre of a footprint of the given size: odd sizes land on cell
        /// centres, even sizes on cell corners. Raycasts down for the terrain height.
        /// </summary>
        public Vector3 SnapToGrid(Vector3 worldPosition, Vector2Int gridSize, int rotation)
        {
            Vector2Int size = RotatedSize(gridSize, rotation);
            int ix = OriginIndex(worldPosition.x, size.x);
            int iz = OriginIndex(worldPosition.z, size.y);
            float snappedX = ix * cellSize + (size.x - 1) * cellSize * 0.5f;
            float snappedZ = iz * cellSize + (size.y - 1) * cellSize * 0.5f;

            float y = worldPosition.y;
            if (SampleGround(snappedX, snappedZ, out var hit))
                y = hit.point.y;

            return new Vector3(snappedX, y, snappedZ);
        }

        /// <summary>Raycasts straight down onto the terrain layer at the given XZ.</summary>
        public bool SampleGround(float x, float z, out RaycastHit hit)
        {
            Ray ray = new Ray(new Vector3(x, 1000f, z), Vector3.down);
            return Physics.Raycast(ray, out hit, 2000f, terrainLayer, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Converts a world position to the cell containing it.</summary>
        public Vector2Int WorldToCell(Vector3 worldPosition)
        {
            int x = Mathf.RoundToInt(worldPosition.x / cellSize);
            int z = Mathf.RoundToInt(worldPosition.z / cellSize);
            return new Vector2Int(x, z);
        }

        private static Vector2Int RotatedSize(Vector2Int gridSize, int rotation)
            => (rotation % 2 == 0) ? gridSize : new Vector2Int(gridSize.y, gridSize.x);

        // Index of the first (lowest) cell covered along one axis by a footprint of n cells centred at coord.
        private int OriginIndex(float coord, int n)
            => Mathf.RoundToInt((coord - (n - 1) * cellSize * 0.5f) / cellSize);

        private Vector2Int OriginCell(Vector3 centre, Vector2Int size)
            => new Vector2Int(OriginIndex(centre.x, size.x), OriginIndex(centre.z, size.y));

        /// <summary>
        /// World-space footprint of a machine centred at <paramref name="worldPosition"/>:
        /// XZ centre and half-extents of the cells it covers.
        /// </summary>
        public Bounds GetFootprint(Vector3 worldPosition, Vector2Int gridSize, int rotation)
        {
            Vector2Int size = RotatedSize(gridSize, rotation);
            Vector2Int origin = OriginCell(worldPosition, size);
            float minX = (origin.x - 0.5f) * cellSize, minZ = (origin.y - 0.5f) * cellSize;
            float maxX = minX + size.x * cellSize, maxZ = minZ + size.y * cellSize;
            return new Bounds(new Vector3((minX + maxX) / 2f, worldPosition.y, (minZ + maxZ) / 2f),
                new Vector3(maxX - minX, 0f, maxZ - minZ));
        }

        /// <summary>
        /// Steepest terrain angle (degrees) under the footprint, sampled at the corners
        /// and centre, plus the height spread between those samples.
        /// </summary>
        public float GetFootprintSlope(Vector3 worldPosition, Vector2Int gridSize, int rotation, out float heightSpread)
            => GetFootprintSlope(worldPosition, gridSize, rotation, out heightSpread, out _);

        public float GetFootprintSlope(Vector3 worldPosition, Vector2Int gridSize, int rotation, out float heightSpread, out bool submerged)
        {
            submerged = false;
            Bounds fp = GetFootprint(worldPosition, gridSize, rotation);
            float inset = 0.15f;
            float[] xs = { fp.min.x + inset, fp.max.x - inset, fp.center.x };
            float[] zs = { fp.min.z + inset, fp.max.z - inset, fp.center.z };
            float maxAngle = 0f, minY = float.MaxValue, maxY = float.MinValue;
            int samples = 0;
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    if (i == 2 ^ j == 2) continue; // corners + centre only
                    if (!SampleGround(xs[i], zs[j], out var hit)) continue;
                    submerged |= CultivationGame.Core.WaterVolume.TryGetSurface(hit.point + Vector3.up * .02f, out _);
                    samples++;
                    maxAngle = Mathf.Max(maxAngle, Vector3.Angle(hit.normal, Vector3.up));
                    minY = Mathf.Min(minY, hit.point.y);
                    maxY = Mathf.Max(maxY, hit.point.y);
                }
            heightSpread = samples > 0 ? maxY - minY : 0f;
            return samples > 0 ? maxAngle : 90f;
        }

        /// <summary>Returns true when every cell the machine would occupy is free.</summary>
        public bool CanPlace(Vector3 worldPosition, Vector2Int gridSize, int rotation)
        {
            Vector2Int size = RotatedSize(gridSize, rotation);
            Vector2Int origin = OriginCell(worldPosition, size);
            for (int gx = 0; gx < size.x; gx++)
                for (int gz = 0; gz < size.y; gz++)
                    if (_occupiedCells.Contains(origin + new Vector2Int(gx, gz)))
                        return false;
            return true;
        }

        /// <summary>Marks the cells covered by a placed machine as occupied.</summary>
        public void OccupyCells(Vector3 worldPosition, Vector2Int gridSize, int rotation)
        {
            Vector2Int size = RotatedSize(gridSize, rotation);
            Vector2Int origin = OriginCell(worldPosition, size);
            for (int gx = 0; gx < size.x; gx++)
                for (int gz = 0; gz < size.y; gz++)
                    _occupiedCells.Add(origin + new Vector2Int(gx, gz));
        }

        /// <summary>Frees the cells that were occupied by a removed machine.</summary>
        public void FreeCells(Vector3 worldPosition, Vector2Int gridSize, int rotation)
        {
            Vector2Int size = RotatedSize(gridSize, rotation);
            Vector2Int origin = OriginCell(worldPosition, size);
            for (int gx = 0; gx < size.x; gx++)
                for (int gz = 0; gz < size.y; gz++)
                    _occupiedCells.Remove(origin + new Vector2Int(gx, gz));
        }

        /// <summary>Clears all occupied cells (used when reloading a save mid-session).</summary>
        public void ClearAllCells() => _occupiedCells.Clear();

        /// <summary>Returns a copy of the occupied-cell set (for saving).</summary>
        public HashSet<Vector2Int> GetOccupiedCells() => new(_occupiedCells);

        /// <summary>Restores the occupied-cell set (for loading).</summary>
        public void LoadOccupiedCells(HashSet<Vector2Int> cells)
        {
            _occupiedCells = new HashSet<Vector2Int>(cells);
        }
    }
}
