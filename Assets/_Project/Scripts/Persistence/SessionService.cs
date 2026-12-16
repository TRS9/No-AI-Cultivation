using UnityEngine;
using System.Linq;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Progression;
using CultivationGame.Gameplay.Save;

namespace CultivationGame.Persistence
{
    internal sealed class SessionService
    {
        private readonly SaveService owner;
        private readonly uint context;
        private readonly int slot;
        private bool ended;
        public bool Active => !ended && context == SaveSystem.SaveContext && slot == SaveSystem.ActiveSlot &&
            Services.Get<SaveService>() == owner && owner && owner.isActiveAndEnabled;

        public SessionService(SaveService owner)
        {
            this.owner = owner;
            context = SaveSystem.SaveContext;
            slot = SaveSystem.ActiveSlot;
        }

        public void End() => ended = true;

        public void Restart(string mainSceneName)
        {
            if (!Active || UniverseLayers.Loading) return;
            if (Services.Get<GameStateMachine>() != null) Services.Get<GameStateMachine>().Resume();
            if (Services.Get<GameStateMachine>() != null) Services.Get<GameStateMachine>().CloseAllPanels();
            PlayerPersistence.RetireCurrentPlayer();
            MeditationToggledEvent.Publish(false);
            SaveSystem.DeleteSave();
            HotbarArchive.Clear();

            WorldState.Clear();
            if (Services.Get<PillBuffSystem>() != null) Services.Get<PillBuffSystem>().ResetSession();
            WorkshopProgress.Reset();
            ValleyJourney.Reset();
            RecipeUnlocks.Restore(null);
            CultivationBuffs.ResetAll();
            SceneTransitionData.ResetAll();
            Time.timeScale = 1f;

            // The persistent player carries qi/realm/inventory — it must go so the
            // freshly loaded scene's player (with default values) takes over.
            owner.playerStats = null;
            owner.playerInventory = null;
            owner.playerTransform = null;
            owner.playerRigidbody = null;
            owner.buildGrid = null;

            // The pause menu lives on the persistent UI; the new scene's state manager
            // starts unpaused, so hide the menu now.
            PauseStateChangedEvent.Publish(false);

            SceneLoader.Load(mainSceneName);
        }

        public void Exit(string titleSceneName)
        {
            if (!Active || UniverseLayers.Loading) return;
            owner.Save();
            End();
            if (Services.Get<GameStateMachine>() != null) Services.Get<GameStateMachine>().Resume();
            if (Services.Get<GameStateMachine>() != null) Services.Get<GameStateMachine>().CloseAllPanels();
            MeditationToggledEvent.Publish(false);
            PauseStateChangedEvent.Publish(false);
            HotbarArchive.Clear();

            WorldState.Clear();
            WorkshopProgress.Reset();
            ValleyJourney.Reset();
            RecipeUnlocks.Restore(null);
            CultivationBuffs.ResetAll();
            SceneTransitionData.ResetAll();
            Time.timeScale = 1f;
            PlayerPersistence.RetireCurrentPlayer();

            SceneLoader.EndSession();
            SceneLoader.Load(titleSceneName);
        }
        public static string PrepareDestination(SaveData data, string mainScene, bool startup)
        {
            string target = string.IsNullOrEmpty(data.currentScene) ? mainScene : data.currentScene;
            bool rebuild = !string.IsNullOrEmpty(data.realmBiome) &&
                (!SceneTransitionData.IsMinorRealm || SceneTransitionData.RealmSeed != data.realmSeed ||
                 SceneTransitionData.RealmBiome.ToString() != data.realmBiome);
            PrepareSceneTransition(data);
            if (startup) return target != mainScene ? target : null;
            return rebuild || target != SceneManager.GetActiveScene().name ? target : null;
        }

        /// <summary>Restores return point and realm seed before redirecting scenes.</summary>
        public static void PrepareSceneTransition(SaveData data)
        {
            SceneTransitionData.ResetAll();
            SceneTransitionData.RestoringSave = true;
            if (!string.IsNullOrEmpty(data.returnScene))
                SceneTransitionData.SetReturn(data.returnScene,
                    new Vector3(data.returnPositionX, data.returnPositionY, data.returnPositionZ),
                    data.returnRotationY);

            if (!string.IsNullOrEmpty(data.realmBiome) &&
                System.Enum.TryParse<BiomeType>(data.realmBiome, out var biome))
                SceneTransitionData.SetRealm(biome, data.realmSeed);
        }

        public static void CaptureTravel(SaveData _data)
        {
            // Scene persistence
            _data.currentScene = SceneManager.GetActiveScene().name;
            if (SceneTransitionData.HasPendingReturn)
            {
                _data.returnScene = SceneTransitionData.ReturnScene;
                _data.returnPositionX = SceneTransitionData.ReturnPosition.x;
                _data.returnPositionY = SceneTransitionData.ReturnPosition.y;
                _data.returnPositionZ = SceneTransitionData.ReturnPosition.z;
                _data.returnRotationY = SceneTransitionData.ReturnRotationY;
            }
            else
            {
                _data.returnScene = null;
            }

            // Minor Realm — persist biome + seed so the same world can be regenerated on load
            if (SceneTransitionData.IsMinorRealm)
            {
                _data.realmBiome = SceneTransitionData.RealmBiome.ToString();
                _data.realmSeed  = SceneTransitionData.RealmSeed;
            }
            else
            {
                _data.realmBiome = null;
                _data.realmSeed = 0;
            }
        }
    }
}
