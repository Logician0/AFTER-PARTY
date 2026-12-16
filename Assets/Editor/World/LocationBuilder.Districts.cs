using System.Collections.Generic;
using Game.World;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>Master spec district locations (D-144): northern airfield, golf resort, millionaire villas, checkpoint.</summary>
    public static partial class LocationBuilder
    {
        /// <summary>Northern Airfield: runway, apron, three hangars, control tower, helipad, fuel station, armoury, bunker.</summary>
        static void Airfield()
        {
            float runwayZ = WorldPlan.k_RunwayZ - s_Location.Position.z;
            float length = WorldPlan.k_RunwayX1 - WorldPlan.k_RunwayX0;
            var runway = new BuildingKit();
            runway.Box(M.DarkConcrete, new Vector3(0f, -0.02f, runwayZ), new Vector3(length, 0.06f, 45f));
            for (float x = -length * 0.5f + 30f; x < length * 0.5f - 30f; x += 40f)
                runway.Box(M.WhitePaint, new Vector3(x, 0.04f, runwayZ), new Vector3(20f, 0.02f, 1f));
            foreach (float end in new[] { -1f, 1f })
                for (int i = -4; i <= 4; i++)
                    runway.Box(M.WhitePaint, new Vector3(end * (length * 0.5f - 12f), 0.04f, runwayZ + i * 4.2f), new Vector3(16f, 0.02f, 1.6f));
            runway.Box(M.Concrete, new Vector3(60f, -0.02f, runwayZ + 62f), new Vector3(300f, 0.06f, 60f)); // apron
            Save(runway, "RunwayAndApron", Vector3.zero, 0f, collider: false);

            foreach (float x in new[] { -60f, 0f, 60f })
                Building("Hangar", new Vector3(x - 120f, 0f, runwayZ + 112f), 0f, 44f, 34f, F(M.Corrugated, 1, 11f, 6f, 4f, 2f, 7f, M.DarkTrim),
                    BuildingKit.Roof.Gable, M.Corrugated, 0.2f, kind: RoomKind.Garage);

            var tower = new BuildingKit();
            Rooms(tower, tower.Block(10f, 10f, Enter(F(M.Concrete, 4, 3.4f, 3f, 1.4f, 1.6f), RoomKind.Office), BuildingKit.Roof.Flat, M.RoofFlat), RoomKind.Office);
            tower.Cylinder(M.Concrete, new Vector3(0f, 13.6f, 0f), 3.2f, 10f, 16);
            tower.Cylinder(M.Glass, new Vector3(0f, 23.6f, 0f), 5f, 3.4f, 12, cap: false);
            tower.Cylinder(M.DarkTrim, new Vector3(0f, 27f, 0f), 5.6f, 0.6f, 12);
            Save(tower, "ControlTower", new Vector3(230f, 0f, runwayZ + 90f));

            var pad = new BuildingKit();
            pad.Helipad(Vector3.zero, 13f);
            Save(pad, "EmergencyHelipad", new Vector3(-400f, 0f, runwayZ + 80f), 0f, collider: false);
            Building("Armoury", new Vector3(330f, 0f, runwayZ + 100f), 180f, 14f, 10f, F(M.DarkConcrete, 1, 3.6f, 3f, 1f, 0.8f, 1.8f), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Storage);
            Building("Terminal", new Vector3(140f, 0f, runwayZ + 112f), 180f, 40f, 16f, F(M.Stucco, 2, 3.6f, 3.4f, 2.4f, 2.2f, ribbon: true), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Office);
            Canopy(new Vector3(400f, 0f, runwayZ + 70f), 0f, 18f, 12f, 5f, M.WhitePaint, M.Steel); // fuel station
            var fuel = new BuildingKit();
            foreach (float x in new[] { -4f, 0f, 4f }) fuel.Prop("gas_pump", new Vector3(x, 0f, 0f));
            Save(fuel, "FuelPumps", new Vector3(400f, 0f, runwayZ + 70f));
            var bunker = new BuildingKit();
            bunker.Box(M.DarkConcrete, new Vector3(0f, -0.5f, 0f), new Vector3(12f, 4.5f, 8f));
            bunker.Box(M.RustyMetal, new Vector3(0f, 0f, -4.05f), new Vector3(3.2f, 2.8f, 0.15f));
            Save(bunker, "EmergencyBunker", new Vector3(-330f, 0f, runwayZ + 110f), 180f);
        }

        /// <summary>Golf Resort: clubhouse on the terrace, six holes over the land around it, tennis court, cart shed.</summary>
        static void GolfResort()
        {
            Building("Clubhouse", new Vector3(0f, 0f, 55f), 180f, 42f, 20f, F(M.Plaster("Golf", new Color(0.96f, 0.95f, 0.9f)), 2, 3.6f, 3.6f, 2.2f, 2.2f, ribbon: true),
                BuildingKit.Roof.Hip, M.GreyTiles, 0.3f, kind: RoomKind.Bar);
            var course = new BuildingKit();
            course.Box(M.Stucco, new Vector3(-80f, -0.02f, 40f), new Vector3(24f, 0.06f, 11f)); // tennis court
            course.Box(M.WhitePaint, new Vector3(-80f, 0.02f, 40f), new Vector3(0.2f, 1f, 11f));
            Save(course, "CourseFeatures", Vector3.zero, 0f, collider: false);
            Building("CartShed", new Vector3(45f, 0f, 60f), 180f, 16f, 8f, F(M.WhitePlanks, 1, 3f, 4f, 3f, 2.2f, 0.4f), BuildingKit.Roof.Shed, M.Corrugated, 0.2f, kind: RoomKind.Garage);
            Palms(new Vector3(-24f, 0f, 38f), new Vector3(24f, 0f, 38f), new Vector3(-100f, 0f, -60f), new Vector3(100f, 0f, 10f));
            DrivingRange(new Vector3(86f, 0f, 48f));
            GolfHoles();
        }

        /// <summary>Millionaire Villas: six modern villas with pools and private garages along an inner lane.</summary>
        static void Villas()
        {
            for (int i = 0; i < 6; i++)
            {
                float x = -90f + (i % 3) * 90f, z = i < 3 ? 35f : -35f;
                float yaw = i < 3 ? 180f : 0f;
                float face = i < 3 ? -1f : 1f; // towards the lane at z = 0
                Building("Villa", new Vector3(x, 0f, z), yaw, 18f, 13f, F(i % 2 == 0 ? M.Stucco : M.Plaster("Villa", new Color(0.93f, 0.92f, 0.88f)), 2, 3.4f, 3.6f, 2.6f, 2.4f, 0.3f, M.DarkTrim, ribbon: true),
                    BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.House);
                var pool = new BuildingKit();
                pool.Box(M.Deck, new Vector3(0f, -0.2f, 0f), new Vector3(16f, 0.3f, 9f));
                pool.Box(M.PoolWater, new Vector3(0f, -0.2f, 0f), new Vector3(11f, 0.32f, 5f));
                Save(pool, "VillaPool", new Vector3(x, 0f, z - face * -17f), 0f, collider: false);
                Building("Garage", new Vector3(x + 14f, 0f, z + face * 2f), yaw, 7f, 9f, F(M.Concrete, 1, 3f, 3f, 2.6f, 2.2f, 0.2f, M.DarkTrim), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Garage);
            }
            var estates = new BuildingKit(); // ready made villas between ours, shut for good (Owner, D-158)
            estates.Prop("villa_white", new Vector3(-45f, -0.05f, 36f), 180f);
            estates.Prop("villa_pool", new Vector3(45f, -1.55f, -36f), 0f);
            Save(estates, "Estates", Vector3.zero);
            Palms(new Vector3(-110f, 0f, 0f), new Vector3(-40f, 0f, 0f), new Vector3(40f, 0f, 0f), new Vector3(110f, 0f, 0f));
        }

        /// <summary>
        /// Northern security checkpoints where roads enter the restricted northern zone: booth, barrier arm,
        /// concrete blocks and a quarantine sign. Returns the number of checkpoints.
        /// </summary>
        static int Checkpoints(Transform root)
        {
            Rect zone = DistrictMap.NorthernZone;
            int count = 0;
            foreach (List<Vector3> road in s_Plan.Roads)
                for (int i = 1; i < road.Count; i++)
                {
                    bool a = zone.Contains(new Vector2(road[i - 1].x, road[i - 1].z)), b = zone.Contains(new Vector2(road[i].x, road[i].z));
                    if (a == b) continue;
                    Vector3 p = a ? road[i - 1] : road[i];
                    Vector3 outward = (a ? road[i] : road[i - 1]) - p;
                    p.y = s_Plan.Map.Sample(p.x, p.z);
                    s_Location = new Location { Name = "Northern Checkpoint", Position = p, Size = new Vector2(30f, 30f) };
                    s_Root = new GameObject($"Northern Checkpoint {++count}").transform;
                    s_Root.SetParent(root, false);
                    s_Root.SetPositionAndRotation(p, Quaternion.LookRotation(new Vector3(outward.x, 0f, outward.z).normalized));
                    s_Random = new System.Random(WorldBuilder.k_Seed + count);
                    var kit = new BuildingKit();
                    kit.Box(M.YellowPaint, new Vector3(-4.8f, 1f, 0f), new Vector3(0.15f, 8.6f, 0.15f)); // the arm stands open: nothing bars a road
                    kit.Box(M.Steel, new Vector3(-4.8f, 0f, 0f), new Vector3(0.4f, 1.2f, 0.4f));
                    foreach (float x in new[] { -7f, 7f }) kit.Box(M.Concrete, new Vector3(x, 0f, 0f), new Vector3(3f, 0.9f, 0.8f));
                    kit.Box(M.RedPaint, new Vector3(6f, 0f, 3f), new Vector3(0.15f, 3.2f, 0.15f));
                    kit.Box(M.WhitePaint, new Vector3(6f, 2.2f, 3f), new Vector3(3f, 1.2f, 0.08f)); // QUARANTINE sign board
                    Save(kit, "Barrier", Vector3.zero);
                    float booth = -99f; // the booth stands level on the highest ground under it, with steps from its door
                    foreach (float x in new[] { -9.8f, -8f, -6.2f }) foreach (float z in new[] { -6.2f, -4f, -1.8f }) booth = Mathf.Max(booth, GroundAt(new Vector3(x, 0f, z)));
                    booth += 0.05f;
                    var plinth = new BuildingKit();
                    plinth.Box(M.Concrete, new Vector3(-8f, booth - 4f, -4f), new Vector3(3.6f, 4f, 4.6f));
                    Save(plinth, "Plinth", Vector3.zero);
                    FrontSteps(new Vector3(-9.8f, booth, -4f), 90f, 3f);
                    Building("Booth", new Vector3(-8f, booth, -4f), 90f, 4f, 3f, F(M.WhitePaint, 1, 2.8f, 2.2f, 1.2f, 1.1f), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Office);
                    break; // one checkpoint per road
                }
            return count;
        }
    }
}
