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
        double cultivationProgress { get; }
        RealmDefinition currentRealm { get; }
        bool isMeditating { get; }
        double MaxQi { get; }
        double CultivationRequired { get; }
        double MeditationCultivationRate { get; }
        double BreakthroughQiCost { get; }
        double PassiveQiRate { get; }
        double MeditationBonusRate { get; }
        double CurrentQiRegenRate { get; }
        bool CultivationReady { get; }
        bool CanBreakthrough { get; }
        bool HasQiLeap { get; }
        string RealmName { get; }
        string SubStage { get; }
        void BroadcastCultivation();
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
