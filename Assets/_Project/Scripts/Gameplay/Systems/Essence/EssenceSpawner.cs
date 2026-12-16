using System.Collections;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Gameplay.Save;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Systems.Essence
{
    [RequireComponent(typeof(MeshRenderer), typeof(Collider))]
    public class EssenceSpawner : MonoBehaviour, IInteractable, ISaveable
    {
        [UnityEngine.Serialization.FormerlySerializedAs("essenceData")]
        [SerializeField] private EssenceData _essenceData;
        public EssenceData essenceData { get => _essenceData; set => _essenceData = value; }
        [UnityEngine.Serialization.FormerlySerializedAs("respawnTimeSeconds")]
        [SerializeField] private float _respawnTimeSeconds = 300f;
        public float respawnTimeSeconds { get => _respawnTimeSeconds; set => _respawnTimeSeconds = value; }

        [SerializeField]
        [Tooltip("Unique identifier for this spawner, used to persist collection and respawn state across sessions.")]
        private string uniqueId;

        private MeshRenderer meshRenderer;
        private Collider col;
        private bool isAvailable;
        private static MaterialPropertyBlock propertyBlock;

        private void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            col = GetComponent<Collider>();
        }

        public string SaveKey => "EssenceSpawner/" + uniqueId;
        public int Order => 31;
        public object Capture() =>
            !string.IsNullOrEmpty(uniqueId) && WorldState.SpawnerTimestamps.TryGetValue(uniqueId, out long ticks) ? ticks : 0L;
        public void Restore(object snapshot)
        {
            if (string.IsNullOrEmpty(uniqueId)) return;
            if (snapshot is long ticks && ticks > 0) WorldState.SpawnerTimestamps[uniqueId] = ticks;
            else WorldState.SpawnerTimestamps.Remove(uniqueId);
            RestoreWorldState();
        }
        private void OnEnable() => SaveRegistry.Register(this);
        private void OnDisable() => SaveRegistry.Unregister(this);

        private void Start()
            => RestoreWorldState();

        public void RestoreWorldState()
        {
            StopAllCoroutines();
            float remaining = WorldState.GetRemainingRespawn(uniqueId, respawnTimeSeconds);
            isAvailable = remaining <= 0f;

            if (isAvailable)
            {
                SetVisible(true);
            }
            else
            {
                SetVisible(false);
                StartCoroutine(RespawnCoroutine(remaining));
            }

            ApplyVisuals();
        }

        private void OnValidate()
        {
#if UNITY_EDITOR
            // Never bake a GUID into the prefab asset itself — instances would
            // share it and their respawn timers would collide.
            if (string.IsNullOrEmpty(uniqueId) &&
                !UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject))
                uniqueId = System.Guid.NewGuid().ToString();
#endif
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
            ApplyVisuals();
        }

        private void ApplyVisuals()
        {
            if (essenceData == null || meshRenderer == null) return;

            if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

            meshRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(ShaderIds.BaseColor, essenceData.essenceColor);
            meshRenderer.SetPropertyBlock(propertyBlock);
        }

        public void Interact(GameObject user)
        {
            if (!isAvailable || essenceData == null) return;

            var inventory = user.GetComponent<IInventory>();
            inventory?.AddItem(essenceData);

            WorldState.RecordSpawnerCollection(uniqueId);
            isAvailable = false;
            SetVisible(false);
            StartCoroutine(RespawnCoroutine(respawnTimeSeconds));
        }

        private IEnumerator RespawnCoroutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            isAvailable = true;
            SetVisible(true);
        }

        private void SetVisible(bool visible)
        {
            if (meshRenderer != null) meshRenderer.enabled = visible;
            if (col != null) col.enabled = visible;
        }
    }
}
