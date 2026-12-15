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
    /// <summary>
    /// The alchemist's recipe book: one page per product, not per recipe. A pill that can be
    /// pressed by a machine or refined by hand appears once, and its page lists every way to
    /// make it — where, from what, how long — against what you carry. The left page is a
    /// searchable index split into chapters by station. Selecting an ingredient turns to that
    /// ingredient's page, so a production chain can be walked back step by step; "Used to
    /// make" walks it forward. J opens the book anywhere; the inventory and the alchemy table
    /// link into it.
    /// </summary>
    public class RecipeBookController : MonoBehaviour
    {
        public const string PanelId = "RecipeBook";

        private static RecipeBookController _instance;

        /// <summary>Live instance, or null once destroyed (see GameStateManager.Instance).</summary>
        public static RecipeBookController Instance => _instance != null ? _instance : null;

        private sealed class Product
        {
            public ItemData Item;
            public readonly List<RecipeData> Methods = new();
        }

        private sealed class Entry { public Product Product; public Button Element; public Label Status; }

        private sealed class MethodView
        {
            public RecipeData Recipe;
            public Label Tag;
            public Label Availability;
            public readonly List<(ItemData item, long required, Label count)> Rows = new();
        }

        private VisualElement _panel;
        private VisualElement _chapters;
        private TextField _search;
        private Toggle _unlocked;
        private Label _summary;
        private Label _progress;
        private Button _back;
        private ScrollView _list;
        private ScrollView _detail;

        private readonly List<Product> _products = new();
        private readonly Dictionary<ItemData, Product> _productByItem = new();
        private readonly List<Entry> _entries = new();
        private readonly List<MethodView> _methods = new();
        private readonly Stack<(ItemData item, string search, MachineType? chapter, bool unlocked)> _history = new();

        private MachineType? _chapter;      // null: every station
        private ItemData _selected;         // the page currently open (a product or a raw ingredient)
        private ItemData _pendingItem;
        private MachineType? _pendingChapter;
        private PlayerInventory _inventory;
        private PlayerStats _stats;

        public bool IsOpen => GameStateManager.Instance != null && GameStateManager.Instance.IsPanelOpen(PanelId);

        public void InitializeUI(VisualElement root)
        {
            _instance = this;
            _panel = root.Q<VisualElement>("RecipeBookPanel");
            if (_panel == null)
            {
                Debug.LogWarning("RecipeBookController: RecipeBookPanel is missing from the UI document.");
                return;
            }
            _chapters = _panel.Q<VisualElement>("BookChapters");
            _search = _panel.Q<TextField>("BookSearch");
            _unlocked = _panel.Q<Toggle>("BookUnlocked");
            _summary = _panel.Q<Label>("BookSummary");
            _progress = _panel.Q<Label>("BookProgress");
            _back = _panel.Q<Button>("BookBack");
            _list = _panel.Q<ScrollView>("BookRecipes");
            _detail = _panel.Q<ScrollView>("BookDetail");

            foreach (var scroll in new[] { _list, _detail })
            {
                // Vertical only: a stray horizontal bar under a page of wrapped text looked broken.
                scroll.mode = ScrollViewMode.Vertical;
                scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
                scroll.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
                scroll.mouseWheelScrollSize = 60f;
            }

            _search.textEdition.placeholder = "Search pills, ingredients or products…";
            _search.RegisterValueChangedCallback(_ => { _history.Clear(); RebuildList(); });
            _unlocked.RegisterValueChangedCallback(_ => RebuildList());
            _back.clicked += GoBack;
            var close = _panel.Q<Button>("CloseRecipeBookBtn");
            if (close != null) close.clicked += () => GameStateManager.Instance?.ClosePanel(PanelId);

            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
            EventBus<InventoryChangedEvent>.Unsubscribe(ReceiveInventoryChanged);
            EventBus<InventoryChangedEvent>.Subscribe(ReceiveInventoryChanged);
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
            EventBus<RealmChangedEvent>.Subscribe(ReceiveRealmChanged);
        }

        private void OnDisable()
        {
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<InventoryChangedEvent>.Unsubscribe(ReceiveInventoryChanged);
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (_panel == null || keyboard == null || !keyboard.jKey.wasPressedThisFrame) return;
            var state = GameStateManager.Instance;
            // Typing a "j" into the search box must not slam the book shut.
            if (state == null || state.IsPaused || GameStateManager.IsTextInputFocused()) return;
            if (state.IsPanelOpen(PanelId)) state.ClosePanel(PanelId);
            else Show();
        }

        /// <summary>Opens the book, optionally at an item's page or turned to one station's chapter.</summary>
        public void Show(ItemData item = null, MachineType? chapter = null)
        {
            _pendingItem = item;
            _pendingChapter = chapter;
            var state = GameStateManager.Instance;
            if (state == null || _panel == null) return;
            if (state.IsPanelOpen(PanelId)) ApplyOpenRequest();
            else state.OpenPanel(PanelId);   // OnPanelStateChanged applies the request
        }

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => OnPanelStateChanged(value.PanelId, value.IsOpen);

        private void OnPanelStateChanged(string panelId, bool isOpen)
        {
            if (panelId != PanelId || _panel == null) return;
            _panel.style.display = isOpen ? DisplayStyle.Flex : DisplayStyle.None;
            if (!isOpen) return;
            LoadProducts();
            ApplyOpenRequest();
        }

        private void ReceiveInventoryChanged(InventoryChangedEvent value) => OnInventoryChanged();

        private void OnInventoryChanged() { if (IsOpen) RefreshCounts(); }
        private void ReceiveRealmChanged(RealmChangedEvent value) => OnRealmChanged(value.RealmName, value.SubStage);

        private void OnRealmChanged(string realm, string stage) { if (IsOpen) RebuildList(keepSelection: true); }

        /// <summary>Groups the recipe catalogue by what it makes: every output gets one page.</summary>
        private void LoadProducts()
        {
            _products.Clear();
            _productByItem.Clear();
            var database = SaveManager.Instance != null ? SaveManager.Instance.recipeDatabase : null;
            if (database?.allRecipes == null) return;
            foreach (var recipe in database.allRecipes.Where(r => r != null && r.IsValid && !r.hideFromPlayerMenu).Distinct())
            {
                foreach (var output in recipe.outputs)
                {
                    if (!_productByItem.TryGetValue(output.item, out var product))
                    {
                        product = new Product { Item = output.item };
                        _productByItem.Add(output.item, product);
                        _products.Add(product);
                    }
                    if (!product.Methods.Contains(recipe)) product.Methods.Add(recipe);
                }
            }
            foreach (var product in _products)
                product.Methods.Sort((a, b) =>
                {
                    int realm = RealmIndex(a).CompareTo(RealmIndex(b));
                    return realm != 0 ? realm : ((int)a.requiredMachine).CompareTo((int)b.requiredMachine);
                });
            _products.Sort((a, b) => string.Compare(a.Item.DisplayName, b.Item.DisplayName, StringComparison.OrdinalIgnoreCase));
        }

        private void ApplyOpenRequest()
        {
            _chapter = _pendingChapter;
            _search.SetValueWithoutNotify("");
            _unlocked.SetValueWithoutNotify(false);
            _history.Clear();
            _selected = _pendingItem;
            _pendingItem = null;
            _pendingChapter = null;
            RebuildChapters();
            RebuildList(keepSelection: _selected != null);
            ScrollToSelected();
        }

        // ------------------------------------------------------------------ index page

        private void RebuildChapters()
        {
            _chapters.Clear();
            AddChapter(null, "All", _products.Count);
            foreach (var station in _products.SelectMany(p => p.Methods).Select(r => r.requiredMachine).Distinct().OrderBy(t => (int)t))
                AddChapter(station, StationName(station), _products.Count(p => p.Methods.Any(m => m.requiredMachine == station)));
        }

        private void AddChapter(MachineType? station, string title, int count)
        {
            var chip = new Button(() =>
            {
                _chapter = station;
                _history.Clear();
                RebuildChapters();
                RebuildList();
            })
            { name = "BookChapter" + (station?.ToString() ?? "All") };
            chip.AddToClassList("recipe-book-chapter");
            chip.EnableInClassList("recipe-book-chapter--active", _chapter == station);
            chip.Add(Text(title, "recipe-book-chapter__title"));
            chip.Add(Text(count.ToString(), "recipe-book-chapter__count"));
            _chapters.Add(chip);
        }

        private void RebuildList(bool keepSelection = false)
        {
            if (_list == null) return;
            _list.Clear();
            _entries.Clear();
            _list.scrollOffset = Vector2.zero;
            var realm = Realm();
            string query = (_search.value ?? "").Trim();

            foreach (var product in _products)
            {
                if (_chapter.HasValue && product.Methods.All(m => m.requiredMachine != _chapter.Value)) continue;
                if (!Matches(product, query)) continue;
                if (_unlocked.value && product.Methods.All(m => !m.IsUnlockedAt(realm))) continue;
                _entries.Add(AddEntry(product));
            }

            _summary.text = $"{_entries.Count} recipe{(_entries.Count == 1 ? "" : "s")}" +
                (_chapter.HasValue ? $" · {StationName(_chapter.Value)}" : "") +
                (query.Length > 0 ? $" · matching “{query}”" : "");
            _back.style.display = _history.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            if (_entries.Count == 0)
                _list.Add(Text("No matching recipes. Try another search or chapter, or include locked recipes.", "recipe-book-note"));

            if (!keepSelection && (_selected == null || _entries.All(e => e.Product.Item != _selected)))
                _selected = _entries.Count > 0 ? _entries[0].Product.Item : null;
            ShowDetail();
        }

        private Entry AddEntry(Product product)
        {
            var entry = new Entry { Product = product };
            entry.Element = new Button(() => Select(product.Item)) { name = "BookEntry", userData = product.Item };
            entry.Element.AddToClassList("recipe-book-entry");
            entry.Element.Add(Icon(product.Item, "recipe-book-entry__icon"));
            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("recipe-book-entry__text");
            text.Add(Text(product.Item.DisplayName, "recipe-book-entry__name"));
            text.Add(Text(string.Join(" · ", Stations(product)), "recipe-book-entry__meta"));
            entry.Element.Add(text);
            entry.Status = Text("", "recipe-book-entry__status");
            entry.Element.Add(entry.Status);
            _list.Add(entry.Element);
            return entry;
        }

        private void Select(ItemData item)
        {
            _selected = item;
            ShowDetail();
        }

        /// <summary>Turns to another item's page (an ingredient or a "used to make" link), remembering the way back.</summary>
        private void ShowItem(ItemData item)
        {
            if (item == null || item == _selected) return;
            _history.Push((_selected, _search.value, _chapter, _unlocked.value));
            _selected = item;
            if (_entries.Any(e => e.Product.Item == item) || !_productByItem.ContainsKey(item))
            {
                _back.style.display = DisplayStyle.Flex;
                ShowDetail();
            }
            else
            {
                // The page exists but the current filter hides it in the index: widen the index.
                _search.SetValueWithoutNotify("");
                _chapter = null;
                _unlocked.SetValueWithoutNotify(false);
                RebuildChapters();
                RebuildList(keepSelection: true);
            }
            ScrollToSelected();
        }

        private void GoBack()
        {
            if (_history.Count == 0) return;
            var (item, search, chapter, unlocked) = _history.Pop();
            _search.SetValueWithoutNotify(search ?? "");
            _chapter = chapter;
            _unlocked.SetValueWithoutNotify(unlocked);
            _selected = item;
            RebuildChapters();
            RebuildList(keepSelection: true);
            ScrollToSelected();
        }

        private void ScrollToSelected()
        {
            var target = _entries.FirstOrDefault(e => e.Product.Item == _selected);
            if (target == null) return;
            // Deferred until layout; by then a search or chapter change may have rebuilt the index.
            _list.schedule.Execute(() =>
            {
                if (target.Element.parent == _list.contentContainer) _list.ScrollTo(target.Element);
            });
        }

        // ------------------------------------------------------------------ item page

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

        private PlayerInventory Inventory()
        {
            if (_inventory == null) _inventory = FindFirstObjectByType<PlayerInventory>();
            return _inventory;
        }

        private RealmDefinition Realm()
        {
            if (_stats == null) _stats = FindFirstObjectByType<PlayerStats>();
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
