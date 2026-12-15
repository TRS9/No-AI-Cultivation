using UnityEngine;
using UnityEngine.InputSystem;
using CultivationGame.Core;

namespace CultivationGame.Player
{
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private float interactionRadius = 2f;
        [SerializeField] private LayerMask interactableLayer;
        [SerializeField] private InputActionReference interactAction;

        [Tooltip("How often (in seconds) the nearby-interactable check runs. Lower = more responsive, higher = cheaper.")]
        [SerializeField] private float checkInterval = 0.15f;

        [Tooltip("Loose items this close are picked up automatically. 0 disables it.")]
        [SerializeField] private float autoCollectRadius = 1.6f;

        private const int MaxNearby = 10;
        private readonly Collider[] _nearbyColliders = new Collider[MaxNearby];
        private int _nearbyCount;
        private bool _promptVisible;
        private float _nextCheckTime;
        private string _lastLabel = "";
        private IInteractable _best;

        /// <summary>The interactable the prompt currently refers to (closest in range).</summary>
        public IInteractable CurrentTarget => _best;

        private void OnEnable()
        {
            if (interactAction != null)
                interactAction.action.performed += AttemptInteraction;
        }

        private void OnDisable()
        {
            if (interactAction != null)
                interactAction.action.performed -= AttemptInteraction;
        }

        private void Update()
        {
            if (Time.time < _nextCheckTime) return;
            _nextCheckTime = Time.time + checkInterval;

            _nearbyCount = Physics.OverlapSphereNonAlloc(transform.position, interactionRadius, _nearbyColliders,
                interactableLayer | PhysicsLayers.InteractionMask, QueryTriggerInteraction.Collide);
            _best = FindClosest();
            bool visible = _best != null;

            if (visible != _promptVisible)
            {
                _promptVisible = visible;
                InteractPromptChangedEvent.Publish(visible);
            }

            string label = visible ? DescribeTarget(_best) : "";
            if (label != _lastLabel)
            {
                _lastLabel = label;
                InteractTargetChangedEvent.Publish(label);
            }

            AutoCollect();
        }

        /// <summary>
        /// Sweeps up loose items you walk over. Pressing E on every single dropped herb is
        /// busywork, but only free-floating pickups opt in — veins, machines and anything
        /// else with a real choice attached still need a deliberate interaction.
        /// </summary>
        private void AutoCollect()
        {
            if (autoCollectRadius <= 0f) return;
            float sqrRadius = autoCollectRadius * autoCollectRadius;

            for (int i = 0; i < _nearbyCount; i++)
            {
                var col = _nearbyColliders[i];
                if (col == null) continue;
                if ((col.transform.position - transform.position).sqrMagnitude > sqrRadius) continue;

                var pickup = col.GetComponentInParent<IAutoCollectable>();
                if (pickup == null) continue;
                pickup.Interact(gameObject);
            }
        }

        private IInteractable FindClosest()
        {
            // Interact with the closest interactable, not the first overlap hit —
            // overlap results come back in arbitrary order.
            IInteractable best = null;
            float bestSqrDist = float.MaxValue;

            for (int i = 0; i < _nearbyCount; i++)
            {
                var col = _nearbyColliders[i];
                if (col == null) continue;

                var interactable = col.GetComponentInParent<IInteractable>();
                if (interactable == null) continue;
                if (interactable is MonoBehaviour mb && (!mb.isActiveAndEnabled)) continue;

                // Unity's exact ClosestPoint excludes terrain and non-convex meshes.
                Vector3 nearest = col is BoxCollider || col is SphereCollider || col is CapsuleCollider || col is MeshCollider mesh &&
                    mesh.convex
                    ? col.ClosestPoint(transform.position) : col.ClosestPointOnBounds(transform.position);
                float sqrDist = (nearest - transform.position).sqrMagnitude;
                if (sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    best = interactable;
                }
            }
            return best;
        }

        private static string DescribeTarget(IInteractable target)
        {
            if (target is IInteractPrompt prompt)
            {
                string text = prompt.InteractPrompt;
                if (!string.IsNullOrEmpty(text)) return text;
            }
            if (target is MonoBehaviour mb) return mb.gameObject.name;
            return "Interact";
        }

        /// <summary>Raised just before the player interacts with something (drives the gesture animation).</summary>
        public event System.Action<IInteractable> Interacted;

        private void AttemptInteraction(InputAction.CallbackContext context)
        {
            _best = FindClosest();
            if (_best == null) return;
            Interacted?.Invoke(_best);
            _best.Interact(gameObject);
            // Refresh the label right away — mining, taking items etc. change it.
            _nextCheckTime = 0f;
        }
    }
}
