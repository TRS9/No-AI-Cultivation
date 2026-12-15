using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Gameplay.World;

namespace CultivationGame.Tests
{
    public class AuthoredTrailNetworkTests
    {
        private GameObject _root;
        private AuthoredTrailNetwork _network;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Trail clearance test");
            _network = _root.AddComponent<AuthoredTrailNetwork>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void ClearanceUsesWorldXZAndIncludesTheFeatheredShoulder()
        {
            _network.SetTrails(new[] { new AuthoredTrailNetwork.Trail(4,
                new Vector3(100, 0, 200), new Vector3(100, 20, 210)) });
            Assert.That(_network.DistanceToEdge(new Vector2(100, 205)), Is.EqualTo(-2).Within(.001f));
            Assert.That(_network.DistanceToEdge(new Vector2(102, 205)), Is.EqualTo(0).Within(.001f));
            Assert.That(_network.DistanceToEdge(new Vector2(102.7f, 205)), Is.EqualTo(.7f).Within(.001f));
        }

        [Test]
        public void EndCapsDoNotExtendAnInfiniteStripBeyondThePath()
        {
            _network.SetTrails(new[] { new AuthoredTrailNetwork.Trail(2, Vector3.zero, Vector3.forward * 10) });
            Assert.That(_network.DistanceToEdge(new Vector2(0, 12)), Is.EqualTo(1).Within(.001f));
            Assert.That(_network.DistanceToEdge(new Vector2(0, 100)), Is.EqualTo(float.PositiveInfinity));
        }

        [Test]
        public void JunctionUsesTheNearestTrailRegardlessOfRouteOrder()
        {
            _network.SetTrails(new[] {
                new AuthoredTrailNetwork.Trail(2, Vector3.left * 10, Vector3.right * 10),
                new AuthoredTrailNetwork.Trail(4, Vector3.back * 10, Vector3.forward * 10) });
            Assert.That(_network.DistanceToEdge(new Vector2(1, 3)), Is.EqualTo(-1).Within(.001f));
        }

        [Test]
        public void ReplacingRoutesClearsOldBoundsAndSupportsEmptyData()
        {
            _network.SetTrails(new[] { new AuthoredTrailNetwork.Trail(2, Vector3.zero, Vector3.forward * 10) });
            _network.SetTrails(new[] { new AuthoredTrailNetwork.Trail(2, Vector3.right * 100, new Vector3(100, 0, 10)) });
            Assert.That(_network.DistanceToEdge(new Vector2(0, 5)), Is.EqualTo(float.PositiveInfinity));
            Assert.That(_network.DistanceToEdge(new Vector2(100, 5)), Is.EqualTo(-1).Within(.001f));
            _network.SetTrails(null);
            Assert.That(_network.DistanceToEdge(new Vector2(100, 5)), Is.EqualTo(float.PositiveInfinity));
        }

        [Test]
        public void RepeatedPointsDoNotProduceNaN()
        {
            _network.SetTrails(new[] { new AuthoredTrailNetwork.Trail(2, Vector3.zero, Vector3.zero, Vector3.forward * 10) });
            Assert.That(_network.DistanceToEdge(new Vector2(0, 5)), Is.EqualTo(-1).Within(.001f));
        }
    }
}
