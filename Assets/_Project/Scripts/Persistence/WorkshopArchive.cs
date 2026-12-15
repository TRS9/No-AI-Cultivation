using UnityEngine;
using System.Linq;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Gameplay.Save;
using CultivationGame.Simulation;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Persistence
{
    internal sealed class WorkshopArchive
    {
        private readonly SaveService owner;
        public WorkshopArchive(SaveService owner) => this.owner = owner;

        public static void RegisterAuthoredMachines(Scene scene)
        {
            if (!scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var machine in root.GetComponentsInChildren<IMachineConnectable>(true))
            {
                if (machine is MonoBehaviour mb && machine.MachineData != null)
                    MachineGuid.Ensure(mb.gameObject);
            }
        }

        /// <summary>
        /// Scene identity used to partition machine save entries. Minor realms are
        /// keyed by seed so each generated world keeps its own buildings.
        /// </summary>
        public static string CurrentSceneKey()
        {
            string name = SceneManager.GetActiveScene().name;
            return SceneTransitionData.IsMinorRealm
                ? $"{name}#{SceneTransitionData.RealmSeed}"
                : name;
        }
        public void Capture(SaveData _data)
        {
            string key = CurrentSceneKey();

            var network = Services.Get<QiNetwork>();
            if (network) network.PrepareForSave();
            var removedGuids = new HashSet<string>();
            _data.buildingEntries.RemoveAll(e =>
            {
                if (e.sceneKey != key) return false;
                removedGuids.Add(e.guid);
                return true;
            });
            _data.pipeConnections.RemoveAll(p => removedGuids.Contains(p.pipeGuid));
            _data.machineInventories.RemoveAll(m => removedGuids.Contains(m.machineGuid));

            var scene = SceneManager.GetActiveScene();
            var machines = MachineGuid.Active.Where(id => id && id.gameObject.scene == scene &&
                id.GetComponent<IMachineConnectable>()?.MachineData != null).ToArray();

            var deposits = OreVein.Active
                .Where(v => v.gameObject.scene == scene && !string.IsNullOrEmpty(v.UniqueId)).ToArray();
            var activeIds = deposits.Select(v => v.UniqueId).ToHashSet();
            _data.oreVeinEntries.RemoveAll(e => activeIds.Contains(e.veinId));
            foreach (var participant in Ordered(deposits.Cast<ISaveable>().Concat(machines)))
            {
                if (participant is MachineGuid identity)
                {
                    var machine = identity.GetComponent<IMachineConnectable>();
                    var t = identity.transform;
                    var position = t.position;
                    _data.buildingEntries.Add(new BuildingSaveEntry
                    {
                        factory = BackgroundProduction.Describe(machine),
                        guid = identity.Guid, machineId = machine.MachineData.MachineId, sceneKey = key,
                        posX = position.x, posY = position.y, posZ = position.z,
                        rotation = Mathf.RoundToInt(t.eulerAngles.y / 90f) % 4
                    });
                    if (machine is SpiritPipe pipe) SaveConnection(_data, pipe, identity.Guid);
                }
                switch (participant.Capture())
                {
                    case MachineInventorySaveEntry inventory: _data.machineInventories.Add(inventory); break;
                    case OreVeinSaveEntry deposit: _data.oreVeinEntries.Add(deposit); break;
                }
            }
        }

        internal static IEnumerable<ISaveable> Ordered(IEnumerable<ISaveable> participants)
        {
            var seen = new HashSet<string>();
            foreach (var participant in participants.OrderBy(p => p.Order).ThenBy(p => p.SaveKey, System.StringComparer.Ordinal))
            {
                if (!seen.Add(participant.SaveKey))
                    throw new System.InvalidOperationException("Duplicate save key " + participant.SaveKey);
                yield return participant;
            }
        }

        private static void SaveConnection(SaveData data, SpiritPipe pipe, string guid)
        {
            // Save connection state. An open-ended run is saved too: it is a real,
            // paid-for pipe the player is mid-way through chaining.
            if (!pipe.IsConnected && !pipe.IsOpenEnded) return;
            var srcMb = pipe.Source as MonoBehaviour;
            var dstMb = pipe.Destination as MonoBehaviour;
            if (srcMb == null || (dstMb == null && !pipe.IsOpenEnded)) return;

            string sourceGuid = srcMb.TryGetComponent<MachineGuid>(out var source) ? source.Guid : null;
            string destGuid = dstMb != null && dstMb.TryGetComponent<MachineGuid>(out var dest) ? dest.Guid : null;
            if (string.IsNullOrEmpty(sourceGuid) || (string.IsNullOrEmpty(destGuid) && !pipe.IsOpenEnded)) return;

            data.pipeConnections.Add(new PipeConnectionSaveEntry
            {
                pipeGuid = guid,
                sourceGuid = sourceGuid,
                destGuid = destGuid,
                filterItemId = pipe.FilterItem != null ? pipe.FilterItem.ItemId : null,
                costUnits = pipe.CostUnits,
                routingMode = (int)pipe.RoutingMode,
                openEnd = pipe.IsOpenEnded,
                endX = pipe.OpenEndPoint.x,
                endY = pipe.OpenEndPoint.y,
                endZ = pipe.OpenEndPoint.z
            });
        }

        public void Restore(SaveData _data)
        {
            var yields = _data.oreVeinEntries.Where(e => !string.IsNullOrEmpty(e.veinId))
                .GroupBy(e => e.veinId).ToDictionary(g => g.Key, g => g.Last());
            var deposits = OreVein.Active
                .Where(v => v.gameObject.scene == SceneManager.GetActiveScene() && !string.IsNullOrEmpty(v.UniqueId));
            foreach (OreVein vein in Ordered(deposits))
                if (yields.TryGetValue(vein.UniqueId, out var saved)) vein.Restore(saved);

            RestoreMachinesForScene(_data);
        }

        public void ClearScene()
        {
            // Same scene: clear existing machines, then restore from the file.
            foreach (var identity in MachineGuid.Active.ToArray())
                if (identity && identity.gameObject.scene == SceneManager.GetActiveScene())
                    UnityEngine.Object.DestroyImmediate(identity.gameObject);
            if (owner.buildGrid != null) owner.buildGrid.ClearAllCells();
        }

        private void RestoreMachinesForScene(SaveData data)
        {
            if (data.buildingEntries == null || data.buildingEntries.Count == 0) return;
            if (owner.allMachines == null || owner.allMachines.Count == 0)
            {
                Debug.LogWarning(
                    "[SaveService] owner.allMachines list is empty — cannot load machines. Assign MachineData assets in the inspector.");
                return;
            }

            string key = CurrentSceneKey();

            // Idempotency: never instantiate a machine whose GUID already exists
            // (protects against double restoration).
            var existingGuids = new HashSet<string>();
            foreach (var existing in MachineGuid.Active.ToArray())
                if (!string.IsNullOrEmpty(existing.Guid))
                    existingGuids.Add(existing.Guid);

            var machinesByGuid = new Dictionary<string, IMachineConnectable>();
            var pipesByGuid = new Dictionary<string, SpiritPipe>();

            foreach (var entry in data.buildingEntries)
            {
                if (entry.sceneKey != key) continue;

                var md = owner.allMachines.Find(m => m != null && m.MatchesSaveId(entry.machineId));
                if (md == null || md.prefab == null)
                {
                    Debug.LogWarning($"[SaveService] Machine data '{entry.machineId}' not found — skipping.");
                    continue;
                }

                string guid = entry.guid;
                if (string.IsNullOrEmpty(guid) || existingGuids.Contains(guid)) continue;

                Vector3 position = new Vector3(entry.posX, entry.posY, entry.posZ);
                // Older extractors could sit beside a deposit; restore them on its anchor.
                if (md.machineType == MachineType.ResourceExtractor &&
                    OreVeinMount.TrySnap(position, owner.buildGrid, out var veinAnchor)) position = veinAnchor;
                Quaternion rotation = Quaternion.Euler(0f, entry.rotation * 90f, 0f);

                var placed = MachineBehaviour.Spawn(md, position, rotation, guid);
                if (!placed) continue;
                existingGuids.Add(guid);
                if (md.machineType != MachineType.SpiritPipe)
                    MachinePlacement.SettleOnGround(placed, owner.buildGrid);

                // Occupy grid cells
                if (owner.buildGrid != null && md.machineType != MachineType.SpiritPipe)
                    owner.buildGrid.OccupyCells(position, md.gridSize, entry.rotation);

                // Register for inventory restoration
                var connectable = placed.GetComponent<IMachineConnectable>();
                if (connectable != null)
                    machinesByGuid[guid] = connectable;

                // Track pipes separately for connection restoration
                var pipe = placed.GetComponent<SpiritPipe>();
                if (pipe != null)
                    pipesByGuid[guid] = pipe;
            }

            var inventories = data.machineInventories.Where(e => !string.IsNullOrEmpty(e.machineGuid))
                .GroupBy(e => e.machineGuid).ToDictionary(g => g.Key, g => g.Last());
            var participants = machinesByGuid.Values.Cast<MonoBehaviour>().Select(m => m.GetComponent<MachineGuid>());
            foreach (MachineGuid machine in Ordered(participants))
            {
                machine.BindCatalog(owner.allItems, owner.recipeDatabase);
                if (inventories.TryGetValue(machine.Guid, out var inventory)) machine.Restore(inventory);
            }
            RestorePipeConnections(data, pipesByGuid, machinesByGuid);
            foreach (var b in data.buildingEntries)
            {
                if (b.sceneKey != key || b.factory == null || b.factory.version != 1 ||
                    !machinesByGuid.TryGetValue(b.guid, out var component)) continue;
                if (component is SpiritPipe pipe) pipe.Elapsed = b.factory.elapsed;
                if (component is ResourceExtractor drill) drill.Elapsed = b.factory.elapsed;
                if (component is Splitter fork && !string.IsNullOrEmpty(b.factory.lastOutput) &&
                    pipesByGuid.TryGetValue(b.factory.lastOutput, out var last)) fork.ResumeAfter(last);
            }
        }

        private void RestorePipeConnections(SaveData data,
            Dictionary<string, SpiritPipe> pipesByGuid,
            Dictionary<string, IMachineConnectable> machinesByGuid)
        {
            if (data.pipeConnections == null || data.pipeConnections.Count == 0) return;

            // A chained run couples to the end of the run that feeds it, so a pipe can only
            // be laid out after its upstream pipe is. Restore in feed order: machine-fed runs
            // first, then whatever those unlock, rather than in save order.
            var pending = new List<PipeConnectionSaveEntry>(data.pipeConnections);
            while (pending.Count > 0)
            {
                bool progressed = false;
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    var conn = pending[i];
                    if (string.IsNullOrEmpty(conn.pipeGuid) || !pipesByGuid.TryGetValue(conn.pipeGuid, out var pipe))
                    { pending.RemoveAt(i); continue; }

                    machinesByGuid.TryGetValue(conn.sourceGuid ?? "", out var source);
                    machinesByGuid.TryGetValue(conn.destGuid ?? "", out var dest);

                    if (source == null || (dest == null && !conn.openEnd))
                    {
                        Debug.LogWarning($"[SaveService] Pipe connection missing source or dest — " +
                            $"pipe:{conn.pipeGuid} src:{conn.sourceGuid} dst:{conn.destGuid}");
                        pending.RemoveAt(i);
                        continue;
                    }

                    // Wait for the upstream run to be laid out before coupling onto its end.
                    if (source is SpiritPipe feed && !feed.IsConnected && !feed.IsOpenEnded) continue;

                    pipe.SetCostUnits(Mathf.Max(1, conn.costUnits));
                    pipe.SetRoutingMode((PipeRoutingMode)Mathf.Clamp(conn.routingMode, 0, 3));
                    if (conn.openEnd) pipe.OpenEnd(source, new Vector3(conn.endX, conn.endY, conn.endZ));
                    else pipe.Connect(source, dest);
                    if (source is SpiritPipe upstream) upstream.Connect(upstream.Source, pipe);

                    // Restore filter
                    if (!string.IsNullOrEmpty(conn.filterItemId))
                    {
                        var filterItem = owner.allItems?.Find(i => i != null && i.MatchesSaveId(conn.filterItemId));
                        if (filterItem != null) pipe.SetFilter(filterItem);
                    }
                    pending.RemoveAt(i);
                    progressed = true;
                }
                if (!progressed) break;
            }
        }
    }
}
