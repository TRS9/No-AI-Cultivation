using CultivationGame.Gameplay;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using CultivationGame.Player;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Simulation.Factory;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Factory
{
    public partial class MachineInspectUI
    {
        // ------------------------------------------------------------------ //
        //  Status display
        // ------------------------------------------------------------------ //

        private void UpdateStatus()
        {
            if (_statusLabel == null || _currentConnectable == null) return;

            var mono = _currentConnectable as MonoBehaviour;
            var feedback = mono != null ? mono.GetComponent<MachineView>() : null;
            string status;
            if (_currentMachine != null)
            {
                var state = MachineView.EvaluateProduction(_currentMachine);
                status = MachineView.Describe(state, _currentMachine);
                // The progress bar owns the live percentage. Repeating it here on
                // the slower status refresh made the two numbers disagree.
                if (state == MachineView.Status.Running) status = "Running";
                if (state == MachineView.Status.NoInput)
                    status = "Waiting for input — " + MissingInputSummary(_currentMachine);
            }
            else if (_currentConnectable is SpiritPipe pipe)
            {
                status = pipe.FlowStatus;
                if (_pipeRouteLabel != null)
                    _pipeRouteLabel.text = $"{pipe.ConnectionSummary}\n{SpiritPipeRoute.ModeLabel(pipe.RoutingMode)} · {pipe.Length:0.#} m";
            }
            else if (feedback != null)
            {
                status = MachineView.Describe(feedback.CurrentStatus, _currentMachine);
            }
            else if (_currentConnectable is ResourceExtractor ext)
                status = ext.HasTarget ? "Mining" : "No vein beneath the drill";
            else
                status = "Active";

            _statusLabel.text = $"Status: {status}";
            if (_standbyButton != null && _currentMachine != null)
                _standbyButton.text = _currentMachine.IsStandby ? "Resume machine" : "Standby";

            if (_powerLabel != null)
            {
                var data = _currentConnectable.MachineData;
                var recipe = _currentMachine != null ? _currentMachine.CurrentRecipe : null;
                double rate = data != null ? data.QiDraw(recipe) : 0;
                if (rate <= 0f) _powerLabel.text = "Power: none needed";
                else
                {
                    bool powered = _currentMachine != null && _currentMachine.IsPowered;
                    bool drawing = powered && _currentMachine.IsProcessing && !_currentMachine.IsWaitingForOutput &&
                        !_currentMachine.IsStandby;
                    string supply = powered ? (drawing ? "drawing Qi" : "connected") : MachineView.PowerProblem(_currentMachine);
                    if (_currentMachine != null && _currentMachine.IsStandby) supply = "standby — no Qi draw";
                    string tier = recipe != null && recipe.QiScale > 1 ? $" (tier ×{recipe.QiScale:N0})" : "";
                    _powerLabel.text = $"Power: {rate:N1} Qi/s while working{tier}  ·  {supply}";
                }
            }
        }

        private string MissingInputSummary(BaseMachine machine)
        {
            var recipe = machine.CurrentRecipe;
            if (recipe == null || recipe.inputs == null) return "";
            var parts = new List<string>();
            foreach (var input in recipe.inputs)
            {
                if (input.item == null) continue;
                int have = 0;
                if (machine.InputInventory != null && machine.InputInventory.Items.TryGetValue(input.item, out int c)) have = c;
                if (have < input.amount) parts.Add($"{input.item.DisplayName} {have}/{input.amount}");
            }
            return parts.Count == 0 ? "output space" : "need " + string.Join(", ", parts);
        }

        private void UpdateProgress()
        {
            if (_progressBar == null || _currentMachine == null) return;

            float progress = _currentMachine.ProcessingProgress;
            _progressBar.value = progress * 100f;

            // The bar slides every frame, but its caption takes at most 101 distinct
            // values per batch — so only build the string when one of them changes.
            int percent = _currentMachine.IsProcessing ? Mathf.RoundToInt(progress * 100f) : -1;
            if (percent == _lastPercent) return;
            _lastPercent = percent;
            _progressBar.title = percent >= 0 ? $"{percent}%" : "Idle";
        }

        private void UpdateTime()
        {
            if (_timeLabel == null || _currentMachine == null) return;

            // Shown to a tenth of a second, so it can only change ten times a second.
            int tenths = _currentMachine.IsProcessing
                ? Mathf.RoundToInt(_currentMachine.ProcessingTimer * 10f) : -1;
            if (tenths == _lastTimeTenths) return;
            _lastTimeTenths = tenths;
            _timeLabel.text = tenths >= 0
                ? $"Time: {_currentMachine.ProcessingTimer:F1}s / {_currentMachine.ProcessingDuration:F1}s"
                : "Time: --";
        }

        private void UpdateRecipeLabel()
        {
            if (_recipeLabel == null || _currentMachine == null) return;

            var recipe = _currentMachine.CurrentRecipe;
            if (recipe == null)
            {
                _recipeLabel.text = "Recipe: none selected";
                return;
            }

            string inputNames = BuildIngredientNames(recipe.inputs);
            string outputNames = BuildIngredientNames(recipe.outputs);
            _recipeLabel.text = $"Recipe: {inputNames} → {outputNames}  ({recipe.craftingDuration:0.#}s)";
        }

        private static string BuildIngredientNames(List<RecipeIngredient> ingredients)
        {
            if (ingredients == null || ingredients.Count == 0) return "---";

            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < ingredients.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                var ing = ingredients[i];
                sb.Append(ing.amount).Append("× ").Append((ing.item != null ? ing.item.DisplayName : "?"));
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ //
        //  Recipe dropdown
        // ------------------------------------------------------------------ //

        private void PopulateRecipes()
        {
            if (_recipeDropdown == null || _currentMachine == null) return;

            _availableRecipes.Clear();

            if (recipeDatabase != null && _currentMachine.MachineData != null)
                _availableRecipes = recipeDatabase.GetRecipesForMachine(
                    _currentMachine.MachineData.machineType).FindAll(r => r.IsValid && !r.hideFromPlayerMenu);

            var choices = new List<string>();
            int selectedIndex = -1;

            for (int i = 0; i < _availableRecipes.Count; i++)
            {
                var recipe = _availableRecipes[i];
                choices.Add(recipe.recipeName + (_currentMachine.IsRecipeUnlocked(recipe) ? ""
                    : " — " + recipe.LockedReason(Services.Get<IPlayerVitals>()?.currentRealm).ToLowerInvariant()));
                if (_currentMachine.CurrentRecipe == _availableRecipes[i])
                    selectedIndex = i;
            }

            _recipeDropdown.choices = choices;
            _recipeDropdown.SetValueWithoutNotify(selectedIndex >= 0 ? choices[selectedIndex] : (choices.Count > 0 ? choices[0] : ""));

            // Auto-select first recipe if none is set
            if (_currentMachine.CurrentRecipe == null && _availableRecipes.Count > 0)
                _currentMachine.SetRecipe(_availableRecipes[0]);
        }

        // ------------------------------------------------------------------ //
        //  Slot display
        // ------------------------------------------------------------------ //

        private void UpdateSlots()
        {
            if (_currentConnectable == null) return;
            RebuildSlotContainer(_inputContainer, _currentConnectable.InputInventory, true);
            if (_outputContainer != null && _currentConnectable.InputInventory != null &&
                ReferenceEquals(_currentConnectable.InputInventory, _currentConnectable.OutputInventory))
            {
                _outputContainer.Clear();
                var shared = new Label("Outgoing pipes draw from the same buffer.");
                shared.AddToClassList("inspect-slot__empty");
                _outputContainer.Add(shared);
                return;
            }
            RebuildSlotContainer(_outputContainer, _currentConnectable.OutputInventory, false);
        }

        private void RebuildSlotContainer(VisualElement container, IItemBuffer inventory, bool isInput)
        {
            if (container == null) return;
            container.Clear();
            if (inventory == null)
            {
                var none = new Label(isInput ? "(no input)" : "(no output)");
                none.AddToClassList("inspect-slot__empty");
                container.Add(none);
                return;
            }

            var snapshot = inventory.Items;
            int capacity = inventory.MaxCapacity;
            var listed = new HashSet<ItemData>();

            // Recipe requirements first (have/need), then whatever else is stored.
            if (isInput && _currentMachine != null && _currentMachine.CurrentRecipe != null && _currentMachine.CurrentRecipe.inputs != null)
            {
                foreach (var req in _currentMachine.CurrentRecipe.inputs)
                {
                    if (req.item == null || !listed.Add(req.item)) continue;
                    snapshot.TryGetValue(req.item, out int have);
                    int playerHas = 0;
                    if (BoundPlayerInventory != null) BoundPlayerInventory.GetItems().TryGetValue(req.item, out playerHas);
                    AddSlot(container, req.item,
                        $"{req.item.DisplayName}\nIn machine: {have} / {req.amount} per batch\nYou carry: {playerHas}", have >= req.amount);
                }
            }
            foreach (var kv in snapshot)
            {
                if (listed.Contains(kv.Key)) continue;
                AddSlot(container, kv.Key, capacity > 0 ? $"{kv.Key.DisplayName} ×{kv.Value}\nBuffer: {inventory.TotalCount()}/{capacity}"
                    : $"{kv.Key.DisplayName}  ×{kv.Value}", true);
            }

            if (container.childCount == 0)
            {
                var empty = new Label("(empty)");
                empty.AddToClassList("inspect-slot__empty");
                container.Add(empty);
            }
        }

        private VisualTreeAsset slotTemplate;

        private void AddSlot(VisualElement container, ItemData item, string text, bool satisfied)
        {
            var slot = slotTemplate.CreateRow<VisualElement>();
            var icon = slot.Q("SlotIcon");
            if (item && item.icon) icon.style.backgroundImage = new StyleBackground(item.icon);
            else icon.RemoveFromHierarchy();
            var label = slot.Q<Label>("SlotText");
            label.text = text;
            label.EnableInClassList("is-bad", !satisfied);
            container.Add(slot);
        }

        // ------------------------------------------------------------------ //
        //  "Take all" – empty all items to player
        // ------------------------------------------------------------------ //

        private void EmptyAllToPlayer()
        {
            if (_currentConnectable == null) return;
            if (BoundPlayerInventory == null) BoundPlayerInventory = Services.Get<IInventoryQuery>();
            if (BoundPlayerInventory == null) return;

            int moved = TransferAllFromInventory(_currentConnectable.InputInventory);
            if (!ReferenceEquals(_currentConnectable.InputInventory, _currentConnectable.OutputInventory))
                moved += TransferAllFromInventory(_currentConnectable.OutputInventory);

            if (moved == 0) NotificationEvent.Publish("Nothing to take", NotificationKind.Info);
            InventoryChangedEvent.Publish();
            if (_currentConnectable is MonoBehaviour mb)
                MachineInventoryChangedEvent.Publish(mb);
        }

        // ------------------------------------------------------------------ //
        //  "Insert" – transfer recipe inputs from player to machine
        // ------------------------------------------------------------------ //

        private void TransferFromPlayer()
        {
            if (_currentMachine == null) return;
            if (BoundPlayerInventory == null) BoundPlayerInventory = Services.Get<IInventoryQuery>();
            if (BoundPlayerInventory == null) return;

            var recipe = _currentMachine.CurrentRecipe;
            if (recipe == null || recipe.inputs == null)
            {
                NotificationEvent.Publish("Select a recipe first", NotificationKind.Warning);
                return;
            }

            int inserted = 0;
            var missing = new List<string>();
            foreach (var ingredient in recipe.inputs)
            {
                if (ingredient.item == null) continue;

                int needed = ingredient.amount;
                int have = 0; BoundPlayerInventory.GetItems().TryGetValue(ingredient.item, out have);
                int give = Mathf.Min(needed, have);
                if (give <= 0) { missing.Add($"{needed} {ingredient.item.DisplayName}"); continue; }

                int added = _currentMachine.InputInventory.TryAdd(ingredient.item, give);
                if (added > 0) { BoundPlayerInventory.RemoveItem(ingredient.item, added); inserted += added; }
                if (give < needed) missing.Add($"{needed - give} more {ingredient.item.DisplayName}");
            }

            if (missing.Count > 0)
                NotificationEvent.Publish("Missing: " + string.Join(", ", missing), NotificationKind.Warning);
            else if (inserted > 0)
                NotificationEvent.Publish($"Inserted one batch into " +
                    $"{(_currentMachine.MachineData != null ? _currentMachine.MachineData.machineName : "the machine")}",
                        NotificationKind.Info);

            InventoryChangedEvent.Publish();
            MachineInventoryChangedEvent.Publish(_currentMachine);
        }

        private int TransferAllFromInventory(IItemBuffer inventory)
        {
            if (inventory == null) return 0;
            int moved = 0;
            var snapshot = inventory.GetSnapshot();
            foreach (var kv in snapshot)
            {
                int removed = inventory.TryRemove(kv.Key, kv.Value);
                if (removed <= 0) continue;
                BoundPlayerInventory.AddItem(kv.Key, removed); // one event per stack, not per item
                ResourceExtractedEvent.Publish(kv.Key, removed); // taken by hand: show "+N item"
                moved += removed;
            }
            return moved;
        }
    }
}
