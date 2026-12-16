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
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.RecipeBook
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
    public partial class RecipeBookController : MonoBehaviour
    {
        public const string PanelId = "RecipeBook";

        private static RecipeBookController CurrentService => Services.Get<RecipeBookController>();

        /// <summary>Live instance, or null once destroyed (see Services.Get<GameStateMachine>()).</summary>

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
        private VisualTreeAsset entryTemplate, methodTemplate, ingredientTemplate;

        private readonly List<Product> _products = new();
        private readonly Dictionary<ItemData, Product> _productByItem = new();
        private readonly List<Entry> _entries = new();
        private readonly List<MethodView> _methods = new();
        private readonly Stack<(ItemData item, string search, MachineType? chapter, bool unlocked)> _history = new();

        private MachineType? _chapter;      // null: every station
        private ItemData _selected;         // the page currently open (a product or a raw ingredient)
        private ItemData _pendingItem;
        private MachineType? _pendingChapter;
        private IInventoryQuery _inventory;
        private IPlayerVitals _stats;

        public bool IsOpen => Services.Get<GameStateMachine>() != null && Services.Get<GameStateMachine>().IsPanelOpen(PanelId);

        public void InitializeUI(VisualElement root)
        {
            Services.Register(this);
            _panel = root.Q<VisualElement>("RecipeBookPanel");
            if (_panel == null)
            {
                Debug.LogWarning("RecipeBookController: RecipeBookPanel is missing from the UI document.");
                return;
            }
            entryTemplate = PanelTemplate.Require(_panel, "BookEntry");
            methodTemplate = PanelTemplate.Require(_panel, "BookMethod");
            ingredientTemplate = PanelTemplate.Require(_panel, "BookIngredient");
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
            if (close != null) close.clicked += () => Services.Get<GameStateMachine>()?.ClosePanel(PanelId);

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
            if (CurrentService == this) Services.Unregister(this);
        }

        private void Update()
        {
            if (_panel == null || !SessionInput.Pressed("UI/RecipeBook")) return;
            var state = Services.Get<GameStateMachine>();
            // Typing a "j" into the search box must not slam the book shut.
            if (state == null || state.IsPaused || GameStateMachine.IsTextInputFocused()) return;
            if (state.IsPanelOpen(PanelId)) state.ClosePanel(PanelId);
            else Show();
        }

        /// <summary>Opens the book, optionally at an item's page or turned to one station's chapter.</summary>
        public void Show(ItemData item = null, MachineType? chapter = null)
        {
            _pendingItem = item;
            _pendingChapter = chapter;
            var state = Services.Get<GameStateMachine>();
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
            var database = Services.Get<ISaveCommands>() != null ? Services.Get<ISaveCommands>().Recipes : null;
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
            entry.Element = entryTemplate.CreateRow<Button>();
            entry.Element.clicked += () => Select(product.Item);
            entry.Element.userData = product.Item;
            entry.Element.Insert(0, Icon(product.Item, "recipe-book-entry__icon"));
            entry.Element.Q<Label>("EntryName").text = product.Item.DisplayName;
            entry.Element.Q<Label>("EntryStations").text = string.Join(" · ", Stations(product));
            entry.Status = entry.Element.Q<Label>("EntryStatus");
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
    }
}
