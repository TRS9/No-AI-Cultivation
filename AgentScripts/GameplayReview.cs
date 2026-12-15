using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using CultivationGame.Core;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;

public static class GameplayReview
{
    static void Guard()
    {
        if (!Application.isPlaying || !SessionState.GetBool("CharacterPlaytest.SaveGuard", false))
            throw new InvalidOperationException("Protected preview required.");
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground = true;
        GameStateManager.Instance.Resume();
        UIManager.Instance.GetComponent<ControlsOverlayUI>().SetVisible(false);
    }
    static async Task Submit(Button button)
    {
        button.Focus();
        using (var evt=NavigationSubmitEvent.GetPooled()) { evt.target=button; button.SendEvent(evt); }
        await Task.Delay(300);
    }
    static async Task Capture(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.GetFullPath("ArtSource/Playtests/"+name+".png"));
        await Task.Delay(650);
    }
    public static async Task<string> Review()
    {
        Guard();
        var root=UIManager.Instance.Root;
        GameStateManager.Instance.OpenPanel("Inventory");
        await Task.Delay(350);
        await Capture("Gameplay-Inventory-Sep14");
        await Submit(root.Q<Button>("TabRecipes"));
        await Capture("Gameplay-Recipes-Sep14");
        root.Q<TextField>("BookSearch").value="Iron";
        await Task.Delay(350);
        await Capture("Gameplay-RecipeSearch-Sep14");
        string bounds="Book="+root.Q<VisualElement>("RecipeBookPage").worldBound+" List="+root.Q<ScrollView>("BookRecipes").worldBound;
        GameStateManager.Instance.CloseAllPanels();
        var machine=UnityEngine.Object.FindFirstObjectByType<BaseMachine>();
        if(machine!=null)
        {
            machine.Interact(PlayerPersistence.Current.gameObject);
            await Task.Delay(350);
            await Submit(root.Q<Button>("InspectStandby"));
            await Capture("Gameplay-Standby-Sep14");
            bounds+=" Machine="+root.Q<VisualElement>(className:"inspect-card").worldBound+" Buttons="+
                string.Join(";",root.Query<Button>(className:"action-btn").ToList().Where(b=>b.worldBound.width>0).Select(b=>b.text+":"+b.worldBound));
        }
        GameStateManager.Instance.CloseAllPanels();
        return bounds;
    }

    public static async Task<string> TravelAndCombat()
    {
        Guard();
        var root=UIManager.Instance.Root;
        var player=PlayerPersistence.Current;
        var stats=player.GetComponent<PlayerStats>();
        if(stats.isMeditating)stats.ToggleMeditation();
        GameStateManager.Instance.CloseAllPanels();
        await Task.Delay(350);
        var mouse=Mouse.current;
        var point=new Vector2(Screen.width*.5f,Screen.height*.5f);
        string report;
        try
        {
            InputSystem.QueueStateEvent(mouse,new MouseState{position=point}.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            await Task.Delay(1150);
            var combat=player.GetComponent<PlayerCombatController>();
            report="Charge="+combat.ChargeProgress+" HUD="+root.Q<ProgressBar>("HeavyAttackCharge").title;
            if(combat.ChargeProgress<.95f)throw new InvalidOperationException("Heavy-attack input did not charge: "+report);
            await Capture("Gameplay-HeavyStrike-Sep14");
        }
        finally {InputSystem.QueueStateEvent(mouse,new MouseState{position=point});}
        await Task.Delay(450);
        var entry=UnityEngine.Object.FindObjectsByType<Portal>(FindObjectsSortMode.None)
            .First(p=>!p.IsExitPortal&&new SerializedObject(p).FindProperty("destinationScene").stringValue=="Grotto");
        entry.Interact(player.gameObject);
        await Task.Delay(1500);
        UIManager.Instance.GetComponent<ControlsOverlayUI>().SetVisible(false);
        await Task.Delay(400);
        await Capture("Gameplay-GrottoReturn-Sep14");
        report+=" Grotto="+root.Q<Label>("ReturnDistance").text+" "+root.Q<Label>("ReturnDirection").text;
        UnityEngine.Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>p.IsExitPortal).Interact(player.gameObject);
        await Task.Delay(1200);
        UnityEngine.Object.FindFirstObjectByType<RealmPortal>().Interact(player.gameObject);
        await Task.Delay(1800);
        UIManager.Instance.GetComponent<ControlsOverlayUI>().SetVisible(false);
        await Task.Delay(400);
        await Capture("Gameplay-MinorRealmReturn-Sep14");
        report+=" Realm="+root.Q<Label>("ReturnDistance").text+" "+root.Q<Label>("ReturnDirection").text;
        return report;
    }

    public static async Task<string> LayoutAudit()
    {
        Guard();
        var root=UIManager.Instance.Root;
        GameStateManager.Instance.OpenPanel("Inventory");
        await Task.Delay(300);
        await Submit(root.Q<Button>("TabRecipes"));
        await Task.Delay(500);
        var panel=root.Q<VisualElement>("InventoryPanel");
        string result="Root "+root.layout+" "+root.worldBound;
        for(var p=panel;p!=null;p=p.parent)
            result+="\n"+p.name+" "+p.GetType().Name+" layout="+p.layout+" bounds="+p.worldBound+" translate="+p.resolvedStyle.translate;
        result+="\nPlayer="+PlayerPersistence.Current.transform.position+" seed="+SceneTransitionData.RealmSeed+" biome="+SceneTransitionData.RealmBiome;
        return result;
    }

    public static string SpawnAudit()
    {
        Guard();
        var player=PlayerPersistence.Current;
        var terrain=UnityEngine.Object.FindFirstObjectByType<Terrain>();
        var pos=player.transform.position;
        var overlaps=Physics.OverlapSphere(pos+Vector3.up*.5f,3,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        string chain="Scene="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().name+" Player="+pos+
            " Ground="+terrain.SampleHeight(pos)+" Destination="+SceneTransitionData.DestinationPosition+
            " Entry="+UnityEngine.Object.FindObjectsByType<SceneEntryPoint>(FindObjectsSortMode.None).Length;
        chain+="\n"+string.Join("\n",overlaps.Select(c=>c.name+" bounds="+c.bounds+" parent="+c.transform.root.name));
        chain+="\n Renderers near="+string.Join("\n",UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
            .Where(r=>r.bounds.SqrDistance(pos)<36).Select(r=>r.name+" "+r.bounds));
        return chain;
    }

    public static async Task<string> MountainRegression()
    {
        Guard();
        GameStateManager.Instance.CloseAllPanels();
        var player=PlayerPersistence.Current;
        SceneTransitionData.CaptureBeforeTransition();
        SceneTransitionData.SetReturn("Universe",player.transform.position,player.transform.eulerAngles.y);
        SceneTransitionData.SetRealm(BiomeType.StoneMountain,438516744);
        UnityEngine.SceneManagement.SceneManager.LoadScene("MinorRealm");
        await Task.Delay(1800);
        UIManager.Instance.GetComponent<ControlsOverlayUI>().SetVisible(false);
        var start=player.transform.position;
        await Task.Delay(2500);
        var end=player.transform.position;
        await Capture("Gameplay-MountainArrival-Fixed-Sep14");
        return "Arrival="+start+" After2.5s="+end+" Destination="+SceneTransitionData.DestinationPosition+
            " Grounded="+player.GetComponent<PlayerMovement>().IsGrounded()+" Drift="+Vector3.Distance(start,end);
    }
}
