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
