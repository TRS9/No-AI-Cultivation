#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Unity.Profiling;
using CultivationGame.Data;
using CultivationGame.Core;
using UnityEngine.SceneManagement;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.Gameplay.Save;
using CultivationGame.Persistence;
using CultivationGame.Presentation.UI;
using CultivationGame.Presentation.UI.Feedback;

namespace CultivationGame.Dev
{
    /// <summary>Opt-in standalone benchmark. Normal launches never create this object.</summary>
    public sealed class ValidationProfile : MonoBehaviour
    {
        private string _output;
        private RenderTexture _target;
        private Camera _camera;

        // A minimized Windows player may skip swap-chain rendering entirely. Use an
        // explicit render target for both measurements and verify it by reading pixels.
        private void LateUpdate()
        {
            if (_camera && _target) _camera.Render();
        }
        private readonly List<BaseMachine> _machines = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "--validation-profile");
            if (index < 0 || index + 1 >= args.Length) return;
            SaveSystem.ValidationSavePath = Path.Combine(Application.temporaryCachePath, "validation-" + Guid.NewGuid() + ".json");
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
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            float timeout = Time.realtimeSinceStartup + 90;
            while (SceneManager.GetActiveScene().name != "TitleScreen" && Time.realtimeSinceStartup < timeout)
                yield return null;
            yield return null;
            SceneLoader.Load("Universe");
            while ((!PlayerPersistence.Current || SceneManager.GetActiveScene().name != "Universe" ||
                    UniverseLayers.Loading || !Camera.main || !Services.Get<SaveService>()) && Time.realtimeSinceStartup < timeout)
                yield return null;
            if (Time.realtimeSinceStartup >= timeout)
            {
                File.WriteAllText(Path.Combine(_output, "error.txt"), "Timed out waiting for the hub");
                Application.Quit(1);
                yield break;
            }
            yield return new WaitForSecondsRealtime(3);
            var origin = SceneRegistry<CraftingStation>.First.transform.position;
            var camera = Camera.main;
            foreach (var behaviour in camera.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().Name == "CinemachineBrain") behaviour.enabled = false;
            camera.transform.position = origin + new Vector3(24, 25, -32);
            camera.transform.LookAt(origin + new Vector3(10, 0, 12));
            _target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            _target.Create();
            _camera = new GameObject("Validation camera").AddComponent<Camera>();
            _camera.transform.SetParent(transform, true);
            _camera.enabled = false;
            _camera.CopyFrom(camera);
            _camera.enabled = false;
            _camera.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
            _camera.targetTexture = _target;
            var overlay = Services.Get<UIManager>().GetComponent<ControlsOverlayUI>();
            if (overlay) overlay.SetVisible(false);
            Time.timeScale = 1;
            yield return new WaitForSecondsRealtime(3);
            yield return Sample("empty-hub");
            BuildFactory(origin);
            yield return new WaitForSecondsRealtime(5);
            yield return Sample("factory-300-machines");
            if (Environment.GetCommandLineArgs().Contains("--review-lighting"))
                yield return ReviewLighting(origin);
            File.WriteAllText(Path.Combine(_output, "complete.txt"), DateTime.UtcNow.ToString("O"));
            yield return new WaitForSecondsRealtime(2);
            Application.Quit();
        }
        private IEnumerator Sample(string label)
        {
            var frames = new List<double>(); var cpu = new List<double>(); var gc = new List<double>();
            var calls = new List<double>();
            var simulation = new List<double>();
            var tickFrames = new List<double>();
            var clock = Services.Get<FactoryTicker>();
            long previous = clock ? clock.Ticks : 0;
            using var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 1);
            using var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            using var allocation = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            using var memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory", 1);
            float end = Time.realtimeSinceStartup + 15;
            while (Time.realtimeSinceStartup < end)
            {
                var stats = PlayerPersistence.Current.GetComponent<PlayerStats>();
                if (_machines.Count > 0 && stats.currentQi < stats.MaxQi)
                    stats.AddQi(stats.MaxQi - stats.currentQi);
                // Keep the synthetic factory supplied; its production and rendering remain real.
                foreach (var machine in _machines)
                {
                    if (machine.InputInventory.TotalCount() < 5)
                        foreach (var input in machine.CurrentRecipe.inputs) machine.AddInput(input.item, input.amount * 20);
                    if (machine.OutputInventory.TotalCount() > 20) machine.OutputInventory.Clear();
                }
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000);
                if (batches.Valid && batches.LastValue > 0) calls.Add(batches.LastValue);
                if (clock && _machines.Count > 0)
                {
                    simulation.Add(clock.LastFrameMs);
                    if (clock.Ticks != previous) tickFrames.Add(clock.LastFrameMs);
                    previous = clock.Ticks;
                }
                if (main.Valid) cpu.Add(main.LastValue / 1000000.0);
                if (allocation.Valid) gc.Add(allocation.LastValue);
            }
            calls.Sort(); simulation.Sort(); tickFrames.Sort();
            frames.Sort(); cpu.Sort(); gc.Sort();
            string Stats(List<double> v) => v.Count == 0 ? "unavailable" : $"median={v[v.Count/2]:F2}, p95={v[(int)((v.Count-1)*.95)]:F2}";
            string text =
                $"# {label}\n\nOffscreen game camera: {_target.width}x{_target.height}; vSync off; uncapped; Development build.\n" +
                $"CPU: {SystemInfo.processorType}\nGPU: {SystemInfo.graphicsDeviceName}\nSamples: {frames.Count}\n" +
                $"Frame time ms: {Stats(frames)}\nMain thread ms: {Stats(cpu)}\nGC allocated bytes/frame: {Stats(gc)}\n" +
                $"Batches/frame: {Stats(calls)}\nFactory ms/frame: {Stats(simulation)}\nFactory ms/tick frame: {Stats(tickFrames)}\n" +
                $"Used memory MiB: {(memory.Valid ? memory.LastValue/1048576.0 : -1):F1}\n" +
                $"Machines: {_machines.Count}; currently processing: " +
                    $"{_machines.Count(m=>m.IsProcessing)}; powered: {_machines.Count(m=>m.IsPowered)}\n";
            File.WriteAllText(Path.Combine(_output, label + ".md"), text);
            Capture(label);
        }

        // Opt-in captures happen after the profiler samples, using only the isolated test slot.
        private IEnumerator ReviewLighting(Vector3 origin)
        {
            _camera.transform.position = origin + new Vector3(6, 3.2f, -3);
            _camera.transform.LookAt(origin + new Vector3(2, 1, 2));
            yield return new WaitForSecondsRealtime(1);
            Capture("workshop-day");
            ValleyJourney.State.daylight = ValleyJourney.CycleSeconds * (Mathf.PI + .65f) / (Mathf.PI * 2);
            yield return new WaitForSecondsRealtime(3);
            Capture("workshop-night");
            SceneTransitionData.SetReturn("Universe", origin, 0);
            SceneTransitionData.SetDestination(new Vector3(390, 1, 406), 0);
            SceneLoader.Load("Grotto");
            float deadline = Time.realtimeSinceStartup + 40;
            while (SceneManager.GetActiveScene().name != "Grotto" && Time.realtimeSinceStartup < deadline) yield return null;
            if (SceneManager.GetActiveScene().name != "Grotto") yield break;
            _camera.transform.position = new Vector3(383, 5, 397);
            _camera.transform.LookAt(new Vector3(391, 1.4f, 409));
            yield return new WaitForSecondsRealtime(3);
            Capture("grotto");
        }

        private void Capture(string label)
        {
            var last = RenderTexture.active;
            RenderTexture.active = _target;
            var image = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(_output, label + ".png"), image.EncodeToPNG());
            RenderTexture.active = last;
            Destroy(image);
        }
        private void BuildFactory(Vector3 origin)
        {
            var save = Services.Get<SaveService>();
            var crusher = save.allMachines.First(m=>m.name=="Crusher");
            var furnace = save.allMachines.First(m=>m.name=="Furnace");
            var conduit = save.allMachines.First(m=>m.machineType==CultivationGame.Core.MachineType.QiConduit);
            var pipeData = save.allMachines.First(m=>m.machineType==CultivationGame.Core.MachineType.SpiritPipe);
            var stats = PlayerPersistence.Current.GetComponent<PlayerStats>();
            // Separate benchmark realm to keep supply above one full step of aggregate demand.
            var benchmarkRealm = Instantiate(stats.currentRealm);
            benchmarkRealm.qiThreshold = Math.Max(benchmarkRealm.qiThreshold, 1000);
            stats.currentRealm = benchmarkRealm;
            stats.AddQi(stats.MaxQi);
            var crush = save.recipeDatabase.allRecipes.First(r=>r.name=="CrushIronOre");
            var smelt = save.recipeDatabase.allRecipes.First(r=>r.name=="SmeltIron");
            for (int row=0; row<15; row++)
            {
                for(int col=0; col<10; col++)
                {
                    Vector3 pos = origin + new Vector3(col*8, 0, row*7);
                    Place(conduit, pos);
                    var a = Place(crusher, pos + new Vector3(0,0,2)).GetComponent<BaseMachine>();
                    var b = Place(furnace, pos + new Vector3(4,0,2)).GetComponent<BaseMachine>();
                    a.SetRecipe(crush);
                    b.SetRecipe(smelt);
                    _machines.Add(a); _machines.Add(b);
                    var pipeObject = MachineBehaviour.Spawn(pipeData, Vector3.zero, Quaternion.identity);
                    var pipe = pipeObject.GetComponent<SpiritPipe>();
                    pipe.SetMachineData(pipeData); pipe.Connect(a,b);
                }
            }
        }
        private GameObject Place(MachineData data, Vector3 pos)
        {
            // A flat load fixture avoids accidental gaps in coverage on distant hills.
            return MachineBehaviour.Spawn(data, pos, Quaternion.identity);
        }
    }
}
#endif
