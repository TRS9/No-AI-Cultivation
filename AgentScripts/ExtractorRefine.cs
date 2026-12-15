using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Reflection;
using System.Threading.Tasks;
using System.IO;
using CultivationGame.Core;
using CultivationGame.Player;
using CultivationGame.UI;
using UnityEngine.UIElements;
using CultivationGame.Data;
using CultivationGame.Systems;
public static class ExtractorRefine
{
    public static string Icon()
    {
        if(EditorApplication.isPlaying)throw new Exception("Edit Mode required");
        var data=AssetDatabase.FindAssets("t:MachineData").Select(g=>AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(g))).First(d=>d.machineType==MachineType.ResourceExtractor);
        var method=typeof(CultivationGame.Editor.MachineIconBaker).GetMethod("RenderPrefab",BindingFlags.Static|BindingFlags.NonPublic);
        data.icon=(Sprite)method.Invoke(null,new object[]{data.prefab,$"{CultivationGame.Editor.MachineIconBaker.Folder}/{data.name}.png"});
        EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();return "Extractor icon updated from open-base prefab.";
    }

    public static async Task<string> Live()
    {
        if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required");
        Application.runInBackground=true;
        EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        var ui=UIManager.Instance;ui.GetComponent<ControlsOverlayUI>().SetVisible(false);GameStateManager.Instance.Resume();
        var veins=UnityEngine.Object.FindObjectsByType<OreVein>(FindObjectsSortMode.None);
        if(veins.Any(v=>!v.IsUnlimited))throw new Exception("Finite test-world deposit remains.");
        foreach(var vein in veins){vein.LoadRemainingYield(0);if(vein.IsDepleted||vein.Extract(100000)!=100000)throw new Exception("Old depletion blocks endless vein.");}
        var extractor=UnityEngine.Object.FindFirstObjectByType<ResourceExtractor>();
        if(!extractor)throw new Exception("Expected the user's saved extractor to restore.");
        await Task.Delay(350);
        if(!extractor.HasTarget||!OreVeinMount.IsCentered(extractor.transform.position,extractor.TargetVein))throw new Exception("Saved extractor did not restore on its vein.");
        var auger=extractor.GetComponentsInChildren<Transform>().First(t=>t.name.Contains("Auger"));
        var local=extractor.transform.InverseTransformPoint(auger.position);
        if(new Vector2(local.x,local.z).magnitude>.01f)throw new Exception("Visual shaft is off-center.");
        var cam=Camera.main;var brain=cam.GetComponent<Unity.Cinemachine.CinemachineBrain>();
        var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();if(stats.isMeditating){stats.ToggleMeditation();await Task.Delay(1000);}
        bool oldBrain=brain&&brain.enabled;var position=cam.transform.position;var rotation=cam.transform.rotation;
        var cameraSystem=UnityEngine.Object.FindFirstObjectByType<CameraSystem>();var mode=cameraSystem.GetType().GetMethod("SetBuildMode",BindingFlags.Instance|BindingFlags.NonPublic);
        try
        {
            if(brain)brain.enabled=false;
            var point=extractor.transform.position+Vector3.up;
            cam.transform.position=point+new Vector3(3.5f,3,-5);cam.transform.LookAt(point);
            mode.Invoke(cameraSystem,new object[]{true});
            await Task.Delay(400);
            var panel=ui.Root.Q<VisualElement>("PlacementFeedback");var bar=ui.Root.Q<VisualElement>("HotbarPanel");
            if(panel.resolvedStyle.display!=DisplayStyle.None)throw new Exception("Idle banner still visible");
            if(ui.Root.Q<Label>("PlacementControls")!=null)throw new Exception("Button legend remains");
            if(bar.worldBound.width>462||bar.worldBound.height>56)throw new Exception("Hotbar too large");
            ScreenCapture.CaptureScreenshot(Path.GetFullPath("ArtSource/Playtests/Extractor-Corner-UI.png"));await Task.Delay(500);
            var data=SaveManager.Instance.allMachines.First(d=>d.machineType==MachineType.ResourceExtractor);
            var placement=UnityEngine.Object.FindFirstObjectByType<PlacementController>();
            placement.StartPlacement(data);await Task.Delay(300);
            ScreenCapture.CaptureScreenshot(Path.GetFullPath("ArtSource/Playtests/Extractor-Placement-UI.png"));await Task.Delay(500);
            placement.CancelPlacement();
            return $"{veins.Length} endless veins survive zero-yield loads and large extraction. Saved extractor centered on {extractor.TargetVein.name}, visual drill aligned; compact hotbar {bar.worldBound}, idle hints hidden. Captured live UI/model.";
        }
        finally{mode.Invoke(cameraSystem,new object[]{false});cam.transform.SetPositionAndRotation(position,rotation);if(brain)brain.enabled=oldBrain;}
    }
    public static string ApplyWorld()
    {
        if(EditorApplication.isPlaying)throw new Exception("Edit Mode required");
        var scene=SceneManager.GetActiveScene();
        if(scene.path!="Assets/_Project/Scenes/Universe.unity")throw new Exception("Open the current Universe test world.");
        var data=AssetDatabase.FindAssets("t:OreVeinData").Select(g=>AssetDatabase.LoadAssetAtPath<OreVeinData>(AssetDatabase.GUIDToAssetPath(g))).ToList();
        int count=0;
        foreach(var vein in UnityEngine.Object.FindObjectsByType<OreVein>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(v=>v.gameObject.scene==scene))
        {
            if(!vein.veinData||vein.IsUnlimited)continue;
            var endless=data.FirstOrDefault(d=>d.resource==vein.veinData.resource&&d.IsUnlimited);
            if(!endless)
            {
                endless=UnityEngine.Object.Instantiate(vein.veinData);endless.name="DeepSpiritStoneNode";
                endless.kind=OreVeinKind.Unlimited;endless.veinName="Deep Spirit Stone Node";endless.canRespawn=false;
                AssetDatabase.CreateAsset(endless,"Assets/_Project/Data/Items/OreVeins/DeepSpiritStoneNode.asset");data.Add(endless);
            }
            Undo.RecordObject(vein,"Use endless test deposit");vein.veinData=endless;
            PrefabUtility.RecordPrefabInstancePropertyModifications(vein);EditorUtility.SetDirty(vein);count++;
        }
        Physics.SyncTransforms();var grid=UnityEngine.Object.FindFirstObjectByType<BuildGrid>();int centered=0;
        foreach(var extractor in UnityEngine.Object.FindObjectsByType<ResourceExtractor>(FindObjectsSortMode.None))
            if(extractor.gameObject.scene==scene&&OreVeinMount.TrySnap(extractor.transform.position,grid,out var ground))
            {
                Undo.RecordObject(extractor.transform,"Center extractor over deposit");extractor.transform.position=ground;
                MachineWiring.SettleOnGround(extractor.gameObject,ground.y);PrefabUtility.RecordPrefabInstancePropertyModifications(extractor.transform);centered++;
            }
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        return $"Replaced {count} finite scene deposits; centered {centered} authored extractors. Other scenes' deposit configurations unchanged.";
    }
    public static string Inspect()
    {
        return "Scene="+SceneManager.GetActiveScene().path+"\n"+string.Join("\n",UnityEngine.Object.FindObjectsByType<OreVein>(FindObjectsSortMode.None).Select(v=>$"{v.name} {v.transform.position} {AssetDatabase.GetAssetPath(v.veinData)} unlimited={v.IsUnlimited}"))+"\nData:\n"+string.Join("\n",AssetDatabase.FindAssets("t:OreVeinData").Select(g=>AssetDatabase.GUIDToAssetPath(g)));
    }
}
