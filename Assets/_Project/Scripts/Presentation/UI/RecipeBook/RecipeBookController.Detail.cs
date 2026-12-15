using CultivationGame.Gameplay;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;

namespace CultivationGame.UI
{
    public partial class RecipeBookController
    {

        private void ShowDetail()
        {
            _detail.Clear();
            _methods.Clear();
            foreach (var entry in _entries)
                entry.Element.EnableInClassList("recipe-book-entry--selected", entry.Product.Item == _selected);

            var item = _selected;
            if (item == null)
            {
                _detail.Add(Text("Choose a recipe from the index to read it.", "recipe-book-note"));
                RefreshCounts();
                return;
            }
            _productByItem.TryGetValue(item, out var product);

            var header = new VisualElement();
            header.AddToClassList("recipe-book-detail__header");
            header.Add(Icon(item, "recipe-book-detail__icon"));
            var titles = new VisualElement();
            titles.AddToClassList("recipe-book-detail__titles");
            var title = Text(item.DisplayName, "recipe-book-detail__title");
            title.name = "BookDetailTitle";
            titles.Add(title);
            titles.Add(Text(product != null
                ? $"{Kind(item)} · made at {JoinOr(Stations(product))}"
                : $"{Kind(item)} · gathered, not crafted", "recipe-book-detail__subtitle"));
            header.Add(titles);
            _detail.Add(header);

            if (!string.IsNullOrWhiteSpace(item.description))
                _detail.Add(Text(item.description, "recipe-book-detail__description"));

            if (product != null)
            {
                _detail.Add(Text(product.Methods.Count == 1 ? "HOW TO MAKE IT" : $"{product.Methods.Count} WAYS TO MAKE IT", "recipe-book-heading"));
                foreach (var recipe in product.Methods) AddMethod(recipe, item);
            }
            else
            {
                _detail.Add(Text($"No recipe makes {item.DisplayName}. Find it by mining, harvesting or exploring — this page shows what it is good for.",
                    "recipe-book-callout"));
            }

            _detail.Add(Text("USED TO MAKE", "recipe-book-heading"));
            var consumers = _products.Where(p => p.Item != item && p.Methods.Any(m => m.inputs.Any(i => i.item == item))).ToList();
            if (consumers.Count == 0)
                _detail.Add(Text("Nothing else is made from this — it is a finished product.", "recipe-book-note"));
            else
            {
                var chips = new VisualElement();
                chips.AddToClassList("recipe-book-used-in");
                foreach (var consumer in consumers)
                {
                    var target = consumer.Item;
                    var chip = new Button(() => ShowItem(target)) { name = "BookUsedIn", userData = target };
                    chip.AddToClassList("recipe-book-link");
                    chip.Add(Icon(target, "recipe-book-link__icon"));
                    chip.Add(Text(target.DisplayName, "recipe-book-link__text"));
                    chips.Add(chip);
                }
                _detail.Add(chips);
            }

            _detail.scrollOffset = Vector2.zero;
            RefreshCounts();
        }

        /// <summary>One way of making the product: the station, what goes in and what comes out.</summary>
        private void AddMethod(RecipeData recipe, ItemData product)
        {
            bool byHand = recipe.requiredMachine == MachineType.None;
            var view = new MethodView { Recipe = recipe };
            var card = new VisualElement { name = "BookMethod", userData = recipe };
            card.AddToClassList("recipe-book-method");
            card.EnableInClassList("recipe-book-method--hand", byHand);

            var top = new VisualElement();
            top.AddToClassList("recipe-book-method__top");
            var badge = Text(StationName(recipe.requiredMachine).ToUpperInvariant(), "recipe-book-station-badge");
            badge.name = "BookStation";
            badge.EnableInClassList("recipe-book-station-badge--hand", byHand);
            top.Add(badge);
            top.Add(Text(recipe.recipeName, "recipe-book-method__name"));
            view.Tag = Text("", "recipe-book-method__tag");
            top.Add(view.Tag);
            card.Add(top);

            string duration = $"{Mathf.Max(0, recipe.craftingDuration):0.#}s";
            card.Add(Text(byHand
                ? $"Refined by hand at an alchemy table · {duration} · {recipe.qiCost:0.#} Qi · {recipe.successRate:P0} success"
                : $"Load a {StationName(recipe.requiredMachine)} and it runs on its own · {duration} per batch at base speed",
                "recipe-book-method__how"));

            var seen = new HashSet<ItemData>();
            foreach (var input in recipe.inputs)
            {
                if (!seen.Add(input.item)) continue;
                var item = input.item;
                var row = new Button(() => ShowItem(item))
                {
                    name = "BookIngredient",
                    userData = item,
                    tooltip = $"Turn to the page for {item.DisplayName}"
                };
                row.AddToClassList("recipe-book-ingredient");
                row.Add(Icon(item, "recipe-book-ingredient__icon"));
                row.Add(Text(item.DisplayName, "recipe-book-ingredient__name"));
                var count = Text("", "recipe-book-ingredient__count");
                count.name = "BookCount";
                row.Add(count);
                row.Add(Text("›", "recipe-book-ingredient__arrow"));
                view.Rows.Add((item, recipe.TotalRequired(item), count));
                card.Add(row);
            }

            var yields = new VisualElement();
            yields.AddToClassList("recipe-book-yield");
            yields.Add(Text("YIELDS", "recipe-book-yield__label"));
            foreach (var output in recipe.outputs)
            {
                yields.Add(Icon(output.item, "recipe-book-yield__icon"));
                yields.Add(Text($"{output.amount} × {output.item.DisplayName}",
                    output.item == product ? "recipe-book-yield__text" : "recipe-book-yield__text recipe-book-yield__text--extra"));
            }
            card.Add(yields);

            view.Availability = Text("", "recipe-book-availability");
            view.Availability.name = "BookAvailability";
            card.Add(view.Availability);

            _methods.Add(view);
            _detail.Add(card);
        }

        /// <summary>
        /// Updates every held/needed number in place. Inventory changes arrive constantly
        /// from extractors, and rebuilding would replace the element under the pointer.
        /// </summary>
        private void RefreshCounts()
        {
            var items = Inventory() != null ? Inventory().GetItems() : null;
            var realm = Realm();

            int known = 0, ready = 0;
            foreach (var product in _products)
            {
                if (!product.Methods.Any(m => m.IsUnlockedAt(realm))) continue;
                known++;
                if (BestBatches(product, items, realm) > 0) ready++;
            }
            if (_progress != null)
                _progress.text = $"{known} of {_products.Count} recipes unlocked · {ready} ready to make from what you carry";

            foreach (var entry in _entries)
            {
                bool unlocked = entry.Product.Methods.Any(m => m.IsUnlockedAt(realm));
                long batches = BestBatches(entry.Product, items, realm);
                entry.Status.text = !unlocked ? "Locked" : batches > 0 ? $"Ready ×{batches}" : "";
                entry.Status.EnableInClassList("recipe-book-entry__status--locked", !unlocked);
                entry.Status.EnableInClassList("recipe-book-entry__status--ready", batches > 0);
                entry.Element.EnableInClassList("recipe-book-entry--locked", !unlocked);
            }

            foreach (var view in _methods)
            {
                foreach (var (item, required, count) in view.Rows)
                {
                    long held = Held(items, item);
                    count.text = $"{held} / {required}";
                    count.EnableInClassList("recipe-book-ingredient__count--short", held < required);
                }

                var recipe = view.Recipe;
                bool unlocked = recipe.IsUnlockedAt(realm);
                long batches = Batches(recipe, items);
                view.Tag.text = !unlocked ? "LOCKED" : batches > 0 ? "READY" : "";
                view.Tag.EnableInClassList("recipe-book-method__tag--locked", !unlocked);
                view.Tag.EnableInClassList("recipe-book-method__tag--ready", unlocked && batches > 0);
                view.Availability.EnableInClassList("recipe-book-availability--ready", unlocked && batches > 0);
                view.Availability.EnableInClassList("recipe-book-availability--locked", !unlocked);
                if (!unlocked)
                    view.Availability.text = $"Unlocks at {recipe.requiredRealm.realmName}" +
                        (batches > 0 ? $" · you already carry ingredients for {batches}" : "");
                else if (batches > 0)
                    view.Availability.text = $"Ingredients for {batches} batch{(batches == 1 ? "" : "es")}" +
                        (recipe.requiredMachine == MachineType.None ? " · refine at an alchemy table" : $" · feed them into a {StationName(recipe.requiredMachine)}");
                else
                    view.Availability.text = "Still missing " + string.Join(", ", view.Rows
                        .Where(r => Held(items, r.item) < r.required)
                        .Select(r => $"{r.required - Held(items, r.item)} × {r.item.DisplayName}"));
            }
        }

        // ------------------------------------------------------------------ helpers

        private IInventoryQuery Inventory()
        {
            _inventory = Services.Get<IInventoryQuery>();
            return _inventory;
        }

        private RealmDefinition Realm()
        {
            _stats = Services.Get<IPlayerVitals>();
            return _stats != null ? _stats.currentRealm : null;
        }

        private static int RealmIndex(RecipeData recipe) => recipe.requiredRealm != null ? recipe.requiredRealm.realmIndex : -1;

        private static IEnumerable<string> Stations(Product product)
            => product.Methods.Select(m => m.requiredMachine).Distinct().Select(StationName);

        private static string JoinOr(IEnumerable<string> parts)
        {
            var list = parts.ToList();
            if (list.Count <= 1) return list.FirstOrDefault() ?? "";
            return string.Join(", ", list.Take(list.Count - 1)) + " or " + list[^1];
        }

        private static string Kind(ItemData item) => item.itemType switch
        {
            ItemType.Pill => "Pill",
            ItemType.Essence => "Essence",
            _ => "Material"
        };

        private static long Held(Dictionary<ItemData, int> items, ItemData item)
            => items != null && item != null && items.TryGetValue(item, out int count) ? count : 0;

        private static long Batches(RecipeData recipe, Dictionary<ItemData, int> items)
        {
            long batches = long.MaxValue;
            foreach (var input in recipe.inputs)
            {
                long required = recipe.TotalRequired(input.item);
                if (required <= 0) continue;
                batches = Math.Min(batches, Held(items, input.item) / required);
            }
            return batches == long.MaxValue ? 0 : batches;
        }

        private static long BestBatches(Product product, Dictionary<ItemData, int> items, RealmDefinition realm)
        {
            long best = 0;
            foreach (var method in product.Methods)
                if (method.IsUnlockedAt(realm)) best = Math.Max(best, Batches(method, items));
            return best;
        }

        private static bool Matches(Product product, string query)
        {
            if (query.Length == 0) return true;
            bool Has(string text) => text != null && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            return Has(product.Item.DisplayName) || product.Methods.Any(m =>
                Has(m.recipeName) || Has(StationName(m.requiredMachine)) || m.inputs.Any(i => Has(i.item.DisplayName)));
        }

        public static string StationName(MachineType type) => type == MachineType.None
            ? "Alchemy table"
            : Regex.Replace(type.ToString(), "([a-z])([A-Z])", "$1 $2");

        private static VisualElement Icon(ItemData item, string style)
        {
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("recipe-book-icon");
            icon.AddToClassList(style);
            if (item != null && item.icon != null)
                icon.style.backgroundImage = new StyleBackground(item.icon);
            else
            {
                // No art yet: a lettered seal instead of an empty square.
                icon.AddToClassList("recipe-book-icon--blank");
                string name = item != null ? item.DisplayName : "";
                icon.Add(new Label(name.Length > 0 ? name.Substring(0, 1).ToUpperInvariant() : "?") { pickingMode = PickingMode.Ignore });
            }
            return icon;
        }

        private static Label Text(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var name in style.Split(' ')) label.AddToClassList(name);
            return label;
        }
    }
}
