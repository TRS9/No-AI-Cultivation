using UnityEngine;
using CultivationGame.Core;

namespace CultivationGame.Data
{
    public readonly struct CraftingStartedEvent : IGameEvent
    {
        public RecipeData Recipe { get; }

        public CraftingStartedEvent(RecipeData recipe)
        {
            Recipe = recipe;
        }

        public static void Publish(RecipeData recipe) =>
            EventBus<CraftingStartedEvent>.Raise(new CraftingStartedEvent(recipe));
    }

    public readonly struct CraftingCompletedEvent : IGameEvent
    {
        public RecipeData Recipe { get; }

        public CraftingCompletedEvent(RecipeData recipe)
        {
            Recipe = recipe;
        }

        public static void Publish(RecipeData recipe) =>
            EventBus<CraftingCompletedEvent>.Raise(new CraftingCompletedEvent(recipe));
    }

    public readonly struct CraftingFailedEvent : IGameEvent
    {
        public RecipeData Recipe { get; }

        public CraftingFailedEvent(RecipeData recipe)
        {
            Recipe = recipe;
        }

        public static void Publish(RecipeData recipe) =>
            EventBus<CraftingFailedEvent>.Raise(new CraftingFailedEvent(recipe));
    }

    public readonly struct CraftingProgressChangedEvent : IGameEvent
    {
        public RecipeData Recipe { get; }
        public float Progress { get; }

        public CraftingProgressChangedEvent(RecipeData recipe, float progress)
        {
            Recipe = recipe;
            Progress = progress;
        }

        public static void Publish(RecipeData recipe, float progress) =>
            EventBus<CraftingProgressChangedEvent>.Raise(new CraftingProgressChangedEvent(recipe, progress));
    }

    public readonly struct PillConsumedEvent : IGameEvent
    {
        public PillData Pill { get; }

        public PillConsumedEvent(PillData pill)
        {
            Pill = pill;
        }

        public static void Publish(PillData pill) =>
            EventBus<PillConsumedEvent>.Raise(new PillConsumedEvent(pill));
    }

    public readonly struct PillEffectsAppliedEvent : IGameEvent
    {
        public PillData Pill { get; }
        public float Effectiveness { get; }
        /// <summary>Qi put back into the pool, up to the maximum.</summary>
        public double Refilled { get; }
        /// <summary>Permanent maximum Qi the dose added.</summary>
        public double MaxQiGained { get; }
        /// <summary>Permanent regeneration (Qi/s) the dose added.</summary>
        public double RegenGained { get; }

        public PillEffectsAppliedEvent(PillData pill, float effectiveness, double refilled = 0,
            double maxQiGained = 0, double regenGained = 0)
        {
            Pill = pill;
            Effectiveness = effectiveness;
            Refilled = refilled;
            MaxQiGained = maxQiGained;
            RegenGained = regenGained;
        }

        public static void Publish(PillData pill, float effectiveness, double refilled = 0,
            double maxQiGained = 0, double regenGained = 0) =>
            EventBus<PillEffectsAppliedEvent>.Raise(
                new PillEffectsAppliedEvent(pill, effectiveness, refilled, maxQiGained, regenGained));
    }

    public readonly struct MachinePlacedEvent : IGameEvent
    {
        public MachineData Machine { get; }
        public Vector3 Position { get; }
        public Quaternion Rotation { get; }

        public MachinePlacedEvent(MachineData machine, Vector3 position, Quaternion rotation)
        {
            Machine = machine;
            Position = position;
            Rotation = rotation;
        }

        public static void Publish(MachineData machine, Vector3 position, Quaternion rotation) =>
            EventBus<MachinePlacedEvent>.Raise(new MachinePlacedEvent(machine, position, rotation));
    }

    public readonly struct BuildModeGhostStartedEvent : IGameEvent
    {
        public MachineData Machine { get; }

        public BuildModeGhostStartedEvent(MachineData machine)
        {
            Machine = machine;
        }

        public static void Publish(MachineData machine) =>
            EventBus<BuildModeGhostStartedEvent>.Raise(new BuildModeGhostStartedEvent(machine));
    }

    public readonly struct BuildModeGhostCancelledEvent : IGameEvent
    {
        public static void Publish() =>
            EventBus<BuildModeGhostCancelledEvent>.Raise(new BuildModeGhostCancelledEvent());
    }

    public readonly struct MachineRemovedEvent : IGameEvent
    {
        public MachineData Machine { get; }
        public UnityEngine.Vector3 Position { get; }

        public MachineRemovedEvent(MachineData machine, UnityEngine.Vector3 position)
        {
            Machine = machine;
            Position = position;
        }

        public static void Publish(MachineData machine, UnityEngine.Vector3 position) =>
            EventBus<MachineRemovedEvent>.Raise(new MachineRemovedEvent(machine, position));
    }

    public readonly struct MachineInteractedEvent : IGameEvent
    {
        public ComponentId Machine { get; }

        public MachineInteractedEvent(Component machine)
        {
            Machine = new ComponentId(machine);
        }

        public static void Publish(Component machine) =>
            EventBus<MachineInteractedEvent>.Raise(new MachineInteractedEvent(machine));
    }

    // A remote batch has no scene component. Audio, effects and local UI should not play in the player's room.
    public readonly struct RemoteBatchEvent : IGameEvent
    {
        public readonly string Site;
        public readonly MachineData Machine;
        public readonly RecipeData Recipe;
        public RemoteBatchEvent(string site, MachineData machine, RecipeData recipe)
        {
            Site = site;
            Machine = machine;
            Recipe = recipe;
        }
    }

    public readonly struct MachineProcessingCompletedEvent : IGameEvent
    {
        public ComponentId Machine { get; }
        public RecipeData Recipe { get; }

        public MachineProcessingCompletedEvent(Component machine, RecipeData recipe)
        {
            Machine = new ComponentId(machine);
            Recipe = recipe;
        }

        public static void Publish(Component machine, RecipeData recipe) =>
            EventBus<MachineProcessingCompletedEvent>.Raise(new MachineProcessingCompletedEvent(machine, recipe));
    }

    public readonly struct MachineInventoryChangedEvent : IGameEvent
    {
        public ComponentId Machine { get; }

        public MachineInventoryChangedEvent(Component machine)
        {
            Machine = new ComponentId(machine);
        }

        public static void Publish(Component machine) =>
            EventBus<MachineInventoryChangedEvent>.Raise(new MachineInventoryChangedEvent(machine));
    }

    public readonly struct MachineStalledEvent : IGameEvent
    {
        public ComponentId Machine { get; }

        public MachineStalledEvent(Component machine)
        {
            Machine = new ComponentId(machine);
        }

        public static void Publish(Component machine) =>
            EventBus<MachineStalledEvent>.Raise(new MachineStalledEvent(machine));
    }

    public readonly struct PipeConnectedEvent : IGameEvent
    {
        public ComponentId Pipe { get; }
        public ComponentId Source { get; }
        public ComponentId Destination { get; }

        public PipeConnectedEvent(Component pipe, Component source, Component destination)
        {
            Pipe = new ComponentId(pipe);
            Source = new ComponentId(source);
            Destination = new ComponentId(destination);
        }

        public static void Publish(Component pipe, Component source, Component destination) =>
            EventBus<PipeConnectedEvent>.Raise(new PipeConnectedEvent(pipe, source, destination));
    }

    public readonly struct PipeDisconnectedEvent : IGameEvent
    {
        public ComponentId Pipe { get; }

        public PipeDisconnectedEvent(Component pipe)
        {
            Pipe = new ComponentId(pipe);
        }

        public static void Publish(Component pipe) =>
            EventBus<PipeDisconnectedEvent>.Raise(new PipeDisconnectedEvent(pipe));
    }

    public readonly struct PipeInteractedEvent : IGameEvent
    {
        public ComponentId Pipe { get; }

        public PipeInteractedEvent(Component pipe)
        {
            Pipe = new ComponentId(pipe);
        }

        public static void Publish(Component pipe) =>
            EventBus<PipeInteractedEvent>.Raise(new PipeInteractedEvent(pipe));
    }

    public readonly struct QiNetworkChangedEvent : IGameEvent
    {
        public float Demand { get; }
        public float Available { get; }

        public QiNetworkChangedEvent(float demand, float available)
        {
            Demand = demand;
            Available = available;
        }

        public static void Publish(float demand, float available) =>
            EventBus<QiNetworkChangedEvent>.Raise(new QiNetworkChangedEvent(demand, available));
    }

    public readonly struct ResourceExtractedEvent : IGameEvent
    {
        public ItemData Resource { get; }
        public int Amount { get; }

        public ResourceExtractedEvent(ItemData resource, int amount)
        {
            Resource = resource;
            Amount = amount;
        }

        public static void Publish(ItemData resource, int amount) =>
            EventBus<ResourceExtractedEvent>.Raise(new ResourceExtractedEvent(resource, amount));
    }

    public readonly struct EnemyDamagedEvent : IGameEvent
    {
        public ComponentId Enemy { get; }
        public float Damage { get; }

        public EnemyDamagedEvent(Component enemy, float damage)
        {
            Enemy = new ComponentId(enemy);
            Damage = damage;
        }

        public static void Publish(Component enemy, float damage) =>
            EventBus<EnemyDamagedEvent>.Raise(new EnemyDamagedEvent(enemy, damage));
    }

    public readonly struct EnemyDiedEvent : IGameEvent
    {
        public ComponentId Enemy { get; }

        public EnemyDiedEvent(Component enemy)
        {
            Enemy = new ComponentId(enemy);
        }

        public static void Publish(Component enemy) =>
            EventBus<EnemyDiedEvent>.Raise(new EnemyDiedEvent(enemy));
    }

    public readonly struct EnemySpawnedEvent : IGameEvent
    {
        public ComponentId Enemy { get; }

        public EnemySpawnedEvent(Component enemy)
        {
            Enemy = new ComponentId(enemy);
        }

        public static void Publish(Component enemy) =>
            EventBus<EnemySpawnedEvent>.Raise(new EnemySpawnedEvent(enemy));
    }

    public readonly struct LootDroppedEvent : IGameEvent
    {
        public ItemData Item { get; }
        public int Amount { get; }
        public UnityEngine.Vector3 Position { get; }

        public LootDroppedEvent(ItemData item, int amount, UnityEngine.Vector3 position)
        {
            Item = item;
            Amount = amount;
            Position = position;
        }

        public static void Publish(ItemData item, int amount, UnityEngine.Vector3 position) =>
            EventBus<LootDroppedEvent>.Raise(new LootDroppedEvent(item, amount, position));
    }

    public readonly struct DialogueRequestedEvent : IGameEvent
    {
        public NPCData Npc { get; }

        public DialogueRequestedEvent(NPCData npc)
        {
            Npc = npc;
        }

        public static void Publish(NPCData npc) =>
            EventBus<DialogueRequestedEvent>.Raise(new DialogueRequestedEvent(npc));
    }
}
