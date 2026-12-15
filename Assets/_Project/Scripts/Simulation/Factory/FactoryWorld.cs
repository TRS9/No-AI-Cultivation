using System;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Data
{
    [Serializable]
    public sealed class FactoryProfile
    {
        public int version, input, output, slots;
        public bool connected, shared, unlimited;
        public double elapsed;
        public float interval;
        public int amount;
        public string deposit, resource, lastOutput;
        public int renewableYield;
        public float respawnSeconds;
        public string[] allowed;
    }
}

namespace CultivationGame.Systems
{
    /// <summary>Unloaded sites run on the same game clock. Only asset definitions survive scene teardown.</summary>
    public interface IBackgroundProduction
    {
        void Step();
    }

    public sealed class FactoryWorld
    {
        private readonly Dictionary<string, FactorySite> sites = new(StringComparer.Ordinal);
        public int Count => sites.Count;
        public void Clear() => sites.Clear();

        public void Include(string key, FactorySite site) => sites.Add(key, site);

        public double Tick(double available, RealmDefinition realm)
        {
            double cost = 0;
            foreach (var site in sites.Values) cost += site.Tick(Math.Max(0, available - cost), realm);
            return cost;
        }

        public void Flush(List<MachineInventorySaveEntry> inventories)
        {
            foreach (var site in sites.Values) site.Flush(inventories);
        }
    }

    /// <summary>One fixed topology between visits. Rebuilt on departure after any placement, rewiring or demolition.</summary>
    public sealed class FactorySite
    {
        private sealed class Station
        {
            public BuildingSaveEntry Placement;
            public MachineData Data;
            public FactoryProfile Profile => Placement.factory;
            public string Id => Placement.guid;
            public MachineType Kind => Data.machineType;
            public IItemBuffer Input, Output;
            public Processor Processor;
            public readonly TransportModel Timer = new();
            public ItemData Resource, Filter;
            public OreVeinSaveEntry Deposit;
            public double Regrowth;
            public Station Source, Destination;
            public bool Blocked;
            public readonly List<Station> Outlets = new();
            public bool Connected => Source != null && Destination != null && !Blocked;
            public IItemBuffer Feed => Source.Kind == MachineType.SpiritPipe ? Input : Source.Output;

            public ItemData Candidate()
            {
                if (!Connected || Feed == null || Destination.Input == null || ReferenceEquals(Feed, Destination.Input))
                    return null;
                if (Filter) return Feed.HasItem(Filter) && Accepts(Filter) ? Filter : null;
                foreach (var row in Feed.Items)
                    if (row.Value > 0 && Accepts(row.Key)) return row.Key;
                return null;
            }

            private bool Accepts(ItemData item)
            {
                if (!Destination.Input.HasSpaceFor(item)) return false;
                var end = Destination;
                for (int i = 0; i < 512; i++)
                {
                    if (end.Kind != MachineType.SpiritPipe)
                    {
                        if (end.Processor != null) return end.Processor.CanReceiveAutomatically(item);
                        var allowed = end.Profile.allowed;
                        return allowed == null || allowed.Length == 0 || Array.IndexOf(allowed, item.ItemId) >= 0;
                    }
                    if (!end.Connected || (end.Filter && end.Filter != item)) return false;
                    end = end.Destination;
                }
                return false;
            }

            private bool IsTurn()
            {
                if (Source.Kind != MachineType.Splitter) return true;
                var ports = Source.Outlets;
                int start = 0;
                for (int i = 0; i < ports.Count; i++)
                    if (ports[i].Id == Source.Profile.lastOutput) { start = i + 1; break; }
                for (int i = 0; i < ports.Count; i++)
                {
                    var next = ports[(start + i) % ports.Count];
                    if (next.Candidate()) return next == this;
                }
                return false;
            }

            public void Transfer()
            {
                if (!Connected || !Timer.Due(FactorySimulation.Step, Profile.interval)) return;
                for (int i = 0; i < Profile.amount && IsTurn(); i++)
                {
                    var item = Candidate();
                    if (!item || TransportModel.Transfer(Feed, Destination.Input, item, 1) == 0) return;
                    if (Source.Kind == MachineType.Splitter) Source.Profile.lastOutput = Id;
                }
            }

            public void Extract(Action<string> onDepleted)
            {
                if (!Resource || Deposit == null) return;
                if (!Profile.unlimited && Deposit.remainingYield <= 0 && Profile.renewableYield > 0)
                {
                    Regrowth -= FactorySimulation.Step;
                    if (Regrowth <= 1e-7) Deposit.remainingYield = Profile.renewableYield;
                }
                if (!Timer.Due(FactorySimulation.Step, Profile.interval)) return;
                if (!Output.HasSpace(Profile.amount)) return;
                int count = Profile.unlimited ? Profile.amount : Math.Min(Profile.amount, Deposit.remainingYield);
                if (count > 0)
                {
                    int added = Output.TryAdd(Resource, count);
                    if (Profile.unlimited) return;
                    Deposit.remainingYield -= added;
                    if (Deposit.remainingYield == 0 && Profile.renewableYield > 0)
                    {
                        Regrowth = Profile.respawnSeconds;
                        onDepleted?.Invoke(Deposit.veinId);
                    }
                }
            }

            public double Process(double budget, RealmDefinition realm)
            {
                double rate = Math.Max(0, Data.qiConsumptionRate);
                bool powered = rate == 0 || (Profile.connected && budget > 0);
                if (!Processor.Batch.Running)
                    Processor.TryStart(powered, Processor.Recipe && Processor.Recipe.IsUnlockedAt(realm));
                if (!Processor.Batch.Running || Processor.Standby) return 0;
                double charge = Processor.WorkWithinBudget(FactorySimulation.Step, powered, budget);
                if (Processor.Batch.Ready) Processor.Complete();
                return charge;
            }
        }

        private readonly Dictionary<string, Station> nodes = new(StringComparer.Ordinal);
        private readonly List<Station> order = new();
        private readonly FactorySimulation clock = new();
        public event Action<string> DepositExhausted;

        public void Add(BuildingSaveEntry placement, MachineData data, IItemBuffer input, IItemBuffer output,
            Processor processor = null, ItemData resource = null, OreVeinSaveEntry deposit = null,
            double regrowthSeconds = 0)
        {
            var node = new Station
            {
                Placement = placement, Data = data, Input = input, Output = output,
                Processor = processor, Resource = resource, Deposit = deposit
            };
            node.Regrowth = regrowthSeconds;
            node.Timer.Elapsed = node.Profile.elapsed;
            nodes.Add(node.Id, node);
            order.Add(node);
        }

        public void Connect(PipeConnectionSaveEntry link, ItemData filter)
        {
            if (link.openEnd || string.IsNullOrEmpty(link.sourceGuid) || string.IsNullOrEmpty(link.destGuid) ||
                !nodes.TryGetValue(link.pipeGuid, out var pipe) ||
                !nodes.TryGetValue(link.sourceGuid, out var from) || !nodes.TryGetValue(link.destGuid, out var to)) return;
            pipe.Source = from;
            pipe.Destination = to;
            pipe.Filter = filter;
            pipe.Blocked = !string.IsNullOrEmpty(link.filterItemId) && !filter;
            from.Outlets.Add(pipe);
        }

        public double Tick(double available, RealmDefinition realm)
        {
            double cost = 0;
            foreach (var node in order)
            {
                if (node.Processor != null) cost += node.Process(Math.Max(0, available - cost), realm);
                else if (node.Kind == MachineType.ResourceExtractor) node.Extract(DepositExhausted);
                else if (node.Kind == MachineType.SpiritPipe) node.Transfer();
                else if (node.Kind == MachineType.ItemBarrel && node.Input.TotalCount() > 0 && node.Output.HasSpace())
                    foreach (var entry in node.Input.GetSnapshot())
                        TransportModel.Transfer(node.Input, node.Output, entry.Key, entry.Value);
            }
            return cost;
        }

        public double Advance(double seconds, double available, RealmDefinition realm)
        {
            double spent = 0;
            clock.Advance(Math.Min(28800, seconds), () => spent += Tick(Math.Max(0, available - spent), realm));
            return spent;
        }

        public void Flush(List<MachineInventorySaveEntry> inventories)
        {
            inventories.RemoveAll(row => nodes.ContainsKey(row.machineGuid));
            foreach (var node in order)
            {
                node.Profile.elapsed = node.Timer.Elapsed;
                var p = node.Processor;
                var record = new MachineInventorySaveEntry { machineGuid = node.Id };
                if (p != null)
                {
                    record.standby = p.Standby;
                    if (p.Recipe) record.recipeId = p.Recipe.RecipeId;
                    if (p.Paid)
                    {
                        record.processingRecipeId = p.Paid.RecipeId;
                        record.processingTimer = (float)p.Batch.Progress;
                        record.processingDuration = (float)p.Batch.Duration;
                    }
                }
                InventoryArchive.Write(node.Input, record.inputItems);
                if (!ReferenceEquals(node.Input, node.Output)) InventoryArchive.Write(node.Output, record.outputItems);
                if (record.standby || record.recipeId != null || record.processingRecipeId != null ||
                    record.inputItems.Count > 0 || record.outputItems.Count > 0) inventories.Add(record);
            }
        }
    }
}
