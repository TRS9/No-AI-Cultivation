using CultivationGame.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using CultivationGame.Gameplay.Save;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Interaction
{
    /// <summary>One transition path for authored gates, procedurally chosen realms and exits.</summary>
    public abstract class ScenePortal : MonoBehaviour, IInteractable, IInteractPrompt
    {
        public abstract string InteractPrompt { get; }

        public void Interact(GameObject user)
        {
            if (!user || (Application.isPlaying && UniverseLayers.Loading)) return;
            var loader = Services.Get<SceneLoader>();
            if (Application.isPlaying && loader && loader.IsLoading) return;
            Travel(user.transform);
        }

        protected abstract void Travel(Transform traveller);

        protected static void Enter(Transform traveller, string scene, SpawnPoint spawn, BiomeType? realm = null)
        {
            // Accept the objective before capturing the source scene. Its listeners leave with the hub.
            if (realm.HasValue) WorldTriggerReachedEvent.Publish("minor_realm_entered");
            SceneTransitionData.CaptureBeforeTransition();
            if (!CanEnter(scene)) return;
            SceneTransitionData.SetReturn(SceneManager.GetActiveScene().name, traveller.position, traveller.eulerAngles.y);
            SceneTransitionData.ClearDestination();
            if (realm.HasValue)
                SceneTransitionData.SetRealm(realm.Value, Random.Range(0, int.MaxValue));
            else
            {
                SceneTransitionData.IsMinorRealm = false;
                SceneTransitionData.SetDestination(spawn.Position, spawn.Yaw);
            }
            SceneLoader.Load(scene);
        }

        protected static void Return(string fallback, SpawnPoint spawn)
        {
            SceneTransitionData.CaptureBeforeTransition();
            string target = SceneTransitionData.ReturnScene;
            if (!SceneTransitionData.HasPendingReturn || string.IsNullOrEmpty(target) ||
                target == SceneManager.GetActiveScene().name || !Application.CanStreamedLevelBeLoaded(target))
            {
                if (!CanEnter(fallback)) return;
                SceneTransitionData.SetReturn(fallback, spawn.Position, spawn.Yaw);
            }
            SceneTransitionData.ClearDestination();
            SceneTransitionData.IsMinorRealm = false;
            SceneLoader.Load(SceneTransitionData.ReturnScene);
        }

        private static bool CanEnter(string scene)
        {
            if (!string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene)) return true;
            Debug.LogError($"Portal destination '{scene}' is missing from the build.");
            return false;
        }
    }
}
