using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;

public static class BuildViewReview
{
    const string Folder = "ArtSource/Playtests/BuildView";
    static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    public static string Begin()
    {
        Require(!Application.isPlaying, "Stop current play mode before protected review.");
        SessionState.SetBool("BuildView.FirstPerson", GameSettings.FirstPerson);
        SessionState.SetBool("BuildView.FirstPersonKey", PlayerPrefs.HasKey("cultivation.settings.firstPerson"));
        CultivationGame.Editor.CharacterPlaytest.Begin("");
        return "Protected build/view preview started.";
    }
    public static string Stop()
    {
        GameSettings.FirstPerson = SessionState.GetBool("BuildView.FirstPerson", false);
        if (!SessionState.GetBool("BuildView.FirstPersonKey", false))
        { PlayerPrefs.DeleteKey("cultivation.settings.firstPerson"); PlayerPrefs.Save(); }
        EditorApplication.isPlaying = false;
        return "Stopping; save guard restores original save.";
    }
    static async Task Press(Key key)
    {
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
        await Task.Delay(180);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        await Task.Delay(180);
    }
    static async Task Capture(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(Folder + "/" + name + ".png"));
        await Task.Delay(450);
    }
    public static async Task<string> Inspect()
    {
        Require(Application.isPlaying && SessionState.GetBool("CharacterPlaytest.SaveGuard", false), "Protected play mode required.");
        Directory.CreateDirectory(Folder);
        GameStateManager.Instance.Resume();
        var rig = UnityEngine.Object.FindFirstObjectByType<CameraSystem>();
        rig.SetFirstPerson(false);
        await Task.Delay(250);
        await Press(Key.F3);
        Require(CameraSystem.IsFirstPersonActive, "F3 did not enter first person.");
        Require(GameSettings.FirstPerson, "POV preference not saved.");
        var camera = Camera.main;
        var player = PlayerPersistence.Current;
        var capsule = player.GetComponent<CapsuleCollider>();
        Require(Vector3.Distance(camera.transform.position, player.transform.TransformPoint(capsule.center + Vector3.up * (capsule.height * .5f - .16f))) < .15f, "Camera not at eye height.");
        await Capture("FirstPerson");
        GameStateManager.Instance.Pause();
        Quaternion paused = camera.transform.rotation;
        await Press(Key.F3);
        Require(CameraSystem.IsFirstPersonActive && Quaternion.Angle(camera.transform.rotation, paused) < .1f, "Pause did not protect perspective.");
        GameStateManager.Instance.Resume();

        // Exercise the actual meditation input and wait for the camera blend.
        await Press(Key.G); await Task.Delay(1400);
        Require(!CameraSystem.IsFirstPersonActive && CursorState.FreeCursorMode, "Meditation did not take over camera.");
        await Press(Key.G); await Task.Delay(1400);
        Require(CameraSystem.IsFirstPersonActive && !CursorState.FreeCursorMode, "Meditation did not restore first person.");
        await Press(Key.F3);
        Require(!CameraSystem.IsFirstPersonActive, "F3 did not restore third person.");
        await Capture("ThirdPerson");

        var pipeGo = new GameObject("Review Pipe");
        try
        {
            var pipe = pipeGo.AddComponent<SpiritPipe>();
            var data = SaveManager.Instance.allMachines.First(d => d != null && d.machineType == MachineType.SpiritPipe);
            pipe.SetMachineData(data);
            pipe.Interact(player.gameObject);
            await Task.Delay(300);
            var root = UIManager.Instance.Root;
            Require(GameStateManager.Instance.IsPanelOpen("MachineInspect"), "Pipe interaction did not open inspector.");
            var dropdown = root.Q<DropdownField>("InspectPipeFilterDropdown");
            Require(dropdown != null && dropdown.choices.Count > 1, "Filter options missing.");
            dropdown.index = 1;
            Require(pipe.FilterItem != null, "Dropdown did not set pipe filter.");
            pipe.Interact(player.gameObject); await Task.Delay(200);
            Require(root.Q<VisualElement>("MachineInspectPanel").resolvedStyle.display != DisplayStyle.None, "Reopening lost pipe selection.");
            Require(root.Q<DropdownField>("InspectPipeFilterDropdown").index == 1, "Filter selection not retained.");
            await Capture("PipeInspector");
            dropdown = root.Q<DropdownField>("InspectPipeFilterDropdown");
            dropdown.index = 0;
            Require(pipe.FilterItem == null, "Any item failed to clear filter.");
            GameStateManager.Instance.CloseAllPanels();
        }
        finally { UnityEngine.Object.Destroy(pipeGo); }
        var report = "Passed: real F3 input in both directions, eye-height attachment, saved POV preference, pause protection, meditation round trip, pipe interaction opens inspector, setting/clearing filter, reopening retains selection.";
        File.WriteAllText(Folder + "/validation.txt", report);
        return report;
    }

    public static async Task<string> InspectPlacement()
    {
        Require(Application.isPlaying && SessionState.GetBool("CharacterPlaytest.SaveGuard", false), "Protected play mode required.");
        var rig = UnityEngine.Object.FindFirstObjectByType<CameraSystem>();
        var placement = UnityEngine.Object.FindFirstObjectByType<PlacementController>();
        var grid = UnityEngine.Object.FindFirstObjectByType<BuildGrid>();
        var data = SaveManager.Instance.allMachines.First(d => d != null && d.name == "Storage");
        var player = PlayerPersistence.Current;
        // Locate a clear spot using the real placement rules and current save resources.
        Vector3 target = player.transform.position;
        bool found = false;
        for (int x = -10; x <= 10 && !found; x += 2)
            for (int z = -10; z <= 10 && !found; z += 2)
            {
                if (x * x + z * z < 25) continue;
                var candidate = grid.SnapToGrid(player.transform.position + new Vector3(x, 0, z), data.gridSize, 0);
                placement.Evaluate(candidate, data, 0, out var block, out _);
                if (block == PlacementBlock.None || block == PlacementBlock.Warning) { target = candidate; found = true; }
            }
        Require(found, "No clear affordable spot for visual placement review.");
        bool hadGridPreference = PlayerPrefs.HasKey("Cultivation.PlacementGrid.Visible");
        int oldGridPreference = PlayerPrefs.GetInt("Cultivation.PlacementGrid.Visible", 1);
        try
        {
            rig.SetFirstPerson(true);
            var view = (FirstPersonView)typeof(CameraSystem).GetField("_firstPersonView", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rig);
            view.RememberLook(Quaternion.LookRotation(target - view.EyePosition));
            await Press(Key.B);
            typeof(PlacementController).GetField("_showPlacementGrid", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(placement, true);
            placement.StartPlacement(data);
            await Task.Delay(500);
            var overlay = placement.GetComponent<BuildGridOverlay>();
            Require(overlay.IsVisible, "Placement grid missing in first person.");
            await Capture("FirstPerson-BuildGrid");
            await Press(Key.V);
            Require(!overlay.IsVisible, "V did not hide the grid.");
            await Press(Key.V);
            Require(overlay.IsVisible, "V did not restore the grid.");
            await Press(Key.F3);
            Require(placement.IsPlacing && !CameraSystem.IsFirstPersonActive, "POV switch cancelled placement.");
            await Capture("ThirdPerson-BuildGrid");
            placement.CancelPlacement();
            Require(!overlay.IsVisible, "Grid did not hide on cancel.");
            await Press(Key.B);
            return "Passed: first-person build preview, V toggle both ways, F3 preserves placement, cancellation hides grid.";
        }
        finally
        {
            if (hadGridPreference) PlayerPrefs.SetInt("Cultivation.PlacementGrid.Visible", oldGridPreference);
            else PlayerPrefs.DeleteKey("Cultivation.PlacementGrid.Visible");
            PlayerPrefs.Save();
        }
    }

    public static async Task<string> InspectPanelBlocking()
    {
        Require(Application.isPlaying && SessionState.GetBool("CharacterPlaytest.SaveGuard", false), "Protected play mode required.");
        GameStateManager.Instance.Resume();
        var rig = UnityEngine.Object.FindFirstObjectByType<CameraSystem>();
        rig.SetFirstPerson(true);
        GameEvents.RaisePanelStateChanged("MachineCatalogue", true);
        GameStateManager.Instance.OpenPanel("Inventory");
        GameEvents.RaisePanelStateChanged("MachineCatalogue", false);
        await Press(Key.F3);
        Require(CameraSystem.IsFirstPersonActive, "Closing catalogue released POV input through open inventory.");
        GameStateManager.Instance.CloseAllPanels();
        await Press(Key.F3);
        Require(!CameraSystem.IsFirstPersonActive, "Closing the last panel did not restore POV input.");
        return "Passed: overlapping catalogue/inventory blocks POV; last panel closing restores F3.";
    }
}
