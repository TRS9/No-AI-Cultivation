using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;
using CultivationGame.Gameplay.Building;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Gameplay.Save;
using CultivationGame.Persistence;
using CultivationGame.Presentation.UI.Factory;

namespace CultivationGame.Tests
{
    /// <summary>
    /// End-to-end factory chain in an isolated Play Mode scene: extractor → crusher →
    /// furnace → storage with a Qi conduit, placement rules (obstruction, slope,
    /// range, resources) and a save/load round trip of every machine, pipe and buffer.
    /// Save round trips use a dedicated temporary file.
    /// </summary>
    public class FactoryChainTests
    {
        private readonly List<Object> _created = new();
        private GameObject _floor, _player, _rig, _vein;
        private PlayerInventory _inventory;
        private PlayerStats _stats;
        private BuildModeController _placement;
        private BuildGrid _grid;
        private SaveService _save;
        private RawMaterialData _ore, _dust, _ingot;
        private MachineData _extractorData, _crusherData, _furnaceData, _storageData, _pipeData, _conduitData;
        private RecipeData _crush, _smelt;
        private RecipeDatabase _db;
        private string _savePath;

        private T Track<T>(T obj) where T : Object { _created.Add(obj); return obj; }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json");
            SaveSystem.ValidationSavePath = _savePath;

            _floor = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            _floor.transform.position = new Vector3(0, -.5f, 0); _floor.transform.localScale = new Vector3(80, 1, 80);
            _floor.layer = 0;

            // Items, recipes, machines
            _ore = Item("IronOre"); _dust = Item("IronDust"); _ingot = Item("IronIngot");
            _crush = Recipe("CrushIronOre", MachineType.Crusher, (_ore, 2), (_dust, 3), 0.3f);
            _smelt = Recipe("SmeltIron", MachineType.Furnace, (_dust, 3), (_ingot, 1), 0.3f);
            _db = Track(ScriptableObject.CreateInstance<RecipeDatabase>()); _db.allRecipes = new List<RecipeData> { _crush, _smelt };
            _extractorData = Machine("ResourceExtractor", MachineType.ResourceExtractor, 2, 0f, (_ore, 6));
            _crusherData = Machine("Crusher", MachineType.Crusher, 2, 1.5f, (_ore, 8));
            _furnaceData = Machine("Furnace", MachineType.Furnace, 2, 2f, (_ore, 8));
            _storageData = Machine("Storage", MachineType.Storage, 2, 0f, (_ore, 4));
            _pipeData = Machine("SpiritPipe", MachineType.SpiritPipe, 1, 0f, (_ore, 1));
            _conduitData = Machine("QiConduit", MachineType.QiConduit, 1, 0f, (_ore, 2));

            // Player stub: inventory, stats with a realm that has Qi
            var realm = Track(ScriptableObject.CreateInstance<RealmDefinition>()); realm.realmName = "Mortal"; realm.qiThreshold = 100; realm.realmIndex = 0; realm.baseQiRate = 0;
            _player = Track(new GameObject("Player", typeof(CapsuleCollider), typeof(Rigidbody)));
            _player.tag = "Player"; _player.transform.position = new Vector3(8, 1, -6); _player.layer = 8; // Machine layer: distinct from the test terrain (Default)
            _player.GetComponent<Rigidbody>().isKinematic = true;
            _stats = _player.AddComponent<PlayerStats>(); _stats.currentRealm = realm; _stats.currentQi = 100;
            _inventory = _player.AddComponent<PlayerInventory>(); _inventory.playerStats = _stats;
            _inventory.AddItem(_ore, 60);

            // Building rig
            _rig = Track(new GameObject("BuildRig"));
            _grid = _rig.AddComponent<BuildGrid>();
            Set(_grid, "cellSize", 2f); Set(_grid, "terrainLayer", (LayerMask)1);
            _placement = _rig.AddComponent<BuildModeController>();
            Set(_placement, "buildGrid", _grid); Set(_placement, "playerInventory", _inventory);
            Set(_placement, "terrainLayer", (LayerMask)1); Set(_placement, "obstructionLayers", (LayerMask)~0);
            Set(_placement, "maxBuildDistance", 14f); Set(_placement, "maxSlopeAngle", 14f); Set(_placement, "maxHeightSpread", .6f);
            Set(_placement, "machineLayer", (LayerMask)(1 << 7));

            // Ore vein for the extractor
            var veinData = Track(ScriptableObject.CreateInstance<OreVeinData>());
            veinData.veinName = "Iron Vein"; veinData.resource = _ore; veinData.totalYield = 500; veinData.yieldPerExtraction = 3; veinData.canRespawn = false;
            _vein = Track(GameObject.CreatePrimitive(PrimitiveType.Cube)); _vein.name = "Vein"; _vein.transform.position = new Vector3(0, .3f, 0);
            _vein.transform.localScale = new Vector3(1.5f, .6f, 1.5f); _vein.layer = 7;
            var vein = _vein.AddComponent<OreVein>(); vein.veinData = veinData; vein.Initialize(veinData, "test_vein");

            // Save coordinator (SaveService is DontDestroyOnLoad; we destroy it explicitly in teardown)
            var saveGo = Track(new GameObject("SaveService"));
            saveGo.SetActive(false);
            _save = saveGo.AddComponent<SaveService>();
            _save.playerStats = _stats; _save.playerInventory = _inventory; _save.playerTransform = _player.transform; _save.playerRigidbody = _player.GetComponent<Rigidbody>();
            _save.allRealms = new List<RealmDefinition> { realm };
            _save.allItems = new List<ItemData> { _ore, _dust, _ingot };
            _save.allMachines = new List<MachineData> { _extractorData, _crusherData, _furnaceData, _storageData, _pipeData, _conduitData };
            _save.buildGrid = _grid; _save.recipeDatabase = _db;
            Set(_save, "machineLayer", (LayerMask)(1 << 7));
            saveGo.SetActive(true);
            // Colliders created this frame must be in the physics scene before the first
            // ground raycast (a test once read "no ground" when its floor was one tick late).
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var guid in Object.FindObjectsByType<MachineGuid>(FindObjectsSortMode.None)) Object.Destroy(guid.gameObject);
            if (Services.Get<QiNetwork>() != null) Object.Destroy(Services.Get<QiNetwork>().gameObject);
            foreach (var o in _created) if (o != null) Object.Destroy(o);
            _created.Clear();
            yield return null;
            SaveSystem.ValidationSavePath = null;
            File.Delete(_savePath);
        }

        // ------------------------------------------------------------------ //

        [UnityTest]
        public IEnumerator LateQuitFromAnExpiredTestCannotOverwriteAnotherSlot()
        {
            string next = Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json");
            try
            {
                SaveSystem.ValidationSavePath = null;
                Assert.AreNotEqual(Application.persistentDataPath, Path.GetDirectoryName(SaveSystem.SlotPath(0)));
                SaveSystem.ValidationSavePath = next;
                Assert.AreEqual(next, SaveSystem.SlotPath(0));
                File.WriteAllText(next, "protected");
                _save.SendMessage("OnApplicationQuit");
                _save.Save();
                _save.NewGame();
                yield return null;
                Assert.AreEqual("protected", File.ReadAllText(next));
            }
            finally
            {
                File.Delete(next);
            }
        }

        [UnityTest]
        public IEnumerator VeinValidation_DefersParticleCreationAndRefreshesOnlyOnce()
        {
            var vein = _vein.GetComponent<OreVein>();
            vein.LoadRemainingYield(500); // Other extraction tests may have depleted this persistent vein ID.
            vein.veinData.kind = OreVeinKind.Unlimited;
            vein.SendMessage("OnValidate"); vein.SendMessage("OnValidate");
            Assert.That(vein.GetComponentsInChildren<ParticleSystem>().Length, Is.Zero,
                "Validation must not add effect components during Unity deserialization.");
            float deadline = Time.realtimeSinceStartup + 3f;
            while (vein.GetComponentsInChildren<ParticleSystem>().Length == 0 && Time.realtimeSinceStartup < deadline)
                yield return null;
            var effects = vein.GetComponentsInChildren<ParticleSystem>();
            Assert.That(effects.Length, Is.EqualTo(1));
            Assert.That(effects[0].isEmitting, Is.True);
            vein.veinData.kind = OreVeinKind.Limited;
            vein.SendMessage("OnValidate");
            deadline = Time.realtimeSinceStartup + 3f;
            while (effects[0].isEmitting && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(effects[0].isEmitting, Is.False);
        }

        [UnityTest]
        public IEnumerator RoutingJunctions_WorkWithNormalPlacementAndRoundTripSharedBuffers()
        {
            var splitterData = Machine("Splitter", MachineType.Splitter, 2, 0, (_ore, 2));
            var mergerData = Machine("Merger", MachineType.Merger, 2, 0, (_ore, 2));
            _save.allMachines.Add(splitterData); _save.allMachines.Add(mergerData);
            var splitter = Place(splitterData, new Vector3(6,0,0)).GetComponent<Splitter>();
            var merger = Place(mergerData, new Vector3(10,0,0)).GetComponent<Merger>();
            var chest = Place(_storageData, new Vector3(6,0,6)).GetComponent<StorageContainer>();
            var incoming = _placement.TryPlacePipe(_pipeData, chest, splitter);
            var outgoing = _placement.TryPlacePipe(_pipeData, splitter, merger);
            Assert.That(incoming, Is.Not.Null, "A junction accepts a real incoming pipe.");
            Assert.That(outgoing, Is.Not.Null, "Splitter output and merger input must both be connectable.");
            chest.InputInventory.TryAdd(_ore, 3);
            TickPipe(incoming); TickPipe(outgoing);
            Assert.That(merger.OutputInventory.HasItem(_ore), Is.True);
            splitter.InputInventory.TryAdd(_dust, 7);
            _save.Save();
            var saved = SaveSystem.LoadGame();
            Assert.That(saved.machineInventories.All(e => e.outputItems.Count == 0), Is.True,
                "Shared inventories must only be persisted once.");
            _save.Load();
            yield return null;
            var restoredSplitter = Object.FindFirstObjectByType<Splitter>();
            var restoredMerger = Object.FindFirstObjectByType<Merger>();
            Assert.That(restoredSplitter.InputInventory, Is.SameAs(restoredSplitter.OutputInventory));
            Assert.That(restoredSplitter.InputInventory.HasItem(_dust, 7), Is.True);
            Assert.That(restoredMerger.OutputInventory.HasItem(_ore, 1), Is.True);
            Assert.That(Object.FindObjectsByType<SpiritPipe>(FindObjectsSortMode.None).Length, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator RoutingJunctions_SplitterAlternatesAndSkipsBlockedOrFilteredBranches()
        {
            var splitter = Track(new GameObject("Splitter QA")).AddComponent<Splitter>();
            var a = Track(new GameObject("Branch A")).AddComponent<Merger>();
            var b = Track(new GameObject("Branch B")).AddComponent<Merger>();
            a.transform.position = Vector3.right * 6; b.transform.position = Vector3.forward * 6;
            var pa = Track(new GameObject("Pipe A")).AddComponent<SpiritPipe>(); pa.Connect(splitter, a);
            var pb = Track(new GameObject("Pipe B")).AddComponent<SpiritPipe>(); pb.Connect(splitter, b);
            for (int i = 0; i < 12; i++)
            {
                splitter.InputInventory.TryAdd(_ore, 1);
                TickPipe(pa); TickPipe(pb);
            }
            Assert.That(a.InputInventory.TotalCount(), Is.EqualTo(6));
            Assert.That(b.InputInventory.TotalCount(), Is.EqualTo(6), "First Update order must not starve the second branch.");
            a.InputInventory.TryAdd(_ore, a.InputInventory.MaxCapacity);
            splitter.InputInventory.TryAdd(_ore, 3);
            for (int i = 0; i < 3; i++) { TickPipe(pa); TickPipe(pb); }
            Assert.That(b.InputInventory.TotalCount(), Is.EqualTo(9), "Full branch must not block its sibling.");
            a.InputInventory.Clear(); pa.SetFilter(_dust);
            splitter.InputInventory.TryAdd(_ore, 1); TickPipe(pa); TickPipe(pb);
            Assert.That(b.InputInventory.TotalCount(), Is.EqualTo(10));
            Assert.That(a.InputInventory.TotalCount(), Is.Zero);
            pb.Disconnect(); pa.SetFilter(null);
            splitter.InputInventory.TryAdd(_ore, 1); TickPipe(pa);
            Assert.That(a.InputInventory.TotalCount(), Is.EqualTo(1), "Disconnecting a preferred branch must not strand items.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator RoutingJunctions_LegacyMergerOutputIsRestoredWithoutLoss()
        {
            var data = Machine("Merger", MachineType.Merger, 2, 0, (_ore, 2));
            _save.allMachines.Add(data);
            var merger = Place(data, new Vector3(6,0,0)).GetComponent<Merger>();
            merger.OutputInventory.TryAdd(_ore, 13);
            _save.Save();
            var saved = SaveSystem.LoadGame();
            var entry = saved.machineInventories.Single();
            entry.outputItems.AddRange(entry.inputItems); entry.inputItems.Clear();
            SaveSystem.SaveGame(saved);
            _save.Load();
            yield return null;
            var restored = Object.FindFirstObjectByType<Merger>();
            Assert.That(restored.InputInventory.TotalCount(), Is.EqualTo(13));
            Assert.That(restored.InputInventory, Is.SameAs(restored.OutputInventory));
            _save.Save();
            Assert.That(SaveSystem.LoadGame().machineInventories.Single().outputItems, Is.Empty);
        }

        [UnityTest]
        public IEnumerator RoutingJunctions_MergesTwoInputsAndReturnsARejectedDelivery()
        {
            var a = Track(new GameObject("Supply A")).AddComponent<Merger>();
            var b = Track(new GameObject("Supply B")).AddComponent<Merger>();
            var merger = Track(new GameObject("Merger QA")).AddComponent<Merger>();
            var destination = Track(new GameObject("Consumer")).AddComponent<Merger>();
            a.transform.position = Vector3.left * 6; b.transform.position = Vector3.forward * 6;
            destination.transform.position = Vector3.right * 6;
            var pa = Track(new GameObject("Input A")).AddComponent<SpiritPipe>(); pa.Connect(a, merger);
            var pb = Track(new GameObject("Input B")).AddComponent<SpiritPipe>(); pb.Connect(b, merger);
            var output = Track(new GameObject("Output")).AddComponent<SpiritPipe>(); output.Connect(merger, destination);
            a.OutputInventory.TryAdd(_ore, 1); b.OutputInventory.TryAdd(_dust, 1);
            TickPipe(pa); TickPipe(pb);
            Assert.That(merger.InputInventory.TotalCount(), Is.EqualTo(2));
            TickPipe(output); TickPipe(output);
            Assert.That(destination.InputInventory.HasItem(_ore), Is.True);
            Assert.That(destination.InputInventory.HasItem(_dust), Is.True);
            Assert.That(merger.InputInventory.TotalCount(), Is.Zero);

            destination.InputInventory.Clear(); merger.InputInventory.TryAdd(_ore, 1);
            bool changed = false;
            merger.InputInventory.OnChanged += () =>
            {
                if (changed) return;
                changed = true;
                destination.InputInventory.TryAdd(_dust, destination.InputInventory.MaxCapacity);
            };
            TickPipe(output);
            Assert.That(merger.OutputInventory.HasItem(_ore), Is.True,
                "If an inventory callback fills the destination, the rejected item must return to the source.");
            destination.InputInventory.Clear(); TickPipe(output);
            Assert.That(destination.InputInventory.HasItem(_ore), Is.True);
            Assert.That(merger.InputInventory.TotalCount(), Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PipeChain_CarriesItemsPastOneRun_OneWayOnly_AndSurvivesSaveLoad()
        {
            var source = Place(_storageData, new Vector3(6, 0, 6)).GetComponent<StorageContainer>();
            var far = Place(_storageData, new Vector3(-4, 0, 0)).GetComponent<StorageContainer>();

            // Leg one stops in open ground: the run the player is still extending.
            var legA = _placement.TryPlacePipeToOpenEnd(_pipeData, source, new Vector3(1, 1, 4));
            Assert.That(legA, Is.Not.Null, "A pipe may be laid to a free end.");
            Assert.That(legA.IsOpenEnded, Is.True);
            Assert.That(legA.IsConnected, Is.False, "An unfinished run carries nothing.");

            source.InputInventory.TryAdd(_ore, 4);
            TickPipe(legA);
            Assert.That(source.OutputInventory.HasItem(_ore, 4), Is.True, "An open end must not pour items onto the ground.");

            // Leg two continues from that end and terminates at the far chest.
            var legB = _placement.TryPlacePipe(_pipeData, legA, far);
            Assert.That(legB, Is.Not.Null, "A run continues from the open end of another run.");
            Assert.That(legA.IsOpenEnded, Is.False, "Continuing the chain couples the first run to the second.");
            Assert.That(ReferenceEquals(legA.Destination, legB), Is.True);
            Assert.That(ReferenceEquals(legB.Source, legA), Is.True);

            // Chain hop: the upstream run hands cargo to the downstream run, which delivers it.
            TickPipe(legA);
            Assert.That(legB.Transit.TotalCount(), Is.GreaterThan(0), "Cargo waits inside the run that was handed it.");
            Assert.That(far.OutputInventory.HasItem(_ore), Is.False, "It takes a second hop to arrive.");
            TickPipe(legB);
            Assert.That(far.OutputInventory.HasItem(_ore), Is.True, "A two-run chain delivers without a chest in between.");

            // One direction only: nothing crawls back up the chain, and a run that already
            // delivers somewhere cannot be tapped as a second source (that is a Splitter's job).
            far.InputInventory.TryAdd(_ore, 3);
            TickPipe(legB); TickPipe(legA);
            Assert.That(legA.Transit.TotalCount(), Is.Zero, "Items never travel back upstream.");
            Assert.That(_placement.TryPlacePipe(_pipeData, legA, far), Is.Null, "A connected run cannot feed a second destination.");
            Assert.That(_placement.TryPlacePipe(_pipeData, source, legB), Is.Null, "Runs are joined end to end, not pointed at mid-chain.");

            int pipesBefore = Object.FindObjectsByType<SpiritPipe>(FindObjectsSortMode.None).Length;
            _save.Save();
            foreach (var guid in Object.FindObjectsByType<MachineGuid>(FindObjectsSortMode.None)) Object.DestroyImmediate(guid.gameObject);
            _grid.ClearAllCells();
            yield return null;
            _save.Load();
            yield return null; yield return null;

            var restored = Object.FindObjectsByType<SpiritPipe>(FindObjectsSortMode.None);
            Assert.That(restored.Length, Is.EqualTo(pipesBefore), "Both runs of the chain come back.");
            SpiritPipe upstream = null, downstream = null;
            foreach (var pipe in restored)
            {
                if (pipe.Source is SpiritPipe) downstream = pipe; else upstream = pipe;
                Assert.That(pipe.GetComponent<SpiritPipeVisual>()?.IsLaidOut, Is.True, "A loaded chain rebuilds its geometry.");
            }
            Assert.That(upstream, Is.Not.Null); Assert.That(downstream, Is.Not.Null);
            Assert.That(ReferenceEquals(upstream.Destination, downstream), Is.True, "The chain link survives a save/load.");
            Assert.That(downstream.IsConnected, Is.True);

            var restoredSource = Object.FindObjectsByType<StorageContainer>(FindObjectsSortMode.None)
                .First(c => ReferenceEquals(c.OutputInventory, upstream.Source.OutputInventory));
            restoredSource.InputInventory.TryAdd(_ore, 2);
            TickPipe(upstream); TickPipe(downstream);
            var restoredFar = (StorageContainer)downstream.Destination;
            Assert.That(restoredFar.OutputInventory.HasItem(_ore), Is.True, "A restored chain still carries items.");
        }

        [UnityTest]
        public IEnumerator PipeChain_DismantlingARunLeavesTheFeedOpenAndRefundsWhatItCarried()
        {
            var source = Place(_storageData, new Vector3(6, 0, 6)).GetComponent<StorageContainer>();
            var far = Place(_storageData, new Vector3(-4, 0, 0)).GetComponent<StorageContainer>();
            var legA = _placement.TryPlacePipeToOpenEnd(_pipeData, source, new Vector3(1, 1, 4));
            var legB = _placement.TryPlacePipe(_pipeData, legA, far);
            Assert.That(legB, Is.Not.Null);

            source.InputInventory.TryAdd(_ore, 2);
            TickPipe(legA);
            int carried = legB.Transit.TotalCount();
            Assert.That(carried, Is.GreaterThan(0));
            int oreHeld = _inventory.GetItems().TryGetValue(_ore, out var before) ? before : 0;

            _placement.Dismantle(null, legB);
            yield return null;

            Assert.That(_inventory.GetItems().TryGetValue(_ore, out var after) ? after : 0,
                Is.GreaterThanOrEqualTo(oreHeld + carried), "Cargo inside a dismantled run comes back to the player.");
            Assert.That(legA.IsOpenEnded, Is.True, "The run that fed it is left open, ready to be continued again.");
            Assert.That(legA.IsConnected, Is.False);
        }

        private static void TickPipe(SpiritPipe pipe) => typeof(SpiritPipe)
            .GetMethod("TransferItems", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pipe, null);

        [UnityTest]
        public IEnumerator Standby_PreservesPaidBatchAcrossSaveAndStopsQiDrain()
        {
            var machine=Place(_crusherData,new Vector3(6,0,0)).GetComponent<BaseMachine>();
            Place(_conduitData,new Vector3(8,0,-4));
            _crush.craftingDuration=1f;
            machine.SetRecipe(_crush);machine.AddInput(_ore,2);
            yield return new WaitForSeconds(.4f);
            Assert.That(machine.IsProcessing,Is.True);
            machine.SetStandby(true);
            float timer=machine.ProcessingTimer;
            double qi=_stats.currentQi;
            yield return new WaitForSeconds(.4f);
            Assert.That(machine.ProcessingTimer,Is.EqualTo(timer));
            Assert.That(_stats.currentQi,Is.EqualTo(qi).Within(.001));
            Assert.That(Services.Get<QiNetwork>().TotalDemand,Is.Zero);
            Assert.That(MachineView.EvaluateProduction(machine),Is.EqualTo(MachineView.Status.Standby));
            _save.Save();
            Assert.That(SaveSystem.LoadGame().machineInventories.Single().standby,Is.True);
            _save.Load();
            yield return null;yield return new WaitForSeconds(.4f);
            var restored=Object.FindFirstObjectByType<BaseMachine>();
            Assert.That(restored.IsStandby,Is.True);
            Assert.That(restored.ProcessingTimer,Is.EqualTo(timer).Within(.001f));
            restored.SetStandby(false);
            yield return new WaitForSeconds(1.2f);
            Assert.That(restored.OutputInventory.Items[_dust],Is.EqualTo(3));
            Assert.That(restored.InputInventory.TotalCount(),Is.Zero);
        }

        [UnityTest]
        public IEnumerator TransportGate_PipesWaitForQiRefinement_AndSubStagePerksExtendReach()
        {
            var qiRef = Track(ScriptableObject.CreateInstance<RealmDefinition>());
            qiRef.realmIndex = 1; qiRef.realmName = "Qi Refinement"; qiRef.qiThreshold = 100; qiRef.baseQiRate = 0;
            _pipeData.requiredCultivationRealm = qiRef;
            var a = Place(_storageData, new Vector3(6, 0, 0)).GetComponent<StorageContainer>();
            var b = Place(_storageData, new Vector3(10, 0, 0)).GetComponent<StorageContainer>();

            Assert.That(_placement.TryPlacePipe(_pipeData, a, b), Is.Null, "Mortal carries by hand");
            Assert.That(_placement.TryPlacePipeToOpenEnd(_pipeData, a, new Vector3(6, 1, 4)), Is.Null, "Open-ended runs too");
            Assert.That(Object.FindObjectsByType<SpiritPipe>(FindObjectsSortMode.None), Is.Empty);

            Vector3 far = _grid.SnapToGrid(new Vector3(8, 0, 10));
            _placement.Evaluate(far, _storageData, 0, out var before, out _);
            Assert.That(before, Is.EqualTo(PlacementBlock.TooFar), "16 m is beyond the 14 m base reach");
            float pipeReach = _placement.MaxPipeLength;

            qiRef.perkBuildReach = 6f; qiRef.perkPipeReach = 3f;
            _stats.currentRealm = qiRef;
            Assert.That(_placement.TryPlacePipe(_pipeData, a, b), Is.Not.Null, "Pipes open with Qi Refinement");
            Assert.That(_placement.MaxPipeLength, Is.EqualTo(pipeReach + 3f).Within(1e-4f));
            _placement.Evaluate(far, _storageData, 0, out var after, out _);
            Assert.That(after, Is.Not.EqualTo(PlacementBlock.TooFar), "The build-reach perk covers it");
            yield return null;
        }

        [UnityTest]
        public IEnumerator RecipeRealmRequirement_PreservesInputsAndUnlocksWithoutInteraction()
        {
            var required=Track(ScriptableObject.CreateInstance<RealmDefinition>());
            required.realmIndex=1;required.realmName="Qi Refinement";required.baseQiRate=0;required.qiThreshold=100;
            _crush.requiredRealm=required;
            _crush.craftingDuration=1f;
            var machine=Place(_crusherData,new Vector3(6,0,0)).GetComponent<BaseMachine>();
            Place(_conduitData,new Vector3(8,0,-4));
            machine.SetRecipe(_crush);machine.AddInput(_ore,2);
            yield return new WaitForSeconds(.4f);
            Assert.That(machine.IsPowered,Is.True);
            Assert.That(machine.IsProcessing,Is.False);
            Assert.That(machine.InputInventory.Items[_ore],Is.EqualTo(2));
            Assert.That(MachineView.EvaluateProduction(machine),Is.EqualTo(MachineView.Status.RealmLocked));
            Assert.That(MachineView.Describe(MachineView.Status.RealmLocked,machine),Does.Contain("Qi Refinement"));
            _stats.currentRealm=required;
            RealmChangedEvent.Publish(_stats.RealmName,_stats.SubStage);
            yield return null;yield return new WaitForSeconds(.15f);
            Assert.That(machine.IsProcessing,Is.True,"A realm unlock must wake a waiting factory without interaction.");
            Assert.That(machine.InputInventory.TotalCount(),Is.Zero);
            yield return new WaitForSeconds(1.1f);
            Assert.That(machine.OutputInventory.Items[_dust],Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator MeditationHealing_OnlyChargesForMissingHealth()
        {
            var health=_player.AddComponent<HealthSystem>();
            health.TakeDamage(.5f);
            _stats.currentQi=10;
            _stats.meditationQiRate=0;_stats.meditationFloorRate=0;
            _stats.meditationHealRate=100;_stats.healCostShare=.1f;
            _stats.isMeditating=true;
            yield return new WaitForSeconds(.25f);
            Assert.That(health.CurrentHealth,Is.EqualTo(health.MaxHealth));
            // A full heal costs a tenth of max Qi, so half a point costs that share of 0.5/MaxHealth.
            Assert.That(_stats.currentQi,Is.EqualTo(10-.5*_stats.MaxQi*.1/health.MaxHealth).Within(.001));
        }

        [UnityTest]
        public IEnumerator Pipe_MixedChestSkipsBlockedItemAndFillsExistingStack()
        {
            var source=Place(_storageData,new Vector3(6,0,0)).GetComponent<StorageContainer>();
            var destination=Place(_storageData,new Vector3(10,0,0)).GetComponent<StorageContainer>();
            source.Slots.TryAdd(_ore,5);
            source.Slots.TryAdd(_dust,5);
            int capacity=destination.SlotCount*_dust.StackSize;
            destination.Slots.TryAdd(_dust,capacity-2);
            Assert.That(destination.Slots.HasSpace(),Is.False);
            Assert.That(destination.Slots.HasSpaceFor(_ore),Is.False);
            Assert.That(destination.Slots.HasSpaceFor(_dust,2),Is.True);
            var pipe=_placement.TryPlacePipe(_pipeData,source,destination);
            Assert.That(pipe,Is.Not.Null);
            Set(pipe,"transferInterval",.1f);
            yield return new WaitForSeconds(.4f);
            Assert.That(destination.Slots.TotalCount(),Is.EqualTo(capacity));
            Assert.That(source.Slots.HasItem(_ore,5),Is.True,"Blocked ore must stay in the source.");
            Assert.That(source.Slots.Items[_dust],Is.EqualTo(3),"Exactly two eligible items should move, with no loss or duplication.");
        }

        [UnityTest]
        public IEnumerator Chest_SaveLoadPreservesSlotPositionsAndDoesNotDuplicateSharedBuffer()
        {
            var chest=Place(_storageData,new Vector3(6,0,0)).GetComponent<StorageContainer>();
            chest.Slots.LoadSlots(new[]{(4,(ItemData)_ore,3),(9,(ItemData)_dust,8)});
            _save.Save();
            var data=SaveSystem.LoadGame();
            var entry=data.machineInventories.Single();
            Assert.That(entry.inputItems.Count,Is.EqualTo(2));
            Assert.That(entry.outputItems,Is.Empty,"The shared chest input/output store must be saved once.");
            _save.Load();
            yield return null;yield return new WaitForSeconds(.3f);
            var restored=Object.FindFirstObjectByType<StorageContainer>();
            Assert.That(restored.Slots.GetSlot(4).Item,Is.SameAs(_ore));
            Assert.That(restored.Slots.GetSlot(4).Count,Is.EqualTo(3));
            Assert.That(restored.Slots.GetSlot(9).Item,Is.SameAs(_dust));
            Assert.That(restored.Slots.GetSlot(9).Count,Is.EqualTo(8));
            Assert.That(restored.Slots.TotalCount(),Is.EqualTo(11));
        }

        [UnityTest]
        public IEnumerator Dashboard_ReportsActualBatchBlockedOutputAndQiSupply()
        {
            var machine = Place(_crusherData, new Vector3(6, 0, 0)).GetComponent<BaseMachine>();
            Place(_conduitData, new Vector3(8, 0, -4));
            _crush.craftingDuration = 5;
            machine.SetRecipe(_crush);
            var dashboard = Track(new GameObject("Dashboard QA")).AddComponent<FactoryDashboardUI>();
            var root = new VisualElement();
            dashboard.InitializeUI(root);
            yield return new WaitForSeconds(.4f);
            MeditationToggledEvent.Publish(true);
            var rates = root.Q<VisualElement>("ProductionRates");
            Assert.That(rates.Q<Label>().text, Is.EqualTo("No batches running."));
            Assert.That(MachineView.EvaluateProduction(machine), Is.EqualTo(MachineView.Status.NoInput));

            machine.AddInput(_ore, 2);
            yield return new WaitForSeconds(.2f);
            Assert.That(machine.IsProcessing, Is.True);
            machine.SetRecipe(null); // Queue a different selection without changing the paid-for batch.
            MeditationToggledEvent.Publish(true);
            Assert.That(rates.Query<Label>().ToList().Any(l => l.text.Contains("36/min")), Is.True);
            Assert.That(root.Q<Label>("FactoryQiBalance").text, Does.Contain("Exploring balance:"));

            machine.OutputInventory.TryAdd(_dust, machine.OutputInventory.MaxCapacity);
            machine.RestoreProcessing(_crush, 5, 5);
            MeditationToggledEvent.Publish(true);
            Assert.That(MachineView.EvaluateProduction(machine), Is.EqualTo(MachineView.Status.OutputFull));
            Assert.That(rates.Q<Label>().text, Is.EqualTo("No batches running."));
            Assert.That(root.Q<VisualElement>("Bottlenecks").Q<Label>().text, Does.Contain("collect output"));

            machine.OutputInventory.TryRemove(_dust, machine.OutputInventory.MaxCapacity);
            machine.RestoreProcessing(_crush, 1, 5);
            _stats.AddQi(-1000);
            yield return new WaitForSeconds(.3f);
            Assert.That(MachineView.EvaluateProduction(machine), Is.EqualTo(MachineView.Status.Unpowered));
            Assert.That(MachineView.Describe(MachineView.Status.Unpowered, machine), Does.Contain("Outage"), "An empty pool trips the factory until it refills to 25%.");
            machine.transform.position = new Vector3(70, 0, 70);
            Assert.That(MachineView.PowerProblem(machine), Does.Contain("Outside Qi network"));
            MeditationToggledEvent.Publish(false);
        }

        [UnityTest]
        public IEnumerator MachineView_UsesCombinedIngredientsAndDetectsFullOutputBeforeStarting()
        {
            var machine = Place(_crusherData, new Vector3(6, 0, 0)).GetComponent<BaseMachine>();
            _crush.inputs.Add(new RecipeIngredient { item = _ore, amount = 2 });
            machine.SetRecipe(_crush);
            machine.IsPowered = true;
            machine.AddInput(_ore, 2);
            Assert.That(machine.HasRequiredInputs(_crush), Is.False);
            Assert.That(MachineView.EvaluateProduction(machine), Is.EqualTo(MachineView.Status.NoInput));
            machine.AddInput(_ore, 2);
            machine.OutputInventory.TryAdd(_dust, machine.OutputInventory.MaxCapacity);
            Assert.That(machine.HasRequiredInputs(_crush), Is.True);
            Assert.That(MachineView.EvaluateProduction(machine), Is.EqualTo(MachineView.Status.OutputFull));
            yield return null;
        }

        [UnityTest]
        public IEnumerator VeinLoad_ReplacesPendingRespawnTimer()
        {
            var vein = _vein.GetComponent<OreVein>();
            vein.veinData.canRespawn = true;
            vein.veinData.respawnTimeSeconds = .3f;
            vein.Extract(500);
            Assert.That(vein.IsDepleted, Is.True);
            vein.LoadRemainingYield(12);
            yield return new WaitForSeconds(.4f);
            Assert.That(vein.RemainingYield, Is.EqualTo(12), "The old depletion timer must not refill a loaded vein.");
            WorldState.RecordSpawnerCollection(vein.UniqueId);
            vein.LoadRemainingYield(0);
            Assert.That(vein.IsDepleted, Is.True);
            yield return new WaitForSeconds(.4f);
            Assert.That(vein.RemainingYield, Is.EqualTo(500), "A restored depleted vein must resume its saved timer.");
        }

        [UnityTest]
        public IEnumerator UnlimitedVein_NeverDepletesAndAlwaysFillsTheRequest()
        {
            var vein = _vein.GetComponent<OreVein>();
            vein.veinData.kind = OreVeinKind.Unlimited;
            // Re-run Start's initialisation path the way a freshly loaded vein would.
            vein.LoadRemainingYield(0);
            yield return null;

            Assert.That(vein.IsUnlimited, Is.True);
            Assert.That(vein.IsDepleted, Is.False, "A vein retuned to Unlimited must not stay depleted.");

            // Far more than the old totalYield of 500, repeatedly.
            for (int i = 0; i < 5; i++)
                Assert.That(vein.Extract(400), Is.EqualTo(400), "An unlimited vein fills the whole request.");

            Assert.That(vein.IsDepleted, Is.False, "An unlimited vein never depletes.");
            Assert.That(vein.InteractPrompt, Does.Contain("Inexhaustible"),
                "The prompt must say the vein cannot run out — the count is meaningless here.");
        }

        [UnityTest]
        public IEnumerator LimitedVein_StillDepletesAndReportsRemaining()
        {
            var vein = _vein.GetComponent<OreVein>();
            vein.veinData.kind = OreVeinKind.Limited;
            vein.veinData.canRespawn = false;
            vein.LoadRemainingYield(10);
            yield return null;

            Assert.That(vein.Extract(4), Is.EqualTo(4));
            Assert.That(vein.RemainingYield, Is.EqualTo(6));
            Assert.That(vein.Extract(999), Is.EqualTo(6), "A limited vein gives only what it has left.");
            Assert.That(vein.IsDepleted, Is.True);
        }

        [UnityTest]
        public IEnumerator TwoActiveMachinesCannotBothSpendTheLastFractionOfQi()
        {
            _crusherData.qiConsumptionRate = 2f;
            _crush.craftingDuration = 1;
            var a = Place(_crusherData, new Vector3(6, 0, 0)).GetComponent<BaseMachine>();
            var b = Place(_crusherData, new Vector3(10, 0, 0)).GetComponent<BaseMachine>();
            Place(_conduitData, new Vector3(8, 0, -4));
            _stats.currentQi = .25;
            QiChangedEvent.Publish(.25, 100);
            foreach (var machine in new[] { a, b })
            {
                machine.SetRecipe(_crush);
                machine.AddInput(_ore, 2);
            }
            yield return new WaitForSeconds(.45f);
            Assert.AreEqual(0, _stats.currentQi, .00001);
            Assert.AreEqual(.125, a.ProcessingTimer + b.ProcessingTimer, .00001);
        }

        [UnityTest]
        public IEnumerator ShortBatch_IsChargedExactlyOnceEvenWhenItEndsWithinOneTick()
        {
            _crush.craftingDuration = .05f;
            _crusherData.qiConsumptionRate = 2f;
            var crusher = Place(_crusherData, new Vector3(6, 0, 0)).GetComponent<BaseMachine>();
            Place(_conduitData, new Vector3(8, 0, -4));
            crusher.SetRecipe(_crush);
            crusher.AddInput(_ore, 2);
            yield return new WaitForSeconds(.65f);
            Assert.That(crusher.OutputInventory.HasItem(_dust, 3), Is.True);
            Assert.That(_stats.currentQi, Is.EqualTo(99.9).Within(.0001));
            Assert.That(Services.Get<QiNetwork>().TotalDemand, Is.Zero);
        }

        [UnityTest]
        public IEnumerator TierRecipe_DrawsItsTierMultipleOfTheMachineRate()
        {
            // A recipe unlocked by a realm with ten times the Mortal base rate draws ten times the machine's rate.
            var tier = Track(ScriptableObject.CreateInstance<RealmDefinition>());
            tier.realmIndex = 0; tier.realmName = "Tier"; tier.qiThreshold = 100; tier.baseQiRate = 10;
            _crush.requiredRealm = tier;
            _crush.craftingDuration = .05f;
            _crusherData.qiConsumptionRate = 2f;
            Assert.That(_crusherData.QiDraw(_crush), Is.EqualTo(20).Within(1e-9));
            var crusher = Place(_crusherData, new Vector3(6, 0, 0)).GetComponent<BaseMachine>();
            Place(_conduitData, new Vector3(8, 0, -4));
            crusher.SetRecipe(_crush);
            crusher.AddInput(_ore, 2);
            yield return new WaitForSeconds(.65f);
            Assert.That(crusher.OutputInventory.HasItem(_dust, 3), Is.True);
            Assert.That(_stats.currentQi, Is.EqualTo(100 - 20 * .05).Within(.0001));
        }

        [UnityTest]
        public IEnumerator Chain_ExtractorCrusherFurnaceStorage_ProducesIngotsWhenPowered()
        {
            var extractor = Place(_extractorData, new Vector3(2, 0, 0)).GetComponent<ResourceExtractor>();
            var crusher = Place(_crusherData, new Vector3(6, 0, 0)).GetComponent<BaseMachine>();
            var furnace = Place(_furnaceData, new Vector3(10, 0, 0)).GetComponent<BaseMachine>();
            var storage = Place(_storageData, new Vector3(14, 0, 0)).GetComponent<StorageContainer>();
            Place(_conduitData, new Vector3(8, 0, -4));
            crusher.SetRecipe(_crush); furnace.SetRecipe(_smelt);
            var p1 = _placement.TryPlacePipe(_pipeData, extractor, crusher);
            var p2 = _placement.TryPlacePipe(_pipeData, crusher, furnace);
            var p3 = _placement.TryPlacePipe(_pipeData, furnace, storage);
            Assert.That(p1 != null && p1.IsConnected && p2 != null && p2.IsConnected && p3 != null && p3.IsConnected, Is.True, "All three pipes must be laid and connected.");
            SpeedUp(extractor);
            yield return null;
            Assert.That(extractor.HasTarget, Is.True, "Extractor should find the vein within 4 m.");

            float elapsed = 0f;
            while (elapsed < 25f && !storage.OutputInventory.HasItem(_ingot, 1)) { elapsed += Time.deltaTime; yield return null; }
            Assert.That(storage.OutputInventory.HasItem(_ingot, 1), Is.True,
                $"No ingot reached storage after {elapsed:F1}s (crusher powered={crusher.IsPowered}, furnace powered={furnace.IsPowered}, extractor buffer={extractor.OutputInventory.TotalCount()}, crusher in={crusher.InputInventory.TotalCount()} out={crusher.OutputInventory.TotalCount()}).");
            Assert.That(_stats.currentQi, Is.LessThan(100), "Running machines must draw Qi from the player.");

            // Power loss stalls processing
            _stats.currentQi = 0; QiChangedEvent.Publish(0, 100);
            yield return new WaitForSeconds(.6f);
            Assert.That(crusher.IsPowered, Is.False, "With no Qi left the crusher must lose power.");
        }

        [UnityTest]
        public IEnumerator Extractor_SnapsToNonGridVeinCenterAndCannotMineBesideIt()
        {
            _vein.transform.position=new Vector3(.73f,.3f,-.61f);
            Physics.SyncTransforms();
            var vein=_vein.GetComponent<OreVein>();
            var extractor=Place(_extractorData,new Vector3(2,0,0)).GetComponent<ResourceExtractor>();
            SpeedUp(extractor);
            yield return new WaitForSeconds(.4f);
            Assert.That(extractor.transform.position.x,Is.EqualTo(_vein.transform.position.x).Within(.001));
            Assert.That(extractor.transform.position.z,Is.EqualTo(_vein.transform.position.z).Within(.001));
            Assert.That(extractor.TargetVein,Is.SameAs(vein));
            Assert.That(extractor.OutputInventory.TotalCount(),Is.GreaterThan(0));
            int oreBefore=_inventory.GetItems().TryGetValue(_ore,out var amount)?amount:0;
            Assert.That(_placement.TryPlaceAt(_extractorData,extractor.transform.position,0,Quaternion.identity,false),Is.Null,"A second extractor cannot occupy this deposit.");
            Assert.That(_inventory.GetItems().TryGetValue(_ore,out amount)?amount:0,Is.EqualTo(oreBefore));
            int stored=extractor.OutputInventory.TotalCount();
            extractor.transform.position+=Vector3.right*2;
            Physics.SyncTransforms();yield return new WaitForSeconds(.5f);
            Assert.That(extractor.HasTarget,Is.False);
            Assert.That(extractor.OutputInventory.TotalCount(),Is.EqualTo(stored),"Nearby deposits must not feed an off-center extractor.");
        }

        [UnityTest]
        public IEnumerator Placement_RejectsObstructionSlopeRangeAndMissingResources()
        {
            // Player standing in the footprint
            _player.transform.position = new Vector3(2, 1, 0.5f);
            Physics.SyncTransforms(); yield return new WaitForFixedUpdate();
            _placement.Evaluate(_grid.SnapToGrid(new Vector3(2, 0, 0)), _crusherData, 0, out var block, out var detail);
            Assert.That(block, Is.EqualTo(PlacementBlock.Obstructed), detail);

            // Too far from the player
            _placement.Evaluate(_grid.SnapToGrid(new Vector3(30, 0, 0)), _crusherData, 0, out block, out detail);
            Assert.That(block, Is.EqualTo(PlacementBlock.TooFar), detail);

            // Steep ground: a 30° ramp on the terrain layer
            var ramp = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ramp.transform.position = new Vector3(-8, 1.5f, 0); ramp.transform.rotation = Quaternion.Euler(0, 0, 30); ramp.transform.localScale = new Vector3(8, .4f, 8);
            Physics.SyncTransforms(); yield return new WaitForFixedUpdate();
            _player.transform.position = new Vector3(-8, 4, -4);
            _placement.Evaluate(_grid.SnapToGrid(new Vector3(-8, 0, 0)), _crusherData, 0, out block, out detail);
            Assert.That(block, Is.EqualTo(PlacementBlock.TooSteep), detail);

            // A machine already occupying the cells
            _player.transform.position = new Vector3(6, 1, -6);
            var placed = Place(_crusherData, new Vector3(6, 0, 0));
            _placement.Evaluate(_grid.SnapToGrid(new Vector3(6, 0, 0)), _furnaceData, 0, out block, out detail);
            Assert.That(block, Is.EqualTo(PlacementBlock.Occupied), detail);

            // Missing resources reported last, with counts
            _inventory.GetItems().TryGetValue(_ore, out int oreLeft);
            _inventory.RemoveItem(_ore, oreLeft);
            _placement.Evaluate(_grid.SnapToGrid(new Vector3(12, 0, 0)), _furnaceData, 0, out block, out detail);
            Assert.That(block, Is.EqualTo(PlacementBlock.MissingResources));
            Assert.That(detail, Does.Contain("8 IronOre").Or.Contain("8 Iron"));

            // Dismantling refunds the cost and frees the cells
            _placement.Dismantle(placed.GetComponent<BaseMachine>(), null);
            yield return null;
            Assert.That(_inventory.HasItem(_ore, 8), Is.True, "Dismantling must refund the build cost.");
            Assert.That(_grid.CanPlace(_grid.SnapToGrid(new Vector3(6, 0, 0)), _crusherData.gridSize, 0), Is.True);
        }

        [UnityTest]
        public IEnumerator PassiveQi_SustainsAffordableMachines_AndExcessDemandDrainsReserve()
        {
            _stats.currentRealm.realmIndex = 1; _stats.currentRealm.baseQiRate = 2;
            _stats.currentQi = 20; _stats.isMeditating = false;
            Set(QiNetwork.GetOrCreate(), "qiSourcePoint", _rig.transform);
            Set(Services.Get<QiNetwork>(), "_sourceIsMobile", false);
            _crush.craftingDuration = 20;
            _crusherData.defaultRecipe = _crush;
            MeditationToggledEvent.Publish(true);
            BuildModeToggledEvent.Publish(true);
            var crusher = Place(_crusherData, new Vector3(6, 0, 0)).GetComponent<BaseMachine>();
            Place(_conduitData, new Vector3(8, 0, -4));
            Assert.That(crusher.CurrentRecipe, Is.SameAs(_crush), "Placement must choose a recipe without opening the inspector.");
            crusher.AddInput(_ore, 20);
            yield return new WaitForSeconds(.5f);
            Assert.That(crusher.IsProcessing, Is.True);
            BuildModeToggledEvent.Publish(false);
            MeditationToggledEvent.Publish(false);
            _player.transform.position += new Vector3(20,0,0); // station/conduit power is independent of player location
            double before = _stats.currentQi;
            yield return new WaitForSeconds(1);
            Assert.That(_stats.currentQi, Is.GreaterThan(before), "2 Qi/s regeneration must sustain the 1.5 Qi/s crusher away from the station.");
            _crusherData.qiConsumptionRate = 4;
            before = _stats.currentQi;
            yield return new WaitForSeconds(1);
            Assert.That(_stats.currentQi, Is.LessThan(before - 1), "An oversized factory must still drain the reserve.");
            Assert.That(_stats.isMeditating, Is.False);
        }

        [UnityTest]
        public IEnumerator SaveLoad_RestoresEveryMachinePipeAndBuffer()
        {
            var extractor = Place(_extractorData, new Vector3(2, 0, 0)).GetComponent<ResourceExtractor>();
            var crusher = Place(_crusherData, new Vector3(6, 0, 0)).GetComponent<BaseMachine>();
            var furnace = Place(_furnaceData, new Vector3(10, 0, 0)).GetComponent<BaseMachine>();
            var storage = Place(_storageData, new Vector3(14, 0, 0)).GetComponent<StorageContainer>();
            var conduit = Place(_conduitData, new Vector3(8, 0, -4)).GetComponent<QiConduit>();
            crusher.SetRecipe(_crush); furnace.SetRecipe(_smelt);
            var p1 = _placement.TryPlacePipe(_pipeData, extractor, crusher);
            var p2 = _placement.TryPlacePipe(_pipeData, crusher, furnace);
            Assert.That(p1, Is.Not.Null); Assert.That(p2, Is.Not.Null);
            int unitsBefore = p1.CostUnits + p2.CostUnits;
            crusher.AddInput(_ore, 7); storage.InputInventory.TryAdd(_ingot, 3); extractor.OutputInventory.TryAdd(_ore, 5);
            yield return null;
            // Let the crusher pay for a batch so the in-flight batch is saved too.
            float t = 0f; while (t < 3f && !crusher.IsProcessing) { t += Time.deltaTime; yield return null; }
            Assert.That(crusher.IsProcessing, Is.True, "Crusher should have started a batch (powered=" + crusher.IsPowered + ").");
            float timerBefore = crusher.ProcessingTimer;
            int crusherInputBefore = crusher.InputInventory.TotalCount();
            var occupiedBefore = new HashSet<Vector2Int>((HashSet<Vector2Int>)typeof(BuildGrid)
                .GetField("_occupiedCells", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_grid));

            _save.Save();
            Assert.That(File.Exists(_savePath), Is.True);

            // Wipe the world and restore
            foreach (var guid in Object.FindObjectsByType<MachineGuid>(FindObjectsSortMode.None)) Object.DestroyImmediate(guid.gameObject);
            _grid.ClearAllCells();
            yield return null;
            Assert.That(Object.FindObjectsByType<BaseMachine>(FindObjectsSortMode.None).Length, Is.EqualTo(0));

            _save.Load();
            yield return null; yield return null;

            var machines = Object.FindObjectsByType<BaseMachine>(FindObjectsSortMode.None);
            var pipes = Object.FindObjectsByType<SpiritPipe>(FindObjectsSortMode.None);
            Assert.That(machines.Length, Is.EqualTo(2), "Crusher and furnace must be restored.");
            Assert.That(Object.FindObjectsByType<ResourceExtractor>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<StorageContainer>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<QiConduit>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(pipes.Length, Is.EqualTo(2));
            int unitsAfter = 0;
            foreach (var pipe in pipes)
            {
                Assert.That(pipe.IsConnected, Is.True, "Pipe connections must be restored.");
                Assert.That(pipe.GetComponent<SpiritPipeVisual>()?.IsLaidOut, Is.True, "Loaded pipes must rebuild their run geometry.");
                unitsAfter += pipe.CostUnits;
            }
            Assert.That(unitsAfter, Is.EqualTo(unitsBefore), "Pipe cost units must survive save/load (for refunds).");
            var occupiedAfter = (HashSet<Vector2Int>)typeof(BuildGrid)
                .GetField("_occupiedCells", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_grid);
            Assert.That(occupiedAfter.SetEquals(occupiedBefore), Is.True,
                "Loading graphical pipes must not occupy additional building cells.");

            BaseMachine restoredCrusher = null;
            foreach (var m in machines) if (m.MachineData == _crusherData) restoredCrusher = m;
            Assert.That(restoredCrusher, Is.Not.Null);
            Assert.That(restoredCrusher.CurrentRecipe, Is.EqualTo(_crush));
            Assert.That(restoredCrusher.IsProcessing, Is.True, "The paid batch must resume.");
            Assert.That(restoredCrusher.ProcessingTimer, Is.GreaterThanOrEqualTo(timerBefore - .05f));
            Assert.That(restoredCrusher.InputInventory.TotalCount(), Is.EqualTo(crusherInputBefore), "Inputs must not be charged twice.");
            var restoredStorage = Object.FindFirstObjectByType<StorageContainer>();
            Assert.That(restoredStorage.OutputInventory.HasItem(_ingot, 3), Is.True, "Storage contents must be restored.");
            var restoredExtractor = Object.FindFirstObjectByType<ResourceExtractor>();
            Assert.That(restoredExtractor.OutputInventory.HasItem(_ore, 5), Is.True, "Extractor buffer must be restored.");
            Assert.That(_grid.CanPlace(_grid.SnapToGrid(new Vector3(6, 0, 0)), _crusherData.gridSize, 0), Is.False, "Grid cells must be re-occupied after loading.");
            foreach (var m in machines) Assert.That(m.GetComponent<MachineView>(), Is.Not.Null, "Loaded machines get status feedback too.");
        }

        [UnityTest]
        public IEnumerator PlacementTool_GhostFollowsAimAndConfirmPlaces_ThenPipeToolPicksSource()
        {
            // A camera looking down at the spot in front of the player, like the third-person rig.
            var camGo = Track(new GameObject("Main Camera")); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            camGo.transform.position = new Vector3(6, 8, -8); camGo.transform.LookAt(new Vector3(6, 0, 0));
            Set(_placement, "buildCamera", cam);
            _player.transform.position = new Vector3(6, 1, -6);

            _placement.StartPlacement(_crusherData);
            Assert.That(_placement.State, Is.EqualTo(BuildModeState.PlacingMachine));
            yield return null; yield return null;
            Assert.That(_placement.IsPlacing, Is.True);
            Assert.That(_placement.CurrentBlock, Is.EqualTo(PlacementBlock.None).Or.EqualTo(PlacementBlock.Warning), "Ghost at the aim point should be buildable: " + _placement.CurrentBlockDetail);
            Assert.That(Vector3.Distance(new Vector3(_placement.GhostPosition.x, 0, _placement.GhostPosition.z), new Vector3(6, 0, 0)), Is.LessThan(2.5f), $"Ghost should sit where the camera aims, was {_placement.GhostPosition}");

            _placement.ConfirmPlacement();
            yield return null;
            Assert.That(_placement.IsPlacing, Is.False, "Confirm ends the placement.");
            var crusher = Object.FindFirstObjectByType<BaseMachine>();
            Assert.That(crusher, Is.Not.Null, "Confirming the ghost must place the machine.");
            var obstacle = crusher.GetComponent<UnityEngine.AI.NavMeshObstacle>();
            Assert.That(Vector3.Distance(obstacle.center, crusher.GetComponent<BoxCollider>().center),
                Is.LessThan(.01f), "Navigation obstacle must use the settled collider pose.");
            // Centred on its 2x2 footprint and standing on the floor (top of the floor cube is y = 0).
            var fp = _grid.GetFootprint(crusher.transform.position, _crusherData.gridSize, 0);
            Assert.That(Vector2.Distance(new Vector2(fp.center.x, fp.center.z), new Vector2(crusher.transform.position.x, crusher.transform.position.z)), Is.LessThan(0.01f), "Machine must sit at the centre of its footprint.");
            Assert.That(Mathf.Abs(crusher.GetComponent<Collider>().bounds.min.y), Is.LessThan(0.05f), $"Machine must stand on the ground, bottom was {crusher.GetComponent<Collider>().bounds.min.y}");

            // Pipe tool: hovering the placed machine offers it as the source, click takes it.
            _placement.StartPlacement(_pipeData);
            yield return null; yield return null;
            Assert.That(_placement.IsPipeMode, Is.True);
            Assert.That(_placement.State, Is.EqualTo(BuildModeState.PlacingPipeStart));
            Assert.That(_placement.PipeHoverTarget, Is.SameAs(crusher), "Aiming at a machine in pipe mode must hover it: " + _placement.CurrentBlockDetail);
            _placement.ConfirmPlacement();
            yield return null;
            Assert.That(_placement.State, Is.EqualTo(BuildModeState.PlacingPipeEnd));
            Assert.That(_placement.PipeSource, Is.SameAs(crusher), "Clicking the hovered machine picks it as the source.");
            _placement.CancelPlacement();
            Assert.That(_placement.IsPlacing, Is.False);
        }

        [UnityTest]
        public IEnumerator RepeatPlacementKeepsPreviewAndRechecksOccupiedCellsAndCosts()
        {
            var camera = Track(new GameObject("Placement camera")).AddComponent<Camera>();
            camera.transform.position = new Vector3(6, 8, -8);
            camera.transform.LookAt(new Vector3(6, 0, 0));
            Set(_placement, "buildCamera", camera);
            _placement.StartPlacement(_crusherData);
            Assert.That(_placement.State, Is.EqualTo(BuildModeState.PlacingMachine));
            yield return null;
            int before = _inventory.GetItems()[_ore];
            _placement.ConfirmPlacement(true);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(_placement.IsPlacing, Is.True);
            Assert.That(_inventory.GetItems()[_ore], Is.EqualTo(before - 8));
            Assert.That(_placement.CurrentBlock, Is.EqualTo(PlacementBlock.Occupied));
            _placement.ConfirmPlacement(true);
            Assert.That(_inventory.GetItems()[_ore], Is.EqualTo(before - 8), "Invalid repeat must not charge again.");
            camera.transform.LookAt(new Vector3(12, 0, 0));
            yield return null;
            _placement.ConfirmPlacement();
            Assert.That(_placement.IsPlacing, Is.False);
            Assert.That(_inventory.GetItems()[_ore], Is.EqualTo(before - 16));
        }

        [UnityTest]
        public IEnumerator Grid_EvenFootprintsAreCentredOnTheirCells()
        {
            Vector3 c = _grid.SnapToGrid(new Vector3(6.3f, 0, 0.2f), new Vector2Int(2, 2), 0);
            var fp = _grid.GetFootprint(c, new Vector2Int(2, 2), 0);
            Assert.That(fp.center.x, Is.EqualTo(c.x).Within(0.001f));
            Assert.That(fp.center.z, Is.EqualTo(c.z).Within(0.001f));
            Assert.That(fp.size.x, Is.EqualTo(4f).Within(0.001f));
            Assert.That(Mathf.Repeat(c.x, _grid.CellSize), Is.EqualTo(_grid.CellSize * 0.5f).Within(0.001f), "A 2-cell footprint is centred on a cell corner.");
            Assert.That(_grid.CanPlace(c, new Vector2Int(2, 2), 0), Is.True);
            _grid.OccupyCells(c, new Vector2Int(2, 2), 0);
            Assert.That(_grid.CanPlace(c, new Vector2Int(2, 2), 0), Is.False);
            Assert.That(_grid.CanPlace(c + new Vector3(2f, 0, 0), new Vector2Int(2, 2), 0), Is.False, "Overlapping by one column must be refused.");
            Assert.That(_grid.CanPlace(c + new Vector3(4f, 0, 0), new Vector2Int(2, 2), 0), Is.True);
            Vector3 one = _grid.SnapToGrid(new Vector3(6.3f, 0, 0.2f));
            Assert.That(Mathf.Repeat(one.x, _grid.CellSize), Is.EqualTo(0f).Within(0.001f), "A 1x1 footprint stays on a cell centre.");
            _grid.FreeCells(c, new Vector2Int(2, 2), 0);
            Assert.That(_grid.CanPlace(c, new Vector2Int(2, 2), 0), Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Extractor_MayCoverItsVeinAndNeedsOne()
        {
            // Directly on the vein (footprint overlaps the vein collider): allowed for an extractor...
            _placement.Evaluate(_grid.SnapToGrid(new Vector3(0, 0, 0)), _extractorData, 0, out var block, out var detail);
            Assert.That(block, Is.EqualTo(PlacementBlock.None), "Extractor on the vein: " + detail);
            // ...but a crusher on the vein is still obstructed by it.
            _placement.Evaluate(_grid.SnapToGrid(new Vector3(0, 0, 0)), _crusherData, 0, out block, out detail);
            Assert.That(block, Is.EqualTo(PlacementBlock.Obstructed), detail);
            // An extractor with no vein in reach is refused with the reason.
            _placement.Evaluate(_grid.SnapToGrid(new Vector3(10, 0, 4)), _extractorData, 0, out block, out detail);
            Assert.That(block, Is.EqualTo(PlacementBlock.NoVein), detail);
            Assert.That(detail, Does.Contain("vein"));

            var extractor = Place(_extractorData, new Vector3(0, 0, 0)).GetComponent<ResourceExtractor>();
            yield return null;
            Assert.That(extractor.HasTarget, Is.True, "An extractor standing on its vein must mine it.");
        }

        [UnityTest]
        public IEnumerator Pipes_SharedSocketFittingSurvivesDismantlingFirstRun()
        {
            var source=Place(_storageData,new Vector3(2,0,6)).GetComponent<StorageContainer>();
            var other=Place(_storageData,new Vector3(8,0,0)).GetComponent<StorageContainer>();
            var destination=Place(_storageData,new Vector3(14,0,6)).GetComponent<StorageContainer>();
            var socket=new GameObject("Shared socket");socket.transform.SetParent(destination.transform,false);
            socket.transform.localPosition=new Vector3(-1,.9f,0);socket.transform.localRotation=Quaternion.LookRotation(Vector3.left);
            socket.AddComponent<MachinePipeSocket>();
            var first=_placement.TryPlacePipe(_pipeData,source,destination);
            var second=_placement.TryPlacePipe(_pipeData,other,destination);
            Assert.That(first,Is.Not.Null);Assert.That(second,Is.Not.Null);
            var mesh=second.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="Pipe_Run").sharedMesh;
            int sharedVertices=mesh.vertexCount;
            Object.Destroy(first.gameObject);yield return new WaitForSeconds(.4f);
            Assert.That(mesh.vertexCount,Is.GreaterThan(sharedVertices),"Remaining pipe must take ownership of the shared fitting");
            Assert.That(second.IsConnected,Is.True);
        }

        [UnityTest]
        public IEnumerator Pipes_FitRotatedSocketsFollowMovedMachinesAndKeepCurvedUVs()
        {
            var source=Place(_storageData,new Vector3(2,0,6)).GetComponent<StorageContainer>();
            var destination=Place(_storageData,new Vector3(14,0,6)).GetComponent<StorageContainer>();
            MachinePipeSocket Socket(MonoBehaviour owner, Vector3 direction)
            {
                var go=new GameObject("Test socket");go.transform.SetParent(owner.transform,false);
                go.transform.localPosition=new Vector3(-1f,.9f,0);go.transform.localRotation=Quaternion.LookRotation(direction);
                return go.AddComponent<MachinePipeSocket>();
            }
            var a=Socket(source,Vector3.left);a.acceptsInput=false;a.providesOutput=true;
            var b=Socket(destination,Vector3.left);
            var pipe=_placement.TryPlacePipe(_pipeData,source,destination);
            Assert.That(pipe,Is.Not.Null);
            var visual=pipe.GetComponent<SpiritPipeVisual>();var route=visual.Route;
            Assert.That(Vector3.Distance(visual.PointA,a.transform.position),Is.LessThan(.001f));
            Assert.That(Vector3.Distance(visual.PointB,b.transform.position),Is.LessThan(.001f));
            Assert.That(Vector3.Dot((route[1]-route[0]).normalized,a.transform.forward),Is.GreaterThan(.99f));
            Assert.That(Vector3.Dot((route[route.Count-2]-route[route.Count-1]).normalized,b.transform.forward),Is.GreaterThan(.99f));
            Assert.That(route.Count,Is.GreaterThan(4),"An away-facing socket must route around the housing");
            var mesh=visual.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="Pipe_Run").sharedMesh;
            Assert.AreEqual(1, mesh.subMeshCount);
            var finish = new System.Collections.Generic.List<Vector3>();
            mesh.GetUVs(3, finish);
            Assert.AreEqual(mesh.vertexCount, finish.Count);
            Assert.IsTrue(finish.Any(value => value.z == 1) && finish.Any(value => value.z == 0));
            Assert.That(mesh.vertices.All(v=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z)),Is.True);
            var uv=mesh.uv;
            Assert.That(uv[(route.Count-1)*17].y,Is.EqualTo(1).Within(.001f),"Flow UV covers the full curved arc");
            Assert.That(pipe.GetComponentsInChildren<Collider>().Where(c=>c.enabled).All(c=>c.isTrigger),Is.True);
            int paid=pipe.CostUnits;
            destination.transform.position+=Vector3.forward*2;destination.transform.rotation=Quaternion.Euler(0,90,0);
            yield return new WaitForSeconds(.3f);
            Assert.That(Vector3.Distance(visual.PointB,b.transform.position),Is.LessThan(.001f));
            Assert.That(pipe.CostUnits,Is.EqualTo(paid),"Moving a connection does not rewrite paid cost/refund history");
            Object.Destroy(pipe.gameObject);yield return null;
            Assert.That(mesh==null,Is.True,"Generated pipe mesh must be released on dismantling");
        }

        [UnityTest]
        public IEnumerator Pipes_ChargePerLengthRejectDuplicatesAndRefund()
        {
            var extractor = Place(_extractorData, new Vector3(2, 0, 0)).GetComponent<ResourceExtractor>();
            var crusher = Place(_crusherData, new Vector3(14, 0, 0)).GetComponent<BaseMachine>();
            var conduit = Place(_conduitData, new Vector3(8, 0, -4)).GetComponent<QiConduit>();
            _inventory.GetItems().TryGetValue(_ore, out int oreBefore);

            var pipe = _placement.TryPlacePipe(_pipeData, extractor, crusher);
            Assert.That(pipe, Is.Not.Null, "Pipe must be laid between two machines in range.");
            Assert.That(pipe.IsConnected, Is.True);
            float length = pipe.Length;
            Assert.That(length, Is.GreaterThan(4f).And.LessThan(14f), $"Run length {length} should span the gap between the machines.");
            int expectedUnits = Mathf.Max(1, Mathf.CeilToInt(length / _placement.PipeCostSegment - 0.001f));
            Assert.That(pipe.CostUnits, Is.EqualTo(expectedUnits));
            _inventory.GetItems().TryGetValue(_ore, out int oreAfter);
            Assert.That(oreBefore - oreAfter, Is.EqualTo(expectedUnits), "One build cost per started 4 m segment.");
            var visual = pipe.GetComponent<SpiritPipeVisual>();
            Assert.That(visual != null && visual.IsLaidOut, Is.True, "Laid pipes carry run geometry.");
            Assert.That(pipe.GetComponentsInChildren<Collider>().Length, Is.GreaterThan(0), "The run needs a collider for E / X.");
            Assert.That(pipe.GetComponentInChildren<UnityEngine.AI.NavMeshObstacle>(), Is.Null, "Pipes must not carve the NavMesh.");

            // A second identical run is refused.
            Assert.That(_placement.TryPlacePipe(_pipeData, extractor, crusher), Is.Null, "Duplicate source→destination must be rejected.");
            // Backwards is impossible: the crusher has an output but the extractor takes no input.
            Assert.That(_placement.TryPlacePipe(_pipeData, crusher, extractor), Is.Null);
            // A conduit is never a pipe endpoint.
            Assert.That(_placement.TryPlacePipe(_pipeData, extractor, conduit), Is.Null);

            // Recipe-aware transport fills only ingredients; standby keeps the
            // delivered ore observable instead of immediately processing it.
            crusher.SetRecipe(_crush);
            crusher.SetStandby(true);
            extractor.OutputInventory.TryAdd(_ore, 3);
            float t = 0f;
            while (t < 3f && !crusher.InputInventory.HasItem(_ore, 1)) { t += Time.deltaTime; yield return null; }
            Assert.That(crusher.InputInventory.HasItem(_ore, 1), Is.True, "Ore must travel through the pipe.");

            // Dismantling refunds every unit paid.
            _placement.Dismantle(null, pipe);
            yield return null;
            _inventory.GetItems().TryGetValue(_ore, out int oreRefunded);
            Assert.That(oreRefunded, Is.EqualTo(oreAfter + expectedUnits), "Dismantling a pipe refunds the full length cost.");
            Assert.That(Object.FindObjectsByType<SpiritPipe>(FindObjectsSortMode.None).Length, Is.EqualTo(0));

            // Dismantling a machine takes its dangling pipes with it (and refunds them).
            var pipe2 = _placement.TryPlacePipe(_pipeData, extractor, crusher);
            Assert.That(pipe2, Is.Not.Null);
            _placement.Dismantle(crusher, null);
            yield return null;
            Assert.That(Object.FindObjectsByType<SpiritPipe>(FindObjectsSortMode.None).Length, Is.EqualTo(0), "Pipes attached to a dismantled machine are removed.");
        }

        [UnityTest]
        public IEnumerator Conduit_ReportsLinkAndPowerCoverage()
        {
            // The test rig has no CraftingStation, so the Qi source falls back to the player (8,1,-6).
            var network = QiNetwork.GetOrCreate();
            yield return null;
            _placement.Evaluate(_grid.SnapToGrid(new Vector3(8, 0, -2)), _conduitData, 0, out var block, out var detail);
            Assert.That(block, Is.EqualTo(PlacementBlock.None), "A conduit near the source links: " + detail);
            Assert.That(detail, Does.Contain("Links"));
            _placement.Evaluate(_grid.SnapToGrid(new Vector3(8, 0, 6)), _crusherData, 0, out block, out detail);
            Assert.That(block, Is.EqualTo(PlacementBlock.Warning), "Without a conduit the crusher spot warns about missing Qi: " + detail);

            var conduit = Place(_conduitData, new Vector3(8, 0, -2)).GetComponent<QiConduit>();
            yield return null; yield return null;
            Assert.That(conduit.IsConnected, Is.True);
            Assert.That(network.IsPositionPowered(new Vector3(8, 0, 4)), Is.True);
            Assert.That(conduit.transform.Find("PowerRange"), Is.Not.Null, "Conduits show their power ring.");
            _placement.Evaluate(_grid.SnapToGrid(new Vector3(8, 0, 4)), _crusherData, 0, out block, out detail);
            Assert.That(block, Is.EqualTo(PlacementBlock.None), "Inside the ring the crusher spot is fine: " + detail);
        }

        // ------------------------------------------------------------------ //
        //  Helpers
        // ------------------------------------------------------------------ //

        private GameObject Place(MachineData data, Vector3 worldPos)
        {
            Vector3 snapped = _grid.SnapToGrid(worldPos);
            _placement.Evaluate(snapped, data, 0, out var block, out var detail);
            // Warning = buildable but without Qi coverage; the tests add conduits where power matters.
            Assert.That(block, Is.EqualTo(PlacementBlock.None).Or.EqualTo(PlacementBlock.Warning), $"Placing {data.name} at {snapped}: {detail}");
            var go = _placement.TryPlaceAt(data, snapped, 0, Quaternion.identity, false);
            Assert.That(go, Is.Not.Null);
            return go;
        }

        private static void SpeedUp(ResourceExtractor extractor) => Set(extractor, "extractionInterval", .15f);

        private RawMaterialData Item(string name)
        {
            var item = Track(ScriptableObject.CreateInstance<RawMaterialData>());
            item.name = name; item.materialName = name; item.itemType = ItemType.RawMaterial;
            return item;
        }

        private RecipeData Recipe(string name, MachineType machine, (ItemData, int) input, (ItemData, int) output, float duration)
        {
            var r = Track(ScriptableObject.CreateInstance<RecipeData>());
            r.name = name; r.recipeName = name; r.requiredMachine = machine; r.craftingDuration = duration; r.successRate = 1f;
            r.inputs = new List<RecipeIngredient> { new RecipeIngredient { item = input.Item1, amount = input.Item2 } };
            r.outputs = new List<RecipeIngredient> { new RecipeIngredient { item = output.Item1, amount = output.Item2 } };
            return r;
        }

        private MachineData Machine(string name, MachineType type, int size, float qi, (ItemData, int) cost)
        {
            var data = Track(ScriptableObject.CreateInstance<MachineData>());
            data.name = name; data.machineName = name; data.machineType = type; data.gridSize = new Vector2Int(size, size);
            data.qiConsumptionRate = qi; data.processingSpeed = 1f;
            data.buildCost = new[] { new RecipeIngredient { item = cost.Item1, amount = cost.Item2 } };
            // Inactive test template with the same components as the shipped variants.
            var prefab = Track(new GameObject(name + "Prefab"));
            prefab.SetActive(false);
            prefab.layer = PhysicsLayers.Machine;
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Visual";
            visual.transform.SetParent(prefab.transform, false);
            visual.transform.localScale = new Vector3(size * 1.6f, 1f, size * 1.6f);
            visual.layer = PhysicsLayers.Machine;
            Object.DestroyImmediate(visual.GetComponent<BoxCollider>());
            var bounds = prefab.AddComponent<BoxCollider>();
            bounds.size = visual.transform.localScale;
            if (type != MachineType.SpiritPipe)
            {
                var obstacle = prefab.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                obstacle.size = bounds.size;
                obstacle.center = bounds.center;
                obstacle.carving = true;
            }
            prefab.AddComponent<MachineBehaviour>();
            switch (type)
            {
                case MachineType.Splitter: prefab.AddComponent<Splitter>(); break;
                case MachineType.Merger: prefab.AddComponent<Merger>(); break;
                case MachineType.Storage: prefab.AddComponent<StorageContainer>(); break;
                case MachineType.QiConduit: prefab.AddComponent<QiConduit>(); break;
                case MachineType.ResourceExtractor: prefab.AddComponent<ResourceExtractor>(); break;
                case MachineType.SpiritPipe:
                    prefab.AddComponent<SpiritPipe>();
                    prefab.AddComponent<SpiritPipeVisual>();
                    break;
                default: prefab.AddComponent<BaseMachine>(); break;
            }
            if (type != MachineType.SpiritPipe) prefab.AddComponent<MachineView>();
            data.prefab = prefab;
            return data;
        }

        private static void Set(Object target, string field, object value)
        {
            var f = target.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            Assert.That(f, Is.Not.Null, $"Field {field} not found on {target.GetType().Name}");
            f.SetValue(target, value);
        }
    }
}
