using System;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Simulation.Factory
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
        public bool hasSource;
        public float sourceX, sourceY, sourceZ, sourceRadius, connectionRadius, machineRadius;
        public int renewableYield;
        public float respawnSeconds;
        public string[] allowed;
        /// <summary>Optional: most of each <see cref="allowed"/> item the input may hold (the medicine bath's list).</summary>
        public int[] limits;
    }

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
        private sealed class Station : ITransportRoute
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
            public object Origin => Source;
            public bool Connected => Source != null && Destination != null && !Blocked;
            public IItemBuffer Feed => Source.Kind == MachineType.SpiritPipe ? Input : Source.Output;

            public IItemBuffer Target => Destination.Input;
            public ITransportRoute Next => Destination.Kind == MachineType.SpiritPipe ? Destination : null;
            ItemData ITransportRoute.Filter => Filter;
            public bool AcceptsAtEnd(ItemData item)
            {
                if (Destination.Processor != null) return Destination.Processor.CanReceiveAutomatically(item);
                var allowed = Destination.Profile.allowed;
                if (allowed == null || allowed.Length == 0) return true;
                int index = Array.IndexOf(allowed, item.ItemId);
                if (index < 0) return false;
                var limits = Destination.Profile.limits;
                if (limits == null || index >= limits.Length) return true;
                return Destination.Input.Items.TryGetValue(item, out int held) ? held < limits[index] : limits[index] > 0;
            }

            private bool IsTurn()
            {
                if (Source.Kind != MachineType.Splitter) return true;
                Station previous = null;
                foreach (var port in Source.Outlets)
                    if (port.Id == Source.Profile.lastOutput) { previous = port; break; }
                return TransportRules.IsTurn(Source.Outlets, previous, this);
            }

            public void Transfer()
            {
                if (!Connected || !Timer.Due(FactorySimulation.Step, Profile.interval)) return;
                for (int i = 0; i < Profile.amount && IsTurn(); i++)
                {
                    if (!TransportRules.TransferOne(this)) return;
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
                int count = ExtractionModel.Available(Profile.amount, Profile.unlimited, Deposit.remainingYield);
                if (!Output.HasSpace(count)) return;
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

            public double Process(double budget, RealmDefinition realm, Action<MachineData, RecipeData> completed)
            {
                double rate = Math.Max(0, Data.qiConsumptionRate);
                bool powered = rate == 0 || (Profile.connected && budget > 0);
                if (!Processor.Batch.Running)
                    Processor.TryStart(powered, Processor.Recipe && Processor.Recipe.IsUnlockedAt(realm));
                if (!Processor.Batch.Running || Processor.Standby) return 0;
                double charge = Processor.WorkWithinBudget(FactorySimulation.Step, powered, budget);
                if (Processor.Batch.Ready && Processor.Complete() is RecipeData product)
                    completed?.Invoke(Data, product);
                return charge;
            }
        }

        private readonly Dictionary<string, Station> nodes = new(StringComparer.Ordinal);
        private readonly List<Station> order = new();
        private readonly FactorySimulation clock = new();
        public event Action<string> DepositExhausted;
        public event Action<MachineData, RecipeData> Completed;
        private readonly QiGridModel grid = new();
        private readonly List<Station> conduits = new();
        private bool topologyDirty;

        // A site retains its own source, including its position when the player left.
        // Old profiles have only a coverage bit. Leave it intact until the first visit.
        private void RebuildGrid()
        {
            topologyDirty = false;
            if (conduits.Count == 0 || !conduits[0].Profile.hasSource) return;
            var source = conduits[0].Profile;
            for (int i = 0; i < conduits.Count; i++)
            {
                var c = conduits[i];
                grid.Set(i, Point(c.Placement), c.Profile.connectionRadius, c.Profile.machineRadius);
            }
            grid.Connect(conduits.Count, new UnityEngine.Vector3(source.sourceX, source.sourceY, source.sourceZ),
                source.sourceRadius);
            foreach (var machine in order)
                if (machine.Processor != null) machine.Profile.connected = grid.Covers(Point(machine.Placement));
        }

        private static UnityEngine.Vector3 Point(BuildingSaveEntry b) => new(b.posX, b.posY, b.posZ);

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
            if (node.Kind == MachineType.QiConduit) conduits.Add(node);
            topologyDirty = true;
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
            if (topologyDirty) RebuildGrid();
            double cost = 0;
            foreach (var node in order)
            {
                if (node.Processor != null) cost += node.Process(Math.Max(0, available - cost), realm, Completed);
                else if (node.Kind == MachineType.ResourceExtractor) node.Extract(DepositExhausted);
                else if (node.Kind == MachineType.SpiritPipe) node.Transfer();
                else if (node.Kind == MachineType.ItemBarrel) TransportRules.Drain(node.Input, node.Output);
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
