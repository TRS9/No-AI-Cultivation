using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.Gameplay.World;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Feedback
{
    /// <summary>North-up relief map. All pins and paths come from the loaded world.</summary>
    public sealed class ValleyAtlas : MonoBehaviour
    {
        const string Panel = "ValleyAtlas";
        const float Span = 420, West = 151, South = 118;
        readonly Dictionary<string, Vector3> positions = new();
        readonly List<Button> entries = new();
        VisualElement overlay, chart, cursor;
        Label trials, excerpt, compass, region;
        Texture2D relief;
        float refreshAt;
        VisualElement controls;
        bool building;
        string selected;
        int sceneHandle = -1;

        public void InitializeUI(VisualElement root)
        {
            controls = root.Q("ControlsOverlay");
            compass = Add(root, new Label(), "valley-compass");
            compass.pickingMode = PickingMode.Ignore;
            overlay = Add(root, new VisualElement { name = Panel }, "atlas-shade");
            overlay.style.display = DisplayStyle.None;
            var card = Add(overlay, new VisualElement(), "atlas-card");
            card.AddToClassList("panel-card");
            chart = Add(card, new VisualElement(), "atlas-map");
            var log = Add(card, new ScrollView(ScrollViewMode.Vertical), "atlas-log");
            region = Add(log, new Label(), "atlas-kicker");
            Add(log, new Label("The Five Seals"), "atlas-title");
            trials = Add(log, new Label(), "atlas-copy");
            for (int i = 0; i <= ValleyJourney.Sites.Count; i++)
            {
                string id = i == ValleyJourney.Sites.Count ? "shen" : ValleyJourney.Sites[i].Id;
                entries.Add(Add(log, new Button(() => Select(id)), "atlas-row"));
            }
            excerpt = Add(log, new Label(), "atlas-excerpt");
            Add(log, new Button(Close) { text = "Return to the trail     [ M ]" }, "atlas-close");
        }

        static T Add<T>(VisualElement host, T child, string style) where T : VisualElement
        {
            child.AddToClassList(style);
            host.Add(child);
            return child;
        }

        void OnEnable()
        {
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
            EventBus<BuildModeToggledEvent>.Subscribe(ReceiveBuildModeToggled);
        }

        void OnDisable()
        {
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<BuildModeToggledEvent>.Unsubscribe(ReceiveBuildModeToggled);
        }

        void OnDestroy() { if (relief) Destroy(relief); }
        private void ReceiveBuildModeToggled(BuildModeToggledEvent value) => BuildMode(value.IsBuildMode);

        void BuildMode(bool active) => building = active;
        void Close() => Services.Get<GameStateMachine>()?.ClosePanel(Panel);

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => PanelChanged(value.PanelId, value.IsOpen);

        void PanelChanged(string id, bool open)
        {
            if (id != Panel || overlay == null) return;
            overlay.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!open) return;
            overlay.BringToFront();
            selected = ValleyJourney.State.tracked;
            BindScene();
            if (positions.Count > 0 && !relief) BuildChart();
            RefreshLog();
        }

        void BindScene()
        {
            var scene = SceneManager.GetActiveScene();
            // A partial map must never be cached while additive scenery is arriving.
            if (scene.name == "Universe" && UniverseLayers.Loading) return;
            if (sceneHandle == scene.handle) return;
            sceneHandle = scene.handle;
            positions.Clear();
            if (relief) Destroy(relief);
            relief = null;
            chart.Clear();
            chart.style.backgroundImage = StyleKeyword.None;
            cursor = null;
            if (scene.name == "Universe")
            {
                foreach (var trigger in SceneRegistry<WorldTrigger>.All)
                    if (ValleyJourney.IndexOf(trigger.TriggerId) >= 0)
                        positions[trigger.TriggerId] = trigger.transform.position;
                foreach (var npc in SceneRegistry<NPCInteractor>.All)
                    if (npc.OffersSeals) positions["shen"] = npc.transform.position;
            }
            chart.style.display = positions.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void Select(string id)
        {
            selected = id;
            ValleyJourney.State.tracked = ValleyJourney.State.tracked == id ? null : id;
            RefreshLog();
        }

        void RefreshLog()
        {
            var state = ValleyJourney.State;
            region.text = positions.Count == 0 ? "JOURNAL    /    OUTSIDE THE VALLEY" : "PRISON VALLEY    /    NORTH UP";
            trials.text = $"Seals  {ValleyJourney.Count}/5      Battles  {state.victories}/3      Machine batches  {state.batches}/12";
            for (int i = 0; i < entries.Count; ++i)
            {
                bool elder = i == ValleyJourney.Sites.Count;
                string id = elder ? "shen" : ValleyJourney.Sites[i].Id;
                bool pinned = state.tracked == id;
                string mark = pinned ? "TRACKING" : (elder ? state.oath : ValleyJourney.Found(i)) ? "DONE" : "";
                entries[i].text = $"{i + 1}     {NameOf(id)}      {mark}";
                entries[i].EnableInClassList("atlas-selected", pinned);
            }
            int index = ValleyJourney.IndexOf(selected);
            excerpt.text = index >= 0 ? (ValleyJourney.Found(index) ? ValleyJourney.Sites[index].Memory : ValleyJourney.Sites[index].Clue)
                : state.oath ? "Oath of the Five   /   Meditation grants 25% more cultivation."
                : ValleyJourney.Ready ? "Ask Elder Shen to take the oath. He waits at the outpost."
                : "Visit the five marks, defeat three enemies and finish twelve machine batches. " +
                    "Choose a stop to track it. Choose it again to clear.";
            if (positions.Count == 0) excerpt.text += "  Guidance resumes in the valley.";
        }

        static string NameOf(string id) => id == "shen" ? "Elder Shen" : ValleyJourney.Sites[ValleyJourney.IndexOf(id)].Name;

        void Update()
        {
            var game = Services.Get<GameStateMachine>();
            if (!game || overlay == null) return;
            if (!building && !game.IsPaused && SessionInput.Pressed("UI/Atlas") &&
                !GameStateMachine.IsTextInputFocused())
            {
                if (game.IsPanelOpen(Panel)) Close();
                else if (!game.AnyPanelOpen) game.OpenPanel(Panel);
                refreshAt = 0;
            }
            if (Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + .2f;
            BindScene();
            var player = PlayerPersistence.Current;
            if (game.IsPanelOpen(Panel))
            {
                if (positions.Count > 0 && !relief && !UniverseLayers.Loading) BuildChart();
                if (cursor != null && player) Place(cursor, player.transform.position);
                RefreshLog();
            }
            bool show = player && (controls == null || controls.resolvedStyle.display == DisplayStyle.None) && !building &&
                !game.IsPaused && !game.AnyPanelOpen && positions.Count > 0;
            compass.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            var pin = ValleyJourney.State.tracked;
            if (pin == null || !positions.TryGetValue(pin, out var destination))
            {
                compass.text = $"[ M ]   Five Seals   {ValleyJourney.Count}/5";
                return;
            }
            var delta = destination - player.transform.position;
            delta.y = 0;
            var camera = Camera.main;
            var forward = camera ? camera.transform.forward : player.transform.forward;
            forward.y = 0;
            float angle = Vector3.SignedAngle(forward, delta, Vector3.up);
            string bearing = Mathf.Abs(angle) > 153 ? "Behind" : angle < -12 ? "Left" : angle > 12 ? "Right" : "Ahead";
            compass.text = $"[ M ]   {NameOf(pin)}    /    {bearing}   {delta.magnitude:0} m";
        }

        static void Place(VisualElement mark, Vector3 p)
        {
            mark.style.left = Length.Percent(100 * Mathf.Clamp01((p.x - West) / Span));
            mark.style.top = Length.Percent(100 * Mathf.Clamp01(1 - (p.z - South) / Span));
        }

        void BuildChart()
        {
            const int size = 320;
            var terrain = Terrain.activeTerrain;
            if (!terrain) return;
            var pixels = new Color32[size * size];
            var paths = Services.Get<AuthoredTrailNetwork>();
            var low = new Color(.13f,.29f,.27f);
            var high = new Color(.47f,.57f,.43f);
            for (int y = 0; y < size; ++y)
                for (int x = 0; x < size; ++x)
                {
                    Vector3 p = new(West + x * Span / size, 0, South + y * Span / size);
                    float height = terrain.SampleHeight(p) + terrain.transform.position.y;
                    Color ink = Color.Lerp(low, high, height / 45);
                    if (Mathf.Repeat(height, 4) < .35f) ink *= .78f;
                    if (x % 38 == 0 || y % 38 == 0) ink = Color.Lerp(ink, Color.white, .08f);
                    p.y = height;
                    if (WaterVolume.TryGetSurface(p, out float water) && water > height) ink = new Color(.18f,.54f,.59f);
                    if (paths && paths.WithinShoulder(new Vector2(p.x,p.z), 0)) ink = new Color(.82f,.72f,.48f);
                    ink.a = 1;
                    pixels[y * size + x] = ink;
                }
            relief = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            relief.SetPixels32(pixels);
            relief.Apply(false, true);
            chart.style.backgroundImage = relief;
            foreach (var pair in positions)
            {
                string key = pair.Key;
                int number = key == "shen" ? 6 : 1 + ValleyJourney.IndexOf(key);
                var pin = Add(chart, new Button(() => Select(key)) { text = number.ToString(), tooltip = NameOf(key) }, "atlas-pin");
                Place(pin, pair.Value);
            }
            cursor = Add(chart, new Label("YOU"), "atlas-you");
            cursor.pickingMode = PickingMode.Ignore;
        }
    }
}
