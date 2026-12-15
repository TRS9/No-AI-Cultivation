using System;
using System.Collections.Generic;
using CultivationGame.Core;
using UnityEngine;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    public interface IFactoryNode
    {
        void FactoryTick(float delta);
    }

    /// <summary>Boot owns the clock. Direct entry into a development scene creates a scene-local clock.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class FactoryTicker : MonoBehaviour
    {
        private readonly FactorySimulation _simulation = new();
        private readonly List<IFactoryNode> _nodes = new();
        private readonly List<IFactoryNode> _snapshot = new();
        private Action _step;
        private static readonly Unity.Profiling.ProfilerMarker Work = new("Cultivation.Factory");
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        public double LastFrameMs { get; private set; }
        public long Ticks => _simulation.Ticks;
#endif

        private void Awake()
        {
            _step = Step;
            Services.Register(this);
        }

        private void OnDestroy() => Services.Unregister(this);

        internal static FactoryTicker Ensure()
        {
            var ticker = Services.Get<FactoryTicker>();
            return ticker ? ticker : new GameObject("Factory clock").AddComponent<FactoryTicker>();
        }

        public static void Register(IFactoryNode node)
        {
            if (!Application.isPlaying) return;
            var ticker = Ensure();
            if (!ticker._nodes.Contains(node)) ticker._nodes.Add(node);
        }

        public static void Unregister(IFactoryNode node)
        {
            var ticker = Services.Get<FactoryTicker>();
            if (ticker) ticker._nodes.Remove(node);
        }

        private void LateUpdate()
        {
            var network = Services.Get<QiNetwork>();
            if (network && network.isActiveAndEnabled) network.RefreshIfDirty();
            var visuals = SceneRegistry<SpiritPipeVisual>.All;
            for (int i = visuals.Count - 1; i >= 0; --i)
                if (visuals[i]) visuals[i].RefreshFlow(Time.deltaTime);
        }

        private void Update()
        {
            var background = Services.Get<IBackgroundProduction>();
            if (_nodes.Count == 0 && !Services.Get<QiNetwork>() && background == null) return;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            using (Work.Auto()) _simulation.Advance(Time.deltaTime, _step);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            LastFrameMs = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000d / System.Diagnostics.Stopwatch.Frequency;
#endif
        }

        private void Step()
        {
            var network = Services.Get<QiNetwork>();
            const float delta = (float)FactorySimulation.Step;
            if (network && network.isActiveAndEnabled) network.BeginStep(delta);
            // Callbacks can place or dismantle a machine. New nodes join on the next tick.
            _snapshot.Clear();
            _snapshot.AddRange(_nodes);
            foreach (var node in _snapshot)
                if (node is MonoBehaviour behaviour && behaviour && behaviour.isActiveAndEnabled)
                    node.FactoryTick(delta);
            if (network && network.isActiveAndEnabled) network.EndStep(delta);
            Services.Get<IBackgroundProduction>()?.Step();
            _snapshot.Clear();
        }
    }
}
