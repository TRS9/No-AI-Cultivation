using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Editor;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;

// Run through Unity CLI run_script; preview progress is restored on leaving Play Mode.
public static class FactoryReview
{
    public static string Begin()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Preview requires Edit Mode.");
        CharacterPlaytest.Begin("");
        return "Protected factory preview started.";
    }

    public static async Task<string> Populate()
    {
        if (!Application.isPlaying || !SessionState.GetBool("CharacterPlaytest.SaveGuard", false))
            throw new InvalidOperationException("Enter protected preview first.");
        SaveManager.Instance.NewGame();
        await Task.Delay(1500);
        var save = SaveManager.Instance;
        var stats = PlayerPersistence.Current.GetComponent<PlayerStats>();
        stats.currentRealm = save.allRealms.First(r => r.realmIndex == 1);
        stats.AddQi(1000);
        GameEvents.RaiseRealmChanged(stats.RealmName, stats.SubStage);
        var station = UnityEngine.Object.FindFirstObjectByType<CraftingStation>();
        var grid = UnityEngine.Object.FindFirstObjectByType<BuildGrid>();
        var placement = UnityEngine.Object.FindFirstObjectByType<PlacementController>();
        var inventory = stats.GetComponent<PlayerInventory>();
        var origin = station.transform.position;
        stats.transform.position = origin + new Vector3(0, 1, -6);
        stats.GetComponent<Rigidbody>().position = stats.transform.position;
        foreach (var item in save.allItems) inventory.AddItem(item, 100);
        var conduitData = save.allMachines.First(d => d.machineType == MachineType.QiConduit);
        var crusherData = save.allMachines.First(d => d.name == "Crusher");
        int placed = 0;
        // The normal placement validator chooses clear terrain around the existing hub.
        for (int x = -10; x <= 10; x += 4)
        for (int z = -10; z <= 10; z += 4)
        {
            if (placed >= 6) break;
            var data = placed == 0 ? conduitData : crusherData;
            var position = grid.SnapToGrid(origin + new Vector3(x, 0, z));
            placement.Evaluate(position, data, 0, out var block, out _);
            if (block != PlacementBlock.None && block != PlacementBlock.Warning) continue;
            var go = placement.TryPlaceAt(data, position, 0, Quaternion.identity, false);
            if (go == null) continue;
            var machine = go.GetComponent<BaseMachine>();
            if (machine != null && placed % 2 == 1 && machine.CurrentRecipe != null)
                foreach (var input in machine.CurrentRecipe.inputs) machine.AddInput(input.item, input.amount * 10);
            if (machine != null && placed == 4 && machine.CurrentRecipe != null)
                machine.OutputInventory.TryAdd(machine.CurrentRecipe.outputs[0].item, machine.OutputInventory.MaxCapacity);
            placed++;
        }
        stats.ToggleMeditation();
        // Hide the onboarding card for the visual review only.
        foreach (var label in UIManager.Instance.Root.Query<Label>().ToList())
            if (label.text != null && label.text.Contains("PRISON REALM — CONTROLS")) label.parent.style.display = DisplayStyle.None;
        await Task.Delay(1500);
        return "Placed via build tool: " + placed + "; " + Inspect();
    }

    public static string Inspect()
    {
        var root = UIManager.Instance.Root;
        var card = root.Q<VisualElement>("FactoryDashboardPanel");
        return "Card=" + card.worldBound + "; labels=" + string.Join(" | ", card.Query<Label>().ToList().Select(l => l.text))
            + "; cameras=" + UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Count(c => c.CompareTag("MainCamera"));
    }

    public static async Task<string> Capture()
    {
        var root = UIManager.Instance.Root;
        var stats = PlayerPersistence.Current.GetComponent<PlayerStats>();
        GameEvents.RaiseRealmChanged(stats.RealmName, stats.SubStage);
        var scroll = root.Q<ScrollView>("FactoryDashboardScroll");
        scroll.scrollOffset = Vector2.zero;
        await Task.Delay(200);
        string folder = Path.GetFullPath("ArtSource/Playtests");
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Factory-Dashboard-Overview.png"));
        await Task.Delay(500);
        scroll.scrollOffset = new Vector2(0, 10000);
        await Task.Delay(200);
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Factory-Dashboard-Bottlenecks.png"));
        await Task.Delay(500);
        return "Scroll offset=" + scroll.scrollOffset + "; last warning=" + root.Q<VisualElement>("Bottlenecks").Children().Last().worldBound;
    }
}
