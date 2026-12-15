using UnityEngine;
using UnityEngine.SceneManagement;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;

namespace CultivationGame.Systems
{
    /// <summary>Local workshop commission; saved separately from the hub tutorial.</summary>
    public class GrottoWorkshop : MonoBehaviour, IInteractable, IInteractPrompt
    {
        [SerializeField] private ItemData ironOre, spiritHerb, ironIngot, copperOre;
        [SerializeField] private RecipeData pillRecipe;
        public int Step => !WorkshopProgress.State.suppliesClaimed ? 0 : WorkshopProgress.State.ingotsProduced < 3 ? 1
            : !WorkshopProgress.State.pillCrafted ? 2 : !WorkshopProgress.State.rewardClaimed ? 3 : 4;
        public string InteractPrompt => Step == 0 ? "Workshop Ledger — Collect starter supplies" : Step == 3
            ? "Workshop Ledger — Claim 24 Copper Ore" : "Workshop Ledger — Review commission";

        private void OnEnable()
        {
            EventBus<MachineProcessingCompletedEvent>.Subscribe(ReceiveMachineProcessingCompleted);
            EventBus<CraftingCompletedEvent>.Subscribe(ReceiveCraftingCompleted);
        }
        private void OnDisable()
        {
            EventBus<MachineProcessingCompletedEvent>.Unsubscribe(ReceiveMachineProcessingCompleted);
            EventBus<CraftingCompletedEvent>.Unsubscribe(ReceiveCraftingCompleted);
        }
        private void Start() => Announce();
        private void ReceiveMachineProcessingCompleted(MachineProcessingCompletedEvent value) => Produced(value.Machine.Resolve<UnityEngine.MonoBehaviour>(), value.Recipe);

        private void Produced(MonoBehaviour machine, RecipeData recipe)
        {
            if (machine == null || machine.gameObject.scene != gameObject.scene || recipe == null || recipe.outputs == null) return;
            int before = WorkshopProgress.State.ingotsProduced;
            foreach (var output in recipe.outputs)
                if (output.item == ironIngot) WorkshopProgress.State.ingotsProduced = (int)System.Math.Min(3L, (long)WorkshopProgress.State.ingotsProduced + output.amount);
            if (before != WorkshopProgress.State.ingotsProduced) Announce();
        }
        private void ReceiveCraftingCompleted(CraftingCompletedEvent value) => Crafted(value.Recipe);

        private void Crafted(RecipeData recipe)
        {
            if (SceneManager.GetActiveScene() != gameObject.scene || recipe != pillRecipe || WorkshopProgress.State.pillCrafted) return;
            WorkshopProgress.State.pillCrafted = true;
            Announce();
        }
        public void Interact(GameObject user)
        {
            var inventory = user != null ? user.GetComponent<PlayerInventory>() : null;
            if (inventory == null) return;
            if (Step == 0)
            {
                if (ironOre == null || spiritHerb == null) return;
                WorkshopProgress.State.suppliesClaimed = true;
                inventory.AddItem(ironOre, 80); inventory.AddItem(spiritHerb, 3);
                NotificationEvent.Publish("Workshop supplies: 80 Iron Ore + 3 Spirit Herbs. Build a crusher and furnace, then connect their Qi.");
            }
            else if (Step == 3)
            {
                if (copperOre == null) return;
                WorkshopProgress.State.rewardClaimed = true;
                inventory.AddItem(copperOre, 24);
                NotificationEvent.Publish("Workshop commission complete: +24 Copper Ore. Your machines remain here when you leave.");
            }
            else NotificationEvent.Publish(Step == 4 ? "Commission completed. Expand the workshop or take the jade gate back to the prison." : "Smelt 3 Iron Ingots here, then refine an Iron Marrow Pill at the alchemy table.");
            Announce();
        }
        public void Announce()
        {
            string[] titles = { "Claim workshop supplies", $"Smelt Iron Ingots ({WorkshopProgress.State.ingotsProduced}/3)", "Refine an Iron Marrow Pill", "Collect your workshop reward", "Workshop established" };
            string[] hints = { "Press E at the copper ledger beside the alchemy table. Starter supplies are available once.",
                "Build a Crusher and Furnace. Place a Qi Conduit near the table; feed Iron Ore, then transfer powder to the furnace.",
                "Take 2 ingots and 1 Spirit Herb to the alchemy table. Keep 5 Qi for refining.",
                "Return to the copper ledger for 24 Copper Ore. The jade arch leads back to the prison.", "Return through the jade arch whenever you are ready." };
            WorkshopObjectiveChangedEvent.Publish(titles[Step], hints[Step], Step, 4);
        }
    }
}
