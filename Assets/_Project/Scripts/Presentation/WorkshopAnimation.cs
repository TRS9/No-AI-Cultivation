using System.Collections.Generic;
using CultivationGame.Core;
using UnityEngine;

namespace CultivationGame.Systems
{
    // One visual clock per session for all authored pivots.
    public sealed class WorkshopAnimation : MonoBehaviour
    {
        private readonly List<MachineMechanism> machines = new();
        private void Awake() => Services.Register(this);
        private void OnDestroy() => Services.Unregister(this);

        public static void Register(MachineMechanism machine)
        {
            if (!Application.isPlaying) return;
            var clock = Services.Get<WorkshopAnimation>();
            if (!clock) clock = new GameObject("Workshop animation").AddComponent<WorkshopAnimation>();
            if (!clock.machines.Contains(machine)) clock.machines.Add(machine);
        }

        public static void Unregister(MachineMechanism machine)
        {
            var clock = Services.Get<WorkshopAnimation>();
            if (clock) clock.machines.Remove(machine);
        }

        private void LateUpdate()
        {
            if (machines.Count == 0) return;
            var player = CultivationGame.Player.PlayerPersistence.Current;
            var position = player ? player.transform.position : Vector3.zero;
            foreach (var mechanism in machines)
            {
                if (!mechanism || (player && (mechanism.transform.position - position).sqrMagnitude > 3600)) continue;
                mechanism.Animate(Time.deltaTime);
            }
        }
    }
}
