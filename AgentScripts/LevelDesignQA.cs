using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.AI;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;

public static class LevelDesignQA
{
    const string Folder="ArtSource/LevelDesign/Sep29";
    static void Guard()
    {
        if(!Application.isPlaying || !SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required.");
        UnityEngine.Object.FindFirstObjectByType<ControlsOverlayUI>()?.SetVisible(false);
        GameStateManager.Instance.CloseAllPanels();GameStateManager.Instance.Resume();Application.runInBackground=true;EditorApplication.isPaused=false;
    }
    public static string SavedFactory()
    {
        Guard();var saved=SaveSystem.LoadGame();var live=UnityEngine.Object.FindObjectsByType<MachineGuid>(FindObjectsSortMode.None).ToDictionary(m=>m.Guid);
        var report=new StringBuilder();int machines=0;
        foreach(var entry in saved.buildingEntries.Where(e=>e.sceneKey=="Universe" || string.IsNullOrEmpty(e.sceneKey)))
        {
            if(!live.TryGetValue(entry.guid,out var machine))throw new Exception("Lost saved machine: "+entry.machineId);
            if(machine.GetComponent<SpiritPipe>())continue;
            var expected=new Vector3(entry.posX,entry.posY,entry.posZ);
            float offset=Vector3.Distance(expected,machine.transform.position);
            if(offset>.15f)throw new Exception("Moved saved machine: "+entry.machineId+" "+expected+" -> "+machine.transform.position);
            machines++;
        }
        foreach(var pipe in SpiritPipe.All)
            if(pipe.IsConnected && pipe.GetComponent<SpiritPipeVisual>().Route.Any(p=>p.y>15))throw new Exception("Pipe routed onto oversized scenery.");
        foreach(var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if(renderer.enabled && renderer.sharedMaterials.Any(m=>m&&m.shader.name=="Hidden/InternalErrorShader"))throw new Exception("Error shader: "+renderer.name);
        foreach(var prefab in new[]{"JadeGate","CourtyardWall","WayLantern","ScholarShelter"})
        {
            var instance=GameObject.Find("JadeOutpost").transform.Cast<Transform>().First(t=>t.name==prefab);
            var renderers=instance.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            report.AppendLine(prefab+" bounds="+bounds.size);
            if(prefab=="JadeGate"&&(bounds.size.y<6||bounds.size.y>10))throw new Exception("Gateway import orientation is invalid.");
        }
        report.AppendLine($"{machines} saved machines retain position; {SpiritPipe.All.Count(p=>p.IsConnected)} pipes connected. No error shaders.");
        File.WriteAllText(Folder+"/saved-factory-qa.txt",report.ToString());return report.ToString();
    }
    public static async Task<string> FreshSession()
    {
        Guard();SaveManager.Instance.NewGame();await Task.Delay(1600);Guard();
        var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
        var gate=UnityEngine.Object.FindFirstObjectByType<RealmGate>();
        if(gate.IsOpen)throw new Exception("Fresh Mortal character bypasses the cultivation gate.");
        return "Fresh start: Mortal gate remains locked; player="+stats.transform.position+". Save is protected.";
    }
    public static async Task<string> WalkTerrace()
    {
        Guard();var movement=PlayerPersistence.Current.GetComponent<PlayerMovement>();var stats=movement.GetComponent<PlayerStats>();
        stats.currentRealm=SaveManager.Instance.allRealms.First(r=>r.realmIndex==1);
        var gate=UnityEngine.Object.FindFirstObjectByType<RealmGate>();gate.RestoreWorldState();
        if(!gate.IsOpen)throw new Exception("Qi Refinement does not unlock the gate.");
        var cameraObject=new GameObject("QA movement reference");var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.transform.rotation=Quaternion.identity;
        var field=typeof(PlayerMovement).GetField("_camera",BindingFlags.NonPublic|BindingFlags.Instance);var previous=field.GetValue(movement);field.SetValue(movement,camera);
        var body=movement.rb;body.position=new Vector3(338,1,312);body.linearVelocity=Vector3.zero;movement.transform.position=body.position;
        var keyboard=Keyboard.current;var report=new StringBuilder();float start=Time.realtimeSinceStartup;int samples=0,grounded=0;
        try
        {
            await Task.Delay(350);
            while(Time.realtimeSinceStartup-start<13 && movement.transform.position.z<327)
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                await Task.Delay(80);samples++;if(movement.IsGrounded())grounded++;
            }
            var end=movement.transform.position;
            report.AppendLine($"Walked terrace approach without jumping: end={end}; grounded samples={grounded}/{samples}.");
            if(end.z<326||end.y<3)throw new Exception("Terrace walk stalled: "+end);
            if(Physics.Raycast(new Vector3(338,10,325.5f),Vector3.down,out var hit,15,1<<LayerMask.NameToLayer("Terrain")))report.AppendLine("Terrace surface y="+hit.point.y);
            File.WriteAllText(Folder+"/movement-qa.txt",report.ToString());return report.ToString();
        }
        finally{InputSystem.QueueStateEvent(keyboard,new KeyboardState());field.SetValue(movement,previous);UnityEngine.Object.Destroy(cameraObject);}
    }
}
