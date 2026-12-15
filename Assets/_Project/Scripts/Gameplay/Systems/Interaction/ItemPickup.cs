using System.Collections;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>
    /// A hand-gathered resource node (spirit herbs, loose ore). Gives 'amount' of
    /// 'item', hides, and regrows after 'respawnSeconds'. Respawn timers persist
    /// through WorldState like essence spawners.
    /// </summary>
    public class ItemPickup : MonoBehaviour, IAutoCollectable, IInteractPrompt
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

        public void Initialize(ItemData data, int count, float respawn, string id)
        {
            item = data; amount = count; respawnSeconds = respawn; uniqueId = id;
        }

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _colliders = GetComponentsInChildren<Collider>();
            _baseLocalPosition = transform.localPosition;
        }

        private ParticleSystem _glimmer;

        private void Start()
        {
            gameObject.layer = PhysicsLayers.Pickup;
            // A faint glimmer marks gatherable nodes from a distance and stops with the node.
            _glimmer = EffectFactory.Create(transform, Vector3.up * 0.25f, new EffectFactory.Spec
            {
                name = "PickupGlimmer", colorA = new Color(1f, 0.92f, 0.6f, 0.8f), colorB = new Color(0.6f, 1f, 0.8f, 0.7f),
                lifetime = 1.8f, speedMin = 0.1f, speedMax = 0.3f, sizeMin = 0.04f, sizeMax = 0.09f, gravity = -0.04f,
                radius = 0.35f, coneAngle = 20f, rate = 2.5f, maxParticles = 8, loop = true, worldSpace = true, upward = true
            });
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
            EffectFactory.PlayCollection(item, transform.position);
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
            if (_glimmer != null)
            {
                if (value) _glimmer.Play();
                else _glimmer.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }
}
