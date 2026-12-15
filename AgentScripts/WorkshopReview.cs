using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;
public static class WorkshopReview
{
    static MachineData[] Data()=>AssetDatabase.FindAssets("t:MachineData",new[]{"Assets/_Project/Data/Machines"}).Select(g=>AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
    static void Guard()
    {
        if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required");
        Application.runInBackground=true;EditorApplication.isPaused=false;
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        GameStateManager.Instance.Resume();GameStateManager.Instance.CloseAllPanels();
        UIManager.Instance.GetComponent<ControlsOverlayUI>().SetVisible(false);
    }
    public static string Icons()
    {
        var method=typeof(CultivationGame.Editor.MachineIconBaker).GetMethod("RenderPrefab",BindingFlags.Static|BindingFlags.NonPublic);
        foreach(var d in Data())
        {
            if(d.prefab==null||d.machineType==MachineType.SpiritPipe)continue;
            d.icon=(Sprite)method.Invoke(null,new object[]{d.prefab,"Assets/_Project/Sprites/Buildings/"+d.name+".png"});EditorUtility.SetDirty(d);
        }
        AssetDatabase.SaveAssets();return "Rebaked machine catalogue icons from the new prefabs at 256px.";
    }
    public static string Audit()
    {
        var s=new StringBuilder();
        foreach(var d in Data())
        {
            if(d.prefab==null||d.machineType==MachineType.SpiritPipe)continue;
            var visual=d.prefab.transform.Find("WorkshopVisual");if(visual==null)throw new Exception("Missing visual: "+d.name);
            var renderers=visual.GetComponentsInChildren<Renderer>();
            var collider=d.prefab.GetComponent<BoxCollider>();
            var volume=new Bounds(collider.center,collider.size+Vector3.one*.03f);
            foreach(var mf in visual.GetComponentsInChildren<MeshFilter>())
            {
                var b=mf.sharedMesh.bounds;
                for(int i=0;i<8;i++)
                {
                    var p=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    p=d.prefab.transform.InverseTransformPoint(mf.transform.TransformPoint(p));
                    if(!volume.Contains(p))throw new Exception(d.name+" art exceeds placement volume: "+p+" "+volume);
                }
            }
            foreach(var r in renderers)foreach(var m in r.sharedMaterials)
                if(m==null||!m.shader.name.Contains("Workshop"))throw new Exception(d.name+" wrong material "+m?.name+" shader="+m?.shader.name);
            var animated=visual.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Spin_")||t.name.StartsWith("Piston_")||t.name.StartsWith("Orbit_"));
            s.AppendLine(d.name+": renderers="+renderers.Length+" | "+string.Join(";",animated.Select(t=>t.name+" pos="+t.localPosition+" rot="+t.localEulerAngles+" scale="+t.localScale)));
        }
        File.WriteAllText("ArtSource/JadeWorkshop/unity-audit.txt",s.ToString());return s.ToString();
    }
    public static async Task<string> Stage()
    {
        Guard();
        if(GameObject.Find("Workshop QA")!=null)throw new Exception("Finish the existing workshop preview before staging again");
        SessionState.SetFloat("WorkshopReview.ShadowDistance",QualitySettings.shadowDistance);
        QualitySettings.shadowDistance=90;
        var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();stats.currentRealm=SaveManager.Instance.allRealms.OrderByDescending(r=>r.realmIndex).First();stats.AddQi(10000);
        var root=new GameObject("Workshop QA");Vector3 origin=new Vector3(1500,20,1500);
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Workshop QA Floor";floor.transform.SetParent(root.transform);floor.transform.position=origin+new Vector3(0,-.2f,0);floor.transform.localScale=new Vector3(32,.4f,28);
        floor.GetComponent<Renderer>().sharedMaterial=Resources.Load<Material>("JadeWorkshop/Stone");
        var set=Data().Where(d=>d.prefab!=null&&d.name==d.machineType.ToString()&&d.machineType!=MachineType.SpiritPipe).OrderBy(d=>d.name).ToArray();
        for(int i=0;i<set.Length;i++)
        {
            var d=set[i];var go=UnityEngine.Object.Instantiate(d.prefab,origin+new Vector3((i%4-1.5f)*7,0,(i/4-1)*7),Quaternion.identity,root.transform);go.name="QA_"+d.name;
            MachineWiring.SettleOnGround(go,go.transform.position.y);MachineWiring.Wire(go,d);
            var machine=go.GetComponent<BaseMachine>();
            if(machine!=null&&machine.CurrentRecipe!=null)foreach(var input in machine.CurrentRecipe.inputs)machine.AddInput(input.item,input.amount*10);
        }
        await Task.Delay(750);
        var camObject=new GameObject("Workshop QA Camera");camObject.transform.SetParent(root.transform);var cam=camObject.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
        cam.transform.position=origin+new Vector3(23,26,29);cam.transform.LookAt(origin+Vector3.up);cam.orthographic=true;cam.orthographicSize=18;cam.farClipPlane=200;
        Render(cam,"Workshop-Unity-Lineup");
        return "Staged "+set.Length+" real prefabs and captured their Unity Shader Graph appearance.";
    }
    public static async Task<string> Motion()
    {
        Guard();
        var root=GameObject.Find("Workshop QA");if(root==null)throw new Exception("Stage first");
        var network=QiNetwork.Instance;bool enabled=network!=null&&network.enabled;if(network!=null)network.enabled=false;
        var report=new StringBuilder();
        try
        {
            foreach(var machine in root.GetComponentsInChildren<BaseMachine>())machine.IsPowered=true;
            await Task.Delay(450);
            var machines=root.GetComponentsInChildren<BaseMachine>();
            var visuals=machines.Select(m=>m.GetComponentInChildren<WorkshopMachineVisual>()).ToArray();
            var before=visuals.Select(v=>v.MotionPhase).ToArray();await Task.Delay(600);
            for(int i=0;i<machines.Length;i++)
            {
                if(!machines[i].IsProcessing)throw new Exception(machines[i].name+" not processing "+machines[i].CurrentRecipe?.name);
                if(visuals[i].AnimatedPartCount>0&&Mathf.Approximately(before[i],visuals[i].MotionPhase))throw new Exception(machines[i].name+" did not animate");
                report.AppendLine(machines[i].name+" running: "+visuals[i].AnimatedPartCount+" moving parts");machines[i].SetStandby(true);
            }
            await Task.Delay(150);before=visuals.Select(v=>v.MotionPhase).ToArray();await Task.Delay(500);
            for(int i=0;i<visuals.Length;i++){if(!Mathf.Approximately(before[i],visuals[i].MotionPhase))throw new Exception("Standby motion: "+machines[i].name);machines[i].SetStandby(false);machines[i].IsPowered=false;}
            await Task.Delay(150);before=visuals.Select(v=>v.MotionPhase).ToArray();await Task.Delay(500);
            for(int i=0;i<visuals.Length;i++)if(!Mathf.Approximately(before[i],visuals[i].MotionPhase))throw new Exception("Unpowered motion: "+machines[i].name);
            report.AppendLine("All production mechanisms freeze on standby and power loss.");
            foreach(var m in machines)m.IsPowered=true;
            await Task.Delay(300);
            var cam=root.GetComponentInChildren<Camera>();
            var crusher=machines.First(m=>m.MachineData.machineType==MachineType.Crusher);var p=crusher.transform.position;
            cam.orthographic=false;cam.fieldOfView=38;cam.transform.position=p+new Vector3(4.3f,4.2f,5.5f);cam.transform.LookAt(p+Vector3.up*1.1f);
            Render(cam,"Workshop-Crusher-Working");await Task.Delay(450);Render(cam,"Workshop-Crusher-Working-2");
            var press=machines.First(m=>m.MachineData.machineType==MachineType.PillPress);p=press.transform.position;
            cam.transform.position=p+new Vector3(6,5,7);cam.transform.LookAt(p+Vector3.up*1.4f);Render(cam,"Workshop-Press-Working");
        }
        finally{if(network!=null)network.enabled=enabled;}
        File.WriteAllText("ArtSource/JadeWorkshop/motion-qa.txt",report.ToString());return report.ToString();
    }
    public static async Task<string> Hub()
    {
        Guard();await Task.Delay(300);
        var table=UnityEngine.Object.FindFirstObjectByType<CraftingStation>();var pos=table.transform.position;
        var go=new GameObject("Table QA camera");var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
        cam.transform.position=pos+new Vector3(4,3,5);cam.transform.LookAt(pos+Vector3.up*.9f);cam.fieldOfView=40;
        Render(cam,"Workshop-Alchemy-Table");UnityEngine.Object.Destroy(go);return "Alchemy table captured in the actual hub.";
    }
    public static async Task<string> Services()
    {
        Guard();var root=GameObject.Find("Workshop QA");var conduit=root.GetComponentInChildren<QiConduit>();
        var network=QiNetwork.Instance;bool oldEnabled=network.enabled;network.enabled=false;
        try
        {
            var visual=conduit.GetComponentInChildren<WorkshopMachineVisual>();conduit.IsConnected=true;
            await Task.Delay(400);float phase=visual.MotionPhase;await Task.Delay(400);
            if(Mathf.Approximately(phase,visual.MotionPhase))throw new Exception("Connected rings are static");
            conduit.IsConnected=false;await Task.Delay(400);phase=visual.MotionPhase;await Task.Delay(400);
            if(!Mathf.Approximately(phase,visual.MotionPhase))throw new Exception("Disconnected rings still move");
            var extractor=root.GetComponentInChildren<ResourceExtractor>();
            var source=UnityEngine.Object.FindObjectsByType<OreVein>(FindObjectsSortMode.None).First(v=>v.VeinData!=null&&v.VeinData.resource!=null);
            var vein=UnityEngine.Object.Instantiate(source.gameObject,extractor.transform.position,Quaternion.identity,root.transform).GetComponent<OreVein>();
            vein.Initialize(source.VeinData,"workshop_qa_vein");Physics.SyncTransforms();await Task.Delay(3500);
            visual=extractor.GetComponentInChildren<WorkshopMachineVisual>();phase=visual.MotionPhase;await Task.Delay(400);
            if(!extractor.HasTarget||Mathf.Approximately(phase,visual.MotionPhase))throw new Exception("Extractor did not mine/animate");
            extractor.OutputInventory.TryAdd(vein.VeinData.resource,extractor.OutputInventory.MaxCapacity);await Task.Delay(400);phase=visual.MotionPhase;await Task.Delay(400);
            if(!Mathf.Approximately(phase,visual.MotionPhase))throw new Exception("Full extractor still animates");
            var report="Connected Qi rings animate and disconnected rings stop. Extractor animates while mining and stops when its output is full.";
            File.AppendAllText("ArtSource/JadeWorkshop/motion-qa.txt",report+Environment.NewLine);return report;
        }
        finally{network.enabled=oldEnabled;}
    }
    public static string Finish()
    {
        Guard();QualitySettings.shadowDistance=SessionState.GetFloat("WorkshopReview.ShadowDistance",40);
        var root=GameObject.Find("Workshop QA");
        var field=typeof(PainterlyMeadow).GetField("workshopFootprints",BindingFlags.NonPublic|BindingFlags.Static);
        var footprints=(System.Collections.IDictionary)field.GetValue(null);
        int before=footprints.Count, removed=root!=null?root.GetComponentsInChildren<WorkshopMachineVisual>().Length:0;
        if(root!=null)UnityEngine.Object.DestroyImmediate(root);
        if(footprints.Count!=before-removed)throw new Exception("Workshop grass footprint cleanup failed");
        return "Temporary workshop staging removed; preview quality restored.";
    }
    public static async Task<string> Placement()
    {
        Guard();var placement=UnityEngine.Object.FindFirstObjectByType<PlacementController>();var grid=UnityEngine.Object.FindFirstObjectByType<BuildGrid>();
        var player=PlayerPersistence.Current;var inventory=player.GetComponent<PlayerInventory>();
        foreach(var item in SaveManager.Instance.allItems)inventory.AddItem(item,100);
        var data=Data().First(d=>d.name=="PillPress");placement.StartPlacement(data);await Task.Delay(200);
        var ghost=GameObject.Find("Ghost_"+data.machineName);
        if(ghost==null||ghost.transform.Find("WorkshopVisual")==null||ghost.GetComponentsInChildren<Collider>().Any(c=>c.enabled)||ghost.GetComponentsInChildren<WorkshopMachineVisual>().Any(v=>v.enabled))throw new Exception("New model ghost is not safely previewed");
        placement.CancelPlacement();
        for(int x=-12;x<=12;x+=3)for(int z=-12;z<=12;z+=3)
        {
            var p=grid.SnapToGrid(player.transform.position+new Vector3(x,0,z),data.gridSize,1);
            placement.Evaluate(p,data,1,out var block,out _);if(block!=PlacementBlock.None&&block!=PlacementBlock.Warning)continue;
            var go=placement.TryPlaceAt(data,p,1,Quaternion.Euler(0,90,0),false);
            if(go==null||go.GetComponent<BaseMachine>()==null||go.GetComponentInChildren<WorkshopMachineVisual>()==null)throw new Exception("Rotated placement did not produce the real machine");
            if(Mathf.Abs(MachineWiring.BottomY(go)-p.y)>.05f)throw new Exception("Rotated placement floats");
            await Task.Delay(300);var result="Real Pill Press ghost is inert; 90-degree build placement settles on the ground and retains its production component.";
            File.AppendAllText("ArtSource/JadeWorkshop/motion-qa.txt",result+Environment.NewLine);return result;
        }
        throw new Exception("No clear location found for a rotated press within player build range");
    }
    static void Render(Camera cam,string label)
    {
        var rt=new RenderTexture(1600,1100,24);var active=RenderTexture.active;var old=cam.targetTexture;var tex=new Texture2D(1600,1100,TextureFormat.RGB24,false);
        try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,1100),0,0);tex.Apply();File.WriteAllBytes("ArtSource/Playtests/"+label+".png",tex.EncodeToPNG());}
        finally{cam.targetTexture=old;RenderTexture.active=active;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
    }
}
