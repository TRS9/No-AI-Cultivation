using UnityEngine;
using CultivationGame.Data;
using CultivationGame.Core;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Shared helper that assigns a MachineData asset to whichever machine
    /// component a placed prefab carries. Used by PlacementController (placement)
    /// and SaveService (loading) so the component list only exists once.
    /// </summary>
    public static class MachineWiring
    {
        /// <summary>Ensures visual-only prefabs receive the same behavior on placement and load.</summary>
        public static bool Wire(GameObject placed, MachineData data)
        {
            if (placed == null || data == null) return false;
            EnsureMachineComponent(placed, data.machineType);
            if (data.machineType != MachineType.SpiritPipe)
            {
                if (!placed.GetComponent<MachineFeedback>()) placed.AddComponent<MachineFeedback>();
                EnsureNavObstacle(placed);
            }
            else if (!placed.GetComponent<SpiritPipeVisual>())
            {
                placed.AddComponent<SpiritPipeVisual>();
            }

            if (placed.GetComponent<IMachineDataReceiver>() is not IMachineDataReceiver receiver) return false;
            receiver.SetMachineData(data);
            if (Application.isPlaying) MachineGuid.Ensure(placed);
            return true;
        }

        /// <summary>
        /// Lowest world-space point of an object's placement volume: its non-trigger
        /// colliders (read from their local shape, so disabled ghost colliders count too),
        /// else its renderers.
        /// </summary>
        public static float BottomY(GameObject go)
        {
            bool found = false; float min = float.MaxValue;
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger || c.GetComponentInParent<SpiritPipeVisual>() != null) continue;
                float b = ColliderBottom(c);
                if (b < min) { min = b; found = true; }
            }
            if (!found)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is LineRenderer || r is ParticleSystemRenderer) continue;
                    if (r.bounds.min.y < min) { min = r.bounds.min.y; found = true; }
                }
            }
            return found ? min : go.transform.position.y;
        }

        private static float ColliderBottom(Collider c)
        {
            var t = c.transform;
            switch (c)
            {
                case BoxCollider box:
                {
                    float min = float.MaxValue;
                    Vector3 h = box.size * 0.5f;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = box.center + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
                        min = Mathf.Min(min, t.TransformPoint(corner).y);
                    }
                    return min;
                }
                case SphereCollider s:
                {
                    var scale = t.lossyScale;
                    float r = s.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                    return t.TransformPoint(s.center).y - r;
                }
                case CapsuleCollider cap:
                {
                    var scale = t.lossyScale;
                    float r = cap.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                    float half = cap.direction == 1 ? Mathf.Max(cap.height * 0.5f * Mathf.Abs(scale.y), r) : r;
                    return t.TransformPoint(cap.center).y - half;
                }
                default:
                    return c.enabled ? c.bounds.min.y : t.position.y;
            }
        }

        /// <summary>Moves the object so the bottom of its placement volume sits at <paramref name="groundY"/>.</summary>
        public static void SettleOnGround(GameObject go, float groundY)
        {
            float delta = groundY - BottomY(go);
            if (Mathf.Abs(delta) > 0.0005f) go.transform.position += Vector3.up * delta;
        }

        /// <summary>Settles the object on the terrain sampled under its XZ position.</summary>
        public static void SettleOnGround(GameObject go, BuildGrid grid)
        {
            if (go == null || grid == null) return;
            var p = go.transform.position;
            if (grid.SampleGround(p.x, p.z, out var hit)) SettleOnGround(go, hit.point.y);
        }

        /// <summary>Carving obstacle sized to the machine's collider so NavMesh agents walk around it.</summary>
        private static void EnsureNavObstacle(GameObject placed)
        {
            if (placed.GetComponent<UnityEngine.AI.NavMeshObstacle>() != null) return;
            var shapes = placed.GetComponentsInChildren<Collider>();
            // Placement/ground settling just moved the collider. Its physics bounds
            // must match that pose before sizing and centering the navigation obstacle.
            Physics.SyncTransforms();
            Bounds b = default;
            bool found = false;
            foreach (var shape in shapes)
            {
                if (!shape.enabled || shape.isTrigger) continue;
                if (!found) b = shape.bounds;
                else b.Encapsulate(shape.bounds);
                found = true;
            }
            if (!found) return;
            var obstacle = placed.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            obstacle.center = placed.transform.InverseTransformPoint(b.center);
            Vector3 size = placed.transform.InverseTransformVector(b.size);
            obstacle.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
        }

        private static void EnsureMachineComponent(GameObject placed, MachineType type)
        {
            switch (type)
            {
                case MachineType.Furnace:
                case MachineType.Crusher:
                case MachineType.Mixer:
                case MachineType.Distiller:
                case MachineType.Condenser:
                case MachineType.PillPress:
                    if (!placed.GetComponent<BaseMachine>()) placed.AddComponent<BaseMachine>();
                    break;
                case MachineType.ResourceExtractor:
                    if (!placed.GetComponent<ResourceExtractor>()) placed.AddComponent<ResourceExtractor>();
                    break;
                case MachineType.Storage:
                    if (!placed.GetComponent<StorageContainer>()) placed.AddComponent<StorageContainer>();
                    break;
                case MachineType.ItemBarrel:
                    if (!placed.GetComponent<ItemBarrel>()) placed.AddComponent<ItemBarrel>();
                    break;
                case MachineType.QiConduit:
                    if (!placed.GetComponent<QiConduit>()) placed.AddComponent<QiConduit>();
                    break;
                case MachineType.Splitter:
                    if (!placed.GetComponent<Splitter>()) placed.AddComponent<Splitter>();
                    break;
                case MachineType.Merger:
                    if (!placed.GetComponent<Merger>()) placed.AddComponent<Merger>();
                    break;
                case MachineType.SpiritPipe:
                    if (!placed.GetComponent<SpiritPipe>()) placed.AddComponent<SpiritPipe>();
                    break;
            }
        }
    }
}
