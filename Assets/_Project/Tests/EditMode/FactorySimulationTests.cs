using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Tests
{
    public sealed class FactorySimulationTests
    {
        [TestCase(30)]
        [TestCase(240)]
        public void ProductionIsIndependentOfFrameRate(int fps)
        {
            var clock = new FactorySimulation();
            var machine = new MachineModel();
            int output = 0;
            void Tick()
            {
                if (!machine.Running) machine.Begin(1.5);
                machine.Advance(FactorySimulation.Step, false, true, true);
                if (!machine.Ready) return;
                output++;
                machine.Finish();
            }
            for (int i = 0; i < 3600 * fps; i++) clock.Advance(1d / fps, Tick);
            Assert.That(clock.Ticks, Is.EqualTo(36000));
            Assert.That(output, Is.EqualTo(2400));
        }

        [Test]
        public void OneHourAdvanceMatchesIndividualTicksAndPreservesTransportRemainder()
        {
            static (long, int) Run(int steps)
            {
                var sim = new FactorySimulation();
                var transport = new TransportModel();
                int sent = 0;
                void Step() { if (transport.Due(FactorySimulation.Step, .35)) sent++; }
                for (int i = 0; i < steps; i++) sim.Advance(3600d / steps, Step);
                return (sim.Ticks, sent);
            }
            Assert.That(Run(1), Is.EqualTo((36000L, 10285)));
            Assert.That(Run(36000), Is.EqualTo(Run(1)));
        }

        [Test]
        public void MovingSourceDoesNotRebuildConduitGraphOrReverseShortRangeConnections()
        {
            var grid = new QiGridModel();
            grid.Set(0, Vector3.zero, 5);
            grid.Set(1, Vector3.right * 4, 5);
            grid.Set(2, Vector3.right * 8, 2);
            grid.Connect(3, Vector3.zero, 1);
            Assert.IsTrue(grid.Connected(2));
            Assert.That(grid.Link(2), Is.EqualTo(1));
            grid.Connect(3, Vector3.right * 8, 1);
            Assert.IsFalse(grid.Connected(0));
            Assert.That(grid.Rebuilds, Is.EqualTo(1));
            grid.Set(2, Vector3.right * 6, 2);
            grid.Connect(3, Vector3.right * 6, 1);
            Assert.IsTrue(grid.Connected(0));
            Assert.That(grid.Rebuilds, Is.EqualTo(2));
        }
    }
}
