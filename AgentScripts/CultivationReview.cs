using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;

public static class CultivationReview
{
    public static async Task<string> Capture()
    {
        if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new InvalidOperationException("Start a protected preview first.");
        try
        {
            EditorApplication.isPaused=false;Application.runInBackground=true;
            EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();
            UnityEngine.Object.FindFirstObjectByType<ControlsOverlayUI>()?.SetVisible(false);
            GameStateManager.Instance.CloseAllPanels();GameStateManager.Instance.Resume();
            var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
            stats.currentRealm=SaveManager.Instance.allRealms.First(r=>r.realmIndex==6);
            stats.cultivationProgress=stats.CultivationRequired*.62;
            stats.AddQi(stats.MaxQi);stats.BroadcastCultivation();GameEvents.RaiseRealmChanged(stats.RealmName,stats.SubStage);
            await Task.Delay(800);
            Directory.CreateDirectory("ArtSource/Balance");
            ScreenCapture.CaptureScreenshot("ArtSource/Balance/Cultivation-HUD.png");
            await Task.Delay(800);
            GameEvents.RaiseBreakthroughConfirmRequested();
            await Task.Delay(800);
            ScreenCapture.CaptureScreenshot("ArtSource/Balance/Cultivation-Breakthrough.png");
            var root=UIManager.Instance.Root;
            var panel=root.Q<VisualElement>("BreakthroughPanel");
            var desc=root.Q<Label>("BreakthroughDescription");
            File.WriteAllText("ArtSource/Balance/visual-qa.txt",$"HUD: {root.Q<Label>("CultivationLabel").text}\nDescription: {desc.text}\nPanel bounds: {panel.worldBound}\nText bounds: {desc.worldBound}\nConfirm enabled: {root.Q<Button>("ConfirmBtn").enabledInHierarchy}\n");
            await Task.Delay(800);
            return "Captured cultivation HUD and blocked breakthrough dialog.";
        }
        catch(Exception ex){File.WriteAllText("ArtSource/Balance/visual-error.txt",ex.ToString());throw;}
    }
    public static string ContentAudit()
    {
        var text="";
        foreach(var guid in AssetDatabase.FindAssets("t:OreVeinData",new[]{"Assets/_Project"}))
        {
            var v=AssetDatabase.LoadAssetAtPath<OreVeinData>(AssetDatabase.GUIDToAssetPath(guid));
            text+=$"{v.name}: {v.resource?.name} requires {v.requiredRealm?.realmIndex??0}\n";
        }
        var save=UnityEngine.Object.FindFirstObjectByType<SaveManager>();
        text+=$"Saved catalogue: {save.allItems.Count} items, {save.recipeDatabase.allRecipes.Count} recipes\n";
        foreach(var recipe in save.recipeDatabase.allRecipes.Where(r=>r!=null))
            foreach(var item in recipe.inputs.Concat(recipe.outputs).Select(i=>i.item).Where(i=>i!=null))
                if(!save.allItems.Contains(item))throw new Exception("Missing item in save catalogue: "+item.name);
        return text;
    }
}
