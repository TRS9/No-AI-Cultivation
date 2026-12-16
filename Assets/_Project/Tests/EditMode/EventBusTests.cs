using System.IO;
using System.Text.RegularExpressions;
using CultivationGame.Core;
using NUnit.Framework;

namespace CultivationGame.Tests
{
    public class EventBusTests
    {
        private readonly struct Signal : IGameEvent
        {
            public int Value { get; }
            public Signal(int value) => Value = value;
        }

        [Test]
        public void DispatchAndResetRemainIsolatedAcrossSessions()
        {
            int sum = 0;
            void Add(Signal signal) => sum += signal.Value;
            EventBus<Signal>.Subscribe(Add);
            try
            {
                EventBus<Signal>.Raise(new Signal(2));
                Assert.AreEqual(2, sum);
                EventBus<Signal>.Unsubscribe(Add);
                EventBus<Signal>.Raise(new Signal(4));
                Assert.AreEqual(2, sum);
                for (int i = 0; i < 2; i++)
                {
                    EventBus<Signal>.Subscribe(Add);
                    EventBus.ResetAll();
                    EventBus<Signal>.Raise(new Signal(8));
                    Assert.AreEqual(2, sum);
                }
            }
            finally
            {
                EventBus<Signal>.Unsubscribe(Add);
            }
        }

        [Test]
        public void FaultyListenerDoesNotSuppressLaterListeners()
        {
            int total = 0;
            void Fail(Signal _) => throw new System.InvalidOperationException("test failure");
            void Record(Signal s) => total += s.Value;
            EventBus<Signal>.Subscribe(Fail);
            EventBus<Signal>.Subscribe(Record);
            try
            {
                UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new Regex(@"Event .*Signal failed in"));
                EventBus<Signal>.Raise(new Signal(3));
                Assert.AreEqual(3, total);
            }
            finally
            {
                EventBus<Signal>.Unsubscribe(Fail);
                EventBus<Signal>.Unsubscribe(Record);
            }
        }

        [Test]
        public void StableDispatchDoesNotAllocate()
        {
            int total = 0;
            void Record(Signal s) => total += s.Value;
            EventBus<Signal>.Subscribe(Record);
            try
            {
                EventBus<Signal>.Raise(new Signal(1));
                long start = System.GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 1000; i++) EventBus<Signal>.Raise(new Signal(1));
                long bytes = System.GC.GetAllocatedBytesForCurrentThread() - start;
                Assert.AreEqual(0, bytes);
                Assert.AreEqual(1001, total);
            }
            finally { EventBus<Signal>.Unsubscribe(Record); }
        }

        [Test]
        public void RuntimeSubscriptionsHaveMatchingUnsubscriptions()
        {
            var subscription = new Regex(@"EventBus<(?<type>\w+)>\.Subscribe\((?<handler>\w+)\);");
            foreach (var path in Directory.EnumerateFiles("Assets/_Project/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                string source = File.ReadAllText(path);
                foreach (Match match in subscription.Matches(source))
                    StringAssert.Contains(match.Value.Replace(".Subscribe(", ".Unsubscribe("), source, path);
            }
        }
    }
}
