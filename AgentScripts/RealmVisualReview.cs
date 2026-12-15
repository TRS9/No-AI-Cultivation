using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using CultivationGame.Player;
using CultivationGame.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class RealmVisualReview
{
    public static string Audit()
    {
        var configs=AssetDatabase.FindAssets("t:MinorRealmConfig").Select(g=>AssetDatabase.LoadAssetAtPath<MinorRealmConfig>(AssetDatabase.GUIDToAssetPath(g)));
        return string.Join("\n",configs.Select(c=>c.name+" "+JsonUtility.ToJson(c)))+
            "\nPipeline="+UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
    }
    static void Guard()
    {
        if(!Application.isPlaying || !SessionState.GetBool("CharacterPlaytest.SaveGuard",false)) throw new Exception("Protected preview required");
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground=true;
        EditorApplication.isPaused=false;
        GameStateManager.Instance.Resume();
        GameStateManager.Instance.CloseAllPanels();
        UIManager.Instance.GetComponent<ControlsOverlayUI>().SetVisible(false);
    }
    public static async Task<string> Visit(string biome,int seed,string label)
    {
        Guard();
        SceneTransitionData.CaptureBeforeTransition();
        SceneTransitionData.SetReturn("Universe",new Vector3(346,1,260),0);
        SceneTransitionData.SetRealm((BiomeType)Enum.Parse(typeof(BiomeType),biome),seed);
        SceneManager.LoadScene("MinorRealm");
        await Task.Delay(2200);
        Guard();
        var terrain=UnityEngine.Object.FindFirstObjectByType<Terrain>();
        var player=PlayerPersistence.Current.transform;
        ScreenCapture.CaptureScreenshot(Path.GetFullPath("ArtSource/Playtests/Realm-"+label+"-Ground.png"));
        await Task.Delay(650);
        var cam=Camera.main;
        var go=new GameObject("ReviewCamera");
        var review=go.AddComponent<Camera>(); review.CopyFrom(cam);
        review.depth=cam.depth+10;
        review.transform.position=new Vector3(0,220,-240);
        review.transform.LookAt(new Vector3(0,30,25));
        review.farClipPlane=1200;
        await Task.Delay(300);
        RenderCamera(review,"Realm-"+label+"-Overview");
        UnityEngine.Object.Destroy(go);
        var h=terrain.terrainData.GetHeights(0,0,terrain.terrainData.heightmapResolution,terrain.terrainData.heightmapResolution);
        var slopes=HeightmapBuilder.ComputeSlopeMap(h,h.GetLength(0),terrain.terrainData.size.y,terrain.terrainData.size.x);
        int walkable=0; float maximum=0;
        foreach(float s in slopes) { if(s<30)walkable++;maximum=Mathf.Max(maximum,s); }
        return "Biome="+biome+" seed="+seed+" size="+terrain.terrainData.size+" player="+player.position+" walkable="+(100f*walkable/slopes.Length)+"% maxSlope="+maximum+
            "\nLights="+string.Join(";",UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Select(l=>l.name+":"+l.type+" "+l.intensity+" "+l.color))+"\nTerrainMaterial="+terrain.materialTemplate+"\n"+TrailAudit();
    }
    public static string TrailAudit()
    {
        var generator=UnityEngine.Object.FindFirstObjectByType<MinorRealmGenerator>();
        if(generator==null || generator.Trails==null) return "No trails";
        var terrain=UnityEngine.Object.FindFirstObjectByType<Terrain>();
        float steepest=0; int blocked=0;
        foreach(var p in generator.Trails.Points)
        {
            float x=(p.x+200)/400,z=(p.z+200)/400;
            steepest=Mathf.Max(steepest,terrain.terrainData.GetSteepness(x,z));
            if(Physics.CheckCapsule(p+Vector3.up*.5f,p+Vector3.up*1.6f,.3f,~(1<<4),QueryTriggerInteraction.Ignore))blocked++;
        }
        var exit=generator.Trails.Exit;
        Vector3 destination=new Vector3(exit.x,terrain.SampleHeight(new Vector3(exit.x,0,exit.y)),exit.y);
        var path=new UnityEngine.AI.NavMeshPath();
        if(UnityEngine.AI.NavMesh.SamplePosition(destination,out var hit,5,UnityEngine.AI.NavMesh.AllAreas))destination=hit.position;
        bool found=UnityEngine.AI.NavMesh.CalculatePath(PlayerPersistence.Current.transform.position,destination,UnityEngine.AI.NavMesh.AllAreas,path);
        return "Trail maxSlope="+steepest+" blockedSamples="+blocked+" exit="+destination+" navFound="+found+" status="+path.status+
            " player="+PlayerPersistence.Current.transform.position+" paused="+EditorApplication.isPaused+" scale="+Time.timeScale+" time="+Time.time;
    }
    public static string RuntimeAudit()
    {
        var terrain=UnityEngine.Object.FindFirstObjectByType<Terrain>();
        var p=PlayerPersistence.Current;
        return TrailAudit()+"\nDestination="+SceneTransitionData.DestinationPosition+" entry="+UnityEngine.Object.FindFirstObjectByType<SceneEntryPoint>()+
            "\nLayers="+string.Join(";",terrain.terrainData.terrainLayers.Select(l=>l.name+" smooth="+l.smoothness+" remap="+l.diffuseRemapMax))+
            "\nWater="+string.Join(";",UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.gameObject.layer==4).Select(r=>r.name+" "+r.bounds+" material="+r.sharedMaterial+" shader="+r.sharedMaterial.shader))+"\nPlayer="+p.gameObject.activeInHierarchy+" RB="+p.GetComponent<Rigidbody>().isKinematic;
    }
    public static string Unpause()
    {
        Guard();EditorApplication.isPaused=false;return RuntimeAudit();
    }
    public static string Ground(string label)
    {
        Guard();RenderCamera(Camera.main,"Realm-"+label+"-PlayerView");return RuntimeAudit();
    }
    public static string Overview(string label)
    {
        Guard();
        var go=new GameObject("ReviewCamera");var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);
        cam.transform.position=new Vector3(0,240,-260);cam.transform.LookAt(new Vector3(0,35,30));cam.farClipPlane=1200;
        RenderCamera(cam,"Realm-"+label+"-Overview");UnityEngine.Object.Destroy(go);return TrailAudit();
    }
    public static string NavigationAudit()
    {
        var g=UnityEngine.Object.FindFirstObjectByType<MinorRealmGenerator>();
        var terrain=g.GetComponentInChildren<Terrain>();
        var nav=UnityEngine.AI.NavMesh.CalculateTriangulation();
        var bounds=new Bounds();if(nav.vertices.Length>0){bounds=new Bounds(nav.vertices[0],Vector3.zero);foreach(var v in nav.vertices)bounds.Encapsulate(v);}
        return "Generator="+g.transform.position+" rotation="+g.transform.rotation+" scale="+g.transform.lossyScale+" vertices="+nav.vertices.Length+" bounds="+bounds+
            "\n"+string.Join(";",g.Trails.Landmarks.Concat(new[]{Vector2.zero,g.Trails.Exit}).Select(p=>{
                var v=new Vector3(p.x,terrain.SampleHeight(new Vector3(p.x,0,p.y)),p.y);
                bool found=UnityEngine.AI.NavMesh.SamplePosition(v,out var hit,100,UnityEngine.AI.NavMesh.AllAreas);
                return v+" nearest="+found+" "+hit.position+" distance="+hit.distance;
            }));
    }
    public static string ExitAudit()
    {
        var portal=UnityEngine.Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>p.IsExitPortal);
        string result=string.Join(";",portal.GetComponentsInChildren<Collider>().Select(c=>c.name+" "+c.bounds));
        var terrain=UnityEngine.Object.FindFirstObjectByType<Terrain>();
        for(int i=0;i<6;i++)
        {
            Vector3 p=portal.transform.position+Vector3.back*i*2;
            p.y=terrain.SampleHeight(p);
            UnityEngine.AI.NavMesh.SamplePosition(p,out var hit,5,UnityEngine.AI.NavMesh.AllAreas);
            var path=new UnityEngine.AI.NavMeshPath();UnityEngine.AI.NavMesh.CalculatePath(PlayerPersistence.Current.transform.position,hit.position,UnityEngine.AI.NavMesh.AllAreas,path);
            result+="\n"+p+" hit="+hit.position+" dist="+hit.distance+" path="+path.status+" corners="+string.Join(";",path.corners.Select(c=>c.ToString()));
        }
        return result;
    }
    public static string GateView()
    {
        Guard();var portal=UnityEngine.Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>p.IsExitPortal);
        var go=new GameObject("Gate review camera");var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);
        cam.transform.position=portal.transform.position+new Vector3(6,3,-9);cam.transform.LookAt(portal.transform.position+Vector3.up*2.1f);
        RenderCamera(cam,"Realm-ReturnGate");UnityEngine.Object.Destroy(go);return portal.name;
    }
    public static async Task<string> WalkTrail(string label)
    {
        Guard();
        var movement=PlayerPersistence.Current.GetComponent<PlayerMovement>();
        var points=UnityEngine.Object.FindFirstObjectByType<MinorRealmGenerator>().Trails.Points;
        var oldMove=movement.move;
        var pad=InputSystem.AddDevice<Gamepad>();
        var asset=ScriptableObject.CreateInstance<InputActionAsset>();
        var map=asset.AddActionMap("TrailReview");
        var action=map.AddAction("Move",InputActionType.Value,"<Gamepad>/leftStick");
        asset.devices=new UnityEngine.InputSystem.Utilities.ReadOnlyArray<InputDevice>(new InputDevice[]{pad});
        var reference=InputActionReference.Create(action);movement.move=reference;asset.Enable();
        int index=1, samples=0,grounded=0;
        float start=Time.time;Vector3 startPosition=movement.transform.position;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        try
        {
            while(Time.time-start<14 && watch.Elapsed.TotalSeconds<23)
            {
                Vector3 delta=points[index]-movement.transform.position;delta.y=0;
                if(delta.magnitude<1.3f){index=(index+1)%points.Count;delta=points[index]-movement.transform.position;delta.y=0;}
                delta.Normalize();
                Vector3 forward=Camera.main.transform.forward,right=Camera.main.transform.right;forward.y=0;right.y=0;forward.Normalize();right.Normalize();
                InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=new Vector2(Vector3.Dot(delta,right),Vector3.Dot(delta,forward))});
                await Task.Delay(25);samples++;if(movement.IsGrounded())grounded++;
            }
            InputSystem.QueueStateEvent(pad,new GamepadState());await Task.Delay(250);
            RenderCamera(Camera.main,"Realm-"+label+"-WalkedTrail");
            return "Travelled="+Vector3.Distance(startPosition,movement.transform.position)+"m; route point="+index+" grounded="+(100f*grounded/Mathf.Max(1,samples))+"%; start="+startPosition+" end="+movement.transform.position+" elapsed="+(Time.time-start);
        }
        finally { movement.move=oldMove;asset.Disable();InputSystem.RemoveDevice(pad);UnityEngine.Object.Destroy(reference);UnityEngine.Object.Destroy(asset); }
    }
    static void RenderCamera(Camera camera,string label)
    {
        var target=RenderTexture.GetTemporary(1600,1000,24,RenderTextureFormat.ARGB32);
        var previous=RenderTexture.active;
        camera.targetTexture=target;
        camera.Render();
        RenderTexture.active=target;
        var image=new Texture2D(1600,1000,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1600,1000),0,0);image.Apply();
        File.WriteAllBytes(Path.GetFullPath("ArtSource/Playtests/"+label+".png"),image.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);UnityEngine.Object.Destroy(image);
    }
}
