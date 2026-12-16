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
                Vector3 mouth = river.Path[river.Path.Count - 1];
                Assert.That(Plan.Map.Sample(mouth.x, mouth.z) < 1f || river.Path[0].y - mouth.y > 40f, "ends at the sea or far downhill");
            }
            // Lengths on the shipped map (on the coarse one a tributary can meet its river early).
            foreach (River river in FullPlan.Rivers) Assert.Greater(Geometry.Length(river.Path), 500f);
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
                if (river.Lips.Contains(i) || river.Lips.Contains(i - 1) || river.Lips.Contains(i + 1)) continue; // a waterfall: rocks stand beside the drop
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
        public void RoadNetworkReachesEveryRoadLocationOnLand()
        {
            int roadLocations = Plan.Locations.FindAll(l => l.OnRoads).Count;
            Assert.AreEqual(roadLocations - 1, Plan.Roads.Count, "a spanning tree: one road per location after the mansion");
            Assert.Greater(Plan.RoadLength(), 6000f);
            foreach (Location l in Plan.Locations)
            {
                if (!l.OnRoads) continue;
                Rect near = new Rect(l.Pad.xMin - 15f, l.Pad.yMin - 15f, l.Pad.width + 30f, l.Pad.height + 30f);
                Assert.IsTrue(Plan.Roads.Exists(road => near.Contains(new Vector2(road[0].x, road[0].z)) || near.Contains(new Vector2(road[road.Count - 1].x, road[road.Count - 1].z))),
                    l.Name + " has a road at its pad");
            }
            // Grades on the shipped map: the coarse one smooths hills into steeper single cells.
            float run = 0f;
            foreach (List<Vector3> road in FullPlan.Roads)
            for (int i = 0, j = 0; i < road.Count; i++)
            {
                Assert.Greater(road[i].y, 0.5f, "roads stay out of the sea");
                if (i == 0) { run = 0f; continue; }
                // Grade over stretches of at least 15 m (a vehicle's length and then some).
                // Measured along the road: a hairpin ends close above where it began.
                run += Vector2.Distance(new Vector2(road[i].x, road[i].z), new Vector2(road[i - 1].x, road[i - 1].z));
                if (run < 15f) continue;
                Assert.Less(Mathf.Abs(road[i].y - road[j].y) / run, 0.3f, $"drivable grade at {road[i]} ({i} of {road.Count})");
                j = i;
                run = 0f;
            }
        }

        [Test]
        public void EveryLocationFromTheSheetsIsOnLandApartAndLevel()
        {
            string[] names = { WorldPlan.k_Mansion, "Main Resort", "Yacht Marina", "Reef Bay", "Coastal Town", "Island Medical Center", "Shopping District",
                "Industrial Complex", "Power Plant", "Rural Farm", "Survivor Settlement", "Research Lab", "Bunker", "Helipad", "Radio Tower",
                "Lighthouse South East", "Lighthouse North West", WorldPlan.k_Airfield, WorldPlan.k_Golf, WorldPlan.k_Villas, WorldPlan.k_Park, WorldPlan.k_Falls, WorldPlan.k_Cabin, WorldPlan.k_SummitView };
            Assert.AreEqual(names.Length, Plan.Locations.Count);
            foreach (string name in names)
            {
                Location l = Plan.Find(name);
                Assert.AreEqual(name, l.Name);
                Assert.Greater(l.Position.y, 1f, name + " is above the sea");
                float inset = Plan.Map.Spacing + 1f; // samples one map cell in: the edge cell blends with the slope outside
                for (float z = l.Pad.yMin + inset; z < l.Pad.yMax - inset; z += 8f)
                for (float x = l.Pad.xMin + inset; x < l.Pad.xMax - inset; x += 8f)
                {
                    if (name == WorldPlan.k_Park && ParkPlan.FromWater(x - l.Position.x, z - l.Position.z) < Plan.Map.Spacing * 2f) continue; // the lake
                    Assert.AreEqual(l.Position.y - 0.05f, Plan.Map.Sample(x, z), 0.05f, name + " pad is level");
                }
                foreach (Location other in Plan.Locations)
                    if (other.Name != name && other.Name != "Helipad" && name != "Helipad")
                        Assert.IsFalse(l.Pad.Overlaps(other.Pad), $"{name} and {other.Name} pads overlap");
            }
            Assert.Greater(Plan.Find("Radio Tower").Position.y, 120f, "the radio tower stands on the high ground");
        }

        [Test]
        public void MansionPadStaysLevel()
        {
            Rect pad = Plan.Pad;
            float inset = Plan.Map.Spacing + 1f;
            for (float z = pad.yMin + inset; z < pad.yMax - inset; z += 10f)
            for (float x = pad.xMin + inset; x < pad.xMax - inset; x += 10f)
                Assert.AreEqual(Plan.MansionSite.y - 0.05f, Plan.Map.Sample(x, z), 0.01f);
        }

        [Test]
        public void ScatterFollowsBiomesAndKeepsClear()
        {
            int jungle = 0, grass = 0, jungleCells = 0, grassCells = 0;
            for (int tz = 0; tz < WorldGrid.k_TilesZ; tz++)
            for (int tx = 0; tx < WorldGrid.k_TilesX; tx++)
            foreach (ScatterInstance s in ScatterPlanner.ForTile(Plan, new Vector2Int(tx, tz)))
            {
                Vector3 p = s.Position;
                Assert.Greater(p.y, 1f, "nothing in the sea");
                Assert.IsFalse(Plan.TryGetPad(p.x, p.z, 0f, out Location pad), "nothing on " + pad.Name);
                if (!s.Street) Assert.LessOrEqual(Plan.RoadMask.Sample(p.x, p.z), 0.02f, "nothing on roads"); // street palms line the sidewalks
                Assert.LessOrEqual(Plan.WetMask.Sample(p.x, p.z), 0.05f, "nothing in rivers");
                Biome biome = Plan.Generator.BiomeAt(p.x, p.z, p.y);
                if (s.Kind == ScatterKind.MangroveTree) Assert.AreEqual(Biome.Mangrove, biome);
                if (s.Kind == ScatterKind.CanopyTree) Assert.IsTrue(biome == Biome.Jungle || biome == Biome.Highland, "canopy trees grow in the jungle");
                if (biome == Biome.Beach) Assert.IsTrue(s.Kind == ScatterKind.Palm || s.Kind == ScatterKind.Boulder, "the beach has palms");
                bool wild = !CityPlanner.IsUrban(Plan, p.x, p.z); // city ground has its own sparse planting (D-146)
                if (wild && biome == Biome.Jungle && !ScatterPlanner.IsRock(s.Kind)) jungle++;
                if (wild && biome == Biome.Grassland && !ScatterPlanner.IsRock(s.Kind) && !s.Street) grass++;
            }
            // Tree density per biome area, sampled on the scatter grid.
            for (float z = 3f; z < WorldGrid.k_SizeZ; z += 30f)
            for (float x = 3f; x < WorldGrid.k_SizeX; x += 30f)
            {
                if (CityPlanner.IsUrban(Plan, x, z)) continue;
                Biome biome = Plan.Generator.BiomeAt(x, z, Plan.Map.Sample(x, z));
                if (biome == Biome.Jungle) jungleCells++;
                if (biome == Biome.Grassland) grassCells++;
            }
            Assert.Greater(jungleCells, 0);
            Assert.Greater(grassCells, 0);
            Assert.Greater(jungle / (float)jungleCells, 5f * grass / grassCells, "jungle is much denser than grassland");
        }

        /// <summary>The picture shrinks only when the graphics chip is too slow, never below its floor, and grows back with room (D-158).</summary>
        [Test]
        public void FrameGuardKeepsThePictureAsLargeAsItCan()
        {
            int easy = 0, last = Game.Util.FrameGuard.k_Steps.Length - 1;
            Assert.AreEqual(0, Game.Util.FrameGuard.Next(0, 16f, 14f, ref easy), "fast enough");
            int first = Game.Util.FrameGuard.Next(0, 31f, 30f, ref easy);
            Assert.AreEqual(1, first, "a little too slow");
            Assert.AreEqual(1f, Game.Util.FrameGuard.k_Steps[first].scale, "the picture keeps its size at first");
            Assert.AreEqual(0, Game.Util.FrameGuard.Next(0, 40f, 12f, ref easy), "the processor is the slow part");
            int step = 0;
            for (int i = 0; i < 20; i++) step = Game.Util.FrameGuard.Next(step, 60f, 58f, ref easy);
            Assert.AreEqual(last, step, "floor");
            for (int i = 0; i < 60; i++) step = Game.Util.FrameGuard.Next(step, 10f, 9f, ref easy);
            Assert.AreEqual(0, step, "back to full quality");
        }

        /// <summary>The far grass meshes hold every blade the shader still shows from there on (D-158).</summary>
        [Test]
        public void GrassKeepsTheBladesTheShaderShows()
        {
            foreach (float d in GrassField.k_From)
                Assert.GreaterOrEqual(GrassField.Kept(d), Mathf.Min(1f, Mathf.Pow(9f / Mathf.Max(d, 1f), 1.25f)), d + " m");
        }
    }
}
