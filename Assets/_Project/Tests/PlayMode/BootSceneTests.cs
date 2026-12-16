using System.Collections;
using System.IO;
using System.Linq;
using CultivationGame.Core;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CultivationGame.Gameplay.Audio;
using CultivationGame.Gameplay.Combat;
using CultivationGame.Gameplay.Save;
using CultivationGame.Persistence;
using CultivationGame.Presentation.UI;

namespace CultivationGame.Tests
{
    public sealed class BootSceneTests
    {
        private string _path;
        private bool _background;

        [UnitySetUp]
        public IEnumerator StartSession()
        {
            _background = Application.runInBackground;
            Application.runInBackground = true;
            _path = Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json");
            SaveSystem.ValidationSavePath = _path;
            SceneTransitionData.ResetAll();
            yield return SceneManager.LoadSceneAsync("Boot");
            yield return WaitFor("TitleScreen");
        }

        [UnityTearDown]
        public IEnumerator EndSession()
        {
            var empty = SceneManager.CreateScene("Boot test cleanup");
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; --i)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            SaveSystem.ValidationSavePath = null;
            File.Delete(_path);
            Application.runInBackground = _background;
            SceneTransitionData.ResetAll();
        }

        private static IEnumerator WaitFor(string target)
        {
            float until = Time.realtimeSinceStartup + 40;
            while ((UniverseLayers.Loading || SceneManager.GetActiveScene().name != target) && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
            yield return null;
            Assert.AreEqual(target, SceneManager.GetActiveScene().name);
            if (target == "Universe" || target == "Grotto")
            {
                var lighting = UnityEngine.Rendering.ProbeReferenceVolume.instance.currentBakingSet;
                Assert.IsTrue(lighting, "Missing probes in " + target);
                Assert.AreEqual("APV_" + target, lighting.name);
                Assert.IsTrue(lighting.HasBakedData("Default"));
                Assert.AreEqual(target == "Universe", lighting.HasBakedData("Night"));
            }
            Assert.AreEqual(2, SceneManager.sceneCount);
            Assert.IsNotNull(Services.Get<SceneLoader>());
            Assert.IsNotNull(Services.Get<PoolService>());
            Assert.IsNotNull(Services.Get<AudioService>().Bank);
            foreach (var source in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Assert.IsNotNull(source.outputAudioMixerGroup, source.name);
                Assert.AreEqual(Services.Get<AudioService>().Bank.mixer, source.outputAudioMixerGroup.audioMixer);
            }
        }

        private static void AssertRig()
        {
            Assert.AreEqual(1, Object.FindObjectsByType<PlayerPersistence>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(1, Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Count(c => c.isActiveAndEnabled && c.targetTexture == null));
            Assert.AreEqual(1, Object.FindObjectsByType<UIManager>(FindObjectsSortMode.None).Length);
            Assert.IsNotNull(Camera.main);
            Assert.IsNotNull(Services.Get<GameStateMachine>());
            Assert.IsNotNull(Services.Get<SaveService>());
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator EditorValleyShortcutUsesTheSameBootOwnership()
        {
            UnityEditor.SessionState.SetBool(SceneLoader.ValleyStartKey, true);
            try
            {
                yield return SceneManager.LoadSceneAsync("Boot");
                yield return WaitFor("Universe");
                AssertRig();
                Assert.AreEqual("Boot", PlayerPersistence.Current.gameObject.scene.name);
                Assert.AreEqual("Boot", Camera.main.gameObject.scene.name);
                Assert.AreEqual("Boot", Services.Get<UIManager>().gameObject.scene.name);
            }
            finally
            {
                UnityEditor.SessionState.EraseBool(SceneLoader.ValleyStartKey);
            }
        }
#endif

        [UnityTest]
        public IEnumerator TitleHubBothRealmsAndBackKeepOneRig()
        {
            Assert.IsNull(PlayerPersistence.Current);
            SceneLoader.Load("Universe");
            yield return WaitFor("Universe");
            AssertRig();
            var spawners = Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None);
            Assert.GreaterOrEqual(spawners.Length, 4);
            foreach (var spawn in spawners)
                Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(spawn.transform.position, out _, 1f,
                    UnityEngine.AI.NavMesh.AllAreas), spawn.name + " " + spawn.transform.position);
            var residents = Object.FindObjectsByType<WorkshopResident>(FindObjectsSortMode.None);
            Assert.AreEqual(3, residents.Length);
            Assert.AreEqual(3, residents.Select(r => r.Duty).Distinct().Count());
            foreach (var unit in residents)
            {
                Assert.IsTrue(unit.GetComponent<UnityEngine.AI.NavMeshAgent>().isOnNavMesh, unit.name);
                Assert.IsTrue(unit.visual.isHuman && unit.visual.runtimeAnimatorController, unit.name);
            }
            var player = PlayerPersistence.Current;
            var camera = Camera.main;
            foreach (string world in new[] { "Grotto", "MinorRealm" })
            {
                SceneTransitionData.CaptureBeforeTransition();
                SceneTransitionData.SetReturn("Universe", player.transform.position, 0);
                if (world == "MinorRealm") SceneTransitionData.SetRealm(BiomeType.StoneMountain, 438516744);
                SceneLoader.Load(world);
                yield return WaitFor(world);
                AssertRig();
                Assert.AreSame(camera, Camera.main);
                Assert.AreSame(player, PlayerPersistence.Current);
                SceneTransitionData.CaptureBeforeTransition();
                SceneTransitionData.IsMinorRealm = false;
                SceneLoader.Load("Universe");
                yield return WaitFor("Universe");
                AssertRig();
                Assert.AreSame(player, PlayerPersistence.Current);
            }
            Services.Get<SaveService>().ReturnToTitle();
            yield return WaitFor("TitleScreen");
            Assert.IsNull(PlayerPersistence.Current);
            Assert.IsNull(Services.Get<UIManager>());
            Assert.IsNull(Services.Get<SaveService>());
            Assert.IsNotNull(Services.Get<AudioService>());
        }
    }
}
