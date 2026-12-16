using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;
using CultivationGame.Gameplay.Building;
using CultivationGame.Gameplay.Crafting;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.Gameplay.Progression;
using CultivationGame.Gameplay.Realm;
using CultivationGame.Gameplay.Save;
using CultivationGame.Gameplay.Systems.Essence;
using CultivationGame.Persistence;
using CultivationGame.Presentation.UI;
using CultivationGame.Presentation.UI.Crafting;
using CultivationGame.Presentation.UI.DataSources;
using CultivationGame.Presentation.UI.Dialogue;
using CultivationGame.Presentation.UI.Feedback;
using CultivationGame.Presentation.UI.Inventory;
using CultivationGame.Presentation.UI.Qi;
using CultivationGame.Presentation.UI.RecipeBook;
using CultivationGame.Presentation.UI.Storage;

namespace CultivationGame.Tests
{
    /// <summary>Real scene reloads: isolated component tests cannot detect persistent UI ownership bugs.</summary>
    public class SessionLifecycleTests
    {
        private string savePath;
        private HashSet<int> originalRoots;
        private bool ranInBackground;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _previousRouting;
#endif

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            savePath = Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json");
            SaveSystem.ValidationSavePath = savePath;
            originalRoots = Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null).Select(g => g.GetInstanceID()).ToHashSet();
            ranInBackground = Application.runInBackground;
            Application.runInBackground = true;
#if UNITY_EDITOR
            // Queued pointer and key events must reach the game even when the editor
            // runs the test with the Scene window focused. Restore user settings afterwards.
            _previousRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            SaveSystem.DeleteSave();
            WorkshopProgress.Reset();
            yield return SceneManager.LoadSceneAsync("Universe");
            yield return WaitForValley();
            yield return null;
            yield return null;
        }

        private static IEnumerator WaitForValley()
        {
            float timeout = Time.realtimeSinceStartup + 40;
            while (UniverseLayers.Loading && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsFalse(UniverseLayers.Loading);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _previousRouting;
#endif
            Time.timeScale = 1;
            yield return WaitForValley();
            foreach (var root in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (root.transform.parent == null && root.scene.name == "DontDestroyOnLoad" &&
                    !originalRoots.Contains(root.GetInstanceID())) Object.Destroy(root);
            yield return null;
            var universe = SceneManager.GetActiveScene();
            if (universe.IsValid() && universe.isLoaded)
            {
                var cleanup = SceneManager.CreateScene("Session lifecycle cleanup");
                SceneManager.SetActiveScene(cleanup);
                yield return SceneManager.UnloadSceneAsync(universe);
            }
            SaveSystem.ValidationSavePath = null;
            File.Delete(savePath);
            Application.runInBackground = ranInBackground;
        }

        [UnityTest]
        public IEnumerator Valley_EveryRecipeInputIsCraftableOrFoundAtHome()
        {
            yield return null;
            // Minor realms are crash sites, so the valley alone must supply every raw material.
            var recipes = Services.Get<SaveService>().recipeDatabase.allRecipes
                .Where(r => r != null && r.IsValid && !r.isAlternate && !r.hideFromPlayerMenu).ToArray();
            var crafted = new HashSet<ItemData>(recipes.SelectMany(r => r.outputs).Select(o => o.item));
            var found = new HashSet<ItemData>(Object.FindObjectsByType<OreVein>(FindObjectsSortMode.None)
                .Where(v => v.VeinData != null).Select(v => (ItemData)v.VeinData.resource));
            var pickups = Object.FindObjectsByType<ItemPickup>(FindObjectsSortMode.None);
            found.UnionWith(pickups.Select(p => p.Item));
            var grass = pickups.Where(p => p.SaveKey.StartsWith("ItemPickup/slice_grass_")).ToArray();
            Assert.That(grass.Length, Is.EqualTo(6));
            foreach (var plant in grass)
                Assert.That(plant.transform.Find("P_SpiritGrass").GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
            var missing = recipes.SelectMany(r => r.inputs).Select(i => i.item).Distinct()
                .Where(item => item != null && !crafted.Contains(item) && !found.Contains(item))
                .Select(item => item.name).ToArray();
            Assert.That(missing, Is.Empty, "Raw materials with no vein or pickup in the valley: " + string.Join(", ", missing));
        }

        [UnityTest]
        public IEnumerator SearchFocusSuppressesShortcutsAndEscapeConsumesOneLayer()
        {
            var game = Services.Get<GameStateMachine>();
            var root = Services.Get<UIManager>().Root;
            game.OpenPanel("Inventory");
            var field = new TextField();
            root.Add(field);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return null;
                field.Focus();
                yield return null;
                Assert.IsTrue(GameStateMachine.IsTextInputFocused());
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.J, Key.I, Key.E, Key.M));
                yield return null;
                yield return null;
                Assert.IsTrue(game.IsPanelOpen("Inventory"));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                field.Blur();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                Assert.IsFalse(game.AnyPanelOpen);
                Assert.IsFalse(game.IsPaused);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                Assert.IsTrue(game.IsPaused);
                game.Resume();
            }
            finally
            {
                field.RemoveFromHierarchy();
                InputSystem.RemoveDevice(keyboard);
                if (game.IsPaused) game.Resume();
            }
        }

        [UnityTest]
        public IEnumerator ValleyOathSurvivesReload()
        {
            var game = Services.Get<GameStateMachine>();
            game.OpenPanel("ValleyAtlas");
            yield return null;
            var panel = Services.Get<UIManager>().Root.Q("ValleyAtlas");
            Assert.AreEqual(DisplayStyle.Flex, panel.resolvedStyle.display);
            Assert.AreEqual(6, panel.Query<Button>(className: "atlas-pin").ToList().Count);
            game.ClosePanel("ValleyAtlas");
            foreach (var trigger in Object.FindObjectsByType<WorldTrigger>(FindObjectsSortMode.None))
                WorldTriggerReachedEvent.Publish(trigger.TriggerId);
            Assert.AreEqual(5, ValleyJourney.Count);
            var guide = Object.FindObjectsByType<NPCInteractor>(FindObjectsSortMode.None).First(npc => npc.OffersSeals);
            var npc = Field<NPCData>(guide, "npcData");
            var oath = npc.startNode.choices.First(choice => choice.nextNode && choice.nextNode.offersValleyOath);
            var dialogue = Object.FindFirstObjectByType<DialogueUI>();
            dialogue.StartDialogue(npc, oath.nextNode);
            Assert.IsFalse(ValleyJourney.State.oath);
            game.CloseAllPanels();
            ValleyJourney.State.batches = 12;
            ValleyJourney.State.victories = 3;
            var notices = new List<string>();
            void Capture(NotificationEvent value) => notices.Add(value.Message);
            EventBus<NotificationEvent>.Subscribe(Capture);
            try { dialogue.StartDialogue(npc, oath.nextNode); }
            finally { EventBus<NotificationEvent>.Unsubscribe(Capture); }
            Assert.IsTrue(ValleyJourney.State.oath);
            Assert.That(notices.Single(text => text.Contains("Oath of the Five")), Does.Not.Contain("25%"));
            game.CloseAllPanels();
            Services.Get<SaveService>().Save();
            ValleyJourney.Reset();
            Services.Get<SaveService>().Load();
            yield return null;
            yield return null;
            Assert.IsTrue(ValleyJourney.State.oath);
            Assert.AreEqual(5, ValleyJourney.Count);
            Services.Get<GameStateMachine>().OpenPanel("ValleyAtlas");
            yield return null;
            var atlas = Services.Get<UIManager>().Root.Q("ValleyAtlas");
            var log = atlas.Q<Label>(className: "atlas-excerpt").text;
            Assert.That(log, Does.Contain("Oath of the Five").And.Not.Contain("25%"));
        }

        private static T Field<T>(object owner, string name) =>
            (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);

        private static void Click(VisualElement target)
        {
            Assert.That(target, Is.Not.Null);
            using (var evt = ClickEvent.GetPooled()) { evt.target = target; target.SendEvent(evt); }
        }

        [UnityTest]
        public IEnumerator RealmLadder_NewSessionKeepsRecipeGatesButAllowsFoundPills()
        {
            var save = Services.Get<SaveService>();
            var stats = PlayerPersistence.Current.GetComponent<PlayerStats>();
            var inventory = stats.GetComponent<PlayerInventory>();
            Assert.AreEqual(25, save.allRealms.Count);
            Assert.AreSame(save.allRealms[0], stats.currentRealm);
            Assert.AreEqual(MajorRealm.Mortal, stats.currentRealm.majorRealm);
            Assert.Less(stats.healCostShare, stats.GetComponent<PlayerCombatController>().DeathQiLossFraction,
                "Healing must cost less than the death penalty");
            for (int i = 1; i < save.allRealms.Count; i++)
                Assert.AreSame(save.allRealms[i], save.allRealms[i - 1].nextRealm);
            var gate = Object.FindFirstObjectByType<RealmGate>();
            Assert.AreSame(save.allRealms[1], Field<RealmDefinition>(gate, "requiredRealm"));
            var recipes = save.recipeDatabase.allRecipes;
            RecipeData Recipe(string name) => recipes.Single(r => r.name == name);
            Assert.IsTrue(Recipe("RefineIronMarrowPill").IsUnlockedAt(stats.currentRealm));
            Assert.IsTrue(Recipe("PressQiGatheringPill").IsUnlockedAt(stats.currentRealm),
                "Entering a major realm unlocks the next realm's pill before it is needed.");
            Assert.IsFalse(Recipe("PressFoundationPill").IsUnlockedAt(stats.currentRealm));
            var advanced = Recipe("PressOpenHeavenPill");
            var found = save.allItems.OfType<PillData>().Single(p => p.name == "OpenHeavenPill");
            Assert.IsFalse(advanced.IsUnlockedAt(stats.currentRealm));
            Assert.IsTrue(advanced.IsUnlockedAt(save.allRealms.Last()));
            double max = stats.MaxQi;
            stats.isMeditating = true;
            yield return null;
            stats.isMeditating = false;
            Assert.AreEqual(max, stats.MaxQi, "Meditation refills the pool; it never raises maximum Qi.");
            stats.currentQi = stats.MaxQi;
            inventory.AddItem(found);
            inventory.UsePill(found);
            Assert.IsFalse(inventory.HasItem(found));
            Assert.That(stats.MaxQi, Is.EqualTo(stats.RealmCeiling), "A found high pill still stops at the realm's ceiling.");
            Assert.AreSame(save.allRealms[0], stats.currentRealm, "Only the medicine bath crosses a major ceiling.");
            Assert.IsFalse(advanced.IsUnlockedAt(stats.currentRealm));
        }

        [UnityTest]
        public IEnumerator CultivationEconomy_PillsRemainPotentAndProgressSurvivesSaveLoad()
        {
            var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
            var inv=stats.GetComponent<PlayerInventory>();
            var save=Services.Get<SaveService>();
            stats.currentRealm=save.allRealms.First(r=>r.realmIndex==1);stats.MaxQi=400;stats.currentQi=400;
            var pill=save.allItems.OfType<PillData>().First(p=>p.name=="BasicPill");
            Assert.That(pill.kind,Is.EqualTo(PillKind.Cultivation));
            inv.AddItem(pill,8);
            for(int i=0;i<8;i++){stats.currentQi=stats.MaxQi;inv.UsePill(pill);}
            double expected=System.Math.Min(400+8*pill.qiAmount,pill.qiCap);
            Assert.That(stats.MaxQi,Is.EqualTo(expected).Within(1e-6),"Daily tolerance must not touch cultivation pills.");
            Assert.That(stats.currentRealm.realmIndex,Is.GreaterThan(1),"Sub-stages follow maximum Qi on their own.");
            double max=stats.MaxQi;var realm=stats.currentRealm;
            stats.AddQi(-stats.MaxQi);Assert.That(stats.MaxQi,Is.EqualTo(max),"Draining the pool never undoes a pill.");
            save.Save();stats.MaxQi=0;save.Load();yield return null;
            stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
            Assert.That(stats.MaxQi,Is.EqualTo(max).Within(1e-6));
            Assert.That(stats.currentRealm,Is.SameAs(realm));
            Assert.That(SaveSystem.LoadGame().maxQi,Is.EqualTo(max).Within(1e-6));
        }

        [UnityTest]
        public IEnumerator CultivationEconomy_MedicineBathAtTheCeilingOpensTheNextMajorRealm()
        {
            var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
            var save=Services.Get<SaveService>();
            var root=Services.Get<UIManager>().Root;
            var hud=Field<HUDDataSource>(Services.Get<UIManager>().GetComponent<HUDController>(),"hudData");
            stats.currentRealm=save.allRealms[0];stats.MaxQi=0;stats.currentQi=stats.MaxQi;
            stats.BroadcastMaxQi();QiChangedEvent.Publish(stats.currentQi,stats.MaxQi);
            Assert.That(hud.BreakthroughReady,Is.False,"A full pool is not the ceiling.");
            var go=new GameObject("Test bath");var bath=go.AddComponent<MedicineBath>();
            try
            {
                Assert.That(bath.Requirements,Is.Not.Empty,"Mortal must have a bath list.");
                foreach(var entry in bath.Requirements)bath.Contents.TryAdd(entry.item,entry.amount);
                Assert.That(bath.IsComplete,Is.True);
                Assert.That(bath.TryStepIn(stats),Is.False,"A full list alone does not open the next realm.");
                stats.AbsorbCultivationQi(1e6,1e9);
                QiChangedEvent.Publish(stats.currentQi,stats.MaxQi);
                Assert.That(stats.MaxQi,Is.EqualTo(stats.RealmCeiling));
                Assert.That(hud.BreakthroughReady,Is.True);
                Assert.That(root.Q<Label>("QiGoalLabel").text,Does.Contain("Medicine Bath"));
                Assert.That(Services.Get<BreakthroughSystem>().StepIntoBath(bath),Is.True);
                yield return null;
                Assert.That(stats.currentRealm,Is.SameAs(save.allRealms[1]));
                Assert.That(bath.Contents.TotalCount(),Is.Zero);
                Assert.That(hud.BreakthroughReady,Is.False);
                Assert.That(root.Q<Label>("QiGoalLabel").text,Does.Contain(save.allRealms[2].qiThreshold.ToString("N0")));
            }
            finally{Object.Destroy(go);Services.Get<GameStateMachine>().CloseAllPanels();}
        }

        [UnityTest]
        public IEnumerator CultivationEconomy_ProgressSurvivesReloadAndNewGameResetsIt()
        {
            var save=Services.Get<SaveService>();
            var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
            stats.currentRealm=save.allRealms.First(r=>r.realmIndex==1);
            stats.MaxQi=400;stats.currentQi=400;stats.AbsorbCultivationQi(300,1e9);stats.AddMeridian(1);
            double expected=stats.MaxQi;double meridian=stats.MeridianBonus;
            Assert.That(expected,Is.EqualTo(700).Within(1e-6));
            save.Save();save.Load();yield return null;
            stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
            Assert.That(stats.MaxQi,Is.EqualTo(expected).Within(.001),"Reload must restore maximum Qi exactly.");
            Assert.That(stats.MeridianBonus,Is.EqualTo(meridian).Within(1e-9));
            save.NewGame();yield return null;yield return null;yield return null;
            yield return WaitForValley();
            stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
            Assert.That(stats.currentRealm.realmIndex,Is.Zero);
            Assert.That(stats.MaxQi,Is.EqualTo(save.allRealms[0].qiThreshold));
            Assert.That(stats.MeridianBonus,Is.Zero);
        }

        [UnityTest]
        public IEnumerator CultivationEconomy_AllNewNectarAndPillBatchesProcessOnRealMachines()
        {
            var save=Services.Get<SaveService>();
            var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
            stats.currentRealm=save.allRealms.Single(r=>!r.nextRealm);
            RealmChangedEvent.Publish(stats.RealmName,stats.SubStage);
            var recipes=save.recipeDatabase.allRecipes.Where(r=>!r.isAlternate&&r.outputs.Any(o=>o.item.name.EndsWith("Nectar") || o.item is PillData p&&p.pillTier>=2&&p.kind==PillKind.Cultivation)).ToArray();
            Assert.That(recipes.Length,Is.EqualTo(24));
            foreach(var recipe in recipes)
            {
                var data=Object.Instantiate(save.allMachines.First(m=>m.machineType==recipe.requiredMachine&&m.name==recipe.requiredMachine.ToString()));
                data.processingSpeed=1000;data.qiConsumptionRate=0;
                var go=new GameObject("Test "+recipe.name);var machine=go.AddComponent<BaseMachine>();
                try
                {
                    machine.SetMachineData(data);machine.SetRecipe(recipe);machine.IsPowered=true;
                    yield return null;
                    Assert.That(machine.IsProcessing,Is.False,"Missing ingredients must block "+recipe.name);
                    foreach(var i in recipe.inputs)Assert.That(machine.AddInput(i.item,i.amount),Is.EqualTo(i.amount));
                    float until=Time.time+2;
                    while(machine.OutputInventory.TotalCount()==0&&Time.time<until){machine.IsPowered=true;yield return null;}
                    foreach(var o in recipe.outputs)Assert.That(machine.OutputInventory.HasItem(o.item,o.amount),Is.True,recipe.name);
                    Assert.That(machine.InputInventory.TotalCount(),Is.Zero,recipe.name);
                }
                finally{Object.Destroy(go);Object.Destroy(data);}
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator MeditationMovement_RealmHoverPreservesPhysicsAndCancels()
        {
            var player = PlayerPersistence.Current;
            var movement = player.GetComponent<PlayerLocomotion>();
            var stats = player.GetComponent<PlayerStats>();
            var animator = movement.animator;
            var driver = animator.GetComponent<PlayerAnimator>();
            var controls = Object.FindFirstObjectByType<ControlsOverlayUI>();
            if (controls) controls.SetVisible(false);
            Services.Get<GameStateMachine>().CloseAllPanels(); Services.Get<GameStateMachine>().Resume();
            yield return new WaitForSeconds(.5f);
            var realm = ScriptableObject.CreateInstance<RealmDefinition>();
            var original = stats.currentRealm;
            var rest = animator.transform.localPosition;
            var root = player.transform.position;
            var capsule = player.GetComponent<CapsuleCollider>();
            var size = capsule.bounds.size;
            try
            {
                realm.realmIndex = 9; realm.qiThreshold = 100; stats.currentRealm = realm;
                stats.ToggleMeditation();
                Services.Get<GameStateMachine>().CloseAllPanels(); Services.Get<GameStateMachine>().Resume();
                yield return new WaitForSeconds(1.2f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Meditate"), Is.True);
                Assert.That(driver.MeditationHoverHeight, Is.EqualTo(0).Within(.001f));
                float seatedHip = animator.GetBoneTransform(HumanBodyBones.Hips).position.y - capsule.bounds.min.y;
                Assert.That(seatedHip, Is.InRange(.12f, .5f), "Humanoid retarget must preserve the lowered seated hips");
                realm.realmIndex = 10;
                yield return new WaitForSeconds(2f);
                Assert.That(driver.MeditationHoverHeight, Is.InRange(.28f, .4f));
                float foundation = driver.MeditationHoverHeight;
                realm.realmIndex = 16;
                yield return new WaitForSeconds(2f);
                Assert.That(driver.MeditationHoverHeight, Is.GreaterThan(foundation + .035f));
                Assert.That(Vector3.Distance(player.transform.position, root), Is.LessThan(.08f));
                Assert.That(Vector3.Distance(capsule.bounds.size, size), Is.LessThan(.001f));
                stats.ToggleMeditation();
                yield return new WaitForSeconds(.8f);
                Assert.That(Vector3.Distance(animator.transform.localPosition, rest), Is.LessThan(.001f));
                Assert.That(movement.IsControlBlocked, Is.False);
                stats.ToggleMeditation();
                Services.Get<GameStateMachine>().CloseAllPanels(); Services.Get<GameStateMachine>().Resume();
                yield return new WaitForSeconds(1.5f);
                Assert.That(driver.MeditationHoverHeight, Is.GreaterThan(.3f));
                driver.enabled = false;
                Assert.That(Vector3.Distance(animator.transform.localPosition, rest), Is.LessThan(.001f));
                driver.enabled = true;
            }
            finally
            {
                if (stats.isMeditating) stats.ToggleMeditation();
                stats.currentRealm = original; Object.Destroy(realm);
            }
        }

        [UnityTest]
        public IEnumerator EffectsPolish_FullBodyActionsSuppressUpperBodyOverride()
        {
            var player = PlayerPersistence.Current;
            var animator = player.GetComponent<PlayerLocomotion>().animator;
            Services.Get<GameStateMachine>().CloseAllPanels(); Services.Get<GameStateMachine>().Resume();
            foreach (string state in new[] { "Dodge", "QiLeap", "Breakthrough", "GetUp" })
            {
                animator.Play("Interact", 1, .35f);
                animator.SetLayerWeight(1, 1);
                animator.Play(state, 0, .25f);
                animator.Update(0);
                yield return null;
                Assert.That(animator.GetLayerWeight(1), Is.EqualTo(0), state + " must own the torso as well as the legs");
            }
        }

        [UnityTest]
        public IEnumerator EffectsPolish_RuneFollowsSlopeFadesAndReleasesMesh()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(1000, 20, 1000);
            floor.transform.localScale = new Vector3(5, .2f, 5);
            floor.transform.rotation = Quaternion.Euler(12, 0, 0);
            Physics.SyncTransforms();
            var rune = GroundRune.Create("Rune QA", null, floor.transform.position + Vector3.up * .1f, Color.green, 2.7f);
            var mesh = rune.GetComponent<MeshFilter>().sharedMesh;
            try
            {
                Assert.That(rune.GetComponent<Collider>(), Is.Null);
                Assert.That(mesh.vertexCount, Is.EqualTo(81));
                foreach (var vertex in mesh.vertices)
                {
                    var world = rune.transform.TransformPoint(vertex);
                    Assert.That(Physics.Raycast(world + Vector3.up, Vector3.down, out var hit, 2), Is.True);
                    Assert.That(world.y - hit.point.y, Is.EqualTo(.035f).Within(.003f));
                }
                rune.SetHeld(true);
                yield return new WaitForSeconds(.5f);
                Assert.That(rune.Intensity, Is.GreaterThan(.95f));
                var block = new MaterialPropertyBlock();rune.GetComponent<Renderer>().GetPropertyBlock(block);
                Assert.That(block.GetFloat("_Phase"), Is.GreaterThan(.1f));
                rune.SetHeld(false);
                yield return new WaitForSeconds(.5f);
                Assert.That(rune.gameObject.activeSelf, Is.False);
                Object.Destroy(rune.gameObject);yield return null;yield return null;
                Assert.That(mesh == null, Is.True, "Owned sigil mesh must be released");
            }
            finally { if(rune != null) Object.Destroy(rune.gameObject); Object.Destroy(floor); }
        }

        [UnityTest]
        public IEnumerator StyleCast_PlayerUsesOwnSkeletonAndDialogueClosesCleanly()
        {
            var player = PlayerPersistence.Current;
            var movement = player.GetComponent<PlayerLocomotion>();
            var skins = movement.animator.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.That(skins.Length, Is.EqualTo(6));
            Assert.That(skins.Count(s => s.GetComponent<Cloth>() != null), Is.EqualTo(3));
            foreach (var skin in skins)
            {
                Assert.That(skin.bones.All(b => b != null && b.IsChildOf(movement.animator.transform)), Is.True,
                    skin.name + " must never bind to an inactive legacy rig");
                Assert.That(skin.sharedMaterial.shader.name, Is.EqualTo("Cultivation/Beauty/AnimeCharacter"));
            }
            var npc = Object.FindFirstObjectByType<NPCInteractor>();
            Assert.That(npc, Is.Not.Null);
            npc.Interact(player.gameObject);
            yield return new WaitForSecondsRealtime(.15f);
            var overlay = Services.Get<UIManager>().Root.Q<VisualElement>("DialogueOverlay");
            var panel = overlay.Q<VisualElement>("DialoguePanel");
            Assert.That(Services.Get<GameStateMachine>().IsPanelOpen("Dialogue"), Is.True);
            Assert.That(overlay.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(panel.worldBound.width, Is.GreaterThan(300));
            Assert.That(panel.worldBound.yMin, Is.GreaterThan(Services.Get<UIManager>().Root.worldBound.height * .4f));
            Assert.That(panel.Q<Label>("DialogueText").resolvedStyle.whiteSpace, Is.EqualTo(WhiteSpace.Normal));
            Assert.That(Services.Get<UIManager>().Root.Query<VisualElement>("DialoguePanel").ToList().Count, Is.EqualTo(1));
            Services.Get<GameStateMachine>().CloseAllPanels();
            yield return null;
            Assert.That(overlay.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(Services.Get<GameStateMachine>().IsPanelOpen("Dialogue"), Is.False);
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator StyleCast_EnemyVariantsKeepMaterialColoursAndCombatLifecycle()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/World/PrisonGuard.prefab");
            foreach (string id in new[] { "PrisonGuard", "CorruptCultivator", "AshWolf", "StoneSerpent" })
            {
                var data = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/_Project/Data/Enemies/" + id + ".asset"));
                data.name = id; data.detectionRange = 0; data.damage = 0;
                var enemy = Object.Instantiate(prefab, new Vector3(370, 0, 260), Quaternion.identity);
                var ai = enemy.GetComponent<EnemyAI>(); ai.enemyData = data; ai.alertRadius = 0;
                yield return null; yield return null;
                var visual = enemy.transform.Find("Body/AuthoredCharacter");
                Assert.That(visual, Is.Not.Null, id);
                var animator = visual.GetComponent<Animator>();
                bool humanoid = id == "PrisonGuard" || id == "CorruptCultivator";
                Assert.That(animator != null, Is.EqualTo(humanoid), id);
                if (humanoid)
                {
                    Assert.That(animator.isHuman && animator.avatar.isValid, Is.True, id);
                    Assert.That(animator.runtimeAnimatorController.animationClips.All(c => c.events.Length == 0), Is.True,
                        "NPC clips must not dispatch player-only damage/footstep events");
                }
                else Assert.That(visual.GetComponent<BeastArticulation>(), Is.Not.Null, id);
                var renderers = visual.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
                Assert.That(renderers.Length, Is.GreaterThan(0), id);
                ai.TakeDamage(1, null);
                yield return new WaitForSeconds(.5f);
                foreach (var renderer in renderers)
                    for (int slot = 0; slot < renderer.sharedMaterials.Length; slot++)
                    {
                        var material = renderer.sharedMaterials[slot]; var block = new MaterialPropertyBlock();
                        renderer.GetPropertyBlock(block, slot);
                        Assert.That(Vector4.Distance(block.GetColor("_BaseColor"), material.GetColor("_BaseColor")), Is.LessThan(.00001f), id + " restored colour slot " + slot);
                        Assert.That(Vector4.Distance(block.GetColor("_EmissionColor"), material.GetColor("_EmissionColor")), Is.LessThan(.00001f), id + " restored glow slot " + slot);
                    }
                ai.TakeDamage(100000, null);
                yield return null;
                Assert.That(ai.IsDead, Is.True, id);
                Assert.That(enemy.GetComponentsInChildren<Collider>().All(c => !c.enabled), Is.True, id);
                if (humanoid)
                {
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    yield return new WaitForSeconds(.15f);
                    Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Death"), Is.True,
                        id + " lethal damage must not replace Death with Hurt");
                }
                yield return new WaitForSeconds(2.7f);
                Assert.That(enemy == null, Is.True, id + " death cleanup");
                Object.Destroy(data);
            }
        }
#endif

        [UnityTest]
        public IEnumerator TutorialCompletion_HidesAndDoesNotReappearUntilNewTutorial()
        {
            var panel = Services.Get<UIManager>().Root.Q<VisualElement>("ObjectivePanel");
            ObjectiveChangedEvent.Publish("Tutorial complete", "", 12, 12);
            Assert.That(panel.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            yield return new WaitForSecondsRealtime(5.3f);
            Assert.That(panel.style.display.value, Is.EqualTo(DisplayStyle.None));
            ObjectiveChangedEvent.Publish("Tutorial complete", "", 12, 12);
            Assert.That(panel.style.display.value, Is.EqualTo(DisplayStyle.None));
            ObjectiveChangedEvent.Publish("Mine Iron", "", 0, 12);
            Assert.That(panel.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        private static void AssertPlayableTravelScene()
        {
            var player = PlayerPersistence.Current;
            Assert.That(player, Is.Not.Null);
            Assert.That(player.GetComponent<CapsuleCollider>().enabled, Is.True);
            Assert.That(Camera.main, Is.Not.Null, "The camera rig must survive portal travel.");
            Assert.That(Camera.main.isActiveAndEnabled, Is.True);
            Assert.That(Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Count(c=>c.CompareTag("MainCamera")), Is.EqualTo(1));
            Assert.That(Services.Get<GameStateMachine>(), Is.Not.Null);
            Assert.That(Services.Get<UIManager>(), Is.Not.Null);
            Assert.That(Physics.Raycast(player.transform.position + Vector3.up, Vector3.down, 10,
                player.GetComponent<PlayerLocomotion>().groundLayer, QueryTriggerInteraction.Ignore), Is.True, "Arrival must have solid ground: " + player.transform.position);
        }

        [UnityTest]
        public IEnumerator Grotto_PreservesCameraGroundPauseExitAndNewGame()
        {
            var player = PlayerPersistence.Current;
            var state = Services.Get<GameStateMachine>();
            var ui = Services.Get<UIManager>();
            player.GetComponent<PlayerStats>().ToggleMeditation();
            var entrance = Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>Field<string>(p,"destinationScene")=="Grotto");
            entrance.Interact(player.gameObject);
            yield return null; yield return new WaitForSecondsRealtime(.8f);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Grotto"));
            AssertPlayableTravelScene();
            Assert.That(Services.Get<GameStateMachine>(), Is.SameAs(state));
            Assert.That(player.GetComponent<PlayerStats>().isMeditating, Is.False);
            ui.GetComponent<ControlsOverlayUI>().SetVisible(false);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(ui.Root.Q<VisualElement>("ReturnGuidance").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(ui.Root.Q<Label>("ReturnDistance").text, Does.Contain("RETURN PORTAL"));
            state.OpenPanel("Inventory");
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(ui.Root.Q<VisualElement>("ReturnGuidance").style.display.value, Is.EqualTo(DisplayStyle.None));
            state.CloseAllPanels();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null; yield return null;
                Assert.That(state.IsPaused, Is.True, "Escape must still reach the pause controller in Grotto.");
                Assert.That(ui.Root.Q<VisualElement>("PausePanel").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                Click(ui.Root.Q<Button>("ResumeBtn"));
                Assert.That(state.IsPaused, Is.False);
            }
            finally { InputSystem.RemoveDevice(keyboard); }
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>Field<bool>(p,"isExitPortal")).Interact(player.gameObject);
            yield return null; yield return new WaitForSeconds(.8f);
            yield return WaitForValley();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Universe"));
            AssertPlayableTravelScene();
            Assert.That(Services.Get<UIManager>(), Is.SameAs(ui));
            Assert.That(ui.Root.Q<VisualElement>("ReturnGuidance").style.display.value, Is.EqualTo(DisplayStyle.None), "Exit guidance must not point into an unloaded realm.");
            entrance = Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>Field<string>(p,"destinationScene")=="Grotto");
            entrance.Interact(player.gameObject);
            yield return null; yield return new WaitForSeconds(.5f);
            state.Pause(); Click(ui.Root.Q<Button>("NewGameBtn"));
            yield return null; yield return new WaitForSecondsRealtime(.8f);
            yield return WaitForValley();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Universe"));
            AssertPlayableTravelScene();
            Assert.That(Services.Get<GameStateMachine>().IsPaused, Is.False);
            Assert.That(PlayerPersistence.Current.GetComponent<PlayerStats>().currentRealm.realmIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ColdLoad_GrottoBootstrapsRigAndRetainsReturnTicket()
        {
            // "Hub tutorial finished". Derived rather than hardcoded: this used to be a
            // literal 12, which silently became "on the last step" the moment a step was added.
            Services.Get<ObjectiveSystem>().SetIndex(Services.Get<ObjectiveSystem>().StepCount);
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>Field<string>(p,"destinationScene")=="Grotto")
                .Interact(PlayerPersistence.Current.gameObject);
            yield return null; yield return new WaitForSeconds(.5f);
            Services.Get<SaveService>().Save();
            Vector3 savedPosition = PlayerPersistence.Current.transform.position;
            foreach (var root in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (root.transform.parent == null && root.scene.name == "DontDestroyOnLoad" && !originalRoots.Contains(root.GetInstanceID())) Object.Destroy(root);
            yield return null;
            SceneTransitionData.ResetAll();
            yield return SceneManager.LoadSceneAsync("Universe");
            yield return WaitForValley();
            yield return null; yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Grotto"));
            AssertPlayableTravelScene();
            Assert.That(Vector3.Distance(PlayerPersistence.Current.transform.position,savedPosition), Is.LessThan(.5f));
            Assert.That(SceneTransitionData.HasPendingReturn, Is.True, "Startup in Universe must not consume the saved Grotto return point.");
            Assert.That(SceneTransitionData.HasPendingDestination, Is.False, "Loading must not leave a destination that overrides the return portal.");
            Assert.That(Services.Get<UIManager>().Root.Q<Label>("ObjectiveCounter").text, Is.EqualTo("WORKSHOP 1 / 4"),
                "A saved Grotto scene must show its local commission, not restart the hub tutorial.");
            yield return new WaitForSecondsRealtime(5.3f);
            Assert.That(Services.Get<UIManager>().Root.Q<VisualElement>("ObjectivePanel").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>Field<bool>(p,"isExitPortal"))
                .Interact(PlayerPersistence.Current.gameObject);
            yield return null; yield return new WaitForSeconds(.8f);
            yield return WaitForValley();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Universe"));
            AssertPlayableTravelScene();
            Assert.That(Services.Get<ObjectiveSystem>().IsComplete, Is.True, "The workshop must not overwrite the completed hub tutorial.");
        }

        [UnityTest]
        public IEnumerator RemoteCrusherFinishesExactlyOnePaidBatchAcrossTravel()
        {
            var save = Services.Get<SaveService>();
            var grid = Services.Get<QiNetwork>();
            var recipe = save.recipeDatabase.allRecipes.Single(r => r.name == "CrushIronOre");
            var source = grid.SourcePosition;
            MachineBehaviour.Spawn(save.allMachines.First(m => m.machineType == MachineType.QiConduit),
                source + Vector3.right * 2, Quaternion.identity);
            var placed = MachineBehaviour.Spawn(save.allMachines.First(m => m.machineType == MachineType.Crusher),
                source + Vector3.right * 4, Quaternion.identity);
            string id = placed.GetComponent<MachineGuid>().Guid;
            var machine = placed.GetComponent<BaseMachine>();
            machine.SetRecipe(recipe);
            save.playerStats.AddQi(1000);
            yield return new WaitForSeconds(.4f);
            Assert.IsTrue(machine.IsPowered);
            machine.RestoreProcessing(recipe, 0, 2);
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None)
                .First(p => Field<string>(p, "destinationScene") == "Grotto").Interact(PlayerPersistence.Current.gameObject);
            yield return null;
            yield return new WaitForSeconds(3f);
            Assert.IsTrue(machine == null);
            Assert.AreEqual("Grotto", SceneManager.GetActiveScene().name);
            save.Save();
            var entry = SaveSystem.LoadGame().machineInventories.Single(e => e.machineGuid == id);
            Assert.AreEqual(recipe.outputs[0].amount, entry.outputItems.Single().count);
            Assert.IsTrue(string.IsNullOrEmpty(entry.processingRecipeId));
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p => p.IsExitPortal)
                .Interact(PlayerPersistence.Current.gameObject);
            yield return null;
            yield return new WaitForSeconds(.6f);
            yield return WaitForValley();
            var returned = MachineGuid.Active.Single(g => g.Guid == id).GetComponent<BaseMachine>();
            Assert.AreEqual(recipe.outputs[0].amount, returned.OutputInventory.TotalCount());
            Assert.IsFalse(returned.IsProcessing);
        }

        [UnityTest]
        public IEnumerator UnloadedFurnaceCreditsOnlyItsOwnCommissionOnce()
        {
            var player = PlayerPersistence.Current;
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None)
                .First(p => Field<string>(p, "destinationScene") == "Grotto").Interact(player.gameObject);
            yield return null;
            yield return new WaitForSeconds(.6f);
            var workshop = Object.FindFirstObjectByType<GrottoWorkshop>();
            workshop.Interact(player.gameObject);
            var save = Services.Get<SaveService>();
            var stats = player.GetComponent<PlayerStats>();
            stats.currentRealm = save.allRealms.First(r => r.realmIndex == 1);
            stats.AddQi(1000);
            var table = Object.FindFirstObjectByType<CraftingStation>().transform.position;
            var furnace = MachineBehaviour.Spawn(save.allMachines.First(m => m.name == "Furnace"),
                table + Vector3.right * 4, Quaternion.identity).GetComponent<BaseMachine>();
            MachineBehaviour.Spawn(save.allMachines.First(m => m.machineType == MachineType.QiConduit),
                table + Vector3.right * 2, Quaternion.identity);
            yield return new WaitForSeconds(.4f);
            Assert.IsTrue(furnace.IsPowered);
            var recipe = furnace.CurrentRecipe;
            var amount = recipe.outputs.Single(o => o.item.MatchesSaveId("iron_ingot")).amount;
            foreach (var row in recipe.inputs) furnace.AddInput(row.item, row.amount);
            int before = ValleyJourney.State.batches;
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p => p.IsExitPortal).Interact(player.gameObject);
            yield return null;
            yield return WaitForValley();
            yield return new WaitForSeconds(recipe.craftingDuration + 1f);
            Assert.AreEqual(amount, WorkshopProgress.State.ingotsProduced);
            Assert.AreEqual(before + 1, ValleyJourney.State.batches);
            save.Save();
            save.Save();
            Assert.AreEqual(amount, SaveSystem.LoadGame().workshop.ingotsProduced);
            Assert.AreEqual(before + 1, ValleyJourney.State.batches);
        }

        [UnityTest]
        public IEnumerator Workshop_CommissionSurvivesTravelAndRewardsOnlyOnce()
        {
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>Field<string>(p,"destinationScene")=="Grotto")
                .Interact(PlayerPersistence.Current.gameObject);
            yield return null; yield return new WaitForSeconds(.6f);
            var workshop = Object.FindFirstObjectByType<GrottoWorkshop>();
            Assert.That(workshop, Is.Not.Null);
            Assert.That(Object.FindFirstObjectByType<BuildModeController>(), Is.Not.Null);
            Assert.That(Object.FindFirstObjectByType<BuildGrid>(), Is.Not.Null);
            var table = Object.FindFirstObjectByType<CraftingStation>();
            Assert.That(Vector3.Distance(Services.Get<QiNetwork>().SourcePosition,table.transform.position), Is.LessThan(.1f));
            var inventory = PlayerPersistence.Current.GetComponent<PlayerInventory>();
            var save = Services.Get<SaveService>();
            var iron = save.allItems.First(i=>i.name=="IronOre");
            var copper = save.allItems.First(i=>i.name=="CopperOre");
            workshop.Interact(PlayerPersistence.Current.gameObject);
            int supply = inventory.GetItems()[iron];
            workshop.Interact(PlayerPersistence.Current.gameObject);
            Assert.That(inventory.GetItems()[iron], Is.EqualTo(supply), "The starter kit cannot be farmed by repeated interaction.");
            Assert.That(supply, Is.EqualTo(80));

            var furnaceData = save.allMachines.First(m=>m.name=="Furnace");
            var conduitData = save.allMachines.First(m=>m.machineType==MachineType.QiConduit);
            var furnaceObject = MachineBehaviour.Spawn(furnaceData,table.transform.position+new Vector3(4,0,0),Quaternion.identity);
            var conduitObject = MachineBehaviour.Spawn(conduitData,table.transform.position+new Vector3(2,0,0),Quaternion.identity);
            var furnace=furnaceObject.GetComponent<BaseMachine>();
            var stats=PlayerPersistence.Current.GetComponent<PlayerStats>();
            stats.currentRealm=save.allRealms.First(r=>r.realmIndex==1);stats.AddQi(1000);
            foreach(var input in furnace.CurrentRecipe.inputs) furnace.AddInput(input.item,input.amount*3);
            float deadline=Time.time+22;
            while(WorkshopProgress.State.ingotsProduced<3 && Time.time<deadline) yield return null;
            Assert.That(WorkshopProgress.State.ingotsProduced, Is.EqualTo(3), "Actual furnace output must advance the local commission.");
            var pill=save.recipeDatabase.allRecipes.First(r=>r.name=="RefineIronMarrowPill");
            foreach(var input in pill.inputs) inventory.AddItem(input.item,input.amount);
            table.Interact(PlayerPersistence.Current.gameObject);
            var crafting=Field<CraftingDataSource>(Services.Get<UIManager>().GetComponent<CraftingController>(),"craftingData");
            crafting.SelectRecipe(pill);
            Click(Services.Get<UIManager>().Root.Q<Button>("CraftBtn"));
            yield return new WaitForSeconds(pill.craftingDuration+.3f);
            Assert.That(WorkshopProgress.State.pillCrafted, Is.True);
            Services.Get<GameStateMachine>().CloseAllPanels();
            workshop.Interact(PlayerPersistence.Current.gameObject);
            Assert.That(inventory.GetItems()[copper], Is.EqualTo(24));
            workshop.Interact(PlayerPersistence.Current.gameObject);
            Assert.That(inventory.GetItems()[copper], Is.EqualTo(24));
            save.Save();
            Assert.That(SaveSystem.LoadGame().workshop.rewardClaimed, Is.True);
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>Field<bool>(p,"isExitPortal")).Interact(PlayerPersistence.Current.gameObject);
            yield return null;yield return new WaitForSeconds(.6f);
            Assert.That(WorkshopProgress.State.rewardClaimed, Is.True);
            yield return WaitForValley();
            save.NewGame();yield return null;yield return new WaitForSeconds(.6f);
            yield return WaitForValley();
            Assert.That(WorkshopProgress.State.suppliesClaimed, Is.False);
            Assert.That(WorkshopProgress.State.rewardClaimed, Is.False);
        }

        [UnityTest]
        public IEnumerator StorageScreen_DepositAndTakeAllConserveItems()
        {
            var save=Services.Get<SaveService>();
            var iron=save.allItems.First(i=>i.name=="IronOre");
            var copper=save.allItems.First(i=>i.name=="CopperOre");
            var inventory=PlayerPersistence.Current.GetComponent<PlayerInventory>();
            inventory.AddItem(iron,137);
            var data=save.allMachines.First(m=>m.machineType==MachineType.Storage);
            var chestObject=MachineBehaviour.Spawn(data,PlayerPersistence.Current.transform.position+Vector3.right*4,Quaternion.identity);
            var chest=chestObject.GetComponent<StorageContainer>();
            chest.Slots.TryAdd(copper,4);
            Assert.That(Services.Get<UIManager>().GetComponent<StorageScreenController>(),Is.Not.Null);
            chest.Interact(PlayerPersistence.Current.gameObject);
            yield return null;
            var root=Services.Get<UIManager>().Root;
            Assert.That(root.Q<VisualElement>("StoragePanel").style.display.value,Is.EqualTo(DisplayStyle.Flex));
            var deposit=root.Q<Button>("StorageDepositAll");
            deposit.Focus();
            using(var evt=NavigationSubmitEvent.GetPooled()){evt.target=deposit;deposit.SendEvent(evt);}
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(inventory.HasItem(iron),Is.False);
            Assert.That(chest.Slots.Items[iron],Is.EqualTo(137));
            var take=root.Q<Button>("StorageTakeAll");
            take.Focus();
            using(var evt=NavigationSubmitEvent.GetPooled()){evt.target=take;take.SendEvent(evt);}
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(chest.StoredCount,Is.Zero);
            Assert.That(inventory.GetItems()[iron],Is.EqualTo(137));
            Assert.That(inventory.GetItems()[copper],Is.EqualTo(4));
            Services.Get<GameStateMachine>().CloseAllPanels();
            Assert.That(root.Q<VisualElement>("StoragePanel").style.display.value,Is.EqualTo(DisplayStyle.None));
            chest.Interact(PlayerPersistence.Current.gameObject);
            yield return null;
            Object.Destroy(chestObject);
            yield return null;
            yield return null;
            Assert.That(root.Q<VisualElement>("StoragePanel").style.display.value,Is.EqualTo(DisplayStyle.None),"Removing the open chest must release the storage screen.");
        }

        [UnityTest]
        public IEnumerator GrottoExit_RecoversMissingReturnTicket()
        {
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>Field<string>(p,"destinationScene")=="Grotto")
                .Interact(PlayerPersistence.Current.gameObject);
            yield return null;yield return new WaitForSeconds(.5f);
            SceneTransitionData.ClearReturn();
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p=>Field<bool>(p,"isExitPortal")).Interact(PlayerPersistence.Current.gameObject);
            yield return null;yield return new WaitForSeconds(.8f);
            yield return WaitForValley();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Universe"));
            AssertPlayableTravelScene();
        }

        [UnityTest]
        public IEnumerator GeneratedRealms_HaveDryConnectedTrailsWaterAndWorkingEnemies()
        {
            var biomes = new[] { BiomeType.StoneMountain, BiomeType.Plains, BiomeType.SpiritForest,
                BiomeType.BarrenWastes, BiomeType.CelestialPeak };
              var seeds = new[] { 438516744, 1729, 91237, 654321, 7331 };
              Mesh[] previousGrassMeshes = System.Array.Empty<Mesh>();
            for (int b = 0; b < biomes.Length; b++)
            {
                SceneTransitionData.CaptureBeforeTransition();
                SceneTransitionData.SetReturn("Universe", new Vector3(346, 1, 260), 0);
                SceneTransitionData.SetRealm(biomes[b], seeds[b]);
                yield return SceneManager.LoadSceneAsync("MinorRealm");
                  yield return new WaitForSeconds(.5f);
                  string context = biomes[b] + " seed=" + seeds[b];
                  Assert.That(previousGrassMeshes.All(m => m == null), Is.True, context + " previous realm must release grass meshes");
                var generator = Object.FindFirstObjectByType<MinorRealmGenerator>();
                var terrain = generator.GetComponentInChildren<Terrain>();
                var data = terrain.terrainData;
                  var player = PlayerPersistence.Current;
                  var meadow = terrain.GetComponent<PainterlyMeadow>();
                  Assert.That(meadow, Is.Not.Null, context + " streamed ground cover");
                  var grass = meadow.GetComponentsInChildren<MeshFilter>();
                  Assert.That(grass.Length, Is.GreaterThan(0).And.LessThan(230), context + " bounded meadow chunks");
                  Assert.That(grass.All(g => g.GetComponent<Collider>() == null), Is.True, context + " grass must not block traversal");
                  previousGrassMeshes = grass.Select(g => g.sharedMesh).ToArray();
                  // Crash sites: nothing to mine, only wreckage to search.
                  Assert.That(generator.GetComponentsInChildren<OreVein>(), Is.Empty, context + " minor realms have no veins");
                  var caches = generator.GetComponentsInChildren<LootCache>();
                  Assert.That(caches.Length, Is.GreaterThan(0), context + " crash-site caches");
                  foreach (var cache in caches)
                  {
                      float ground = terrain.SampleHeight(cache.transform.position) + terrain.transform.position.y;
                      Assert.That(Mathf.Abs(cache.transform.position.y - ground), Is.LessThan(1.5f), context + " cache grounded");
                      Assert.That(cache.UniqueId, Does.StartWith("realm_" + seeds[b] + "_cache_"), context);
                  }
                  Assert.That(player.GetComponent<PlayerLocomotion>().IsGrounded(), Is.True, context);
                Assert.That(new Vector2(player.transform.position.x, player.transform.position.z).magnitude, Is.LessThan(2), context);
                foreach (var p in generator.Trails.Points)
                {
                    float slope = data.GetSteepness((p.x - terrain.transform.position.x) / data.size.x,
                        (p.z - terrain.transform.position.z) / data.size.z);
                    Assert.That(slope, Is.LessThan(40f), context + " trail=" + p);
                }
                var targets = generator.Trails.Landmarks.Concat(new[] { generator.Trails.Exit });
                foreach (var target in targets)
                {
                    var ground = new Vector3(target.x, terrain.SampleHeight(new Vector3(target.x, 0, target.y)), target.y);
                    Assert.That(UnityEngine.AI.NavMesh.SamplePosition(ground, out var hit, 5f, UnityEngine.AI.NavMesh.AllAreas), Is.True, context);
                    var path = new UnityEngine.AI.NavMeshPath();
                    UnityEngine.AI.NavMesh.CalculatePath(player.transform.position, hit.position, UnityEngine.AI.NavMesh.AllAreas, path);
                    Assert.That(path.status, Is.EqualTo(UnityEngine.AI.NavMeshPathStatus.PathComplete), context + " destination=" + target);
                }
                var water = generator.GetComponentsInChildren<Renderer>().Where(r => r.gameObject.layer == 4).ToArray();
                Assert.That(water.Length, Is.GreaterThan(0), context);
                foreach (var renderer in water)
                {
                    Assert.That(renderer.bounds.size.x, Is.LessThanOrEqualTo(data.size.x + 1), context + " water must fit the realm");
                    Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo("Cultivation/Style/RealmWater"), context);
                }
                var enemies = Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
                Assert.That(enemies.Length, Is.GreaterThan(0), context);
                foreach (var enemy in enemies)
                {
                    var agent = enemy.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    Assert.That(agent.enabled && agent.isOnNavMesh, Is.True, context + " enemy=" + enemy.name);
                }
            }
        }

        [UnityTest]
        public IEnumerator CrashSite_CacheGivesLootAndManualOnceAndBuildingIsRefused()
        {
            var player = PlayerPersistence.Current;
            var inventory = player.GetComponent<PlayerInventory>();
            RecipeUnlocks.Restore(null);
            SceneTransitionData.CaptureBeforeTransition();
            SceneTransitionData.SetReturn("Universe", player.transform.position, 0);
            SceneTransitionData.SetRealm(BiomeType.StoneMountain, 438516744);
            yield return SceneManager.LoadSceneAsync("MinorRealm");
            yield return new WaitForSeconds(.5f);
            Assert.That(SceneTransitionData.IsMinorRealm, Is.True);

            var camera = Object.FindFirstObjectByType<CameraSystem>();
            typeof(CameraSystem).GetMethod("SetBuildMode", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(camera, new object[] { true });
            Assert.That((bool)typeof(CameraSystem).GetField("_isBuildMode", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(camera), Is.False, "Build mode must stay closed in a crash site.");

            var caches = Object.FindObjectsByType<LootCache>(FindObjectsSortMode.None);
            var cache = caches.FirstOrDefault(c => c.Manual != null) ?? caches.First();
            int Total() => inventory.GetItems().Values.Sum();
            int before = Total();
            var lid = cache.transform.Find("Lid");
            Assert.IsTrue(lid.gameObject.activeSelf);
            int loot = cache.Contents.Sum(c => c.amount);
            cache.Interact(player.gameObject);
            Assert.That(cache.IsOpened, Is.True);
            Assert.IsFalse(lid.gameObject.activeSelf);
            Assert.IsTrue(cache.transform.Find("Body").gameObject.activeSelf);
            Assert.That(Total(), Is.EqualTo(before + loot), "Every item in the cache goes to the bag.");
            if (cache.Manual != null) Assert.That(RecipeUnlocks.IsFound(cache.Manual.RecipeId), Is.True);
            cache.Interact(player.gameObject);
            Assert.That(Total(), Is.EqualTo(before + loot), "An opened cache gives nothing twice.");

            var save = Services.Get<SaveService>();
            save.Save();
            RecipeUnlocks.Restore(null);
            save.Load(); yield return null;
            if (cache.Manual != null)
                Assert.That(RecipeUnlocks.IsFound(cache.Manual.RecipeId), Is.True, "Found manuals survive a reload.");
            SceneTransitionData.IsMinorRealm = false;
            RecipeUnlocks.Restore(null);
        }

        [UnityTest]
        public IEnumerator MountainArrival_AvoidsCliffEdge()
        {
            var player = PlayerPersistence.Current;
            SceneTransitionData.CaptureBeforeTransition();
            SceneTransitionData.SetReturn("Universe", player.transform.position, 0);
            SceneTransitionData.SetRealm(BiomeType.StoneMountain, 438516744);
            yield return SceneManager.LoadSceneAsync("MinorRealm");
            yield return new WaitForSeconds(1f);
            Vector3 arrival = player.transform.position;
            Assert.That(player.GetComponent<PlayerLocomotion>().IsGrounded(), Is.True);
            Assert.That(Vector3.Distance(arrival, SceneTransitionData.DestinationPosition), Is.LessThan(2),
                "Arrival must settle near the chosen spawn, not slide off a cliff.");
            yield return new WaitForSeconds(2.5f);
            Assert.That(Vector3.Distance(player.transform.position, arrival), Is.LessThan(.2f));
        }

        [UnityTest]
        public IEnumerator RealmPortalEntry_CompletesObjectiveAcrossReturn()
        {
            var player = PlayerPersistence.Current;
            int total = Services.Get<ObjectiveSystem>().StepCount;
            Services.Get<ObjectiveSystem>().SetIndex(total - 1);
            Object.FindFirstObjectByType<RealmPortal>().Interact(player.gameObject);
            yield return null; yield return new WaitForSeconds(1);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("MinorRealm"));
            var departure = SaveSystem.LoadGame().objectiveProgress;
            Assert.That(departure.Count, Is.EqualTo(total));
            Assert.That(departure[total - 1].count, Is.GreaterThan(0),
                "The realm-entry objective must be included in the departure save before its scene-local listener is unloaded.");
            yield return new WaitForSecondsRealtime(5.2f);
            Assert.That(Services.Get<UIManager>().Root.Q<VisualElement>("ObjectivePanel").style.display.value, Is.EqualTo(DisplayStyle.None));
            Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p => p.IsExitPortal).Interact(player.gameObject);
            yield return null; yield return new WaitForSeconds(.8f);
            yield return WaitForValley();
            Assert.That(Services.Get<ObjectiveSystem>().IsComplete, Is.True);
        }

        [UnityTest]
        public IEnumerator Inventory_FirstOpenAndReopenShowAllItemsWithoutTabClick()
        {
            var inventory = PlayerPersistence.Current.GetComponent<PlayerInventory>();
            var iron = Services.Get<SaveService>().allItems.First(i => i.name == "IronOre");
            var herb = Services.Get<SaveService>().allItems.First(i => i.name == "SpiritHerb");
            inventory.AddItem(iron, 3);
            Services.Get<GameStateMachine>().OpenPanel("Inventory");
            var root = Services.Get<UIManager>().Root;
            var grid = root.Q<ScrollView>("InventoryGrid");
            Assert.That(grid.Query<VisualElement>(className: "shelf-slot").ToList().Count, Is.EqualTo(1));
            Assert.That(grid.Query<Label>().ToList().Any(l => l.text == "x3"), Is.True);
            Click(root.Q<Button>("TabPills"));
            Assert.That(grid.Q<Label>("InventoryEmptyState"), Is.Not.Null);
            Services.Get<GameStateMachine>().CloseAllPanels();
            inventory.AddItem(herb, 2);
            Services.Get<GameStateMachine>().OpenPanel("Inventory");
            Assert.That(grid.Query<VisualElement>(className: "shelf-slot").ToList().Count, Is.EqualTo(2));
            var slot = grid.Query<VisualElement>(className: "shelf-slot").ToList().First(s => s.userData == iron);
            Click(slot);
            inventory.RemoveItem(iron, 3);
            Assert.That(grid.Query<VisualElement>(className: "shelf-slot").ToList().Count, Is.EqualTo(1));
            Assert.That(root.Q<VisualElement>("ItemDetailPanel").style.display.value, Is.EqualTo(DisplayStyle.None));
            yield return null;
        }

        [UnityTest]
        public IEnumerator RecipeBook_OnePagePerProductTracesChainsAndOpensFromInventory()
        {
            var inventory = PlayerPersistence.Current.GetComponent<PlayerInventory>();
            var db = Services.Get<SaveService>().recipeDatabase;
            var crush = db.allRecipes.First(r => r.name == "CrushIronOre");
            var smelt = db.allRecipes.First(r => r.name == "SmeltIron");
            var press = db.allRecipes.First(r => r.name == "PressIronMarrowPill");
            var refine = db.allRecipes.First(r => r.name == "RefineIronMarrowPill");
            var root = Services.Get<UIManager>().Root;
            var state = Services.Get<GameStateMachine>();
            void Submit(Button button)
            {
                button.Focus();
                using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = button; button.SendEvent(evt); }
            }
            var list = root.Q<ScrollView>("BookRecipes");
            var detail = root.Q<ScrollView>("BookDetail");
            List<VisualElement> Entries() => list.Query<VisualElement>(className: "recipe-book-entry").ToList();
            List<VisualElement> Methods() => detail.Query<VisualElement>("BookMethod").ToList();
            string Title() => detail.Q<Label>("BookDetailTitle").text;

            state.OpenPanel("Inventory");
            Submit(root.Q<Button>("TabRecipes"));
            yield return null;
            var panel = root.Q<VisualElement>("RecipeBookPanel");
            Assert.That(state.IsPanelOpen(RecipeBookController.PanelId), Is.True, "The inventory's recipe tab opens the recipe book.");
            Assert.That(state.IsPanelOpen("Inventory"), Is.False);
            Assert.That(panel.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(panel.worldBound.yMin, Is.GreaterThanOrEqualTo(root.worldBound.yMin));
            Assert.That(panel.worldBound.yMax, Is.LessThanOrEqualTo(root.worldBound.yMax), "The open book must fit on screen.");
            var playable = db.allRecipes.Where(r => r != null && r.IsValid && !r.hideFromPlayerMenu).Distinct().ToList();
            Assert.That(Entries().Count, Is.EqualTo(playable.SelectMany(r => r.outputs).Select(o => o.item).Distinct().Count()),
                "One entry per product, however many recipes make it.");
            Assert.That(Entries().Select(e => e.userData).Distinct().Count(), Is.EqualTo(Entries().Count));

            // A pill made two ways is one page that says where each way is crafted.
            var marrow = press.outputs[0].item;
            Assert.That(refine.outputs.Any(o => o.item == marrow), Is.True);
            Submit((Button)Entries().Single(e => e.userData == marrow));
            Assert.That(Title(), Is.EqualTo(marrow.DisplayName));
            Assert.That(Methods().Select(m => m.userData), Is.EquivalentTo(new object[] { press, refine }));
            var stations = detail.Query<Label>("BookStation").ToList().Select(l => l.text).ToList();
            Assert.That(stations, Does.Contain("PILL PRESS").And.Contain("ALCHEMY TABLE"));

            var ingot = smelt.outputs[0].item;
            var search = root.Q<TextField>("BookSearch");
            search.value = ingot.DisplayName;
            var entry = Entries().First(e => e.userData == ingot);
            Submit((Button)entry);
            var ingredient = smelt.inputs[0].item;
            inventory.AddItem(ingredient, (int)smelt.TotalRequired(ingredient) * 3);
            Assert.That(Methods().First(m => m.userData == smelt).Q<Label>("BookAvailability").text, Does.Contain("Ingredients for 3 batches"));
            Assert.That(Entries().First(e => e.userData == ingot), Is.SameAs(entry),
                "Inventory changes must update counts without rebuilding the index under the pointer.");

            // An ingredient is a page of its own; Back returns to where you were.
            Submit(Methods().First(m => m.userData == smelt).Query<Button>("BookIngredient").ToList().First(b => b.userData == ingredient));
            Assert.That(Title(), Is.EqualTo(ingredient.DisplayName));
            Assert.That(Methods().Any(m => m.userData == crush), Is.True);
            Submit(root.Q<Button>("BookBack"));
            Assert.That(Title(), Is.EqualTo(ingot.DisplayName));
            Assert.That(search.value, Is.EqualTo(ingot.DisplayName));

            // "Used to make" walks forward again, even when the index had been widened.
            Submit(Methods().First(m => m.userData == smelt).Query<Button>("BookIngredient").ToList().First(b => b.userData == ingredient));
            Submit(detail.Query<Button>("BookUsedIn").ToList().First(b => b.userData == ingot));
            Assert.That(Title(), Is.EqualTo(ingot.DisplayName));
            Assert.That(Entries().Single(e => e.ClassListContains("recipe-book-entry--selected")).userData, Is.SameAs(ingot));

            search.value = "no-such-recipe-qa";
            Assert.That(list.Query<Label>().ToList().Any(l => l.text.Contains("No matching recipes")), Is.True);
            state.CloseAllPanels();
            Assert.That(panel.style.display.value, Is.EqualTo(DisplayStyle.None));

            // An item's "Related recipes" opens the book at that item's page.
            state.OpenPanel("Inventory");
            var grid = root.Q<ScrollView>("InventoryGrid");
            Click(grid.Query<VisualElement>(className: "shelf-slot").ToList().First(s => s.userData == ingredient));
            Submit(root.Q<Button>("DetailRecipesBtn"));
            Assert.That(state.IsPanelOpen(RecipeBookController.PanelId), Is.True);
            Assert.That(Title(), Is.EqualTo(ingredient.DisplayName));
            yield return null;
            Assert.That(list.worldBound.yMax, Is.LessThanOrEqualTo(panel.worldBound.yMax));
            state.CloseAllPanels();
        }

        [UnityTest]
        public IEnumerator Alchemy_ButtonReenablesAfterCraftAndRefreshesQiAndReopening()
        {
            var player = PlayerPersistence.Current;
            var stats = player.GetComponent<PlayerStats>();
            var inventory = player.GetComponent<PlayerInventory>();
            var ui = Services.Get<UIManager>();
            var data = Field<CraftingDataSource>(ui.GetComponent<CraftingController>(), "craftingData");
            Object.FindFirstObjectByType<CraftingStation>().Interact(player.gameObject);
            Assert.That(data.Recipes.Count, Is.GreaterThan(0));
            var recipe = data.Recipes.First(r => r.Recipe.qiCost > 0 && r.Recipe.successRate >= 1).Recipe;
            foreach (var input in recipe.inputs) inventory.AddItem(input.item, input.amount * 4);
            stats.AddQi(stats.MaxQi);
            data.SelectRecipe(recipe);
            var button = ui.Root.Q<Button>("CraftBtn");
            Assert.That(button.enabledSelf, Is.True);
            int before = inventory.GetItems().TryGetValue(recipe.outputs[0].item, out int n) ? n : 0;
            Click(button);
            Assert.That(data.IsCrafting, Is.True);
            yield return new WaitForSeconds(recipe.craftingDuration + .3f);
            Assert.That(data.IsCrafting, Is.False);
            Assert.That(button.enabledSelf, Is.True, "A completed craft must allow the next craft without another click/selection.");
            Assert.That(inventory.GetItems()[recipe.outputs[0].item], Is.EqualTo(before + recipe.outputs[0].amount));
            stats.AddQi(-stats.MaxQi);
            Assert.That(button.enabledSelf, Is.False);
            stats.AddQi(stats.MaxQi);
            Assert.That(button.enabledSelf, Is.True, "Qi changes must refresh availability.");
            Services.Get<GameStateMachine>().CloseAllPanels();
            stats.AddQi(-stats.MaxQi);
            Object.FindFirstObjectByType<CraftingStation>().Interact(player.gameObject);
            Assert.That(data.SelectedRecipe, Is.SameAs(recipe));
            Assert.That(button.enabledSelf, Is.False, "Reopening must refresh the retained selection.");
            stats.AddQi(stats.MaxQi);
            Services.Get<SaveService>().Save();
            Click(button);
            Services.Get<SaveService>().Load();
            yield return new WaitForSeconds(recipe.craftingDuration + .3f);
            Assert.That(data.IsCrafting, Is.False);
            Assert.That(inventory.GetItems()[recipe.outputs[0].item], Is.EqualTo(before + recipe.outputs[0].amount),
                "Loading must cancel an old craft, not deliver its output into the restored inventory.");
        }

        [UnityTest]
        public IEnumerator SaveCycleRestoresInactiveEssencesAndTimedSpawners()
        {
            var save = Services.Get<SaveService>();
            var permanent = GameObject.CreatePrimitive(PrimitiveType.Cube).AddComponent<SpiritEssence>();
            var timed = GameObject.CreatePrimitive(PrimitiveType.Cube).AddComponent<EssenceSpawner>();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            string key = System.Guid.NewGuid().ToString("N");
            typeof(SpiritEssence).GetField("uniqueId", flags).SetValue(permanent, key);
            typeof(EssenceSpawner).GetField("uniqueId", flags).SetValue(timed, key + "-timed");
            try
            {
                save.Save();
                long now = System.DateTime.UtcNow.Ticks;
                permanent.Restore(true);
                timed.Restore(now);
                Assert.IsFalse(permanent.gameObject.activeSelf);
                Assert.IsFalse(timed.GetComponent<Collider>().enabled);
                save.Load();
                Assert.IsTrue(permanent.gameObject.activeSelf);
                Assert.IsTrue(timed.GetComponent<Collider>().enabled);

                permanent.Restore(true);
                timed.Restore(now);
                save.Save();
                permanent.Restore(false);
                timed.Restore(0L);
                save.Load();
                Assert.IsFalse(permanent.gameObject.activeSelf);
                Assert.IsFalse(timed.GetComponent<Collider>().enabled);
                Assert.AreEqual(now, timed.Capture());
            }
            finally
            {
                Object.Destroy(permanent.gameObject);
                Object.Destroy(timed.gameObject);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Load_RestoresGatheredPickupAndClosesPreviouslyOpenedGate()
        {
            var player = PlayerPersistence.Current;
            var pickup = Object.FindObjectsByType<ItemPickup>(FindObjectsSortMode.None).First(p => p.IsAvailable);
            var gate = Object.FindFirstObjectByType<RealmGate>();
            Services.Get<SaveService>().Save();
            pickup.Interact(player.gameObject);
            Assert.That(pickup.IsAvailable, Is.False);
            var stats = player.GetComponent<PlayerStats>();
            stats.currentRealm = Services.Get<SaveService>().allRealms.First(r => r.realmIndex == 1);
            gate.Interact(player.gameObject);
            yield return new WaitForSeconds(2);
            Assert.That(gate.IsOpen, Is.True);
            Services.Get<SaveService>().Load();
            yield return null;
            Assert.That(pickup.IsAvailable, Is.True);
            Assert.That(player.GetComponent<PlayerInventory>().GetItems(), Is.Empty);
            Assert.That(gate.IsOpen, Is.False);
            var barrier = Field<GameObject>(gate, "barrier");
            Assert.That(barrier.GetComponentsInChildren<Collider>().Any(c => c.enabled), Is.True);
            Assert.That(barrier.GetComponentsInChildren<Renderer>().Any(r => r.enabled), Is.True);
            pickup.Interact(player.gameObject);
            Services.Get<SaveService>().Save();
            Services.Get<SaveService>().Load();
            Assert.That(pickup.IsAvailable, Is.False, "Loading a cooldown must not respawn the pickup early.");
        }

        [UnityTest]
        public IEnumerator Tutorial_OutOfOrderEvidenceAndPartialProgressSurviveLoad()
        {
            var objectives = Services.Get<ObjectiveSystem>();
            var original = objectives.Sequence;
            var sequence = ScriptableObject.CreateInstance<ObjectiveSequence>();
            var recipe = ScriptableObject.CreateInstance<RecipeData>();
            try
            {
                var iron = Services.Get<SaveService>().allItems.First(i => i.name == "IronOre");
                var pill = Services.Get<SaveService>().allItems.OfType<PillData>().First();
                var wrongPill = Services.Get<SaveService>().allItems.OfType<PillData>().First(p => p != pill);
                var realm = Services.Get<SaveService>().allRealms.First(r => r.realmIndex == 1);
                sequence.steps = new List<ObjectiveStep> {
                    new() { id="test-mine", title="Mine", condition=ObjectiveConditionType.HaveItems, item=iron, amount=3 },
                    new() { id="test-produce", title="Produce", condition=ObjectiveConditionType.MachineProduced, item=iron, amount=2 },
                    new() { id="test-pill", title="Pill", condition=ObjectiveConditionType.PillConsumed, item=pill },
                    new() { id="test-realm", title="Realm", condition=ObjectiveConditionType.Breakthrough, realm=realm } };
                typeof(ObjectiveSystem).GetField("sequence", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(objectives, sequence);
                objectives.SetIndex(0);
                var player = PlayerPersistence.Current;
                player.GetComponent<PlayerStats>().currentRealm = realm;
                RealmBreakthroughEvent.Publish(true, realm.realmName);
                PillConsumedEvent.Publish(wrongPill);
                Assert.That(objectives.CurrentIndex, Is.Zero, "A later realm must not pretend earlier work was done.");
                recipe.outputs = new List<RecipeIngredient> { new() { item=iron, amount=1 } };
                MachineProcessingCompletedEvent.Publish(player, recipe);
                player.GetComponent<PlayerInventory>().AddItem(iron, 3);
                Assert.That(objectives.CurrentIndex, Is.EqualTo(1));
                Assert.That(objectives.CurrentProgress, Is.EqualTo(1));
                Services.Get<SaveService>().Save();
                Services.Get<SaveService>().Load();
                Assert.That(objectives.CurrentIndex, Is.EqualTo(1));
                Assert.That(objectives.CurrentProgress, Is.EqualTo(1));
                MachineProcessingCompletedEvent.Publish(player, recipe);
                Assert.That(objectives.CurrentIndex, Is.EqualTo(2), "The wrong pill must not count.");
                PillConsumedEvent.Publish(pill);
                Assert.That(objectives.IsComplete, Is.True, "The earlier breakthrough evidence must still count.");
                yield return null;
            }
            finally
            {
                typeof(ObjectiveSystem).GetField("sequence", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(objectives, original);
                Object.Destroy(sequence); Object.Destroy(recipe);
            }
        }

        [UnityTest]
        public IEnumerator PillEffectsAndToleranceSurviveGrottoPortalRoundTripAndLoad()
        {
            var player = PlayerPersistence.Current;
            var pill = Services.Get<SaveService>().allItems.OfType<PillData>().First(p => p.UsesTolerance && p.damageBoost > 0 && p.buffDuration > 20);
            var inventory = player.GetComponent<PlayerInventory>();
            inventory.AddItem(pill, 1);
            inventory.UsePill(pill);
            float multiplier = CultivationBuffs.DamageMultiplier;
            Assert.That(multiplier, Is.GreaterThan(1));
            Services.Get<SaveService>().Save();
            Services.Get<PillBuffSystem>().ResetSession();
            Services.Get<SaveService>().Load();
            Assert.That(CultivationBuffs.DamageMultiplier, Is.EqualTo(multiplier).Within(.001));
            Assert.That(Services.Get<PillBuffSystem>().UseCount(pill), Is.EqualTo(1));
            var entrance = Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p => Field<string>(p, "destinationScene") == "Grotto");
            entrance.Interact(player.gameObject);
            yield return null; yield return new WaitForSeconds(.6f);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Grotto"));
            Assert.That(PlayerPersistence.Current, Is.SameAs(player));
            Assert.That(CultivationBuffs.DamageMultiplier, Is.EqualTo(multiplier).Within(.001));
            var exit = Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p => Field<bool>(p, "isExitPortal"));
            exit.Interact(player.gameObject);
            yield return null; yield return new WaitForSeconds(.6f);
            yield return WaitForValley();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Universe"));
            Assert.That(CultivationBuffs.DamageMultiplier, Is.EqualTo(multiplier).Within(.001));
            Assert.That(Services.Get<PillBuffSystem>().UseCount(pill), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator NewGameButton_Twice_ResetsPlayerTutorialAndLiveUI()
        {
            var initial = PlayerPersistence.Current.GetComponent<PlayerStats>();
            var startingRealm = initial.currentRealm;
            double startingQi = initial.currentQi;
            Assert.That(startingRealm.realmIndex, Is.Zero);
            var ui = Services.Get<UIManager>();
            var hud = Field<HUDDataSource>(ui.GetComponent<HUDController>(), "hudData");
            var inventoryData = Field<InventoryDataSource>(ui.GetComponent<InventoryController>(), "inventoryData");
            var craftingData = Field<CraftingDataSource>(ui.GetComponent<CraftingController>(), "craftingData");
            var item = Services.Get<SaveService>().allItems.First(i => i != null && i.name == "IronOre");

            for (int round = 0; round < 2; round++)
            {
                var old = PlayerPersistence.Current.GetComponent<PlayerStats>();
                old.currentRealm = Services.Get<SaveService>().allRealms.First(r => r != null && r.realmIndex > 0);
                old.currentQi = 42;
                old.GetComponent<PlayerInventory>().AddItem(item, 37);
                RealmChangedEvent.Publish(old.RealmName, old.SubStage);
                QiChangedEvent.Publish(old.currentQi, old.MaxQi);
                Assert.That(hud.RealmName, Is.EqualTo(old.RealmName));
                Assert.That(inventoryData.Items.Any(i => i.Item == item && i.Quantity == 37), Is.True);
                Services.Get<SaveService>().Save();
                CraftingStartedEvent.Publish(Services.Get<SaveService>().recipeDatabase.allRecipes.First(r => r != null));
                Assert.That(craftingData.IsCrafting, Is.True);
                old.ToggleMeditation();
                Services.Get<GameStateMachine>().Pause();

                var button = ui.Root.Q<Button>("NewGameBtn");
                Assert.That(button, Is.Not.Null);
                using (var click = ClickEvent.GetPooled())
                {
                    click.target = button;
                    button.SendEvent(click);
                }
                yield return null;
                yield return null;
                yield return new WaitForSecondsRealtime(.7f);
                yield return WaitForValley();

                var player = PlayerPersistence.Current.GetComponent<PlayerStats>();
                Assert.That(old == null, Is.True, "Old player must be destroyed after the transition.");
                Assert.That(Object.FindObjectsByType<PlayerStats>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(Services.Get<UIManager>(), Is.SameAs(ui), "The surviving UI must remain functional.");
                Assert.That(Object.FindObjectsByType<UIManager>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(player.currentRealm, Is.SameAs(startingRealm));
                // Mortal regenerates now, so allow a moment of regen between the two readings.
                Assert.That(player.currentQi, Is.EqualTo(startingQi).Within(player.PassiveQiRate * 1.5 + .01));
                Assert.That(player.GetComponent<PlayerInventory>().GetItems(), Is.Empty);
                Assert.That(Services.Get<SaveService>().playerStats, Is.SameAs(player));
                Assert.That(hud.RealmName, Is.EqualTo(startingRealm.realmName));
                Assert.That(inventoryData.Inventory, Is.SameAs(player.GetComponent<PlayerInventory>()));
                Assert.That(inventoryData.Items, Is.Empty);
                Assert.That(craftingData.IsCrafting, Is.False, "Restart must clear interrupted hand-crafting UI state.");
                Assert.That(Services.Get<ObjectiveSystem>().CurrentIndex, Is.Zero, "Old realm must not skip the fresh tutorial.");
                Assert.That(Services.Get<GameStateMachine>().IsPaused, Is.False);
                Assert.That(player.isMeditating, Is.False);
                Assert.That(ui.Root.Q<VisualElement>("FactoryDashboardPanel").style.display.value, Is.EqualTo(DisplayStyle.None));
                Assert.That(Time.timeScale, Is.EqualTo(1));
                Assert.That(File.Exists(savePath), Is.False, "Old progress must not be autosaved back during restart.");

                player.AddQi(3);
                Assert.That(hud.QiLabel, Does.Contain($"{player.currentQi:F0}/{player.MaxQi:F0}"));
                player.GetComponent<PlayerInventory>().AddItem(item, 1);
                Assert.That(inventoryData.Items.Single(i => i.Item == item).Quantity, Is.EqualTo(1));
                var recipe = Services.Get<SaveService>().recipeDatabase.allRecipes.First(r => r != null);
                CraftingStartedEvent.Publish(recipe);
                Assert.That(craftingData.IsCrafting, Is.True, "Duplicate UI teardown must not unsubscribe crafting.");
                CraftingFailedEvent.Publish(recipe);
                player.GetComponent<PlayerInventory>().RemoveItem(item, 1);
            }

            var persistentPlayer = PlayerPersistence.Current;
            Services.Get<ObjectiveSystem>().SetIndex(4);
            Services.Get<SaveService>().Save();
            CraftingStartedEvent.Publish(Services.Get<SaveService>().recipeDatabase.allRecipes.First(r => r != null));
            yield return SceneManager.LoadSceneAsync("Universe");
            yield return WaitForValley();
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(PlayerPersistence.Current, Is.SameAs(persistentPlayer));
            Assert.That(craftingData.IsCrafting, Is.False, "Scene travel must clear interrupted hand-crafting UI state.");
            Assert.That(Services.Get<ObjectiveSystem>().CurrentIndex, Is.EqualTo(4), "Ordinary scene travel must retain tutorial progress.");
            Assert.That(Services.Get<CraftingSystem>().playerInventory, Is.SameAs(persistentPlayer.GetComponent<PlayerInventory>()),
                "Scene-local crafting must bind to the persistent player.");
            Assert.That(Field<PlayerStats>(Object.FindFirstObjectByType<BreakthroughSystem>(), "playerStats"),
                Is.SameAs(persistentPlayer.GetComponent<PlayerStats>()), "Breakthrough must retain the live player after travel.");
            Assert.That(Field<PlayerInventory>(Object.FindFirstObjectByType<BuildModeController>(), "playerInventory"),
                Is.SameAs(persistentPlayer.GetComponent<PlayerInventory>()), "Building must retain the live player after travel.");
        }

        [UnityTest]
        public IEnumerator MinorRealm_SaveAndPortalReturnPreserveInventoryAndSeed()
        {
            var player = PlayerPersistence.Current;
            var inventory = player.GetComponent<PlayerInventory>();
            var iron = Services.Get<SaveService>().allItems.First(i => i.name == "IronOre");
            inventory.AddItem(iron, 7);
            var realmPortal = Object.FindFirstObjectByType<RealmPortal>();
            if (realmPortal == null)
            {
                var grotto = Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p => Field<string>(p, "destinationScene") == "Grotto");
                grotto.Interact(player.gameObject);
                yield return null; yield return new WaitForSeconds(.6f);
                realmPortal = Object.FindFirstObjectByType<RealmPortal>();
            }
            // The authored slice deliberately exposes Grotto only. Exercise the
            // procedural realm component through a temporary entrance in this fixture.
            if (realmPortal == null) realmPortal = new GameObject("Test Minor Realm entrance").AddComponent<RealmPortal>();
            typeof(RealmPortal).GetField("availableBiomes", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(realmPortal, new[] { BiomeType.DeepVoid }); // deliberately unconfigured in this slice
            string returnScene = SceneManager.GetActiveScene().name;
            realmPortal.Interact(player.gameObject);
            yield return null; yield return new WaitForSeconds(1);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("MinorRealm"));
            Assert.That(SceneTransitionData.RealmBiome, Is.Not.EqualTo(BiomeType.DeepVoid));
            int seed = SceneTransitionData.RealmSeed;
            Assert.That(SceneTransitionData.IsMinorRealm, Is.True);
            Services.Get<SaveService>().Save();
            inventory.AddItem(iron, 2);
            Services.Get<SaveService>().Load();
            yield return null;
            Assert.That(SceneTransitionData.RealmSeed, Is.EqualTo(seed));
            Assert.That(inventory.GetItems()[iron], Is.EqualTo(7));
            var exit = Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p => Field<bool>(p, "isExitPortal"));
            exit.Interact(player.gameObject);
            yield return null; yield return new WaitForSeconds(.6f);
            yield return WaitForValley();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(returnScene));
            Assert.That(PlayerPersistence.Current, Is.SameAs(player));
            Assert.That(SceneTransitionData.IsMinorRealm, Is.False);
            Assert.That(inventory.GetItems()[iron], Is.EqualTo(7));
        }

        [UnityTest]
        public IEnumerator StatsPage_ShowsLiveRealmRates_AndTableGeometryMatchesStation()
        {
            var player = PlayerPersistence.Current.GetComponent<PlayerStats>();
            player.currentQi = 0;
            yield return new WaitForSeconds(.3f);
            Assert.That(player.currentQi, Is.GreaterThan(0), "Mortals regenerate at their realm's base rate: it powers the first machines.");
            var firstRealm = Services.Get<SaveService>().allRealms.First(r=>r.realmIndex==1);
            player.currentRealm = firstRealm;
            yield return new WaitForSeconds(.5f);
            Assert.That(player.currentQi, Is.GreaterThan(.4));
            // Read the expectation from the realm asset rather than pinning a literal:
            // the point is that PassiveQiRate reflects the authored rate, not that the
            // rate happens to be any particular number. A literal here turns every
            // balance pass into a failing UI test.
            Assert.That(player.PassiveQiRate, Is.EqualTo(firstRealm.baseQiRate).Within(.001));
            double firstRate = player.PassiveQiRate;
            player.currentRealm = Services.Get<SaveService>().allRealms.First(r=>r.realmIndex==2);
            Assert.That(player.PassiveQiRate, Is.GreaterThan(firstRate));
            Assert.That(player.HasQiLeap, Is.True);
            Services.Get<GameStateMachine>().OpenPanel("Inventory");
            var root = Services.Get<UIManager>().Root;
            Click(root.Q<Button>("TabStats"));
            yield return null; yield return null;
            Assert.That(root.Q<ScrollView>("PlayerStatsPage").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(root.Q<Label>("StatRealm").text, Is.EqualTo(player.RealmName));
            Assert.That(root.Q<Label>("StatLeap").text, Does.StartWith("Unlocked"));
            Assert.That(root.Q<Label>("StatPassive").text, Does.Contain(player.PassiveQiRate.ToString("0.00")));
            player.ToggleMeditation();
            yield return new WaitForSeconds(.35f);
            Assert.That(root.Q<Label>("StatMeditation").text, Does.Contain("(active)"));
            var table = Object.FindFirstObjectByType<CraftingStation>();
            Assert.That(Vector3.Distance(table.transform.Find("Top").localPosition, new Vector3(0,.9f,0)), Is.LessThan(.01f));
            Click(root.Q<Button>("TabAll"));
            Assert.That(root.Q<ScrollView>("InventoryGrid").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(root.Q<ScrollView>("PlayerStatsPage").style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [UnityTest]
        public IEnumerator PillHUD_GroupsTwoDosesAndClearsOnReset()
        {
            var inventory = PlayerPersistence.Current.GetComponent<PlayerInventory>();
            var pill = Services.Get<SaveService>().allItems.OfType<PillData>().First(p=>p.pillName=="Iron Marrow Pill");
            inventory.AddItem(pill, 2);
            inventory.UsePill(pill); inventory.UsePill(pill);
            yield return null;
            var root = Services.Get<UIManager>().Root;
            var cards = root.Query<VisualElement>(className:"buff-icon").ToList();
            Assert.That(cards.Count, Is.EqualTo(1), "Multiple effects must not create duplicate pill cards.");
            Assert.That(cards[0].Q<Label>(className:"buff-icon__name").text, Does.Contain("×2"));
            Assert.That(cards[0].Q<Label>(className:"buff-icon__effects").text, Does.Contain("Meditation"));
            Services.Get<SaveService>().Save();
            Services.Get<PillBuffSystem>().ResetSession();
            Assert.That(root.Query<VisualElement>(className:"buff-icon").ToList(), Is.Empty);
            Services.Get<SaveService>().Load();
            yield return null;
            Assert.That(root.Query<VisualElement>(className:"buff-icon").ToList().Count, Is.EqualTo(1));
            Assert.That(root.Q<Label>(className:"buff-icon__name").text, Does.Contain("×2"));
            InteractPromptChangedEvent.Publish(true);
            Services.Get<GameStateMachine>().OpenPanel("Crafting");
            yield return null; yield return null;
            Assert.That(root.Q<Label>("InteractPrompt").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(root.Q<VisualElement>("CraftingPanel").resolvedStyle.backgroundColor.a, Is.EqualTo(1).Within(.001));
            var data = Field<CraftingDataSource>(Services.Get<UIManager>().GetComponent<CraftingController>(), "craftingData");
            Assert.That(data.Recipes.All(r=>!r.Recipe.hideFromPlayerMenu && !string.IsNullOrEmpty(r.Name)), Is.True);
        }

        [UnityTest]
        public IEnumerator FactoryOverview_KeepsStylesFitsBelowObjectiveAndTabsStayInteractive()
        {
            var ui = Services.Get<UIManager>();
            var root = ui.Root;
            ui.GetComponent<ControlsOverlayUI>().SetVisible(false);
            PlayerPersistence.Current.GetComponent<PlayerStats>().ToggleMeditation();
            yield return new WaitForSecondsRealtime(1.3f);
            var panel = root.Q<VisualElement>("FactoryDashboardPanel");
            Assert.That(panel.resolvedStyle.backgroundColor.a, Is.GreaterThan(.95f), "Factory stylesheet must survive runtime initialization.");
            Assert.That(panel.worldBound.width, Is.InRange(250f, 400f));
            Assert.That(panel.worldBound.xMax, Is.LessThanOrEqualTo(root.worldBound.xMax));
            Assert.That(panel.worldBound.yMax, Is.LessThanOrEqualTo(root.worldBound.yMax - 80));
            Assert.That(panel.worldBound.yMin, Is.GreaterThan(root.Q<VisualElement>("ObjectivePanel").worldBound.yMax));
            var center = panel.worldBound.center;
            var screenPoint = new Vector2(center.x / root.worldBound.width * Screen.width,
                Screen.height - center.y / root.worldBound.height * Screen.height);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = screenPoint });
            yield return null;
            Assert.That(UiPointerGuard.IsBlocked, Is.True, "Factory panel must block world input underneath it.");
            var spiritCamera = Object.FindFirstObjectByType<SpiritSenseCamera>();
            float zoom = Field<float>(spiritCamera, "_currentZoom");
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = screenPoint, scroll = new Vector2(0, 120) });
            yield return null; yield return null;
            Assert.That(Field<float>(spiritCamera, "_currentZoom"), Is.EqualTo(zoom).Within(.001f));
            var output = root.Q<Button>("FactoryTab1");
            output.Focus();
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = output; output.SendEvent(submit); }
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(root.Q<VisualElement>("ProductionRates").parent.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            var row = root.Q<VisualElement>("ProductionRates").Q<Label>();
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(root.Q<VisualElement>("ProductionRates").Q<Label>(), Is.SameAs(row), "Refreshing numbers must not rebuild interactive rows.");
            var collapse = root.Q<Button>("FactoryCollapse");
            collapse.Focus();
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = collapse; collapse.SendEvent(submit); }
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(collapse.text, Is.EqualTo("Show"));
            Assert.That(panel.worldBound.height, Is.LessThan(140));
            ui.GetComponent<ControlsOverlayUI>().SetVisible(true);
            yield return null;
            Assert.That(panel.style.display.value, Is.EqualTo(DisplayStyle.None));
            var controls = root.Q<ScrollView>("ControlsScroll");
            Assert.That(controls.worldBound.yMax, Is.LessThan(root.worldBound.yMax));
            Assert.That(controls.parent.worldBound.yMin, Is.GreaterThanOrEqualTo(0));
        }

        [UnityTest]
        public IEnumerator BuildUi_KeepsHotbarCenteredAndPlacementStatusCompact()
        {
            var root = Services.Get<UIManager>().Root;
            Services.Get<UIManager>().GetComponent<ControlsOverlayUI>().SetVisible(false);
            var width=root.style.width; var height=root.style.height; var grow=root.style.flexGrow;
            try
            {
                foreach (var size in new[]{new Vector2(900,560),new Vector2(390,700),new Vector2(1280,720)})
                {
                    root.style.flexGrow=0; root.style.width=size.x; root.style.height=size.y;
                    BuildModeToggledEvent.Publish(true);
                    yield return new WaitForSecondsRealtime(.2f);
                    var hint=root.Q<VisualElement>("PlacementFeedback"); var bar=root.Q<VisualElement>("HotbarPanel");
                    Assert.That(hint.resolvedStyle.display,Is.EqualTo(DisplayStyle.None),"Idle build mode must not show a banner.");
                    Assert.That(root.Q<Label>("PlacementControls"),Is.Null,"Persistent button legend has been removed.");
                    BuildModeGhostStartedEvent.Publish(Services.Get<SaveService>().allMachines.First(m=>m.name=="Crusher"));
                    yield return new WaitForSecondsRealtime(.2f);
                    Assert.That(hint.resolvedStyle.display,Is.EqualTo(DisplayStyle.Flex));
                    Assert.That(hint.worldBound.width,Is.LessThanOrEqualTo(302));
                    Assert.That(bar.worldBound.width,Is.LessThanOrEqualTo(732));
                    Assert.That(bar.worldBound.height,Is.LessThanOrEqualTo(94));
                    Assert.That(bar.worldBound.center.x,Is.EqualTo(root.worldBound.center.x).Within(2));
                    Assert.That(hint.worldBound.center.x,Is.EqualTo(root.worldBound.center.x).Within(2));
                    Assert.That(hint.worldBound.yMin,Is.GreaterThan(root.worldBound.center.y),"Aim point must remain clear.");
                    Assert.That(hint.worldBound.yMax,Is.LessThanOrEqualTo(bar.worldBound.yMin-4));
                    Assert.That(hint.worldBound.xMin,Is.GreaterThanOrEqualTo(root.worldBound.xMin));
                    Assert.That(hint.worldBound.xMax,Is.LessThanOrEqualTo(root.worldBound.xMax+1));
                    Assert.That(bar.worldBound.xMax,Is.LessThanOrEqualTo(root.worldBound.xMax+1));
                    BuildModeGhostCancelledEvent.Publish();
                }
                Assert.That(root.Q<Label>("SubStageLabel"),Is.Null);
                Assert.That(root.Q<Label>("RealmNameLabel").text,Is.Not.Empty);
                Services.Get<GameStateMachine>().OpenPanel("Inventory");
                yield return null;
                Assert.That(root.Q<VisualElement>("PlacementFeedback").resolvedStyle.display,Is.EqualTo(DisplayStyle.None));
            }
            finally { root.style.width=width;root.style.height=height;root.style.flexGrow=grow;BuildModeToggledEvent.Publish(false); }
        }

        [UnityTest]
        public IEnumerator BuildUi_MedicineBathIsCenteredExclusiveAndCancelsOldResultTimers()
        {
            var root=Services.Get<UIManager>().Root;
            Services.Get<UIManager>().GetComponent<ControlsOverlayUI>().SetVisible(false);
            PlayerPersistence.Current.GetComponent<PlayerStats>().ToggleMeditation();
            yield return new WaitForSecondsRealtime(.8f);
            var bath=new GameObject("Test bath").AddComponent<MedicineBath>();
            var dashboard=root.Q<VisualElement>("FactoryDashboardPanel");
            Assert.That(dashboard.resolvedStyle.display,Is.EqualTo(DisplayStyle.Flex));
            var width=root.style.width;var height=root.style.height;var grow=root.style.flexGrow;
            try
            {
                foreach(var size in new[]{new Vector2(390,582),new Vector2(900,560),new Vector2(1280,720)})
                {
                    root.style.flexGrow=0;root.style.width=size.x;root.style.height=size.y;
                    MedicineBathInteractedEvent.Publish(bath);
                    yield return new WaitForSecondsRealtime(.2f);
                    var dialog=root.Q<VisualElement>("BreakthroughPanel");
                    Assert.That(Services.Get<GameStateMachine>().IsPanelOpen("Breakthrough"),Is.True);
                    Assert.That(dashboard.resolvedStyle.display,Is.EqualTo(DisplayStyle.None));
                    Assert.That(Vector2.Distance(dialog.worldBound.center,root.worldBound.center),Is.LessThan(3));
                    Assert.That(dialog.worldBound.xMin,Is.GreaterThanOrEqualTo(root.worldBound.xMin));
                    Assert.That(dialog.worldBound.xMax,Is.LessThanOrEqualTo(root.worldBound.xMax+1));
                    Assert.That(dialog.Q<Button>("CancelBtn").worldBound.xMax,Is.LessThanOrEqualTo(dialog.worldBound.xMax));
                    Click(root.Q<Button>("CancelBtn"));
                    yield return null;
                    Assert.That(Services.Get<GameStateMachine>().AnyPanelOpen,Is.False);
                    Assert.That(dashboard.resolvedStyle.display,Is.EqualTo(DisplayStyle.Flex));
                }
                RealmBreakthroughEvent.Publish(true,"Qi Refinement II");
                yield return new WaitForSecondsRealtime(1.65f);
                MedicineBathInteractedEvent.Publish(bath);
                yield return new WaitForSecondsRealtime(.9f);
                Assert.That(Services.Get<GameStateMachine>().IsPanelOpen("Breakthrough"),Is.True,"Old result timer must not close a new confirmation.");
                Services.Get<GameStateMachine>().CloseAllPanels();
                yield return null;
                Assert.That(root.Q<VisualElement>("BreakthroughOverlay").resolvedStyle.display,Is.EqualTo(DisplayStyle.None));
            }
            finally {root.style.width=width;root.style.height=height;root.style.flexGrow=grow;Object.Destroy(bath.gameObject);}
        }

        [UnityTest]
        public IEnumerator BuildUi_MachineHoverUsesGraphRespectsOcclusionAndClears()
        {
            Services.Get<UIManager>().GetComponent<ControlsOverlayUI>().SetVisible(false);
            var placement=Object.FindFirstObjectByType<BuildModeController>();
            var data=Services.Get<SaveService>().allMachines.First(m=>m.name=="Crusher");
            var go=MachineBehaviour.Spawn(data,new Vector3(350,100,270),Quaternion.identity);
            var machine=go.GetComponent<BaseMachine>();
            // Establish the normal, unpowered lamp state before hovering. The
            // selection overlay must leave every resulting material untouched.
            yield return null;
            yield return new WaitForSecondsRealtime(.2f);
            var sources=go.GetComponentsInChildren<MeshRenderer>();
            var materials=sources.Select(r=>r.sharedMaterials).ToArray();
            var bounds=sources[0].bounds;foreach(var renderer in sources)bounds.Encapsulate(renderer.bounds);
            var cameraObject=new GameObject("Hover ray test camera");var cam=cameraObject.AddComponent<Camera>();cam.enabled=false;
            cam.transform.position=bounds.center+Vector3.back*7;cam.transform.LookAt(bounds.center);
            typeof(BuildModeController).GetField("buildCamera",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(placement,cam);
            var player=PlayerPersistence.Current;var rb=player.GetComponent<Rigidbody>();
            rb.useGravity=false;rb.constraints=RigidbodyConstraints.FreezeAll;rb.position=bounds.center+Vector3.right*5;
            var hitTest=UiPointerGuard.HitTest;UiPointerGuard.HitTest=()=>false;
            try
            {
                GameStateMachine.SetFreeCursorMode(false);
                BuildModeToggledEvent.Publish(true);Physics.SyncTransforms();
                yield return null;yield return null;
                Assert.That(placement.HoveredMachine,Is.SameAs(machine));
                yield return new WaitForSecondsRealtime(.15f);
                var root=Services.Get<UIManager>().Root;
                var info=root.Q<Label>("InteractPrompt");
                Assert.That(info.resolvedStyle.display,Is.EqualTo(DisplayStyle.Flex));
                Assert.That(info.text,Does.Contain(data.machineName));
                Assert.That(info.worldBound.width,Is.LessThanOrEqualTo(462));
                Assert.That(info.worldBound.center.x,Is.EqualTo(root.worldBound.center.x).Within(2));
                Assert.That(info.worldBound.yMax,Is.LessThan(root.Q<VisualElement>("HotbarPanel").worldBound.yMin));
                // Spirit Sense must describe the pointer's target, even when off-center.
                cam.transform.LookAt(bounds.center+Vector3.right*1.5f);
                GameStateMachine.SetFreeCursorMode(true);
                InputSystem.QueueStateEvent(Mouse.current,new MouseState{position=cam.WorldToScreenPoint(bounds.center)});
                yield return new WaitForSecondsRealtime(.15f);
                Assert.That(placement.HoveredMachine,Is.SameAs(machine));
                Assert.That(info.resolvedStyle.display,Is.EqualTo(DisplayStyle.Flex));
                Assert.That(info.text,Does.Contain(data.machineName));
                GameStateMachine.SetFreeCursorMode(false);cam.transform.LookAt(bounds.center);
                var surfaces=go.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Build hover surface").ToArray();
                Assert.That(surfaces.Length,Is.GreaterThan(0));
                foreach(var surface in surfaces)
                {
                    Assert.That(surface.sharedMaterial.shader.name,Is.EqualTo("Cultivation/Style/MachineHover"));
                    Assert.That(surface.GetComponent<Collider>(),Is.Null);
                    Assert.That(surface.shadowCastingMode,Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
                }
                for(int i=0;i<sources.Length;i++)Assert.That(sources[i].sharedMaterials,Is.EqualTo(materials[i]));
                var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.transform.position=bounds.center+Vector3.back*3;
                blocker.transform.localScale=Vector3.one*3;Physics.SyncTransforms();yield return null;
                Assert.That(placement.HoveredMachine,Is.Null,"Hover cannot see machines through walls.");
                Object.Destroy(blocker);yield return null;yield return null;
                Assert.That(placement.HoveredMachine,Is.SameAs(machine));
                cam.transform.rotation=Quaternion.LookRotation(Vector3.up);yield return null;
                Assert.That(placement.HoveredMachine,Is.Null);
                yield return new WaitForSecondsRealtime(.1f);
                Assert.That(info.resolvedStyle.display,Is.EqualTo(DisplayStyle.None));
                cam.transform.LookAt(bounds.center);yield return null;
                Services.Get<GameStateMachine>().OpenPanel("Inventory");yield return null;
                Assert.That(placement.HoveredMachine,Is.Null);
                Services.Get<GameStateMachine>().CloseAllPanels();BuildModeToggledEvent.Publish(true);yield return null;
                Assert.That(placement.HoveredMachine,Is.SameAs(machine));
                BuildModeToggledEvent.Publish(false);yield return null;
                Assert.That(go.GetComponentsInChildren<MeshRenderer>().Any(r=>r.name=="Build hover surface"),Is.False);
                InteractTargetChangedEvent.Publish("Alchemy Table");InteractPromptChangedEvent.Publish(true);
                yield return new WaitForSecondsRealtime(.1f);
                Assert.That(info.text,Is.EqualTo("E  ·  Alchemy Table"));
                Assert.That(info.style.bottom.value.value,Is.EqualTo(132).Within(1));
            }
            finally { UiPointerGuard.HitTest=hitTest;Object.Destroy(cameraObject);Object.Destroy(go);BuildModeToggledEvent.Publish(false); }
        }

        [UnityTest]
        public IEnumerator MachineInspector_ContainsRowsAndHidesDashboard()
        {
            var player = PlayerPersistence.Current;
            Services.Get<UIManager>().GetComponent<ControlsOverlayUI>().SetVisible(false);
            player.GetComponent<PlayerStats>().ToggleMeditation();
            var root = Services.Get<UIManager>().Root;
            var data = Services.Get<SaveService>().allMachines.First(m=>m.name=="Crusher");
            var machineObject = MachineBehaviour.Spawn(data, new Vector3(345,0,265), Quaternion.identity);
            var machine = machineObject.GetComponent<BaseMachine>();
            machine.SetRecipe(Services.Get<SaveService>().recipeDatabase.allRecipes.First(r=>r.name=="CrushIronOre"));
            yield return new WaitForSecondsRealtime(.7f);
            var issuesTab = root.Q<Button>("FactoryTab2");
            issuesTab.Focus();
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = issuesTab; issuesTab.SendEvent(submit); }
            yield return null;
            var issue = root.Q<VisualElement>("Bottlenecks").Query<Label>().ToList().First(l => l.userData == machine);
            issue.Focus();
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = issue; issue.SendEvent(submit); }
            machine.AddInput(machine.CurrentRecipe.inputs[0].item, 20);
            yield return null; yield return null;
            var panel = root.Q<VisualElement>("MachineInspectPanel");
            var card = panel.Q<VisualElement>(className:"panel-card");
            Assert.That(panel.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(card.worldBound.width, Is.GreaterThan(0));
            var dropdown = root.Q<DropdownField>("InspectRecipeDropdown");
            Assert.That(dropdown.worldBound.xMax, Is.LessThanOrEqualTo(card.worldBound.xMax));
            var inputs = root.Q<VisualElement>("InspectInputSlots");
            var label = inputs.Q<Label>(className:"inspect-slot__label");
            Assert.That(label.worldBound.xMax, Is.LessThanOrEqualTo(inputs.worldBound.xMax));
            Assert.That(root.Q<VisualElement>("FactoryDashboardPanel").style.display.value, Is.EqualTo(DisplayStyle.None));
            // Button.clicked is driven by Clickable's submit/pointer handler, not a
            // synthetic ClickEvent (used by the other controllers' explicit callbacks).
            var close = root.Q<Button>("InspectCloseButton");
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = close; close.SendEvent(submit); }
            yield return null;
            Assert.That(Services.Get<GameStateMachine>().IsPanelOpen("MachineInspect"), Is.False);
            Assert.That(root.Q<VisualElement>("FactoryDashboardPanel").style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }
    }
}
