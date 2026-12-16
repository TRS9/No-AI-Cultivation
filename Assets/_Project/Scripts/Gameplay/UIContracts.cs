using System;
using System.Collections.Generic;
using CultivationGame.Data;
using UnityEngine;

namespace CultivationGame.Gameplay
{
    public interface IInventoryQuery
    {
        Dictionary<ItemData, int> GetItems();
        bool HasItem(ItemData item, int amount = 1);
        bool RemoveItem(ItemData item, int amount = 1);
        void AddItem(ItemData item, int amount = 1);
        void UseEssence(EssenceData essence);
        void UsePill(PillData pill);
    }

    public interface IPlayerVitals
    {
        double currentQi { get; }
        RealmDefinition currentRealm { get; }
        bool isMeditating { get; }
        double MaxQi { get; }
        /// <summary>The next sub-stage threshold, or the ceiling on a major realm's last step.</summary>
        double NextTarget { get; }
        double RealmCeiling { get; }
        bool AtRealmCeiling { get; }
        double MeridianBonus { get; }
        double MeridianCap { get; }
        double PassiveQiRate { get; }
        double MeditationBonusRate { get; }
        double CurrentQiRegenRate { get; }
        /// <summary>The factory's breaker: tripped at 0 Qi, closed again at 25% of maximum.</summary>
        bool FactoryTripped { get; }
        bool HasQiLeap { get; }
        string RealmName { get; }
        string SubStage { get; }
        void BroadcastMaxQi();
    }

    public interface ICraftingQuery
    {
        IInventoryQuery Inventory { get; }
        bool CanCraft(RecipeData recipe);
        string DescribeBlock(RecipeData recipe);
        void TryCraft(RecipeData recipe, Action<bool> onComplete = null);
    }

    public interface IPlacementCommands
    {
        MonoBehaviour HoveredMachine { get; }
        string CurrentPipeRoutingModeLabel { get; }
        bool IsPlacing { get; }
        void StartPlacement(MachineData machine);
        string CostText(MachineData machine);
    }

    public interface ISaveCommands
    {
        RecipeDatabase Recipes { get; }
        IReadOnlyList<ItemData> Items { get; }
        void Save();
        void Load();
        void ReturnToTitle();
        void NewGame();
    }
}
