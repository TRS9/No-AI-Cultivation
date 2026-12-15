using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Player;
using CultivationGame.UI;
using CultivationGame.Systems;

public static class UiReview
{
    public static async Task<string> Factory()
    {
        Guard();
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground=true;
        GameStateManager.Instance.Resume();
        var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
        if(!stats.isMeditating)stats.ToggleMeditation();
        await Task.Delay(1400);
        await Capture("Factory-Before");
        return Inspect();
    }
    public static string Inspect()
    {
        var root=UIManager.Instance.Root;
        var panel=root.Q<VisualElement>("FactoryDashboardPanel");
        return "Root="+root.worldBound+" Dashboard="+panel.worldBound+" color="+panel.resolvedStyle.backgroundColor+" font="+panel.Q<Label>().resolvedStyle.fontSize+
            " ancestors="+string.Join(" > ",Ancestors(panel))+"\n"+string.Join(" | ",panel.Query<Label>().ToList().Select(l=>l.text));
    }
    public static async Task<string> After()
    {
        Guard();
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground = true;
        GameStateManager.Instance.Resume();
        var stats = PlayerPersistence.Current.GetComponent<PlayerStats>();
        if (!stats.isMeditating) stats.ToggleMeditation();
        UIManager.Instance.GetComponent<ControlsOverlayUI>().SetVisible(false);
        await Task.Delay(800);
        await Capture("Factory-After-Qi");
        var root = UIManager.Instance.Root;
        await Submit(root.Q<Button>("FactoryTab2"));
        await Capture("Factory-After-Issues");
        GameStateManager.Instance.OpenPanel("Inventory");
        await Task.Delay(600);
        await Capture("Inventory-Review-Sep14");
        GameStateManager.Instance.CloseAllPanels();
        UIManager.Instance.GetComponent<ControlsOverlayUI>().SetVisible(true);
        await Task.Delay(500);
        await Capture("Controls-After");
        return Inspect();
    }
    static async Task Submit(Button button)
    {
        button.Focus();
        using(var evt=NavigationSubmitEvent.GetPooled()){evt.target=button;button.SendEvent(evt);}
        await Task.Delay(300);
    }
    public static async Task<string> Panels()
    {
        Guard();
        var ui=UIManager.Instance; var root=ui.Root;
        ui.GetComponent<ControlsOverlayUI>().SetVisible(false);
        await Submit(root.Q<Button>("FactoryTab1"));
        await Capture("Factory-After-Output");
        var machine=UnityEngine.Object.FindFirstObjectByType<BaseMachine>();
        machine.Interact(PlayerPersistence.Current.gameObject);
        await Task.Delay(500); await Capture("Machine-Review-Sep14");
        GameStateManager.Instance.CloseAllPanels();
        UnityEngine.Object.FindFirstObjectByType<CraftingStation>().Interact(PlayerPersistence.Current.gameObject);
        await Task.Delay(500); await Capture("Alchemy-Review-Sep14");
        GameStateManager.Instance.OpenPanel("Inventory");
        var stats=root.Q<Button>("TabStats");
        using(var evt=ClickEvent.GetPooled()){evt.target=stats;stats.SendEvent(evt);}
        await Task.Delay(500);await Capture("Stats-Review-Sep14");
        GameStateManager.Instance.CloseAllPanels();
        return "Captured output, machine, alchemy and stats screens.";
    }
    public static async Task<string> FinalMachine()
    {
        Guard();
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground=true;
        var ui=UIManager.Instance;
        ui.GetComponent<ControlsOverlayUI>().SetVisible(false);
        var machine=UnityEngine.Object.FindFirstObjectByType<BaseMachine>();
        machine.Interact(PlayerPersistence.Current.gameObject);
        await Task.Delay(700);await Capture("Machine-After-Sep14");
        var root=ui.Root;
        var oldWidth=root.style.width;var oldHeight=root.style.height;var oldGrow=root.style.flexGrow;
        try
        {
            root.style.flexGrow=0;root.style.width=960;root.style.height=640;
            await Task.Delay(700);await Capture("Machine-Narrow-Layout-Sep14");
            var card=root.Q<VisualElement>(className:"inspect-card");
            if(card.worldBound.yMin<root.worldBound.yMin||card.worldBound.yMax>root.worldBound.yMax) throw new Exception("Inspector exceeds narrow viewport.");
            return "Narrow UI root="+root.worldBound+" card="+card.worldBound+" progress color="+root.Q<ProgressBar>("InspectProgress").Q<Label>().resolvedStyle.color;
        }
        finally{root.style.width=oldWidth;root.style.height=oldHeight;root.style.flexGrow=oldGrow;GameStateManager.Instance.CloseAllPanels();}
    }
    static System.Collections.Generic.IEnumerable<string> Ancestors(VisualElement e){while(e!=null){yield return e.name+"("+e.GetType().Name+", styles="+e.styleSheets.count+")";e=e.parent;}}
    public static async Task<string> Capture(string name)
    {
        Guard();
        ScreenCapture.CaptureScreenshot(Path.GetFullPath("ArtSource/Playtests/"+name+".png"));
        await Task.Delay(600);return name;
    }
    static void Guard(){if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new InvalidOperationException("Protected preview required.");}
}
