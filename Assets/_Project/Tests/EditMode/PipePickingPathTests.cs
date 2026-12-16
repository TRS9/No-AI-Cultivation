using System.Collections.Generic;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Gameplay.Factory;

namespace CultivationGame.Tests
{
    public class PipePickingPathTests
    {
        [Test]
        public void RoutingModesProduceTheExpectedCenterlines()
        {
            var a = new SpiritPipeRoute.Socket(new Vector3(0, 1, 0), Vector3.right);
            var b = new SpiritPipeRoute.Socket(new Vector3(8, 1, 6), Vector3.left);
            var direct = SpiritPipeRoute.Build(a, b, null, null, PipeRoutingMode.Direct);
            var rightAngle = SpiritPipeRoute.Build(a, b, null, null, PipeRoutingMode.RightAngle);
            var rounded = SpiritPipeRoute.Build(a, b, null, null, PipeRoutingMode.Rounded);
            var curved = SpiritPipeRoute.Build(a, b, null, null, PipeRoutingMode.Curved);
            Assert.That(direct.Count, Is.EqualTo(2));
            Assert.That(rightAngle.Count, Is.EqualTo(3));
            Assert.That(rounded.Count, Is.GreaterThan(2));
            Assert.That(curved.Count, Is.GreaterThan(8));
            Assert.That(SpiritPipeRoute.Length(direct), Is.LessThan(SpiritPipeRoute.Length(rightAngle)));
        }

        [Test]
        public void DenseStraightRunNeedsOnePickingSegment()
        {
            var points = new List<Vector3>();
            for (int i = 0; i <= 200; i++) points.Add(Vector3.right * (i * .1f));
            var reduced = new List<Vector3>();
            PipePickingPath.Simplify(points, reduced);
            Assert.That(reduced.Count, Is.EqualTo(2));
            Assert.That(reduced[0], Is.EqualTo(points[0]));
            Assert.That(reduced[^1], Is.EqualTo(points[^1]));
        }

        [Test]
        public void GradedCurvedRunStaysInsidePickingCapsules()
        {
            var points = SpiritPipeRoute.Build(
                new SpiritPipeRoute.Socket(new Vector3(1,1,0), Vector3.right),
                new SpiritPipeRoute.Socket(new Vector3(10,4,8), Vector3.left),
                new Bounds(new Vector3(0,1,0), new Vector3(2,2,2)),
                new Bounds(new Vector3(11,4,8), new Vector3(2,2,2)));
            var reduced = new List<Vector3>();
            PipePickingPath.Simplify(points, reduced);
            Assert.That(reduced.Count, Is.LessThan(points.Count / 2));
            for (int i = 1; i < points.Count; i++)
                for (int sample = 0; sample <= 4; sample++)
                {
                    var point = Vector3.Lerp(points[i-1], points[i], sample / 4f);
                    float nearest = float.PositiveInfinity;
                    for (int j = 1; j < reduced.Count; j++)
                    {
                        var span = reduced[j] - reduced[j-1];
                        float t = Mathf.Clamp01(Vector3.Dot(point - reduced[j-1], span) / span.sqrMagnitude);
                        nearest = Mathf.Min(nearest, Vector3.Distance(point, reduced[j-1] + span * t));
                    }
                    Assert.That(nearest, Is.LessThanOrEqualTo(PipePickingPath.MaxDeviation + .0001f));
                    Assert.That(nearest + SpiritPipeVisual.Radius, Is.LessThan(.18f));
                }
        }
    }
}
