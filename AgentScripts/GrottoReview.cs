using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using CultivationGame.Editor;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;
using CultivationGame.Core;

public static class GrottoReview
{
    public static string Begin()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Begin from Edit Mode.");
        CharacterPlaytest.Begin("");return "Protected Grotto review started.";
    }
    public static async Task<string> Enter()
    {
        if (!Application.isPlaying || !SessionState.GetBool("CharacterPlaytest.SaveGuard",false)) throw new InvalidOperationException("Protected preview required.");
        if (SceneManager.GetActiveScene().name!="Grotto")
        {
            var entrance=UnityEngine.Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>
                (string)typeof(Portal).GetField("destinationScene",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(p)=="Grotto");
            entrance.Interact(PlayerPersistence.Current.gameObject);
            await Task.Delay(1800);
        }
        var root=UIManager.Instance.Root;
        foreach(var label in root.Query<Label>().ToList())
            if(label.text!=null && label.text.Contains("PRISON REALM — CONTROLS")) label.parent.style.display=DisplayStyle.None;
        await Task.Delay(300);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath("ArtSource/Playtests/Grotto-Arrival.png"));
        await Task.Delay(500);
        return Inspect();
    }
    public static string Inspect()
    {
        var quest=UnityEngine.Object.FindFirstObjectByType<GrottoWorkshop>();
        var root=UIManager.Instance.Root;
        return "Scene="+SceneManager.GetActiveScene().name+" player="+PlayerPersistence.Current.transform.position+" camera="+Camera.main.transform.position+
            " quest="+quest.Step+" HUD="+root.Q<Label>("ObjectiveTitle").text+" source="+QiNetwork.Instance.SourcePosition;
    }
    public static string ShowGame()
    {
        if (!SessionState.GetBool("CharacterPlaytest.SaveGuard",false)) throw new InvalidOperationException("Protected preview required.");
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground = true;
        return "Paused="+EditorApplication.isPaused+" timeScale="+Time.timeScale+" cwd="+Environment.CurrentDirectory;
    }
    public static async Task<string> SpiritView()
    {
        var player=PlayerPersistence.Current;
        var quest=UnityEngine.Object.FindFirstObjectByType<GrottoWorkshop>();
        player.transform.position=new Vector3(397,1,400);
        player.GetComponent<Rigidbody>().position=player.transform.position;
        var stats=player.GetComponent<PlayerStats>();if(!stats.isMeditating)stats.ToggleMeditation();
        await Task.Delay(1800);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath("ArtSource/Playtests/Grotto-Workshop-View.png"));
        await Task.Delay(500);return Inspect();
    }
    public static async Task<string> Storage()
    {
        if (!SessionState.GetBool("CharacterPlaytest.SaveGuard",false)) throw new InvalidOperationException("Protected preview required.");
        var player=PlayerPersistence.Current;
        var stats=player.GetComponent<PlayerStats>();if(stats.isMeditating)stats.ToggleMeditation();
        var exit=UnityEngine.Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>(bool)typeof(Portal).GetField("isExitPortal",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(p));
        exit.Interact(player.gameObject);
        await Task.Delay(1800);
        var save=SaveManager.Instance;
        var data=save.allMachines.First(m=>m.machineType==MachineType.Storage);
        player=PlayerPersistence.Current;
        var go=UnityEngine.Object.Instantiate(data.prefab,player.transform.position+Vector3.right*4,Quaternion.identity);
        MachineWiring.Wire(go,data);
        var chest=go.GetComponent<StorageContainer>();
        foreach(var item in save.allItems.Take(15)) chest.Slots.TryAdd(item,137);
        chest.Interact(player.gameObject);
        await Task.Delay(800);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath("ArtSource/Playtests/Storage-Review.png"));
        await Task.Delay(500);
        return "Storage slots="+chest.UsedSlots+" panel="+UIManager.Instance.Root.Q<VisualElement>("StoragePanel").worldBound;
    }
}
