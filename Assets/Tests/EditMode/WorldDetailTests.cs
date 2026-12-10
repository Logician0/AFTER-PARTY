using System.Collections.Generic;
using Game.World;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Rivers, roads and scatter of the world plan (Bible 7.5), on a coarse map so the suite stays fast.</summary>
    public class WorldDetailTests
    {
        const int k_Seed = 20261210;
        const int k_Samples = 64; // 7.8 m spacing
        static WorldPlan s_Plan;
        static WorldPlan Plan => s_Plan ??= new WorldPlan(k_Seed, k_Samples);
        static WorldPlan s_FullPlan;
        /// <summary>The shipped resolution (1.95 m): river banks are only a few samples wide on the coarse map.</summary>
        static WorldPlan FullPlan => s_FullPlan ??= new WorldPlan(k_Seed, 256);

        [Test]
        public void SameSeedSamePlan()
        {
            var again = new WorldPlan(k_Seed, k_Samples);
            Assert.AreEqual(Plan.Rivers.Count, again.Rivers.Count);
            Assert.AreEqual(Plan.Rivers[0].Path[10], again.Rivers[0].Path[10]);
            Assert.AreEqual(Plan.RoadLength(), again.RoadLength());
            var tile = new Vector2Int(3, 2);
            List<ScatterInstance> a = ScatterPlanner.ForTile(Plan, tile), b = ScatterPlanner.ForTile(again, tile);
            Assert.AreEqual(a.Count, b.Count);
            Assert.AreEqual(a[a.Count / 2].Position, b[b.Count / 2].Position);
        }

        [Test]
        public void RiversRunDownhillFromTheMountainsToTheSea()
        {
            Assert.AreEqual(WorldPlan.k_RiverCount, Plan.Rivers.Count);
            foreach (River river in Plan.Rivers)
            {
                for (int i = 1; i < river.Path.Count; i++)
                    Assert.LessOrEqual(river.Path[i].y, river.Path[i - 1].y + 1e-4f, "water never flows uphill");
                Assert.Greater(Geometry.Length(river.Path), 500f);
                Vector3 mouth = river.Path[river.Path.Count - 1];
                Assert.That(Plan.Map.Sample(mouth.x, mouth.z) < 1f || river.Path[0].y - mouth.y > 40f, "ends at the sea or far downhill");
            }
        }

        /// <summary>
        /// No floating water: the river mesh skirt (1.5 m down, 2 m beyond the water, see WorldBuilder) ends under the
        /// ground, and the banks 8 m out are at most half a metre under the water (steep rapids shave them a little).
        /// </summary>
        [Test]
        public void RiverWaterIsNeverAboveItsBanks()
        {
            foreach (River river in FullPlan.Rivers)
            for (int i = 1; i < river.Path.Count - 1; i++)
            {
                Vector3 p = river.Path[i];
                if (p.y <= WorldGrid.k_SeaLevel + 0.01f) continue; // the mouth: the river has reached the sea
                Vector3 forward = river.Path[i + 1] - river.Path[i - 1];
                forward.y = 0f;
                Vector3 across = Vector3.Cross(Vector3.up, forward.normalized);
                float half = river.Widths[i] * 0.5f;
                foreach (float sign in new[] { -1f, 1f })
                {
                    Vector3 skirt = p + across * (half + 2f) * sign, bank = p + across * (half + 8f) * sign;
                    if (NearerToOtherWater(river, i, bank, half + 8f)) continue; // inside a tight bend: the bank of another reach
                    Assert.GreaterOrEqual(FullPlan.Map.Sample(skirt.x, skirt.z), p.y - 1.5f, $"water edge beside {p} ({i} of {river.Path.Count})");
                    Assert.GreaterOrEqual(FullPlan.Map.Sample(bank.x, bank.z), p.y - 0.5f, $"bank beside {p} ({i} of {river.Path.Count})");
                }
            }
        }

        static bool NearerToOtherWater(River river, int index, Vector3 bank, float distance)
        {
            for (int k = 0; k < river.Path.Count; k++)
            {
                if (Mathf.Abs(k - index) <= 3) continue;
                Vector3 q = river.Path[k];
                if (Vector2.Distance(new Vector2(q.x, q.z), new Vector2(bank.x, bank.z)) < distance - 0.5f) return true;
            }
            return false;
        }

        [Test]
        public void RoadsLinkTheMansionToTheDestinationsOnLand()
        {
            Assert.AreEqual(3, Plan.Roads.Count);
            Assert.Greater(Plan.RoadLength(), 2500f);
            List<Vector3> first = Plan.Roads[0];
            Assert.Less(Vector2.Distance(new Vector2(first[0].x, first[0].z), new Vector2(Plan.MansionSite.x, Plan.MansionSite.z)), 120f);
            foreach (List<Vector3> road in Plan.Roads)
            for (int i = 0, j = 0; i < road.Count; i++)
            {
                Assert.Greater(road[i].y, 0.5f, "roads stay out of the sea");
                // Grade over stretches of at least 15 m (a vehicle's length and then some).
                float run = Vector2.Distance(new Vector2(road[i].x, road[i].z), new Vector2(road[j].x, road[j].z));
                if (run < 15f) continue;
                Assert.Less(Mathf.Abs(road[i].y - road[j].y) / run, 0.3f, $"drivable grade at {road[i]} ({i} of {road.Count})");
                j = i;
            }
        }

        [Test]
        public void MansionPadStaysLevel()
        {
            Rect pad = Plan.Pad;
            for (float z = pad.yMin + 2f; z < pad.yMax - 2f; z += 10f)
            for (float x = pad.xMin + 2f; x < pad.xMax - 2f; x += 10f)
                Assert.AreEqual(Plan.MansionSite.y - 0.05f, Plan.Map.Sample(x, z), 0.01f);
        }

        [Test]
        public void ScatterFollowsBiomesAndKeepsClear()
        {
            int forest = 0, grass = 0, forestCells = 0, grassCells = 0;
            for (int tz = 0; tz < WorldGrid.k_TilesZ; tz++)
            for (int tx = 0; tx < WorldGrid.k_TilesX; tx++)
            foreach (ScatterInstance s in ScatterPlanner.ForTile(Plan, new Vector2Int(tx, tz)))
            {
                Vector3 p = s.Position;
                Assert.Greater(p.y, 1f, "nothing in the sea");
                Assert.IsFalse(Plan.Pad.Contains(new Vector2(p.x, p.z)), "nothing on the mansion pad");
                Assert.LessOrEqual(Plan.RoadMask.Sample(p.x, p.z), 0.02f, "nothing on roads");
                Assert.LessOrEqual(Plan.WetMask.Sample(p.x, p.z), 0.05f, "nothing in rivers");
                Biome biome = Plan.Generator.BiomeAt(p.x, p.z, p.y);
                if (biome == Biome.Desert) Assert.AreNotEqual(ScatterKind.Conifer, s.Kind);
                if (s.Kind == ScatterKind.Cactus) Assert.AreEqual(Biome.Desert, biome);
                if (biome == Biome.Forest && !ScatterPlanner.IsRock(s.Kind) && s.Kind != ScatterKind.Bush) forest++;
                if (biome == Biome.Grassland && !ScatterPlanner.IsRock(s.Kind) && s.Kind != ScatterKind.Bush) grass++;
            }
            // Tree density per biome area, sampled on the scatter grid.
            for (float z = 3f; z < WorldGrid.k_SizeZ; z += 30f)
            for (float x = 3f; x < WorldGrid.k_SizeX; x += 30f)
            {
                Biome biome = Plan.Generator.BiomeAt(x, z, Plan.Map.Sample(x, z));
                if (biome == Biome.Forest) forestCells++;
                if (biome == Biome.Grassland) grassCells++;
            }
            Assert.Greater(forest / (float)forestCells, 5f * grass / grassCells, "forest is much denser than grassland");
        }
    }
}
