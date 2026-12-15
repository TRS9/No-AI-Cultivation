using System.Collections.Generic;
using CultivationGame.Core;
using UnityEngine;

namespace CultivationGame.Systems
{
    // One visual clock per session for all authored pivots.
    public sealed class WorkshopAnimation : MonoBehaviour
    {
        private readonly List<MachineMechanism> machines = new();
        private readonly List<MachineView> views = new();
        private int cursor;
        private float credit;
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

        public static void Register(MachineView view)
        {
            if (!Application.isPlaying) return;
            var clock = Services.Get<WorkshopAnimation>();
            if (!clock) clock = new GameObject("Workshop animation").AddComponent<WorkshopAnimation>();
            if (!clock.views.Contains(view)) clock.views.Add(view);
        }

        public static void Unregister(MachineView view)
        {
            var clock = Services.Get<WorkshopAnimation>();
            if (clock) clock.views.Remove(view);
        }

        private void LateUpdate()
        {
            if (machines.Count == 0 && views.Count == 0) return;
            var player = CultivationGame.Player.PlayerPersistence.Current;
            var position = player ? player.transform.position : Vector3.zero;
            // Stagger the 10 Hz status and range checks across rendered frames.
            credit = Mathf.Min(views.Count, credit + views.Count * Time.deltaTime * 10);
            while (credit >= 1 && views.Count != 0)
            {
                credit -= 1;
                if (cursor >= views.Count) cursor = 0;
                var view = views[cursor++];
                if (view) view.RefreshVisual(.1f, player, position);
            }
            foreach (var mechanism in machines)
            {
                if (!mechanism || (player && (mechanism.transform.position - position).sqrMagnitude > 3600)) continue;
                mechanism.Animate(Time.deltaTime);
            }
        }
    }
}
