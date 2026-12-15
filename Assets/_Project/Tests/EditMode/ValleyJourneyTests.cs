using CultivationGame.Data;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Gameplay.World;
using CultivationGame.Persistence;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Tests
{
    public sealed class ValleyJourneyTests
    {
        [SetUp, TearDown]
        public void ResetJourney() => ValleyJourney.Reset();

        [Test]
        public void OldSavesStartWithoutSeals()
        {
            var old = JsonUtility.FromJson<SaveData>("{\"schemaVersion\":2}");
            ValleyJourney.Restore(old.journey);
            Assert.AreEqual(0, ValleyJourney.Count);
            Assert.IsFalse(ValleyJourney.Ready);
        }

        [Test]
        public void OnlyNewMarksClearTracking()
        {
            var mark = ValleyJourney.Sites[2].Id;
            ValleyJourney.State.tracked = mark;
            Assert.IsFalse(ValleyJourney.Discover("jade_terrace"));
            Assert.IsTrue(ValleyJourney.Discover(mark));
            Assert.IsNull(ValleyJourney.State.tracked);
            Assert.IsFalse(ValleyJourney.Discover(mark));
            Assert.AreEqual(1, ValleyJourney.Count);
        }

        [Test]
        public void OathNeedsAllThreeTrials()
        {
            foreach (var site in ValleyJourney.Sites) Assert.IsTrue(ValleyJourney.Discover(site.Id));
            Assert.IsFalse(ValleyJourney.TakeOath());
            ValleyJourney.State.batches = 12;
            Assert.IsFalse(ValleyJourney.TakeOath());
            ValleyJourney.State.victories = 3;
            Assert.IsTrue(ValleyJourney.TakeOath());
            var snapshot = ValleyJourney.Capture();
            ValleyJourney.Reset();
            ValleyJourney.Restore(JsonUtility.FromJson<JourneySave>(JsonUtility.ToJson(snapshot)));
            Assert.IsTrue(ValleyJourney.State.oath);
            Assert.IsFalse(ValleyJourney.TakeOath());
        }

        [Test]
        public void BrokenSaveCannotGrantOath()
        {
            ValleyJourney.Restore(new JourneySave { oath = true, victories = -2, batches = 900,
                daylight = float.NaN, tracked = "invalid" });
            Assert.IsFalse(ValleyJourney.State.oath);
            Assert.AreEqual(0, ValleyJourney.State.victories);
            Assert.AreEqual(12, ValleyJourney.State.batches);
            Assert.AreEqual(0, ValleyJourney.State.daylight);
            Assert.IsNull(ValleyJourney.State.tracked);
        }

        [Test]
        public void HistoryUsesRollingWindow()
        {
            var history = new ProductionHistory();
            var recipe = ScriptableObject.CreateInstance<RecipeData>();
            var item = ScriptableObject.CreateInstance<RawMaterialData>();
            try
            {
                recipe.outputs = new() { new RecipeIngredient { item = item, amount = 2 } };
                history.Record(1,recipe);
                history.Record(55,recipe);
                Assert.AreEqual(4, history.Totals[item]);
                history.Expire(61);
                Assert.AreEqual(2, history.Totals[item]);
                history.Clear();
                Assert.IsEmpty(history.Totals);
            }
            finally
            {
                Object.DestroyImmediate(recipe);
                Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void IndexedEdgesMatchExactEdges()
        {
            var go = new GameObject();
            try
            {
                var paths = go.AddComponent<AuthoredTrailNetwork>();
                paths.SetTrails(new[] { new AuthoredTrailNetwork.Trail(3,
                    new Vector3(-25,0,-20), Vector3.zero, Vector3.zero, new Vector3(37,3,14)) });
                for (int x = -32; x <= 45; x++)
                    for (int y = -25; y <= 20; y++)
                    {
                        Vector2 p = new(x,y);
                        Assert.AreEqual(paths.DistanceToEdge(p) <= .74f, paths.WithinShoulder(p,.74f));
                    }
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
