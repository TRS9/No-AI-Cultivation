using NUnit.Framework;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Building;

namespace CultivationGame.Tests
{
    public class WaterVolumeTests
    {
        GameObject first, second;
        GameObject floor, grid;
        [TearDown] public void Cleanup()
        { if(first) Object.DestroyImmediate(first);if(second) Object.DestroyImmediate(second);if(floor) Object.DestroyImmediate(floor);if(grid) Object.DestroyImmediate(grid); }
        WaterVolume Lake(float elevation)
        {
            first=new GameObject("Test lake");first.transform.position=new Vector3(20,elevation,30);
            var water=first.AddComponent<WaterVolume>();water.size=new Vector2(10,6);water.depth=4;return water;
        }
        [Test] public void EllipseRejectsDryCornersAndPointsAboveOrBelowVolume()
        {
            var lake=Lake(5);
            Assert.True(lake.Contains(new Vector3(20,3,30)));
            Assert.False(lake.Contains(new Vector3(24.5f,3,32.8f)));
            Assert.False(lake.Contains(new Vector3(20,5.01f,30)));
            Assert.False(lake.Contains(new Vector3(20,.9f,30)));
        }
        [Test] public void DisabledLakeStopsAffectingPhysicsAndMeadowQueries()
        {
            var lake=Lake(5);
            Assert.True(WaterVolume.TryGetSurface(new Vector3(20,3,30),out float height));Assert.AreEqual(5,height);
            lake.enabled=false;Assert.False(WaterVolume.TryGetSurface(new Vector3(20,3,30),out _));
        }
        [Test] public void IrregularShorelineMatchesRenderedLakeBoundary()
        {
            var lake=Lake(5);lake.shorelineVariation=.075f;
            float angle=Mathf.PI/6;
            var inset=new Vector3(20+Mathf.Cos(angle)*5*.99f,3,30+Mathf.Sin(angle)*3*.99f);
            Assert.False(lake.Contains(inset),"Indented shoreline must reject water outside its visible bank.");
            Assert.True(lake.Contains(new Vector3(20+Mathf.Cos(angle)*5*.8f,3,30+Mathf.Sin(angle)*3*.8f)));
        }
        [Test] public void OverlappingLakesUseHighestSurfaceAndUnregisterOnDestruction()
        {
            Lake(5);second=new GameObject("Upper lake");second.transform.position=new Vector3(20,6,30);
            var upper=second.AddComponent<WaterVolume>();upper.size=new Vector2(10,6);upper.depth=4;
            Assert.True(WaterVolume.TryGetSurface(new Vector3(20,3,30),out float height));Assert.AreEqual(6,height);
            Object.DestroyImmediate(second);Assert.True(WaterVolume.TryGetSurface(new Vector3(20,3,30),out height));Assert.AreEqual(5,height);
        }
        [Test] public void RectangularGeneratedRealmSupportsItsCorner()
        {
            var lake=Lake(5);lake.elliptical=false;
            Assert.True(lake.Contains(new Vector3(24.5f,3,32.8f)));
            Assert.False(lake.Contains(new Vector3(26,3,30)));
        }
        [Test] public void FootprintRejectsASubmergedCornerWhileRaisedDecksRemainDry()
        {
            floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.position=new Vector3(4000,-.5f,4000);floor.transform.localScale=new Vector3(30,1,30);
            grid=new GameObject("Water footprint grid");var build=grid.AddComponent<BuildGrid>();
            typeof(BuildGrid).GetField("terrainLayer",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(build,(LayerMask)1);
            var footprint=build.GetFootprint(new Vector3(4000,0,4000),new Vector2Int(2,2),0);
            first=new GameObject("Corner lake");first.transform.position=new Vector3(footprint.max.x-.15f,1,footprint.max.z-.15f);
            var lake=first.AddComponent<WaterVolume>();lake.size=new Vector2(1,1);lake.depth=4;
            Physics.SyncTransforms();
            build.GetFootprintSlope(new Vector3(4000,0,4000),new Vector2Int(2,2),0,out _,out bool wet);
            Assert.True(wet,"A dry centre must not hide a submerged footprint corner.");
            floor.transform.position=new Vector3(4000,1.5f,4000);Physics.SyncTransforms();
            build.GetFootprintSlope(new Vector3(4000,2,4000),new Vector2Int(2,2),0,out _,out wet);
            Assert.False(wet,"A deck above water is dry ground.");
        }
    }
}
