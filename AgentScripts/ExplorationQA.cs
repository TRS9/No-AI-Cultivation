using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.AI;
using CultivationGame.Core;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;

public static class ExplorationQA
{
    const string Folder="ArtSource/WorldExpansion/QA";
    public static string Begin()
    {CultivationGame.Editor.CharacterPlaytest.Begin("");return "Protected world preview started.";}
    static void Guard()
    {
        if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required");
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        GameStateManager.Instance.CloseAllPanels();GameStateManager.Instance.Resume();
        UnityEngine.Object.FindFirstObjectByType<ControlsOverlayUI>()?.SetVisible(false);
        Application.runInBackground=true;EditorApplication.isPaused=false;
    }
    public static string Layout()
    {
        var terrain=Terrain.activeTerrain;var paths=terrain.GetComponent<AuthoredTrailNetwork>();
        var report=new StringBuilder();int samples=0,steep=0,wet=0;float length=0,maxSlope=0;
        foreach(var trail in paths.Trails.Skip(4))for(int j=1;j<trail.points.Length;j++)
        {
            var a=trail.points[j-1];var b=trail.points[j];float span=Vector3.Distance(a,b);length+=span;
            for(float d=0;d<span;d+=1)
            {
                var p=Vector3.Lerp(a,b,d/span);float slope=terrain.terrainData.GetSteepness(p.x/terrain.terrainData.size.x,p.z/terrain.terrainData.size.z);
                p.y=terrain.SampleHeight(p);
                // A pier is a dry walkable surface even when its lakebed is submerged.
                if(Physics.Raycast(p+Vector3.up*100,Vector3.down,out var deck,200,1<<LayerMask.NameToLayer("Terrain"),QueryTriggerInteraction.Ignore))p.y=Mathf.Max(p.y,deck.point.y);
                if(WaterVolume.TryGetSurface(p,out _)){wet++;report.AppendLine("Submerged route point="+p);}
                maxSlope=Mathf.Max(maxSlope,slope);if(slope>40)steep++;samples++;
            }
        }
        report.AppendLine($"New trails: {length:F0} m; {samples} terrain samples; max slope {maxSlope:F1} deg; steep samples {steep}; submerged samples {wet}.");
        report.AppendLine("Water volumes="+UnityEngine.Object.FindObjectsByType<WaterVolume>(FindObjectsSortMode.None).Length);
        int submergedTrees=0;
        foreach(var tree in terrain.terrainData.treeInstances)
        {
            var p=Vector3.Scale(tree.position,terrain.terrainData.size)+terrain.transform.position;
            p.y=terrain.SampleHeight(p)+terrain.transform.position.y;
            if(WaterVolume.TryGetSurface(p,out _))submergedTrees++;
        }
        report.AppendLine("Submerged terrain trees="+submergedTrees);
        if(submergedTrees>0)throw new Exception("Old terrain trees remain inside a lake basin.");
        report.AppendLine("New veins="+GameObject.Find("ExplorationWorld").GetComponentsInChildren<OreVein>().Length+"; herbs="+GameObject.Find("ExplorationWorld").GetComponentsInChildren<ItemPickup>().Length);
        var extension=GameObject.Find("ExplorationWorld");var veins=extension.GetComponentsInChildren<OreVein>();
        if(veins.Select(v=>v.UniqueId).Distinct().Count()!=veins.Length||veins.Any(v=>!v.UniqueId.StartsWith("universe-expansion-vein-")))throw new Exception("Resource save identities are not stable and unique.");
        var herbIds=extension.GetComponentsInChildren<ItemPickup>().Select(p=>(string)typeof(ItemPickup).GetField("uniqueId",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(p)).ToArray();
        if(herbIds.Distinct().Count()!=herbIds.Length||herbIds.Any(id=>!id.StartsWith("universe-expansion-herb-")))throw new Exception("Herb save identities are not stable and unique.");
        report.AppendLine("Persistent resource IDs are unique and stable.");
        foreach(var jetty in extension.GetComponentsInChildren<Transform>().Where(t=>t.name=="LakeJetty" && t.parent==extension.transform))
        {
            var renderers=jetty.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            if(Mathf.Max(bounds.size.x,bounds.size.z)<9||bounds.size.y<3)throw new Exception("Blender prop scale/orientation is invalid.");
        }
        int missing=0;foreach(var obj in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))missing+=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(obj.gameObject);
        report.AppendLine("Missing scripts="+missing);
        foreach(var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            foreach(var mat in renderer.sharedMaterials)if(!mat||mat.shader.name=="Hidden/InternalErrorShader"||ShaderUtil.ShaderHasError(mat.shader))throw new Exception("Invalid material: "+renderer.name);
        var nav=NavMesh.CalculateTriangulation();report.AppendLine("Navigation triangles="+nav.indices.Length/3);
        foreach(var dest in new[]{new Vector3(393,0,250),new Vector3(521,0,320),new Vector3(213,0,352),new Vector3(353,0,459)})
        {
            Vector3 start=new Vector3(339,0,250),target=dest;target.y=terrain.SampleHeight(target);
            bool nearStart=NavMesh.SamplePosition(start,out var a,6,NavMesh.AllAreas),nearEnd=NavMesh.SamplePosition(target,out var b,6,NavMesh.AllAreas);
            var path=new NavMeshPath();bool valid=nearStart&&nearEnd&&NavMesh.CalculatePath(a.position,b.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete;
            report.AppendLine("Route to "+dest+" complete="+valid);
            if(!valid)throw new Exception("Disconnected destination "+dest+"\n"+report);
        }
        Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/layout.txt",report.ToString());
        if(steep>0||wet>0||missing>0)throw new Exception(report.ToString());return report.ToString();
    }
    static void Teleport(PlayerMovement player,Vector3 p)
    {player.rb.position=p;player.transform.position=p;player.rb.linearVelocity=Vector3.zero;Physics.SyncTransforms();}
    public static async Task<string> Capture()
    {
        Guard();var player=UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();var old=player.transform.position;
        var go=new GameObject("World QA camera");var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;cam.fieldOfView=58;
        try
        {
            await Shot(player,cam,new Vector3(406,25,261),new Vector3(444,3,207),"jade-lake");
            await Shot(player,cam,new Vector3(417,6,241),new Vector3(443,3,205),"lake-shore");
            await Shot(player,cam,new Vector3(218,19,458),new Vector3(238,4,407),"willow-spring");
            await Shot(player,cam,new Vector3(502,11,303),new Vector3(525,6,327),"copper-ridge");
            await Shot(player,cam,new Vector3(358,46,239),new Vector3(425,2,240),"world-overview");
        }
        finally{Teleport(player,old);UnityEngine.Object.Destroy(go);}
        return "Five world views rendered.";
    }
    public static string SaveIntact()
    {
        string current=Path.Combine(Application.persistentDataPath,"cultivator_save.json");
        string backup="Library/CharacterPlaytest/saveBefore.json";
        if(!File.Exists(current)||!File.Exists(backup))return "No existing save available for hash comparison.";
        using(var hash=System.Security.Cryptography.SHA256.Create())
        {
            string a=Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(current))),b=Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(backup)));
            if(a!=b)throw new Exception("The existing save differs from its protected-preview backup.");
            File.WriteAllText(Folder+"/save-check.txt","Existing save matches protected-preview backup byte for byte (SHA-256).\n");
            return "Existing save preserved byte for byte.";
        }
    }
    static async Task Shot(PlayerMovement player,Camera cam,Vector3 eye,Vector3 target,string label)
    {
        var p=eye;p.y=Terrain.activeTerrain.SampleHeight(p)+1;Teleport(player,p);await Task.Delay(2200);
        cam.transform.position=eye;cam.transform.LookAt(target);
        var rt=new RenderTexture(1440,900,24);var old=RenderTexture.active;var tex=new Texture2D(1440,900,TextureFormat.RGB24,false);
        try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1440,900),0,0);tex.Apply();File.WriteAllBytes(Folder+"/"+label+".png",tex.EncodeToPNG());}
        finally{cam.targetTexture=null;RenderTexture.active=old;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
    }
    public static async Task<string> Swim()
    {
        Guard();var player=UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();var old=player.transform.position;
        var camera=new GameObject("Swim test direction").AddComponent<Camera>();camera.enabled=false;camera.transform.rotation=Quaternion.Euler(0,90,0);
        var field=typeof(PlayerMovement).GetField("_camera",BindingFlags.Instance|BindingFlags.NonPublic);var previous=field.GetValue(player);field.SetValue(player,camera);
        var report=new StringBuilder();
        try
        {
            Teleport(player,new Vector3(435,2.6f,205));await Task.Delay(2500);
            report.AppendLine("Deep lake resting position="+player.transform.position+" immersion="+player.WaterImmersion+" swimming="+player.IsSwimming);
            if(!player.IsSwimming||player.rb.linearVelocity.y<-.3f)throw new Exception("Player does not float stably.");
            var start=player.transform.position;float until=Time.realtimeSinceStartup+3;
            while(Time.realtimeSinceStartup<until){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.W));await Task.Delay(70);}
            InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
            float distance=Vector3.Distance(start,player.transform.position);report.AppendLine("Input swim distance="+distance);
            if(distance<1)throw new Exception("Swimming input does not move player.");
            // An actual approach out of the sloped bank must return to grounded locomotion.
            var bank=new Vector3(465,2.7f,205);bank.y=Mathf.Max(bank.y,Terrain.activeTerrain.SampleHeight(bank)+1.1f);
            Teleport(player,bank);until=Time.realtimeSinceStartup+12;
            while(Time.realtimeSinceStartup<until){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.W));await Task.Delay(70);}
            InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());await Task.Delay(300);
            report.AppendLine("Bank exit position="+player.transform.position+" grounded="+player.IsGrounded()+" immersion="+player.WaterImmersion);
            if(player.IsSwimming||player.transform.position.x<480||!player.IsGrounded())throw new Exception("Cannot leave the lake bank\n"+report);
            foreach(var log in UnityEngine.Object.FindObjectsByType<WaterBuoyancy>(FindObjectsSortMode.None))
            {report.AppendLine("Floating prop="+log.transform.position);if(log.transform.position.y<2)throw new Exception("Buoyant prop sank");}
            File.WriteAllText(Folder+"/swim.txt",report.ToString());return report.ToString();
        }
        finally{InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());field.SetValue(player,previous);Teleport(player,old);UnityEngine.Object.Destroy(camera.gameObject);}
    }
    public static async Task<string> WalkApproaches()
    {
        Guard();var player=UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();var old=player.transform.position;
        var camera=new GameObject("Trail input direction").AddComponent<Camera>();camera.enabled=false;
        var field=typeof(PlayerMovement).GetField("_camera",BindingFlags.Instance|BindingFlags.NonPublic);var previous=field.GetValue(player);field.SetValue(player,camera);
        var report=new StringBuilder();
        try
        {
            foreach(var pair in new[]{(new Vector3(339,0,250),new Vector3(365,0,229)),(new Vector3(257,0,279),new Vector3(238,0,313))})
            {
                var start=pair.Item1;start.y=Terrain.activeTerrain.SampleHeight(start)+1.1f;Teleport(player,start);await Task.Delay(300);
                camera.transform.rotation=Quaternion.LookRotation(pair.Item2-pair.Item1);float until=Time.realtimeSinceStartup+25;
                while(Time.realtimeSinceStartup<until && new Vector2(player.transform.position.x-pair.Item2.x,player.transform.position.z-pair.Item2.z).magnitude>1.5f)
                {var heading=pair.Item2-player.transform.position;heading.y=0;camera.transform.rotation=Quaternion.LookRotation(heading);InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.W));await Task.Delay(70);}
                InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());await Task.Delay(300);
                float gap=new Vector2(player.transform.position.x-pair.Item2.x,player.transform.position.z-pair.Item2.z).magnitude;
                report.AppendLine("Walk "+pair.Item1+" -> "+pair.Item2+": end="+player.transform.position+" gap="+gap+" grounded="+player.IsGrounded());
                if(gap>3||!player.IsGrounded())throw new Exception("Trail approach obstructed\n"+report);
            }
            File.WriteAllText(Folder+"/walking.txt",report.ToString());return report.ToString();
        }
        finally{InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());field.SetValue(player,previous);Teleport(player,old);UnityEngine.Object.Destroy(camera.gameObject);}
    }
}
