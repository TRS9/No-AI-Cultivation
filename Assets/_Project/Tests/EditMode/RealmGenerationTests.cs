using NUnit.Framework;
using UnityEngine;
using CultivationGame.Systems;
using CultivationGame.Data;
using CultivationGame.Core;
using CultivationGame.Gameplay.Realm;

namespace CultivationGame.Tests
{
    public class RealmGenerationTests
    {
        [Test]
        public void BiomeBoundary_IsEqualAndContinuousAcrossBothSides()
        {
            HeightmapBuilder.BuildVoronoiMap(257,new[]{new Vector2(.25f,.5f),new Vector2(.75f,.5f)},28,out _,out var w);
            Assert.That(w[128,128,0],Is.EqualTo(.5f).Within(.0001));
            for(int x=1;x<257;x++)
            {
                Assert.That(w[128,x,0]+w[128,x,1],Is.EqualTo(1).Within(.0001));
                Assert.That(w[128,x,0],Is.LessThanOrEqualTo(w[128,x-1,0]+.0001f));
                Assert.That(Mathf.Abs(w[128,x,0]-w[128,x-1,0]),Is.LessThan(.04f));
            }
        }
        [Test]
        public void BiomeJunction_BlendsEveryEquidistantCell()
        {
            HeightmapBuilder.BuildVoronoiMap(65,new[]{new Vector2(.25f,.5f),new Vector2(.75f,.5f),new Vector2(.5f,.75f)},10,out _,out var w);
            for(int c=0;c<3;c++) Assert.That(w[32,32,c],Is.EqualTo(1f/3).Within(.0001));
        }
        [Test]
        public void LakeRim_MeetsOriginalTerrainWithoutCliffOrNegativeBed()
        {
            var h=new float[257,257];for(int z=0;z<257;z++)for(int x=0;x<257;x++)h[z,x]=.8f;
            HeightmapBuilder.CarveLakeBasins(h,257,new[]{Vector2.one*.5f},.25f,.2f,.3f);
            Assert.That(h[128,128],Is.EqualTo(0));
            Assert.That(h[128,192],Is.EqualTo(.8f));
            for(int x=129;x<=193;x++)Assert.That(Mathf.Abs(h[128,x]-h[128,x-1]),Is.LessThan(.025f));
        }
        [TestCase(3)][TestCase(6)][TestCase(12)]
        public void TerraceShelves_JoinContinuously(int steps)
        {
            var h=new float[1,2];h[0,0]=1f/steps-.00001f;h[0,1]=1f/steps+.00001f;
            HeightmapBuilder.ApplyTerracing(h,steps,.9f);
            Assert.That(h[0,1]-h[0,0],Is.InRange(0,.0001f));
        }
        [Test]
        public void SeedReproducesHeightmapAndTrailCarving()
        {
            static byte[] Hash(int seed)
            {
                var profile = new TerrainShapeProfile { ridgeWeight = .6f, heightContrast = 2f };
                var heights = HeightmapBuilder.Build(129, profile, seed % 997, seed % 631, BiomeType.StoneMountain);
                _ = new RealmTrailNetwork(heights, 400, 150, 12, new Vector2(0, 144), seed);
                byte[] data = new byte[heights.Length * sizeof(float)];
                System.Buffer.BlockCopy(heights, 0, data, 0, data.Length);
                using var sha = System.Security.Cryptography.SHA256.Create();
                return sha.ComputeHash(data);
            }

            var first = Hash(438516744);
            CollectionAssert.AreNotEqual(first, Hash(91237));
            CollectionAssert.AreEqual(first, Hash(438516744));
        }

        [TestCase(17)][TestCase(438516744)][TestCase(91237)]
        public void TrailCircuit_StaysDryAndLimitsClimbsAcrossMountainTerrain(int seed)
        {
            var h=HeightmapBuilder.Build(257,new TerrainShapeProfile{ridgeWeight=.6f,heightContrast=2f},seed%997,seed%631,BiomeType.StoneMountain);
            var network=new RealmTrailNetwork(h,400,150,12,new Vector2(0,144),seed);
            float maxGrade=0;
            for(int i=0;i<network.Points.Count;i++)
            {
                var a=network.Points[i];var b=network.Points[(i+1)%network.Points.Count];
                Assert.That(a.y,Is.GreaterThan(12f),"The complete walking circuit must be above water.");
                float horizontal=new Vector2(a.x-b.x,a.z-b.z).magnitude;
                maxGrade=Mathf.Max(maxGrade,Mathf.Abs(a.y-b.y)/horizontal);
            }
            Assert.That(maxGrade,Is.LessThan(.65f),"Even the ramps into clearings must be walkable without a jump.");
            Assert.That(network.Landmarks.Count,Is.GreaterThanOrEqualTo(4));
        }
    }
}
