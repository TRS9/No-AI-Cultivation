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
        private void PopulatePipeFilters()
        {
            if (_pipeFilterDropdown == null || _currentConnectable is not SpiritPipe pipe) return;

            _pipeFilterItems.Clear();
            var seen = new HashSet<ItemData>();
            if (Services.Get<ISaveCommands>() != null && Services.Get<ISaveCommands>().Items != null)
            {
                foreach (var item in Services.Get<ISaveCommands>().Items)
                    if (item != null && seen.Add(item)) _pipeFilterItems.Add(item);
            }
            // A partially configured ISaveCommands should not make a pipe unusable:
            // include items already visible in the local chain and inventory as a fallback.
            AddPipeItems(pipe.Source?.OutputInventory, seen);
            AddPipeItems(pipe.Transit, seen);
            if (pipe.FilterItem != null && seen.Add(pipe.FilterItem)) _pipeFilterItems.Add(pipe.FilterItem);
            if (pipe.Destination is BaseMachine destination && destination.CurrentRecipe != null)
                foreach (var ingredient in destination.CurrentRecipe.inputs)
                    if (ingredient.item != null && seen.Add(ingredient.item)) _pipeFilterItems.Add(ingredient.item);
            if (BoundPlayerInventory != null)
                foreach (var item in BoundPlayerInventory.GetItems().Keys)
                    if (item != null && seen.Add(item)) _pipeFilterItems.Add(item);
            _pipeFilterItems.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, System.StringComparison.OrdinalIgnoreCase));

            var choices = new List<string>(_pipeFilterItems.Count + 1) { "Any item" };
            var nameCounts = new Dictionary<string, int>();
            foreach (var item in _pipeFilterItems)
            {
                nameCounts.TryGetValue(item.DisplayName, out int count);
                nameCounts[item.DisplayName] = count + 1;
            }
            foreach (var item in _pipeFilterItems)
                choices.Add(nameCounts[item.DisplayName] > 1 || item.DisplayName == "Any item"
                    ? $"{item.DisplayName} ({item.ItemId})" : item.DisplayName);
            _pipeFilterDropdown.choices = choices;
            UpdatePipeFilterUI();
        }

        private void AddPipeItems(IItemBuffer buffer, HashSet<ItemData> seen)
        {
            if (buffer == null) return;
            foreach (var item in buffer.Items.Keys)
                if (item != null && seen.Add(item)) _pipeFilterItems.Add(item);
        }

        private void UpdatePipeFilterUI()
        {
            if (_pipeFilterDropdown == null || _currentConnectable is not SpiritPipe pipe) return;
            int selected = 0;
            if (pipe.FilterItem != null)
            {
                int index = _pipeFilterItems.IndexOf(pipe.FilterItem);
                if (index >= 0) selected = index + 1;
            }
            if (_pipeFilterDropdown.choices != null && _pipeFilterDropdown.choices.Count > selected)
                _pipeFilterDropdown.SetValueWithoutNotify(_pipeFilterDropdown.choices[selected]);
            _pipeClearButton?.SetEnabled(pipe.FilterItem != null);
            UpdateStatus();
        }
    }
}
