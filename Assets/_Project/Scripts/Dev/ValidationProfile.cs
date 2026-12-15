#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Unity.Profiling;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;

namespace CultivationGame.UI
{
    /// <summary>Opt-in standalone benchmark. Normal launches never create this object.</summary>
    public sealed class ValidationProfile : MonoBehaviour
    {
        private string _output;
        private readonly List<BaseMachine> _machines = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "--validation-profile");
            if (index < 0 || index + 1 >= args.Length) return;
            SaveSystem.ValidationSavePath = Path.Combine(Application.temporaryCachePath, "cultivation-validation-save.json");
            SaveSystem.DeleteSave();
            var go = new GameObject("Standalone validation");
            DontDestroyOnLoad(go);
            go.AddComponent<ValidationProfile>()._output = args[index + 1];
        }
        private IEnumerator Start()
        {
            Directory.CreateDirectory(_output);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(4);
            var origin = FindFirstObjectByType<CraftingStation>().transform.position;
            var camera = Camera.main;
            foreach (var behaviour in camera.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().Name == "CinemachineBrain") behaviour.enabled = false;
            camera.transform.position = origin + new Vector3(24, 25, -32);
            camera.transform.LookAt(origin + new Vector3(10, 0, 12));
            UIManager.Instance.GetComponent<ControlsOverlayUI>().SetVisible(false);
            yield return new WaitForSecondsRealtime(3);
            yield return Sample("baseline");
            BuildFactory(origin);
            yield return new WaitForSecondsRealtime(5);
            yield return Sample("factory-48-machines");
            File.WriteAllText(Path.Combine(_output, "complete.txt"), DateTime.UtcNow.ToString("O"));
            yield return new WaitForSecondsRealtime(2);
            Application.Quit();
        }
        private IEnumerator Sample(string label)
        {
            var frames = new List<double>(); var cpu = new List<double>(); var gc = new List<double>();
            using var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            using var allocation = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            using var memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory", 1);
            float end = Time.realtimeSinceStartup + 15;
            while (Time.realtimeSinceStartup < end)
            {
                // Keep the synthetic factory supplied; its production and rendering remain real.
                foreach (var machine in _machines)
                {
                    if (machine.InputInventory.TotalCount() < 5)
                        foreach (var input in machine.CurrentRecipe.inputs) machine.AddInput(input.item, input.amount * 20);
                    if (machine.OutputInventory.TotalCount() > 20) machine.OutputInventory.Clear();
                }
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000);
                if (main.Valid) cpu.Add(main.LastValue / 1000000.0);
                if (allocation.Valid) gc.Add(allocation.LastValue);
            }
            frames.Sort(); cpu.Sort(); gc.Sort();
            string Stats(List<double> v) => v.Count == 0 ? "unavailable" : $"median={v[v.Count/2]:F2}, p95={v[(int)((v.Count-1)*.95)]:F2}";
            string text = $"# {label}\n\nResolution: {Screen.width}x{Screen.height}; vSync off; uncapped; Development build.\n" +
                $"CPU: {SystemInfo.processorType}\nGPU: {SystemInfo.graphicsDeviceName}\nSamples: {frames.Count}\n" +
                $"Frame time ms: {Stats(frames)}\nMain thread ms: {Stats(cpu)}\nGC allocated bytes/frame: {Stats(gc)}\n" +
                $"Used memory MiB: {(memory.Valid ? memory.LastValue/1048576.0 : -1):F1}\n" +
                $"Machines: {_machines.Count}; currently processing: {_machines.Count(m=>m.IsProcessing)}; powered: {_machines.Count(m=>m.IsPowered)}\n";
            File.WriteAllText(Path.Combine(_output, label + ".md"), text);
            ScreenCapture.CaptureScreenshot(Path.Combine(_output, label + ".png"));
        }
        private void BuildFactory(Vector3 origin)
        {
            var save = SaveService.Instance;
            var crusher = save.allMachines.First(m=>m.name=="Crusher");
            var furnace = save.allMachines.First(m=>m.name=="Furnace");
            var conduit = save.allMachines.First(m=>m.machineType==CultivationGame.Core.MachineType.QiConduit);
            var pipeData = save.allMachines.First(m=>m.machineType==CultivationGame.Core.MachineType.SpiritPipe);
            var grid = FindFirstObjectByType<BuildGrid>();
            var stats = PlayerPersistence.Current.GetComponent<PlayerStats>();
            stats.isMeditating = true; stats.meditationQiRate = 1000;
            for (int row=0; row<6; row++)
            {
                for(int col=0; col<4; col++)
                {
                    Vector3 pos = origin + new Vector3(col*8, 0, row*7);
                    Place(conduit, pos, grid);
                    var a = Place(crusher, pos + new Vector3(0,0,2), grid).GetComponent<BaseMachine>();
                    var b = Place(furnace, pos + new Vector3(4,0,2), grid).GetComponent<BaseMachine>();
                    a.SetRecipe(save.recipeDatabase.allRecipes.First(r=>r.name=="CrushIronOre"));
                    b.SetRecipe(save.recipeDatabase.allRecipes.First(r=>r.name=="SmeltIron"));
                    _machines.Add(a); _machines.Add(b);
                    var pipeObject = Instantiate(pipeData.prefab);
                    MachineWiring.Wire(pipeObject, pipeData);
                    var pipe = pipeObject.GetComponent<SpiritPipe>();
                    pipe.SetMachineData(pipeData); pipe.Connect(a,b);
                }
            }
        }
        private GameObject Place(MachineData data, Vector3 pos, BuildGrid grid)
        {
            var go = Instantiate(data.prefab, pos, Quaternion.identity);
            MachineWiring.Wire(go, data); MachineWiring.SettleOnGround(go, grid);
            return go;
        }
    }
}
#endif
