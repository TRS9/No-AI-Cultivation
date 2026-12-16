using System.Collections;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Gameplay.Save;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Interaction
{
    /// <summary>
    /// A hand-gathered resource node (spirit herbs, loose ore). Gives 'amount' of
    /// 'item', hides, and regrows after 'respawnSeconds'. Respawn timers persist
    /// through WorldState like essence spawners.
    /// </summary>
    public class ItemPickup : MonoBehaviour, IAutoCollectable, IInteractPrompt, ISaveable
    {
        [SerializeField] private ItemData item;
        [SerializeField] private int amount = 1;
        [SerializeField] private float respawnSeconds = 90f;
        [SerializeField] [Tooltip("Unique identifier used to persist the respawn timer.")] private string uniqueId;
        [SerializeField] [Tooltip("Slow bob/spin so the node reads as a pickup.")] private bool animate = true;

        private bool _available = true;
        private Vector3 _baseLocalPosition;
        private Renderer[] _renderers;
        private Collider[] _colliders;

        public ItemData Item => item;
        public bool IsAvailable => _available;
        public string InteractPrompt => _available
            ? $"{DisplayName} — Gather {amount}"
            : $"{DisplayName} — Regrowing";

        private string DisplayName => item == null ? "Pickup"
            : item is RawMaterialData raw && !string.IsNullOrEmpty(raw.materialName) ? raw.materialName
            : item is EssenceData ess && !string.IsNullOrEmpty(ess.essenceName) ? ess.essenceName
            : item.name;

        public void Initialize(ItemData data, int count, float respawn, string id, bool animated = true)
        {
            item = data; amount = count; respawnSeconds = respawn; uniqueId = id; animate = animated;
        }

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _colliders = GetComponentsInChildren<Collider>();
            _baseLocalPosition = transform.localPosition;
        }

        private ParticleSystem _glimmer;

        public string SaveKey => "ItemPickup/" + uniqueId;
        public int Order => 30;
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
        {
            gameObject.layer = PhysicsLayers.Pickup;
            // A faint glimmer marks gatherable nodes from a distance and stops with the node.
            RestoreWorldState();
        }

        public void RestoreWorldState()
        {
            StopAllCoroutines();
            float remaining = WorldState.GetRemainingRespawn(uniqueId, respawnSeconds);
            if (remaining > 0f) { SetAvailable(false); StartCoroutine(Respawn(remaining)); }
            else SetAvailable(true);
        }

        // A realm scatters hundreds of pickups, and every one of them was bobbing and
        // spinning whether or not it was on screen. Unity reports visibility for free,
        // so off-screen nodes now cost nothing but the Update call itself.
        private bool _visible = true;

        private void OnBecameVisible() => _visible = true;
        private void OnBecameInvisible() => _visible = false;

        private void Update()
        {
            if (!animate || !_available || !_visible) return;
            transform.localPosition = _baseLocalPosition + Vector3.up * (0.06f * Mathf.Sin(Time.time * 1.6f + _baseLocalPosition.x));
            transform.Rotate(0f, 25f * Time.deltaTime, 0f, Space.World);
        }

        private void OnValidate()
        {
#if UNITY_EDITOR
            if (string.IsNullOrEmpty(uniqueId) && !UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject))
                uniqueId = System.Guid.NewGuid().ToString();
#endif
        }

        public void Interact(GameObject user)
        {
            if (!_available || item == null) return;
            var inventory = user.GetComponent<IInventory>();
            if (inventory == null) return;
            inventory.AddItem(item, amount);
            ResourceExtractedEvent.Publish(item, amount);
            ParticleEffects.PlayCollection(item, transform.position);
            WorldState.RecordSpawnerCollection(uniqueId);
            SetAvailable(false);
            StartCoroutine(Respawn(respawnSeconds));
        }

        private IEnumerator Respawn(float delay)
        {
            yield return new WaitForSeconds(delay);
            SetAvailable(true);
        }

        private void SetAvailable(bool value)
        {
            _available = value;
            foreach (var r in _renderers) if (r != null) r.enabled = value;
            foreach (var c in _colliders) if (c != null) c.enabled = value;
            if (value)
            {
                if (!_glimmer) _glimmer = ParticleEffects.Attach(transform, Vector3.up * .25f, "PickupGlimmer");
                _glimmer.Play();
            }
            else ParticleEffects.Release(ref _glimmer);
        }
    }
}
