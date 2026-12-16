using System.Collections;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Gameplay.Save;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Interaction
{
    /// <summary>
    /// A spirit barrier that only cultivators of a given realm can pass. It dissolves
    /// (collider off, panels sink) the moment the player's realm satisfies it — the
    /// reward beat of the first breakthrough.
    /// </summary>
    public class RealmGate : MonoBehaviour, IInteractable, IInteractPrompt, ISaveable
    {
        [SerializeField] [Tooltip("Realm needed to pass. Null = always open.")] private RealmDefinition requiredRealm;
        [SerializeField] [Tooltip("Renderers/colliders of the barrier that dissolve when the gate opens.")] private GameObject barrier;
        [SerializeField] [Tooltip("Optional particle burst played when the gate opens.")] private ParticleSystem openEffect;
        [SerializeField] [Tooltip("Player-facing name of the gate.")] private string gateName = "Spirit Gate";
        [SerializeField] private float openDuration = 1.6f;

        private PlayerStats _stats;
        private bool _open;
        private bool _opening;
        private Renderer[] _barrierRenderers;
        private Collider[] _barrierColliders;
        private Vector3[] _closedScales;
        private bool[] _rendererEnabled;
        private bool[] _colliderEnabled;

        public bool IsOpen => _open;
        public string InteractPrompt =>
            _open ? $"{gateName} — Open" : $"{gateName} — Requires {(requiredRealm != null ? requiredRealm.realmName : "?")}";

        public string SaveKey => "RealmGate/" + gateName;
        public int Order => 33;
        public object Capture() =>
            Meets();
        public void Restore(object snapshot)
        {
            RestoreWorldState();
        }

        private void Start()
            => RestoreWorldState();

        public void RestoreWorldState()
        {
            if (barrier == null) barrier = gameObject;
            if (_barrierRenderers == null)
            {
                _barrierRenderers = barrier.GetComponentsInChildren<Renderer>(true);
                _barrierColliders = barrier.GetComponentsInChildren<Collider>(true);
                _closedScales = new Vector3[_barrierRenderers.Length];
                _rendererEnabled = new bool[_barrierRenderers.Length];
                _colliderEnabled = new bool[_barrierColliders.Length];
                for (int i = 0; i < _barrierRenderers.Length; i++)
                {
                    _closedScales[i] = _barrierRenderers[i].transform.localScale;
                    _rendererEnabled[i] = _barrierRenderers[i].enabled;
                }
                for (int i = 0; i < _barrierColliders.Length; i++) _colliderEnabled[i] = _barrierColliders[i].enabled;
            }
            StopAllCoroutines();
            if (openEffect != null) openEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _open = _opening = false;
            for (int i = 0; i < _barrierRenderers.Length; i++)
            {
                _barrierRenderers[i].transform.localScale = _closedScales[i];
                _barrierRenderers[i].enabled = _rendererEnabled[i];
            }
            for (int i = 0; i < _barrierColliders.Length; i++) _barrierColliders[i].enabled = _colliderEnabled[i];
            if (Meets()) SetOpenImmediate();
        }

        private void OnEnable()
        {
            SaveRegistry.Register(this);
            // The only thing that can satisfy the gate is the player's realm changing,
            // which is already broadcast — no need to re-check twice a second forever.
            EventBus<RealmChangedEvent>.Subscribe(ReceiveRealmChanged);
            EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);
        }

        private void OnDisable()
        {
            SaveRegistry.Unregister(this);
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
        }

        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => HandlePlayerSpawned(value.Player);

        private void HandlePlayerSpawned(GameObject player)
        {
            _stats = player != null ? player.GetComponent<PlayerStats>() : null;
            TryOpen();
        }

        private void ReceiveRealmChanged(RealmChangedEvent value) => HandleRealmChanged(value.RealmName, value.SubStage);

        private void HandleRealmChanged(string realmName, string subStage) => TryOpen();

        private void TryOpen()
        {
            if (_open || _opening) return;
            if (Meets()) StartCoroutine(OpenRoutine());
        }

        private bool Meets()
        {
            if (requiredRealm == null) return true;
            if (_stats == null)
            {
                var player = Services.PlayerObject;
                if (player != null) _stats = player.GetComponent<PlayerStats>();
            }
            return _stats != null && _stats.currentRealm != null && _stats.currentRealm.realmIndex >= requiredRealm.realmIndex;
        }

        public void Interact(GameObject user)
        {
            if (_open) return;
            if (Meets()) { if (!_opening) StartCoroutine(OpenRoutine()); return; }
            NotificationEvent.Publish($"{gateName}: only {requiredRealm.realmName} cultivators may pass. Break through first.",
                NotificationKind.Warning);
        }

        private void SetOpenImmediate()
        {
            _open = true;
            foreach (var col in barrier.GetComponentsInChildren<Collider>()) col.enabled = false;
            foreach (var r in barrier.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        private IEnumerator OpenRoutine()
        {
            _opening = true;
            foreach (var col in barrier.GetComponentsInChildren<Collider>()) col.enabled = false;
            if (openEffect != null) openEffect.Play();
            NotificationEvent.Publish($"{gateName} recognises your cultivation and dissolves.", NotificationKind.Success);
            WorldTriggerReachedEvent.Publish("gate_opened");
            var renderers = barrier.GetComponentsInChildren<Renderer>();
            var starts = new Vector3[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) starts[i] = renderers[i].transform.localScale;
            float t = 0f;
            while (t < openDuration)
            {
                t += Time.deltaTime;
                float k = 1f - Mathf.SmoothStep(0f, 1f, t / openDuration);
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i] != null) renderers[i].transform.localScale = new Vector3(starts[i].x, starts[i].y * k, starts[i].z);
                yield return null;
            }
            foreach (var r in renderers) if (r != null) r.enabled = false;
            _open = true;
            _opening = false;
        }
    }
}
