using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class BuildUiReview
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    public static string FinalAudit()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit preview first.");
        var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/Style/MachineHover.shadergraph");
        if(!shader||!shader.isSupported||ShaderUtil.ShaderHasError(shader))throw new Exception("Hover shader validation failed.");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        return "Hover Shader Graph supported without compiler errors; scene="+scene.path+" dirty="+scene.isDirty+" saveGuard="+SessionState.GetBool("CharacterPlaytest.SaveGuard",false);
    }
    public static string InspectEditor()
    {
        return string.Join("\n", new[]{"UnityEditor.GameView","UnityEditor.GameViewSizes","UnityEditor.GameViewSizeGroup","UnityEditor.GameViewSize"}.Select(n=> {
            var t=typeof(Editor).Assembly.GetType(n);
            return n+"\n"+string.Join("\n",t.GetMembers(Flags).Where(m=>m.Name.Contains("Size")||m.Name.Contains("Group")||m.Name.Contains("instance")||m is ConstructorInfo).Select(m=>m.ToString()));
        }));
    }
    public static async Task<string> InspectHotbar()
    {
        Guard();GameEvents.RaiseBuildModeToggled(true);await Task.Delay(200);
        return string.Join("\n",UIManager.Instance.Root.Q<VisualElement>("HotbarPanel").Children().Select(s=>s.worldBound+" "+string.Join(",",s.Children().Select(c=>c.GetType().Name+" "+c.worldBound+" image="+c.resolvedStyle.backgroundImage+" display="+c.resolvedStyle.display+" opacity="+c.resolvedStyle.opacity))));
    }
    public static async Task<string> Layouts()
    {
        Guard();
        var view=EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));view.Focus();
        var index=view.GetType().GetProperty("selectedSizeIndex",Flags);int original=(int)index.GetValue(view);
        var sizesType=typeof(Editor).Assembly.GetType("UnityEditor.GameViewSizes");
        var sizes=sizesType.BaseType.GetProperty("instance",Flags).GetValue(null);
        var group=sizesType.GetProperty("currentGroup",Flags).GetValue(sizes);
        int count=(int)group.GetType().GetMethod("GetTotalCount",Flags).Invoke(group,null);
        var sizeType=typeof(Editor).Assembly.GetType("UnityEditor.GameViewSize");
        var fixedType=Enum.Parse(typeof(Editor).Assembly.GetType("UnityEditor.GameViewSizeType"),"FixedResolution");
        var log=new System.Text.StringBuilder();
        var ui=UIManager.Instance;ui.GetComponent<ControlsOverlayUI>().SetVisible(false);
        GameStateManager.Instance.Resume();
        var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
        if(stats.isMeditating)stats.ToggleMeditation();
        try
        {
            foreach(var size in new[]{new Vector2Int(900,560),new Vector2Int(390,700),new Vector2Int(1280,720)})
            {
                var custom=Activator.CreateInstance(sizeType,Flags,null,new object[]{fixedType,size.x,size.y,"Build UI QA"},null);
                group.GetType().GetMethod("AddCustomSize",Flags).Invoke(group,new[]{custom});
                index.SetValue(view,count);view.Repaint();
                await Task.Delay(700);
                GameEvents.RaiseBuildModeToggled(true);
                await Task.Delay(400);
                var root=ui.Root;
                var hint=root.Q<VisualElement>("PlacementFeedback");var hotbar=root.Q<VisualElement>("HotbarPanel");
                log.AppendLine($"{Screen.width}x{Screen.height} root={root.worldBound} hint={hint.worldBound} bar={hotbar.worldBound}");
                await Capture("Build-UI-"+size.x);
                GameEvents.RaiseBuildModeToggled(false);
                if(!stats.isMeditating)stats.ToggleMeditation();
                await Task.Delay(700);
                GameEvents.RaiseBreakthroughConfirmRequested();
                await Task.Delay(400);
                var panel=root.Q<VisualElement>("BreakthroughPanel");
                log.AppendLine("Breakthrough="+panel.worldBound+" factory="+root.Q<VisualElement>("FactoryDashboardPanel").resolvedStyle.display);
                await Capture("Breakthrough-UI-"+size.x);
                GameStateManager.Instance.CloseAllPanels();
                if(stats.isMeditating)stats.ToggleMeditation();
                index.SetValue(view,original);
                group.GetType().GetMethod("RemoveCustomSize",Flags).Invoke(group,new object[]{count});
            }
        }
        finally{index.SetValue(view,original);GameStateManager.Instance.CloseAllPanels();GameEvents.RaiseBuildModeToggled(false);}
        File.WriteAllText("ArtSource/Playtests/Build-UI-layout.txt",log.ToString());return log.ToString();
    }
    public static async Task<string> Hover()
    {
        Guard();
        EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        var ui=UIManager.Instance;ui.GetComponent<ControlsOverlayUI>().SetVisible(false);
        GameStateManager.Instance.Resume();
        var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
        if(stats.isMeditating)stats.ToggleMeditation();
        var cameraSystem=UnityEngine.Object.FindFirstObjectByType<CameraSystem>();
        var mode=cameraSystem.GetType().GetMethod("SetBuildMode",Flags);
        var placement=UnityEngine.Object.FindFirstObjectByType<PlacementController>();
        var machine=UnityEngine.Object.FindObjectsByType<BaseMachine>(FindObjectsSortMode.None).First(m=>m.name.Contains("Furnace"));
        var renderers=machine.GetComponentsInChildren<MeshRenderer>();var bounds=renderers[0].bounds;
        foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
        var cam=Camera.main;var brain=cam.GetComponent<Unity.Cinemachine.CinemachineBrain>();
        bool brainEnabled=brain&&brain.enabled;var pos=cam.transform.position;var rot=cam.transform.rotation;
        try
        {
            if(brain)brain.enabled=false;
            cam.transform.position=bounds.center+new Vector3(3,2,-6);cam.transform.LookAt(bounds.center);
            mode.Invoke(cameraSystem,new object[]{false});await Task.Delay(300);await Capture("Machine-Hover-Off");
            mode.Invoke(cameraSystem,new object[]{true});CursorState.SetFreeCursorMode(false);
            InputSystem.QueueStateEvent(Mouse.current,new MouseState{position=new Vector2(Screen.width/2f,Screen.height/2f)});
            await Task.Delay(350);
            if(placement.HoveredMachine!=machine)throw new Exception("Third person failed to select furnace; selected="+placement.HoveredMachine);
            await Capture("Machine-Hover-On");
            stats.ToggleMeditation();await Task.Delay(1000);
            // The real free-cursor aim path, with the dashboard still visible.
            var spirit=UnityEngine.Object.FindFirstObjectByType<SpiritSenseCamera>();
            spirit.Initialize(cam.transform,bounds.center,40);
            mode.Invoke(cameraSystem,new object[]{true});
            InputSystem.QueueStateEvent(Mouse.current,new MouseState{position=new Vector2(Screen.width/2f,Screen.height/2f)});
            await Task.Delay(350);
            if(placement.HoveredMachine!=machine)throw new Exception("Spirit Sense failed to select furnace; selected="+placement.HoveredMachine+" blocked="+UiPointerGuard.IsBlocked);
            await Capture("Machine-Hover-SpiritSense");
            var panel=ui.Root.Q<VisualElement>("FactoryDashboardPanel");var center=panel.worldBound.center;
            var point=new Vector2(center.x/ui.Root.worldBound.width*Screen.width,Screen.height-center.y/ui.Root.worldBound.height*Screen.height);
            InputSystem.QueueStateEvent(Mouse.current,new MouseState{position=point});await Task.Delay(200);
            if(placement.HoveredMachine)throw new Exception("Pointer over dashboard must clear machine hover.");
            return "Third-person and Spirit Sense ray hover passed; pointing over the factory panel clears hover. Captured before/after and Spirit Sense views.";
        }
        finally
        {
            mode.Invoke(cameraSystem,new object[]{false});if(stats.isMeditating)stats.ToggleMeditation();
            cam.transform.SetPositionAndRotation(pos,rot);if(brain)brain.enabled=brainEnabled;
        }
    }
    static async Task Capture(string name){ScreenCapture.CaptureScreenshot(Path.GetFullPath("ArtSource/Playtests/"+name+".png"));await Task.Delay(400);}
    static void Guard(){if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required.");Application.runInBackground=true;}
}
