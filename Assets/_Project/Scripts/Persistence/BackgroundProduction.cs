using System.Collections.Generic;
using System.Linq;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using UnityEngine;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Gameplay.Save;
using CultivationGame.Simulation;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Persistence
{
    internal sealed class BackgroundProduction : IBackgroundProduction
    {
        private readonly FactoryWorld world = new();
        private readonly SaveService owner;
        private SaveData snapshot;
        private string current;
        public BackgroundProduction(SaveService owner) => this.owner = owner;

        public void Step()
        {
            if (world.Count == 0 || !owner || !owner.isActiveAndEnabled || !owner.playerStats) return;
            var loader = Services.Get<SceneLoader>();
            if (loader && loader.IsLoading) return;
            var stats = owner.playerStats;
            // The breaker is shared with the live factory: a tripped site stands still too.
            double charge = world.Tick(stats.FactoryTripped ? 0 : stats.currentQi, stats.currentRealm);
            if (charge > 0) stats.AddQi(-charge);
        }

        public void Clear()
        {
            world.Clear();
            snapshot = null;
            current = null;
        }

        public void Flush()
        {
            if (snapshot != null) world.Flush(snapshot.machineInventories);
        }

        public static FactoryProfile Describe(IMachineConnectable machine)
        {
            var profile = new FactoryProfile
            {
                version = 1,
                input = machine.InputInventory?.MaxCapacity ?? 0,
                output = machine.OutputInventory?.MaxCapacity ?? 0,
                shared = ReferenceEquals(machine.InputInventory, machine.OutputInventory)
            };
            switch (machine)
            {
                case BaseMachine processor:
                    var grid = Services.Get<QiNetwork>();
                    profile.connected = grid && grid.IsPositionPowered(processor.transform.position);
                    break;
                case QiConduit conduit:
                    var source = Services.Get<QiNetwork>();
                    if (source)
                    {
                        var pointOfSupply = source.SourcePosition;
                        profile.hasSource = true;
                        profile.sourceX = pointOfSupply.x;
                        profile.sourceY = pointOfSupply.y;
                        profile.sourceZ = pointOfSupply.z;
                        profile.sourceRadius = source.SourceRadius;
                        profile.connectionRadius = conduit.ConnectionRadius;
                        profile.machineRadius = conduit.MachineRadius;
                    }
                    break;
                case SpiritPipe pipe:
                    profile.interval = pipe.Interval;
                    profile.amount = pipe.TransferCount;
                    profile.elapsed = pipe.Elapsed;
                    break;
                case Splitter splitter:
                    profile.lastOutput = splitter.LastOutputId;
                    break;
                case StorageContainer chest:
                    profile.slots = chest.SlotCount;
                    break;
                case ItemBarrel barrel:
                    profile.allowed = barrel.AcceptedItems?.Select(i => i ? i.ItemId : "").ToArray();
                    break;
                case MedicineBath bath:
                    // Frozen at departure: the bath takes what the current list still lacks.
                    var wanted = bath.Requirements.Where(r => r.item).GroupBy(r => r.item)
                        .Select(g => (id: g.Key.ItemId, amount: g.Sum(r => r.amount))).ToArray();
                    profile.allowed = wanted.Length > 0 ? wanted.Select(w => w.id).ToArray() : new[] { "" };
                    profile.limits = wanted.Select(w => w.amount).ToArray();
                    break;
                case ResourceExtractor extractor:
                    profile.interval = extractor.Interval;
                    profile.amount = extractor.ExtractionCount;
                    profile.elapsed = extractor.Elapsed;
                    var point = extractor.transform.position;
                    var vein = extractor.TargetVein;
                    // Depleted veins have no active collider. Keep their timer when leaving the site.
                    if (!vein || !OreVeinMount.IsCentered(point, vein))
                        vein = OreVein.Active.FirstOrDefault(v => v && v.gameObject.scene == extractor.gameObject.scene &&
                            Mathf.Abs(v.transform.position.y - point.y) <= 4 && OreVeinMount.IsCentered(point, v));
                    if (vein && vein.VeinData && vein.VeinData.resource)
                    {
                        var definition = vein.VeinData;
                        profile.resource = definition.resource.ItemId;
                        profile.deposit = vein.UniqueId;
                        profile.unlimited = vein.IsUnlimited;
                        if (!vein.IsUnlimited && definition.canRespawn)
                        {
                            profile.renewableYield = definition.totalYield;
                            profile.respawnSeconds = definition.respawnTimeSeconds;
                        }
                    }
                    break;
            }
            return profile;
        }

        private ItemData Item(string id) => string.IsNullOrEmpty(id) ? null :
            owner.allItems?.Find(item => item && item.MatchesSaveId(id));
        private RecipeData Recipe(string id) => string.IsNullOrEmpty(id) || !owner.recipeDatabase ? null :
            owner.recipeDatabase.allRecipes.Find(r => r && r.MatchesSaveId(id));

        public void Activate(SaveData data, string active)
        {
            if (snapshot == data && active == current) return;
            Flush();
            Clear();
            snapshot = data;
            current = active;
            if (data == null || owner.allMachines == null) return;
            var saved = data.machineInventories.ToLookup(e => e.machineGuid);
            var deposits = data.oreVeinEntries.ToLookup(e => e.veinId);
            var pipes = data.pipeConnections.ToLookup(e => e.pipeGuid);
            foreach (var group in data.buildingEntries.Where(b => b.sceneKey != active &&
                !string.IsNullOrEmpty(b.sceneKey)).GroupBy(b => b.sceneKey))
            {
                // Older saves have no profile for unseen sites. Preserve every record until the next visit.
                var site = new FactorySite();
                site.DepositExhausted += WorldState.RecordSpawnerCollection;
                var key = group.Key;
                site.Completed += (machine, recipe) =>
                    EventBus<RemoteBatchEvent>.Raise(new RemoteBatchEvent(key, machine, recipe));
                bool valid = true;
                var ids = new HashSet<string>();
                foreach (var b in group)
                {
                    if (string.IsNullOrEmpty(b.guid) || !ids.Add(b.guid) || b.factory == null || b.factory.version != 1 ||
                        !Add(site, b, saved[b.guid].LastOrDefault(), deposits[b.factory.deposit].LastOrDefault()))
                    {
                        valid = false;
                        break;
                    }
                }
                if (!valid) continue;
                foreach (var b in group)
                    foreach (var link in pipes[b.guid]) site.Connect(link, Item(link.filterItemId));
                world.Include(group.Key, site);
            }
            if (world.Count > 0 && !Services.Get<FactoryTicker>())
                new GameObject("Factory clock").AddComponent<FactoryTicker>();
        }

        private bool Add(FactorySite site, BuildingSaveEntry b, MachineInventorySaveEntry state, OreVeinSaveEntry ore)
        {
            var data = owner.allMachines.Find(m => m && m.MatchesSaveId(b.machineId));
            if (!data) return false;
            var p = b.factory;
            IItemBuffer input = p.slots > 0 ? new SlotInventory(p.slots) : new MachineInventory(p.input);
            var output = p.shared ? input : new MachineInventory(p.output);
            if (state != null)
            {
                if (state.inputItems == null || state.outputItems == null) return false;
                if (state.inputItems.Any(i => !Item(i.essenceId)) || state.outputItems.Any(i => !Item(i.essenceId)))
                    return false;
                InventoryArchive.Read(input, state.inputItems, Item);
                if (!p.shared) InventoryArchive.Read(output, state.outputItems, Item);
            }
            Processor processor = null;
            if (data.machineType is MachineType.Furnace or MachineType.Crusher or MachineType.Mixer or
                MachineType.Distiller or MachineType.Condenser or MachineType.PillPress or MachineType.SpiritField)
            {
                var recipe = Recipe(state?.recipeId);
                if (!string.IsNullOrEmpty(state?.recipeId) && !recipe) return false;
                processor = new Processor(data, recipe, input, output) { Standby = state?.standby ?? false };
                if (!string.IsNullOrEmpty(state?.processingRecipeId) &&
                    !processor.Restore(Recipe(state.processingRecipeId), state.processingTimer, state.processingDuration))
                    return false;
            }
            double remaining = p.renewableYield > 0 && ore != null && ore.remainingYield <= 0
                ? WorldState.GetRemainingRespawn(ore.veinId, p.respawnSeconds) : 0;
            site.Add(b, data, input, output, processor, Item(p.resource), ore, remaining);
            return true;
        }
    }
}
