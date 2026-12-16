using System.Collections.Generic;
using System.Linq;
using Game.Save;
using Game.Sky;
using Game.World;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Master spec milestone 4 (island): districts, gates, day and night, weather, vehicle saves.</summary>
    public class IslandMilestoneTests
    {
        static WorldPlan s_Plan;
        static WorldPlan Plan => s_Plan ??= new WorldPlan(20261210, 64);

        static WorldPlan s_City;
        /// <summary>The plan with its city lots, street plants and jungle fence.</summary>
        static WorldPlan CityPlan
        {
            get
            {
                if (s_City != null) return s_City;
                s_City = new WorldPlan(20261210, 64);
                s_City.SetPlaces(new List<PlacedEntry>());
                s_City.PlanCity();
                return s_City;
            }
        }

        [Test]
        public void TenDistrictsCoverAboutEightSquareKilometres()
        {
            var areas = DistrictMap.Areas((x, z) => Plan.Map.Sample(x, z) >= 0f, Plan.SeaDistance, WorldGrid.k_SizeX, WorldGrid.k_SizeZ);
            float total = areas.Values.Sum() / 1e6f;
            Assert.That(total, Is.InRange(7.2f, 9.5f), "island land area km²");
            Assert.That(total, Is.GreaterThanOrEqualTo(4f), "never below the 4 km² floor");
            foreach (var pair in areas)
                Assert.That(pair.Value / 1e6f, Is.GreaterThan(0.2f), $"{pair.Key} has land");
        }

        [Test]
        public void AirfieldIsFarNorthOfTheMansion()
        {
            Location mansion = Plan.Locations.First(l => l.Name == WorldPlan.k_Mansion);
            Location airfield = Plan.Locations.First(l => l.Name == WorldPlan.k_Airfield);
            Assert.That(Vector3.Distance(mansion.Position, airfield.Position), Is.GreaterThan(800f));
            Assert.That(airfield.Position.z, Is.GreaterThan(mansion.Position.z + 500f));
            Assert.AreEqual(District.NorthernAirfield, Plan.DistrictAt(airfield.Position.x, airfield.Position.z));
            Assert.AreEqual(District.GrandMansion, Plan.DistrictAt(mansion.Position.x, mansion.Position.z));
        }

        [Test]
        public void EveryLocationIsOnLandAndReachedByARoad()
        {
            foreach (Location l in Plan.Locations.Where(l => l.OnRoads))
            {
                Assert.That(Plan.Map.Sample(l.Position.x, l.Position.z), Is.GreaterThan(0f), l.Name);
                bool reached = Plan.Roads.Any(r => r.Any(p => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(l.Position.x, l.Position.z)) < Mathf.Max(l.Size.x, l.Size.y)));
                Assert.IsTrue(reached, $"{l.Name} has a road");
            }
        }

        [Test]
        public void NorthernRoadIsGated()
        {
            Rect zone = DistrictMap.NorthernZone;
            bool crosses = Plan.Roads.Any(r => r.Any(p => zone.Contains(new Vector2(p.x, p.z))) && r.Any(p => !zone.Contains(new Vector2(p.x, p.z))));
            Assert.IsTrue(crosses, "a road enters the northern zone (where the checkpoint stands)");
        }

        [Test]
        public void PlayAreaGates()
        {
            var rules = new PlayAreaRules
            {
                Estate = Rect.MinMaxRect(0f, 0f, 100f, 100f), HasEstate = true,
                NorthernZone = Rect.MinMaxRect(0f, 500f, 1000f, 1000f), HasNorthernZone = true,
                Ocean = Rect.MinMaxRect(-50f, -50f, 2000f, 2000f),
            };
            Assert.AreEqual(PlayAreaBlock.None, rules.Check(new Vector3(50f, 0f, 50f), false, false));
            Assert.AreEqual(PlayAreaBlock.Estate, rules.Check(new Vector3(200f, 0f, 50f), false, false));
            Assert.AreEqual(PlayAreaBlock.None, rules.Check(new Vector3(200f, 0f, 50f), true, false));
            Assert.AreEqual(PlayAreaBlock.NorthernCheckpoint, rules.Check(new Vector3(200f, 0f, 600f), true, false));
            Assert.AreEqual(PlayAreaBlock.None, rules.Check(new Vector3(200f, 0f, 600f), true, true));
            Assert.AreEqual(PlayAreaBlock.Ocean, rules.Check(new Vector3(3000f, 0f, 50f), true, true));
            foreach (PlayAreaBlock b in new[] { PlayAreaBlock.Estate, PlayAreaBlock.NorthernCheckpoint, PlayAreaBlock.Ocean })
                StringAssert.DoesNotContain(" - ", PlayAreaRules.Message(b));
        }

        [Test]
        public void DayAndNight()
        {
            Assert.That(DayNightMath.Daylight(12f), Is.EqualTo(1f).Within(0.01f));
            Assert.That(DayNightMath.Daylight(0f), Is.EqualTo(0f).Within(0.01f));
            Assert.That(DayNightMath.Daylight(8f), Is.GreaterThan(0.5f), "the story starts in daylight");
            Assert.That(DayNightMath.SunElevation(6f), Is.EqualTo(0f).Within(0.01f));
            Assert.AreEqual(1f, DayNightMath.Wrap(25f), 1e-4f);
        }

        [Test]
        public void WeatherIsDeterministicAndVaried()
        {
            var seen = new System.Collections.Generic.HashSet<Weather>();
            for (int b = 0; b < 200; b++)
            {
                Assert.AreEqual(WeatherSchedule.At(7, b), WeatherSchedule.At(7, b));
                seen.Add(WeatherSchedule.At(7, b));
            }
            Assert.AreEqual(Weather.Clear, WeatherSchedule.At(7, 0));
            Assert.That(seen.Count, Is.EqualTo(4));
        }

        [Test]
        public void SaveKeepsTheVehicle()
        {
            var data = new SaveData { HasVehicle = true, InVehicle = true, VehiclePosition = new Vector3(1200f, 30f, 900f), VehicleYaw = 75f };
            SaveData back = SaveData.FromJson(data.ToJson());
            Assert.IsTrue(back.HasVehicle && back.InVehicle);
            Assert.AreEqual(data.VehiclePosition, back.VehiclePosition);
            Assert.AreEqual(75f, back.VehicleYaw);
        }

        [Test]
        public void EveryPlaceOfTheOwnerListIsPlaced()
        {
            string path = System.IO.Path.Combine(Application.dataPath, "..", LocationCatalogue.k_Path);
            var entries = LocationCatalogue.Parse(System.IO.File.ReadAllText(path));
            Assert.That(entries.Count, Is.GreaterThan(400), "the Owner list parses");
            var placed = CataloguePlanner.Place(Plan, entries);
            var missing = entries.Select(e => e.Id).Except(placed.Where(p => p.Entry.Type != Archetype.Interior || p.Parent >= 0).Select(p => p.Entry.Id)).ToList();
            Assert.IsEmpty(missing, "places without a spot: " + string.Join(", ", missing));
            var built = placed.Where(p => p.Entry.Type != Archetype.Interior).ToList();
            foreach (PlacedEntry p in built)
                if (p.Entry.Type != Archetype.Waterfront)
                    Assert.That(Plan.Map.Sample(p.Position.x, p.Position.z), Is.GreaterThan(0.5f), p.Entry.Id + " on land");
            int own = built.Count(p => p.InOwnDistrict);
            Assert.That(own, Is.GreaterThanOrEqualTo(built.Count * 95 / 100), "nearly all places stand in their own district");
            for (int i = 0; i < built.Count; i++)
            for (int j = i + 1; j < built.Count; j++)
            {
                float r = (built[i].Footprint.magnitude + built[j].Footprint.magnitude) * 0.5f;
                Vector2 a = new Vector2(built[i].Position.x, built[i].Position.z), b = new Vector2(built[j].Position.x, built[j].Position.z);
                if (Vector2.Distance(a, b) < r) Assert.Fail($"{built[i].Entry.Id} and {built[j].Entry.Id} overlap");
            }
        }

        [Test]
        public void CityAndJungleShareTheIsland()
        {
            int land = 0, city = 0;
            for (float z = 10f; z < WorldGrid.k_SizeZ; z += 20f)
            for (float x = 10f; x < WorldGrid.k_SizeX; x += 20f)
            {
                if (Plan.Map.Sample(x, z) < 0f) continue;
                land++;
                if (CityPlanner.IsUrban(Plan, x, z)) city++;
            }
            float share = city / (float)land;
            Assert.That(share, Is.InRange(0.55f, 0.65f), $"Owner: about 60% city and 40% jungle ({Plan.City.Streets.Count} streets)");
            Assert.Greater(Plan.City.Streets.Count, 40, "street grids in the districts");
        }

        [Test]
        public void StreetsMeetAtOneHeight()
        {
            // Owner (D-157): sidewalks of one street ran over the other on a bank. No crossing may have a step.
            int crossings = 0;
            List<List<Vector3>> streets = Plan.City.Streets;
            for (int a = 0; a < streets.Count; a++)
            for (int b = a + 1; b < streets.Count; b++)
            for (int i = 1; i < streets[a].Count; i++)
            for (int j = 1; j < streets[b].Count; j++)
            {
                Vector3 p = streets[a][i - 1], r = streets[a][i] - p, q = streets[b][j - 1], s = streets[b][j] - q;
                if (Mathf.Abs(p.x - q.x) > 25f || Mathf.Abs(p.z - q.z) > 25f) continue;
                float cross = r.x * s.z - r.z * s.x;
                if (Mathf.Abs(cross) < 1e-3f) continue;
                float t = ((q.x - p.x) * s.z - (q.z - p.z) * s.x) / cross, u = ((q.x - p.x) * r.z - (q.z - p.z) * r.x) / cross;
                if (t < 0f || t > 1f || u < 0f || u > 1f) continue;
                crossings++;
                Assert.AreEqual((p + r * t).y, (q + s * u).y, 0.15f, $"streets {a + 1} and {b + 1} at {p}");
            }
            Assert.Greater(crossings, 50, "the districts are street grids");
        }

        [Test]
        public void LotsLineTheStreetsAndTheMetroJoinsEveryDistrict()
        {
            var plan = new WorldPlan(20261210, 64);
            plan.SetPlaces(new System.Collections.Generic.List<PlacedEntry>());
            plan.PlanCity();
            Assert.Greater(plan.City.Lots.Count, 500, "city buildings");
            int inCity = plan.City.Lots.Count(lot => CityPlanner.IsUrban(plan, lot.Position.x, lot.Position.z));
            Assert.That(inCity, Is.GreaterThanOrEqualTo(plan.City.Lots.Count * 9 / 10), "buildings stand in the city, not the jungle belts");
            Assert.AreEqual(10, plan.City.Stations.Count, "a station under every district centre");
            Assert.AreEqual(plan.City.Stations.Count - 1, plan.City.Tunnels.Count, "tunnels join all stations");
            foreach (MetroStation st in plan.City.Stations)
                Assert.IsTrue(st.Surface.y - st.Floor >= CityPlanner.k_StationDepth - 0.01f || st.Floor <= -49.99f, "the hall is under ground");
            foreach (MetroTunnel t in plan.City.Tunnels)
                for (int i = 1; i < t.Path.Count - 1; i++)
                {
                    Vector3 p = t.Path[i];
                    float ground = plan.Map.Sample(p.x, p.z);
                    Assert.IsTrue(p.y + CityPlanner.k_TunnelHeight < ground - 1f || p.y <= -49.99f, $"tunnel under ground at {p}");
                    Assert.That(p.y, Is.GreaterThanOrEqualTo(-50.01f));
                }
        }

        [Test]
        public void CityLotsAreLevelAndTheCityIsBuiltUp()
        {
            var plan = new WorldPlan(20261210, 64);
            plan.SetPlaces(new System.Collections.Generic.List<PlacedEntry>());
            plan.PlanCity();
            int level = plan.City.Lots.Count(l => Mathf.Abs(plan.Map.Sample(l.Position.x, l.Position.z) - l.Position.y) < 0.3f);
            Assert.That(level, Is.GreaterThanOrEqualTo(plan.City.Lots.Count * 95 / 100), "lots are levelled, doors at ground level");
            Assert.That(plan.City.Lots.All(l => CityPlanner.IsOpen(l.Kind) || CityPlanner.FrontWalkable(plan, l)), "no building faces a bank it cannot be left over");
            Assert.That(plan.City.Lots.Count(l => CityPlanner.IsOpen(l.Kind)), Is.GreaterThan(20), "parks, playgrounds, plazas and car parks");
            int city = 0, built = 0;
            for (float z = 10f; z < WorldGrid.k_SizeZ; z += 20f)
            for (float x = 10f; x < WorldGrid.k_SizeX; x += 20f)
            {
                if (!CityPlanner.HasStreets(plan, x, z) || plan.Map.Sample(x, z) < 1.5f || plan.WetMask.Sample(x, z) > 0.1f) continue;
                city++;
                if (plan.InPlace(x, z, 4f) || plan.RoadMask.Sample(x, z) > 0.2f) built++;
            }
            float share = built / (float)city;
            Assert.That(share, Is.GreaterThan(0.6f), $"city ground under buildings, open lots or streets: {share:P0} of {city} samples");
        }

        [Test]
        public void EveryDistrictBuildsItsOwnMix()
        {
            float Share(District d, params LotKind[] kinds)
            {
                var built = CityPlan.City.Lots.Where(l => l.District == d && !CityPlanner.IsOpen(l.Kind)).ToList();
                return built.Count(l => kinds.Contains(l.Kind)) / (float)Mathf.Max(1, built.Count);
            }
            string all = string.Join("; ", CityPlan.City.Lots.GroupBy(l => l.District).Select(g => $"{g.Key} {g.Count()}: " + string.Join(", ", g.GroupBy(l => l.Kind).OrderByDescending(k => k.Count()).Select(k => $"{k.Key} {k.Count()}"))));
            Debug.Log("[CityMix] " + all);
            foreach (District west in new[] { District.MillionaireVillas, District.GrandMansion })
                Assert.Greater(Share(west, LotKind.Villa, LotKind.House, LotKind.Townhouse), 0.6f, $"homes in {west}; {all}");
            Assert.Greater(Share(District.BeachResort, LotKind.Hotel, LotKind.Inn), 0.4f, "hotels by the beach; " + all);
            Assert.Greater(Share(District.YachtMarina, LotKind.Hotel, LotKind.Inn, LotKind.Apartment), 0.4f, "hotels and flats by the marina; " + all);
            Assert.Greater(Share(District.ServiceDistrict, LotKind.Warehouse, LotKind.Workshop, LotKind.Office), 0.6f, "works and offices in the service district; " + all);
            Assert.AreEqual(CityPlanner.k_Variants, CityPlan.City.Lots.Select(l => l.Variant).Distinct().Count(), "every architecture stands in the city");
        }

        [Test]
        public void PlantedGrassSurvivesPacking()
        {
            var cells = new byte[4096];
            for (int i = 0; i < cells.Length; i++) cells[i] = (byte)(i * 7 % 17);
            byte[] packed = GrassField.Pack(cells);
            Assert.Less(packed.Length, cells.Length);
            CollectionAssert.AreEqual(cells, GrassField.Unpack(packed, cells.Length));
        }

        [Test]
        public void CityGroundIsGrasslandExceptPlaygroundsAndPlantsLeaveDoorsFree()
        {
            WorldPlan plan = CityPlan;
            int land = 0, worn = 0, bare = 0;
            for (float z = 20f; z < WorldGrid.k_SizeZ; z += 20f)
            for (float x = 20f; x < WorldGrid.k_SizeX; x += 20f)
            {
                float h = plan.Map.Sample(x, z);
                if (!DistrictMap.InCityCore(x, z) || !CityPlanner.IsStreetDistrict(plan.DistrictAt(x, z)) || h < 4f || plan.OnSoil(x, z)) continue;
                land++;
                if (plan.CityLand(x, z, h) < 1f) bare++;
                if (plan.Worn(x, z) > 0.5f) worn++;
            }
            Assert.Greater(land, 500);
            Assert.AreEqual(0, bare, $"samples of {land} in the cities that are not open land (Owner, D-155)");
            Assert.That(worn / (float)land, Is.InRange(0.01f, 0.25f), "grass rules, with some worn earth");
            foreach (CityLot lot in plan.City.Lots)
            {
                if (lot.Kind != LotKind.Playground) continue;
                Assert.IsTrue(plan.OnSoil(lot.Position.x, lot.Position.z), "playgrounds are bare soil");
                Assert.AreEqual(0f, plan.CityLand(lot.Position.x, lot.Position.z, lot.Position.y));
            }
            Assert.Greater(plan.StreetPlants.Count(p => p.Bush), 300, "bushes along the roads");
            Assert.Greater(plan.StreetPlants.Count(p => !p.Bush), 300, "trees along the roads");
            foreach (ScatterPlanner.StreetPlant p in plan.StreetPlants) Assert.IsFalse(plan.InFront(p.Position.x, p.Position.z), "no plant in the way into a building");
        }

        [Test]
        public void FenceKeepsTheJungleOutAndOpensForRoads()
        {
            WorldPlan plan = CityPlan;
            float length = plan.Fence.Runs.Sum(r => (r.Count - 1) * FencePlanner.k_Panel);
            Debug.Log($"[Fence] {length:F0} m, {plan.Fence.Runs.Count} runs, {plan.Fence.Gates.Count(g => g.Road)} road gates, {plan.Fence.Gates.Count(g => !g.Road)} foot gates");
            Assert.Greater(length, 5000f, "metres of fence round the jungle");
            Assert.Greater(plan.Fence.Gates.Count(g => g.Road), 5, "road gates");
            Assert.Greater(plan.Fence.Gates.Count(g => !g.Road), 5, "foot gates");
            foreach (List<Vector3> run in plan.Fence.Runs)
                foreach (Vector3 p in run)
                {
                    Assert.IsFalse(DistrictMap.InCityCore(p.x, p.z), "the fence stands outside the city");
                    Assert.Less(plan.RoadMask.Sample(p.x, p.z), 0.9f, $"no fence across a road at {p}");
                    Assert.IsFalse(plan.InFront(p.x, p.z), "no fence before a door");
                }
        }

        [Test]
        public void ParkHasALakeAndTheRiverFalls()
        {
            WorldPlan plan = Plan;
            Location park = plan.Find(WorldPlan.k_Park), golf = plan.Find(WorldPlan.k_Golf);
            Assert.IsFalse(park.Pad.Overlaps(golf.Pad));
            Assert.Less(plan.Map.Sample(park.Position.x + 45f, park.Position.z), park.Position.y - 0.9f, "the lake is dug");
            Assert.AreEqual(park.Position.y, plan.Map.Sample(park.Position.x, park.Position.z + 100f), 0.2f, "the park round it is level");
            foreach ((Vector2 tee, Vector2 green) in GolfPlan.k_Holes)
            {
                Assert.IsFalse(park.Pad.Contains(tee) || park.Pad.Contains(green), "golf stays on its own half");
                Assert.Greater(plan.Map.Sample(green.x, green.y), 3f, "greens are on dry land");
            }
            for (int h = 0; h < GolfPlan.k_Holes.Length; h++)
                for (float t = 0f; t <= 1f; t += 0.1f)
                {
                    Vector2 path = GolfPlan.Path(h, t);
                    Assert.Greater(GolfPlan.FromBunker(path.x, path.y), 0.5f, $"the cart path of hole {h + 1} keeps out of the sand");
                }
            Assert.Greater(plan.Falls.Count, 0);
            Assert.Greater(plan.Falls.Sum(f => f.Drop), 25f, "metres of falling water");
            Location view = plan.Find(WorldPlan.k_Falls);
            Assert.Less(Vector3.Distance(view.Position, plan.Falls[plan.Falls.Count - 1].Top), 90f, "the terrace looks at the waterfall");
        }

        [Test]
        public void LightSwitchTurnsTheRoomLightsOnAndOff()
        {
            var light = new GameObject("Room Light").AddComponent<Light>();
            var room = new GameObject("Light Switch").AddComponent<Game.Interaction.LightSwitch>();
            room.Configure(new[] { light }, null, false);
            Assert.IsFalse(light.enabled);
            Assert.AreEqual("Lights on", room.Prompt);
            room.Interact(null);
            Assert.IsTrue(light.enabled);
            Assert.AreEqual("Lights off", room.Prompt);
            room.Interact(null);
            Assert.IsFalse(light.enabled);
            Object.DestroyImmediate(light.gameObject);
            Object.DestroyImmediate(room.gameObject);
        }
    }
}
