using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Player;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Effects
{
    /// <summary>
    /// What Spirit Sense actually senses.
    ///
    /// Entering Spirit Sense (by meditating) used to do nothing but detach the camera —
    /// the realm's spiritSenseRange only set how far you could zoom out. Now extending
    /// your awareness reveals what is around you: ore veins, hostiles and loose spirit
    /// essence get a ring on the ground, out to the range your realm affords.
    ///
    /// That turns the ladder's perception stat into a capability the player can feel —
    /// a deeper cultivator genuinely finds more — instead of a camera limit.
    /// </summary>
    public class SpiritSenseVision : MonoBehaviour
    {
        private static readonly Color VeinColor = new Color(1f, 0.72f, 0.25f, 0.85f);
        /// <summary>Unlimited veins ring in pale gold-white — brighter than an ordinary vein.</summary>
        private static readonly Color UnlimitedVeinColor = new Color(1f, 0.95f, 0.72f, 0.95f);
        private static readonly Color EnemyColor = new Color(1f, 0.3f, 0.28f, 0.9f);
        private static readonly Color EssenceColor = new Color(0.45f, 0.9f, 1f, 0.85f);
        private static readonly Color RangeColor = new Color(0.6f, 0.75f, 1f, 0.28f);

        private const float RescanInterval = 0.4f;
        private const float MarkerRadius = 1.1f;
        private const int MaxMarkers = 48;
        private const float DefaultRange = 30f;

        private readonly List<LineRenderer> _markers = new();
        private readonly Collider[] _hits = new Collider[256];
        private LineRenderer _rangeRing;
        private PlayerStats _stats;
        private Transform _player;
        private bool _active;
        private float _nextScan;
        private int _scanMask;

        /// <summary>
        /// Creates itself so no scene or prefab has to carry the component. It is a
        /// player-wide sense, not a property of any one scene's contents.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var host = new GameObject("Spirit Sense");
            host.AddComponent<SpiritSenseVision>();
            SceneLoader.Keep(host, true);
        }

        private void Awake()
        {
            // Everything except terrain and water: those are huge colliders that would
            // swamp the overlap buffer and crowd out the things worth seeing.
            int terrain = LayerMask.NameToLayer("Terrain");
            _scanMask = ~0;
            if (terrain >= 0) _scanMask &= ~(1 << terrain);
            _scanMask &= ~(1 << 4); // built-in Water
        }

        private void OnEnable()
        {
            EventBus<MeditationToggledEvent>.Subscribe(ReceiveMeditationToggled);
            EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);
        }

        private void OnDisable()
        {
            EventBus<MeditationToggledEvent>.Unsubscribe(ReceiveMeditationToggled);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
            SetActive(false);
        }

        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => HandlePlayerSpawned(value.Player);

        private void HandlePlayerSpawned(GameObject player)
        {
            _player = player != null ? player.transform : null;
            _stats = player != null ? player.GetComponent<PlayerStats>() : null;
            if (_active) SetActive(false); // the old scene's sense is meaningless now
        }

        private void ReceiveMeditationToggled(MeditationToggledEvent value) => HandleMeditation(value.IsMeditating);

        private void HandleMeditation(bool meditating) => SetActive(meditating);

        private void SetActive(bool value)
        {
            _active = value;
            if (!value) HideAll();
            else _nextScan = 0f;
        }

        private void Update()
        {
            if (!_active) return;
            if (!ResolvePlayer()) return;
            if (Time.time < _nextScan) return;
            _nextScan = Time.time + RescanInterval;
            Scan();
        }

        private bool ResolvePlayer()
        {
            if (_player != null) return true;
            var current = PlayerPersistence.Current;
            if (current == null) return false;
            _player = current.transform;
            _stats = current.GetComponent<PlayerStats>();
            return true;
        }

        private float Range =>
            _stats != null && _stats.currentRealm != null && _stats.currentRealm.spiritSenseRange > 0f
                ? _stats.currentRealm.spiritSenseRange : DefaultRange;

        private void Scan()
        {
            float range = Range;
            Vector3 origin = _player.position;

            // The perimeter of your awareness, so the range your realm grants is visible.
            _rangeRing ??= RangeRing.CreateCircle(transform, "SenseRange", range, RangeColor, 0.05f);
            RangeRing.LayoutCircle(_rangeRing, origin, range);
            RangeRing.SetColor(_rangeRing, RangeColor);
            _rangeRing.enabled = true;

            int count = Physics.OverlapSphereNonAlloc(origin, range, _hits, _scanMask, QueryTriggerInteraction.Collide);
            int used = 0;

            for (int i = 0; i < count && used < MaxMarkers; i++)
            {
                var col = _hits[i];
                if (col == null) continue;

                if (!Classify(col, out Color color, out Transform anchor)) continue;
                if (anchor == null || anchor == _player) continue;

                var marker = MarkerAt(used++);
                RangeRing.LayoutCircle(marker, anchor.position, MarkerRadius);
                RangeRing.SetColor(marker, color);
                marker.enabled = true;
            }

            for (int i = used; i < _markers.Count; i++) _markers[i].enabled = false;
        }

        /// <summary>Decides whether a collider is worth revealing, and in what colour.</summary>
        private static bool Classify(Collider col, out Color color, out Transform anchor)
        {
            color = default;
            anchor = null;

            var vein = col.GetComponentInParent<OreVein>();
            if (vein != null && !vein.IsDepleted)
            {
                // Inexhaustible nodes get their own colour. Spirit Sense is how a player
                // surveys a realm before committing to a factory site, so "this one never
                // runs out" is exactly the thing the survey needs to tell them.
                color = vein.IsUnlimited ? UnlimitedVeinColor : VeinColor;
                anchor = vein.transform;
                return true;
            }

            var enemy = col.GetComponentInParent<EnemyAI>();
            if (enemy != null && !enemy.IsDead) { color = EnemyColor; anchor = enemy.transform; return true; }

            var essence = col.GetComponentInParent<SpiritEssence>();
            if (essence != null) { color = EssenceColor; anchor = essence.transform; return true; }

            var pickup = col.GetComponentInParent<ItemPickup>();
            if (pickup != null) { color = EssenceColor; anchor = pickup.transform; return true; }

            return false;
        }

        private LineRenderer MarkerAt(int index)
        {
            while (_markers.Count <= index)
                _markers.Add(RangeRing.CreateCircle(transform, $"Sense_{_markers.Count}", MarkerRadius, VeinColor, 0.07f, 24));
            return _markers[index];
        }

        private void HideAll()
        {
            if (_rangeRing != null) _rangeRing.enabled = false;
            foreach (var m in _markers) if (m != null) m.enabled = false;
        }
    }
}
