using System.Linq;
using Game.Sky;
using Game.World;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The snow mountain of the south east (Owner, D-154) on the shipped map, and the cold it brings.</summary>
    public class SnowMountainTests
    {
        static WorldPlan s_Plan;
        static WorldPlan Plan => s_Plan ??= new WorldPlan(20261210, 256);

        static float ColdAt(float x, float z) => SnowMountain.Cold(x, Plan.Map.Sample(x, z), z);

        [Test]
        public void ItIsAHighMountainThatReachesTheSea()
        {
            float top = 0f;
            int shore = 0, white = 0;
            Rect area = SnowMountain.k_Area;
            for (float z = area.yMin; z < area.yMax; z += 6f)
            for (float x = area.xMin; x < area.xMax; x += 6f)
            {
                float h = Plan.Map.Sample(x, z);
                top = Mathf.Max(top, h);
                // Dry ground with water 18 m further out, on the east side that faces the open sea.
                if (x < 4050f || h < 1.5f || Plan.Map.Sample(x + 18f, z) > -0.5f) continue;
                shore++;
                if (ColdAt(x, z) > SnowMountain.k_FrostFrom) white++;
            }
            Assert.Greater(top, 230f);
            Assert.LessOrEqual(top, 280f);
            Assert.Greater(shore, 10);
            Assert.Greater(white, shore * 0.6f, "the snow comes down to the sea");
        }

        [Test]
        public void TheEdgeOfTheSnowIsNotAStraightLine()
        {
            // Where the snow begins going east along rows 12 m apart: neighbouring rows wander and the line is no ruler edge.
            var starts = new System.Collections.Generic.List<float>();
            for (float z = 420f; z <= 960f; z += 12f)
                for (float x = SnowMountain.k_Area.xMin; x < 4000f; x += 3f)
                    if (ColdAt(x, z) > SnowMountain.k_SnowFrom) { starts.Add(x); break; }
            Assert.Greater(starts.Count, 35);
            float mean = starts.Average();
            Assert.Greater(Mathf.Sqrt(starts.Average(s => (s - mean) * (s - mean))), 20f);
        }

        [Test]
        public void NoCityOnItAndNoColdInTheCities()
        {
            foreach (CityLot lot in Plan.City.Lots) Assert.Less(ColdAt(lot.Position.x, lot.Position.z), 0.1f, lot.Kind.ToString());
            foreach (Location l in Plan.Locations)
                if (l.Name != WorldPlan.k_Cabin && l.Name != WorldPlan.k_SummitView && l.Name != "Lighthouse")
                    Assert.Less(ColdAt(l.Position.x, l.Position.z), 0.2f, l.Name);
        }

        [Test]
        public void ThePathClimbsFromTheCabinToTheSummit()
        {
            Location cabin = Plan.Find(WorldPlan.k_Cabin), summit = Plan.Find(WorldPlan.k_SummitView);
            Assert.Greater(Plan.Trail.Count, 20);
            Vector3 first = Plan.Trail[0], last = Plan.Trail[Plan.Trail.Count - 1];
            Assert.Less(Vector2.Distance(new Vector2(first.x, first.z), new Vector2(cabin.Position.x, cabin.Position.z)), 25f);
            Assert.Less(Vector2.Distance(new Vector2(last.x, last.z), new Vector2(summit.Position.x, summit.Position.z)), 15f);
            Assert.Greater(summit.Position.y - cabin.Position.y, 130f);
            int steep = 0;
            for (int i = 1; i < Plan.Trail.Count; i++)
            {
                Vector3 a = Plan.Trail[i - 1], b = Plan.Trail[i];
                float run = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                float rise = Mathf.Abs(Plan.Map.Sample(b.x, b.z) - Plan.Map.Sample(a.x, a.z));
                if (rise > run * 1f) steep++; // 45 degrees is the most the player can walk
            }
            Assert.LessOrEqual(steep, Plan.Trail.Count / 50, "the path can be walked");
        }

        [Test]
        public void FirsGrowInTheSnowAndNoJungleDoes()
        {
            int firs = 0, young = 0, rocks = 0;
            foreach (Vector2Int tile in new[] { new Vector2Int(7, 1), new Vector2Int(7, 2), new Vector2Int(8, 1) })
                foreach (ScatterInstance s in ScatterPlanner.ForTile(Plan, tile))
                {
                    float cold = ColdAt(s.Position.x, s.Position.z);
                    if (s.Kind == ScatterKind.Fir) firs++;
                    if (s.Kind == ScatterKind.YoungFir) young++;
                    if (s.Kind == ScatterKind.SnowCliff || s.Kind == ScatterKind.SnowBoulder) rocks++;
                    if (ScatterPlanner.IsCold(s.Kind)) Assert.Greater(cold, 0.1f, s.Kind.ToString());
                    else Assert.Less(cold, SnowMountain.k_SnowFrom, s.Kind + " in the snow");
                }
            Assert.Greater(firs, 300);
            Assert.Greater(young, 100);
            Assert.Greater(rocks, 60);
        }

        [Test]
        public void ColdChillsAndFireWarms()
        {
            float outside = 0f, inside = 0f;
            for (int i = 0; i < 120; i++)
            {
                outside = ColdClimate.StepChill(outside, 1f, false, 0f, 1f);
                inside = ColdClimate.StepChill(inside, 1f, true, 0f, 1f);
            }
            Assert.AreEqual(1f, outside, 1e-3f);
            Assert.AreEqual(0.5f, inside, 1e-3f);
            for (int i = 0; i < 15; i++) outside = ColdClimate.StepChill(outside, 1f, true, 1f, 1f);
            Assert.AreEqual(0f, outside, 1e-3f);
            Assert.Greater(ColdClimate.Snowfall(Weather.Storm), ColdClimate.Snowfall(Weather.Clear));
        }
    }
}
