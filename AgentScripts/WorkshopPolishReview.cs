using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using CultivationGame.UI;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;

public static class WorkshopPolishReview
{
    const string Folder = "ArtSource/Playtests/WorkshopPolish";

    public static string Begin()
    {
        CultivationGame.Editor.CharacterPlaytest.Begin("");
        return "Protected preview started.";
    }

    public static string Stop()
    {
        EditorApplication.isPlaying = false;
        return "Stopping protected preview; save restoration runs on entering Edit Mode.";
    }

    public static string RefreshDistiller()
    {
        if (Application.isPlaying) throw new Exception("Requires Edit Mode");
        const string path = "Assets/_Project/Models/JadeWorkshop/Distiller.fbx";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var data = AssetDatabase.LoadAssetAtPath<MachineData>("Assets/_Project/Data/Machines/Distiller.asset");
        var instance = UnityEngine.Object.Instantiate(data.prefab);
        try
        {
            var meshes = instance.GetComponentsInChildren<MeshFilter>();
            if (meshes.Any(m => m.sharedMesh == null)) throw new Exception("Missing imported mesh reference");
            var renderers = instance.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            if (renderers.Any(r => r.sharedMaterials.Any(m => !m || m.shader.name == "Hidden/InternalErrorShader")))
                throw new Exception("Missing material after distiller reimport");
            return "Reimported distiller; existing prefab mesh references and Shader Graph materials remain valid. " + model.name;
        }
        finally { UnityEngine.Object.DestroyImmediate(instance); }
    }

    public static async Task<string> Inspect()
    {
        if (!Application.isPlaying || !SessionState.GetBool("CharacterPlaytest.SaveGuard", false))
            throw new Exception("Protected preview required.");
        Application.runInBackground = true;
        GameStateManager.Instance.Resume();
        var stats = PlayerPersistence.Current.GetComponent<PlayerStats>();
        stats.currentRealm = SaveManager.Instance.allRealms.OrderByDescending(r => r.realmIndex).First();
        var network = QiNetwork.Instance;
        bool wasEnabled = network != null && network.enabled;
        if (network != null) network.enabled = false;
        var root = new GameObject("Workshop polish QA");
        var cameraGo = new GameObject("Workshop polish camera");
        cameraGo.transform.SetParent(root.transform);
        var camera = cameraGo.AddComponent<Camera>();
        camera.CopyFrom(Camera.main); camera.enabled = false; camera.fieldOfView = 36;
        var report = new StringBuilder();
        Directory.CreateDirectory(Folder);
        try
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(root.transform);
            floor.transform.position = new Vector3(1500, 19.75f, 1500);
            floor.transform.localScale = new Vector3(30, .5f, 16);
            floor.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("JadeWorkshop/Stone");
            var types = new[] { MachineType.Furnace, MachineType.Crusher, MachineType.Distiller, MachineType.PillPress };
            var machines = new BaseMachine[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                var data = AssetDatabase.FindAssets("t:MachineData", new[] { "Assets/_Project/Data/Machines" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(g)))
                    .First(d => d.name == types[i].ToString());
                var go = UnityEngine.Object.Instantiate(data.prefab, new Vector3(1491 + i * 6, 20, 1500), Quaternion.identity, root.transform);
                MachineWiring.Wire(go, data);
                MachineWiring.SettleOnGround(go, 20f);
                var machine = machines[i] = go.GetComponent<BaseMachine>();
                if (machine.CurrentRecipe == null) throw new Exception("Missing recipe: " + types[i]);
                foreach (var input in machine.CurrentRecipe.inputs) machine.AddInput(input.item, input.amount * 4);
            }
            await Task.Delay(350);
            foreach (var machine in machines) machine.IsPowered = true;
            await Task.Delay(1500);
            for (int i = 0; i < machines.Length; i++)
            {
                var machine = machines[i];
                var visual = machine.GetComponentInChildren<WorkshopMachineVisual>();
                var particles = machine.GetComponentsInChildren<ParticleSystem>().First(p => p.name.Contains("_") && p.main.loop);
                // A hidden preview is culled normally; simulate only for this capture.
                particles.Simulate(1.2f, true, false); particles.Play();
                if (machine.GetComponent<MachineFeedback>().CurrentStatus != MachineFeedback.Status.Running)
                    throw new Exception("Not running: " + machine.name);
                float phase = visual.MotionPhase;
                await Task.Delay(150);
                if (visual.AnimatedPartCount > 0 && Mathf.Approximately(phase, visual.MotionPhase))
                    throw new Exception("No working animation: " + machine.name);
                Vector3 target = machine.transform.position + Vector3.up * 1.35f;
                camera.transform.position = target + new Vector3(4.2f, 2.9f, 6f);
                camera.transform.LookAt(target);
                Render(camera, types[i].ToString());
                machine.SetStandby(true);
                await Task.Delay(150);
                phase = visual.MotionPhase;
                await Task.Delay(150);
                if (!Mathf.Approximately(phase, visual.MotionPhase)) throw new Exception("Standby animation continues");
                if (particles.isEmitting) throw new Exception("Standby effect continues emitting");
                report.AppendLine(types[i] + ": production, animated pivots, " + particles.name + ", standby stop verified.");
            }
            File.WriteAllText(Folder + "/live-validation.txt", report.ToString());
            return report.ToString();
        }
        finally
        {
            if (network != null) network.enabled = wasEnabled;
            UnityEngine.Object.Destroy(root);
        }
    }

    static void Render(Camera camera, string name)
    {
        var rt = new RenderTexture(1200, 900, 24);
        var previous = RenderTexture.active;
        var image = new Texture2D(1200, 900, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0); image.Apply();
            File.WriteAllBytes(Folder + "/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null; RenderTexture.active = previous;
            rt.Release(); UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(image);
        }
    }
    public static string SaveAndStop()
    {
        if (Application.isPlaying) SaveManager.Instance?.Save();
        string path = Path.Combine(Application.persistentDataPath, "cultivator_save.json");
        Directory.CreateDirectory("Library/WorkshopPolish");
        if (File.Exists(path)) File.Copy(path, "Library/WorkshopPolish/saveBefore.json", true);
        EditorApplication.isPlaying = false;
        return "Current session saved and backed up for workshop validation.";
    }
}
