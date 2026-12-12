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
