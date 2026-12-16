using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Interaction
{
    /// <summary>
    /// Invisible trigger volume that reports when the player enters it (objective
    /// checkpoints such as "reached the Jade Terrace").
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class WorldTrigger : MonoBehaviour
    {
        private void OnDisable() => SceneRegistry<WorldTrigger>.Unregister(this);

        private void OnEnable() => SceneRegistry<WorldTrigger>.Register(this);

        [SerializeField] private string triggerId = "trigger";
        [SerializeField] [Tooltip("Fire every time the player enters instead of only once.")] private bool repeatable;
        [SerializeField] [Tooltip("Optional message shown when the trigger fires.")] private string message;

        private bool _fired;

        public string TriggerId => triggerId;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        public void Initialize(string id, string text, bool repeat = false)
        {
            triggerId = id; message = text; repeatable = repeat;
        }

        private void OnTriggerEnter(Collider other)
        {
            // A same-scene load can roll discovery back without recreating this volume.
            int site = CultivationGame.Data.ValleyJourney.IndexOf(triggerId);
            if (!repeatable && (site >= 0 ? CultivationGame.Data.ValleyJourney.Found(site) : _fired)) return;
            if (!other.CompareTag("Player") && other.GetComponentInParent<CultivationGame.Player.PlayerStats>() == null) return;
            _fired = true;
            WorldTriggerReachedEvent.Publish(triggerId);
            if (!string.IsNullOrEmpty(message)) NotificationEvent.Publish(message, NotificationKind.Success);
        }
    }
}
