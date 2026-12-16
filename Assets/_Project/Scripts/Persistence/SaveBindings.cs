using CultivationGame.Gameplay;
using UnityEngine;
using System.Linq;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Audio;
using CultivationGame.Gameplay.Building;
using CultivationGame.Gameplay.Progression;

namespace CultivationGame.Persistence
{
    /// <summary>Keeps the inspector data and service bindings on the original scene component.</summary>
    public abstract class SaveBindings : MonoBehaviour, ISaveCommands
    {
        public abstract void Save();
        public abstract void Load();
        public abstract void NewGame();
        public abstract void ReturnToTitle();

        RecipeDatabase ISaveCommands.Recipes => recipeDatabase;
        IReadOnlyList<ItemData> ISaveCommands.Items => allItems;
        [Header("Player References")]
        [UnityEngine.Serialization.FormerlySerializedAs("playerStats")]
        [SerializeField] private PlayerStats _playerStats;
        public PlayerStats playerStats { get => _playerStats; set => _playerStats = value; }
        [UnityEngine.Serialization.FormerlySerializedAs("playerInventory")]
        [SerializeField] private PlayerInventory _playerInventory;
        public PlayerInventory playerInventory { get => _playerInventory; set => _playerInventory = value; }
        [UnityEngine.Serialization.FormerlySerializedAs("playerTransform")]
        [SerializeField] private Transform _playerTransform;
        public Transform playerTransform { get => _playerTransform; set => _playerTransform = value; }
        [UnityEngine.Serialization.FormerlySerializedAs("playerRigidbody")]
        [SerializeField] private Rigidbody _playerRigidbody;
        public Rigidbody playerRigidbody { get => _playerRigidbody; set => _playerRigidbody = value; }

        [Header("Data References")]
        [UnityEngine.Serialization.FormerlySerializedAs("allRealms")]
        [SerializeField] private List<RealmDefinition> _allRealms;
        public List<RealmDefinition> allRealms { get => _allRealms; set => _allRealms = value; }
        [UnityEngine.Serialization.FormerlySerializedAs("allItems")]
        [SerializeField] private List<ItemData> _allItems;
        public List<ItemData> allItems { get => _allItems; set => _allItems = value; }

        [Header("Machine References")]
        [Tooltip("All MachineData assets in the project. Used to look up machines by name when loading.")]
        [UnityEngine.Serialization.FormerlySerializedAs("allMachines")]
        [SerializeField] private List<MachineData> _allMachines;
        public List<MachineData> allMachines { get => _allMachines; set => _allMachines = value; }
        [Tooltip("The build grid used to track occupied cells. Re-resolved per scene.")]
        [UnityEngine.Serialization.FormerlySerializedAs("buildGrid")]
        [SerializeField] private BuildGrid _buildGrid;
        public BuildGrid buildGrid { get => _buildGrid; set => _buildGrid = value; }
        [Tooltip("Recipe database for restoring machine recipes on load.")]
        [UnityEngine.Serialization.FormerlySerializedAs("recipeDatabase")]
        [SerializeField] private RecipeDatabase _recipeDatabase;
        public RecipeDatabase recipeDatabase { get => _recipeDatabase; set => _recipeDatabase = value; }

        protected void AttachBindings()
        {
            EventBus<PlayerSpawnedEvent>.Subscribe(BindPlayer);
            ValleyJourney.Reset();
            RecipeUnlocks.Restore(null);
            gameObject.AddComponent<JourneyTracker>();
            gameObject.AddComponent<ValleyScore>();
        }

        protected void DetachBindings() => EventBus<PlayerSpawnedEvent>.Unsubscribe(BindPlayer);

        private void BindPlayer(PlayerSpawnedEvent spawn)
        {
            var player = spawn.Player;
            if (player == null) return;
            playerStats = player.GetComponent<PlayerStats>();
            playerInventory = player.GetComponent<PlayerInventory>();
            playerTransform = player.transform;
            playerRigidbody = player.GetComponent<Rigidbody>();
        }

        protected void RefreshSceneRefs()
        {
            if (buildGrid == null) buildGrid = Services.Get<BuildGrid>();
            if (playerStats == null && PlayerPersistence.Current != null)
                playerStats = PlayerPersistence.Current.GetComponent<PlayerStats>();
            if (playerStats == null) playerStats = Services.Get<PlayerStats>();
            if (playerStats != null)
            {
                if (playerInventory == null) playerInventory = playerStats.GetComponent<PlayerInventory>();
                if (playerTransform == null) playerTransform = playerStats.transform;
                if (playerRigidbody == null) playerRigidbody = playerStats.GetComponent<Rigidbody>();
            }
        }

    }
}
