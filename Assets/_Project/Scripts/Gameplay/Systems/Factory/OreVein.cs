using System.Collections;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>
    /// A resource deposit in the overworld. Can be manually interacted with
    /// (gives a small amount) or connected to a ResourceExtractor for automated mining.
    /// Follows the EssenceSpawner pattern for respawn and persistence.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer), typeof(Collider))]
    public class OreVein : MonoBehaviour, IInteractable, IInteractPrompt, IInteractGesture, ISaveable
    {
        public InteractGesture Gesture => _isDepleted ? InteractGesture.None : InteractGesture.Mine;

        public string InteractPrompt
        {
            get
            {
                string name = veinData != null ? veinData.veinName : "Ore Vein";
                if (_isDepleted) return $"{name} — Depleted (regrowing)";
                int per = veinData != null ? veinData.yieldPerExtraction : 1;
                // An unlimited vein must say so: "1000 left" and "never runs out" lead to
                // completely different decisions about where to build.
                if (IsUnlimited) return $"{name} — Mine {per}  ·  Inexhaustible";
                return $"{name} — Mine {per} ({_remainingYield} left)";
            }
        }

        /// <summary>True when this vein never depletes.</summary>
        public bool IsUnlimited => veinData != null && veinData.IsUnlimited;

        [Header("Configuration")]
        public OreVeinData veinData;

        [Header("Persistence")]
        [SerializeField] [Tooltip("Unique identifier for this vein, used to persist depletion state across sessions.")] private string uniqueId;

        private MeshRenderer _meshRenderer;
        private Collider _collider;
        private int _remainingYield;
        private bool _isDepleted;
        private bool _loadedFromSave;
        private bool _started;
        private static MaterialPropertyBlock _propertyBlock;
        private ParticleSystem _chips, _motes;

        // --- Public API ---
        public OreVeinData VeinData => veinData;
        private bool _warnedLowYield;

        public int RemainingYield => _remainingYield;
        public bool IsDepleted => _isDepleted;
        public string UniqueId => uniqueId;
        private static readonly System.Collections.Generic.HashSet<OreVein> active = new();
        public static System.Collections.Generic.IReadOnlyCollection<OreVein> Active => active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => active.Clear();
        private void OnEnable() => active.Add(this);
        private void OnDisable() => active.Remove(this);

        public string SaveKey => "ore/" + uniqueId;
        public int Order => 10;
        public object Capture() => new OreVeinSaveEntry { veinId = uniqueId, remainingYield = RemainingYield };

        public void Restore(object snapshot)
        {
            if (snapshot is not OreVeinSaveEntry entry || entry.veinId != uniqueId)
                throw new System.ArgumentException("Wrong deposit snapshot for " + SaveKey);
            LoadRemainingYield(entry.remainingYield);
        }

        /// <summary>
        /// Restores the persisted yield. Called by SaveService before Start();
        /// Start() must not overwrite this state again.
        /// </summary>
        public void LoadRemainingYield(int yield)
        {
            StopAllCoroutines();
            // A vein retuned from Limited to Unlimited must not stay stuck on a depleted
            // count saved under the old configuration.
            if (IsUnlimited)
            {
                _remainingYield = int.MaxValue;
                _isDepleted = false;
                _loadedFromSave = true;
                ApplyVisuals();
                return;
            }
            _remainingYield = Mathf.Max(0, yield);
            _isDepleted = yield <= 0;
            _loadedFromSave = true;
            if (_started) ResumeSavedRespawn();
            ApplyVisuals();
        }

        private void Awake()
        {
            _meshRenderer = GetComponent<MeshRenderer>();
            _collider = GetComponent<Collider>();
        }

        /// <summary>
        /// Called after procedural spawning to assign vein configuration at runtime.
        /// Pass a deterministic <paramref name="persistentId"/> (e.g. derived from the
        /// realm seed) so the same vein keeps the same identity across regenerations.
        /// </summary>
        public void Initialize(OreVeinData data, string persistentId = null)
        {
            veinData = data;
            if (!string.IsNullOrEmpty(persistentId))
                uniqueId = persistentId;
            else if (string.IsNullOrEmpty(uniqueId))
                uniqueId = System.Guid.NewGuid().ToString();
        }

        private void Start()
        {
            _started = true;
            if (veinData == null) return;

            if (_loadedFromSave)
            {
                // Saved state already applied — only resume a pending respawn timer.
                ResumeSavedRespawn();
                ApplyVisuals();
                return;
            }

            // An unlimited vein has no depletion state to restore or wait out.
            if (IsUnlimited)
            {
                _remainingYield = int.MaxValue;
                _isDepleted = false;
                ApplyVisuals();
                return;
            }

            // Check if this vein was depleted and is still respawning
            float remaining = WorldState.GetRemainingRespawn(uniqueId, veinData.respawnTimeSeconds);
            if (remaining > 0f)
            {
                _isDepleted = true;
                _remainingYield = 0;
                StartCoroutine(RespawnCoroutine(remaining));
            }
            else
            {
                _remainingYield = veinData.totalYield;
                _isDepleted = false;
            }

            ApplyVisuals();
        }

        private void ResumeSavedRespawn()
        {
            if (!_isDepleted || veinData == null || !veinData.canRespawn) return;
            float remaining = WorldState.GetRemainingRespawn(uniqueId, veinData.respawnTimeSeconds);
            if (remaining > 0f) StartCoroutine(RespawnCoroutine(remaining));
            else Respawn();
        }

        private void OnValidate()
        {
#if UNITY_EDITOR
            // Validation can run while Unity is deserializing scene objects. Defer
            // renderer access and effect creation until the editor's next safe update.
            UnityEditor.EditorApplication.update -= RefreshValidatedVisuals;
            UnityEditor.EditorApplication.update += RefreshValidatedVisuals;
#endif
        }

#if UNITY_EDITOR
        private void RefreshValidatedVisuals()
        {
            UnityEditor.EditorApplication.update -= RefreshValidatedVisuals;
            if (this == null || UnityEditor.EditorUtility.IsPersistent(this)) return;
            // Prefab assets must not share a baked-in collection/respawn identity.
            if (string.IsNullOrEmpty(uniqueId)) uniqueId = System.Guid.NewGuid().ToString();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();
            ApplyVisuals();
        }

        private void OnDestroy() => UnityEditor.EditorApplication.update -= RefreshValidatedVisuals;
#endif

        /// <summary>
        /// Manual interaction: player collects a small amount by hand.
        /// </summary>
        public void Interact(GameObject user)
        {
            if (_isDepleted || veinData == null || veinData.resource == null) return;

            var inventory = user.GetComponent<IInventory>();
            if (inventory == null) return;

            int amount = IsUnlimited
                ? veinData.yieldPerExtraction
                : Mathf.Min(veinData.yieldPerExtraction, _remainingYield);
            if (amount <= 0) return;

            inventory.AddItem(veinData.resource, amount);
            SpawnChips(10);

            ResourceExtractedEvent.Publish(veinData.resource, amount);
            if (IsUnlimited) return;

            _remainingYield -= amount;
            WarnIfRunningOut();

            if (_remainingYield <= 0)
                Deplete();
        }

        /// <summary>
        /// Says so once when a vein is nearly spent. A vein that simply stopped yielding
        /// mid-swing read as a bug; this gives the player time to line up the next one.
        /// </summary>
        private void WarnIfRunningOut()
        {
            if (_warnedLowYield || veinData == null || IsUnlimited || _remainingYield <= 0) return;
            int full = Mathf.Max(1, veinData.totalYield);
            if (_remainingYield > full * 0.2f) return;

            _warnedLowYield = true;
            NotificationEvent.Publish(
                $"{veinData.veinName} is nearly exhausted ({_remainingYield} left)", NotificationKind.Warning);
        }

        /// <summary>
        /// Called by ResourceExtractor to extract resources automatically.
        /// Returns the actual amount extracted.
        /// </summary>
        public int Extract(int requestedAmount)
        {
            if (_isDepleted || veinData == null || veinData.resource == null) return 0;

            // An unlimited vein always satisfies the request in full, so an extractor
            // parked on one produces a steady rate forever.
            if (IsUnlimited)
            {
                if (requestedAmount > 0) SpawnChips(3);
                return Mathf.Max(0, requestedAmount);
            }

            int amount = Mathf.Min(requestedAmount, _remainingYield);
            _remainingYield -= amount;
            if (amount > 0) SpawnChips(3);

            if (_remainingYield <= 0)
                Deplete();

            return amount;
        }

        private void Deplete()
        {
            _isDepleted = true;
            _remainingYield = 0;
            SpawnChips(26); // the last swing crumbles the seam
            ApplyVisuals();

            if (veinData.canRespawn)
            {
                WorldState.RecordSpawnerCollection(uniqueId);
                StartCoroutine(RespawnCoroutine(veinData.respawnTimeSeconds));
            }
        }

        private IEnumerator RespawnCoroutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            Respawn();
        }

        private void Respawn()
        {
            _remainingYield = veinData.totalYield;
            _isDepleted = false;
            ApplyVisuals();
        }

        /// <summary>
        /// Single source of truth for the vein color — depleted veins are dimmed.
        /// (Previously SetDepleted and ApplyVisuals fought over the same property.)
        /// </summary>
        private void ApplyVisuals()
        {
            if (_meshRenderer == null) return;

            if (_propertyBlock == null) _propertyBlock = new MaterialPropertyBlock();
            Color color = veinData != null ? veinData.veinColor : Color.gray;
            if (_isDepleted) color *= 0.3f;
            // Inexhaustible veins read brighter than ordinary ones, so a player scanning a
            // valley can pick out the deposits worth building a factory next to without
            // walking up and reading each prompt.
            else if (IsUnlimited) color = Color.Lerp(color, Color.white, 0.35f) * 1.25f;

            // An inexhaustible vein also breathes light through the glint shader. URP/Lit
            // ignores _EmissionColor without its keyword, so this is safe on any material.
            Color glow = !_isDepleted && IsUnlimited && veinData != null ? veinData.veinColor * 0.45f : Color.black;

            _meshRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(ShaderIds.BaseColor, color);
            _propertyBlock.SetColor(ShaderIds.EmissionColor, glow);
            _meshRenderer.SetPropertyBlock(_propertyBlock);
            if(TryGetComponent<OreDepositVisual>(out var deposit))deposit.SetTint(color,glow);

            UpdateAmbientMotes();
        }

        /// <summary>Sparks of ore thrown off by a pick or an extractor.</summary>
        private void SpawnChips(int count)
        {
            if (!Application.isPlaying || veinData == null) return;
            if (_chips == null)
            {
                Color c = veinData.veinColor;
                _chips = EffectFactory.Create(transform, Vector3.up * 0.3f, new EffectFactory.Spec
                {
                    name = "VeinChips", colorA = Color.Lerp(c, Color.white, 0.35f), colorB = new Color(1f, 0.85f, 0.5f, 0.9f),
                    lifetime = 0.55f, speedMin = 1.5f, speedMax = 3.2f, sizeMin = 0.05f, sizeMax = 0.12f, gravity = 1.2f,
                    radius = 0.25f, maxParticles = 48, worldSpace = true
                });
            }
            EffectFactory.Burst(_chips, transform.position + Vector3.up * 0.35f, count);
        }

        /// <summary>
        /// Inexhaustible veins breathe a slow column of motes, so they can be spotted from
        /// across a valley. Runtime only; validation refreshes are deferred until a safe editor update.
        /// </summary>
        private void UpdateAmbientMotes()
        {
            if (!Application.isPlaying || veinData == null) return;
            bool want = IsUnlimited && !_isDepleted;
            if (want && _motes == null)
            {
                _motes = EffectFactory.Create(transform, Vector3.up * 0.2f, new EffectFactory.Spec
                {
                    name = "InexhaustibleMotes", colorA = Color.Lerp(veinData.veinColor, new Color(0.5f, 1f, 0.8f), 0.5f),
                    colorB = new Color(1f, 0.95f, 0.75f, 0.8f), lifetime = 2.6f, speedMin = 0.2f, speedMax = 0.45f,
                    sizeMin = 0.05f, sizeMax = 0.11f, gravity = -0.03f, radius = 0.6f, coneAngle = 12f, rate = 3f,
                    maxParticles = 14, loop = true, worldSpace = true, upward = true
                });
            }
            if (_motes == null) return;
            if (want && !_motes.isPlaying) _motes.Play();
            else if (!want && _motes.isPlaying) _motes.Stop();
        }
    }
}
