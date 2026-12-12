using System.Collections.Generic;
using Game.World;
using UnityEditor;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>
    /// The buildings of every island location, laid out after the Owner's environment sheets (D-126): exteriors
    /// with window openings, roofs and props, one combined mesh per building (BuildingKit). Most buildings can be
    /// entered: floors, stairs and furniture by RoomKind (Furniture, D-127). Crown Mansion keeps its own builder.
    /// Local frame per location: origin at the pad centre on the pad, x east, z north.
    /// </summary>
    public static partial class LocationBuilder
    {
        const string k_MeshFolder = "Assets/_Game/Data/World/Buildings";
        const string k_PalmPrefab = "Assets/_Game/Art/World/Generated/P_Tree_palm_{0}.prefab"; // D-139 imported palms

        static WorldPlan s_Plan;
        static Location s_Location;
        static Transform s_Root;
        static System.Random s_Random;
        static int s_Count;

        /// <summary>Builds all locations under one root in the open scene. Returns the number of buildings.</summary>
        public static int Build(WorldPlan plan)
        {
            s_Plan = plan;
            AssetDatabase.DeleteAsset(k_MeshFolder);
            InteriorProps.Reset(); // rebuild the prop prefabs from their slimmed models once per world build
            var root = new GameObject("Locations").transform;
            int total = 0;
            foreach (Location l in plan.Locations)
            {
                if (l.Name == WorldPlan.k_Mansion) continue;
                s_Location = l;
                s_Root = new GameObject(l.Name).transform;
                s_Root.SetParent(root, false);
                s_Root.position = l.Position;
                s_Random = new System.Random(WorldBuilder.StableHash(l.Name) ^ WorldBuilder.k_Seed);
                s_Count = 0;
                switch (l.Name)
                {
                    case "Main Resort": Resort(); break;
                    case "Yacht Marina": Marina(); break;
                    case "Reef Bay": ReefBay(); break;
                    case "Coastal Town": Town(); break;
                    case "Island Medical Center": Hospital(); break;
                    case "Shopping District": Shopping(); break;
                    case "Industrial Complex": Industrial(); break;
                    case "Power Plant": PowerPlant(); break;
                    case "Rural Farm": Farm(); break;
                    case "Survivor Settlement": Settlement(); break;
                    case "Research Lab": Lab(); break;
                    case "Bunker": Bunker(); break;
                    case "Helipad": HelipadSite(); break;
                    case "Radio Tower": RadioTower(); break;
                    case WorldPlan.k_Airfield: Airfield(); break;
                    case WorldPlan.k_Golf: GolfResort(); break;
                    case WorldPlan.k_Villas: Villas(); break;
                    case WorldPlan.k_Park: MonumentPark(); break;
                    case WorldPlan.k_Falls: FallsTerrace(); break;
                    case WorldPlan.k_Cabin: MountainCabin(); break;
                    case WorldPlan.k_SummitView: SummitView(); break;
                    default:
                        if (l.Name.StartsWith("Lighthouse")) Lighthouse();
                        break;
                }
                total += s_Count;
            }
            total += Checkpoints(root);
            return total;
        }

        // ── Helpers ──────────────────────────────────────────────────────────────

        static float Range(float a, float b) => a + (float)s_Random.NextDouble() * (b - a);

        static T Pick<T>(params T[] items) => items[s_Random.Next(items.Length)];

        static BuildingKit.Facade F(Material wall, int floors, float floorHeight = 3.2f, float spacing = 3.2f, float windowWidth = 1.3f,
            float windowHeight = 1.6f, float sill = 0.9f, Material frame = null, bool door = true, bool ribbon = false, bool shopfront = false)
        {
            return new BuildingKit.Facade
            {
                Wall = wall, Frame = frame ?? M.Trim, Glass = M.Glass, Door = M.Door, Floors = floors, FloorHeight = floorHeight,
                Spacing = spacing, WindowWidth = windowWidth, WindowHeight = windowHeight, Sill = sill, Depth = 0.22f,
                GroundDoor = door, Ribbon = ribbon, GroundShopfront = shopfront,
            };
        }

        /// <summary>Saves a kit as one building at a local position and yaw.</summary>
        static GameObject Save(BuildingKit kit, string name, Vector3 position, float yaw = 0f, bool collider = true)
        {
            s_Count++;
            kit.SolidMesh = true; // the shape itself collides: a box round a canopy or porch would seal the door behind it
            string folder = $"{k_MeshFolder}/{s_Location.Name.Replace(" ", "")}";
            return kit.Save($"{s_Location.Name.Replace(" ", "")}_{s_Count:00}_{name}", folder, s_Root, position, yaw, collider);
        }

        static GameObject Building(string name, Vector3 position, float yaw, float width, float depth, BuildingKit.Facade f,
            BuildingKit.Roof roof, Material roofMaterial, float pitch = 0.45f, RoomKind kind = RoomKind.None)
        {
            var kit = new BuildingKit();
            Rooms(kit, kit.Block(width, depth, Enter(f, kind), roof, roofMaterial, pitch), kind);
            OutsidePosters(kit, width, depth, f, kind);
            return Save(kit, name, position, yaw);
        }

        /// <summary>Makes a facade enterable with the finishes of a kind of building (None keeps it solid).</summary>
        static BuildingKit.Facade Enter(BuildingKit.Facade f, RoomKind kind)
        {
            if (kind == RoomKind.None) return f;
            f.Inside = Furniture.WallFinish(kind);
            f.Floor = Furniture.FloorFinish(kind);
            return f;
        }

        static void Rooms(BuildingKit kit, Interior interior, RoomKind kind) => Furniture.Furnish(kit, interior, kind, s_Random);

        /// <summary>Decorative palms (the island's palm prefabs) at local points.</summary>
        static void Palms(params Vector3[] points)
        {
            foreach (Vector3 p in points)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(string.Format(k_PalmPrefab, s_Random.Next(5)));
                if (prefab == null) return;
                var palm = (GameObject)PrefabUtility.InstantiatePrefab(prefab, s_Root);
                palm.transform.localPosition = p;
                palm.transform.localRotation = Quaternion.Euler(0f, Range(0f, 360f), 0f);
                palm.transform.localScale = Vector3.one * Range(0.85f, 1.15f);
                GameObjectUtility.SetStaticEditorFlags(palm, StaticEditorFlags.BatchingStatic);
            }
        }

        /// <summary>Ground height under a local point, relative to the pad.</summary>
        static float GroundAt(Vector3 local)
        {
            Vector3 p = s_Root.TransformPoint(local);
            return s_Plan.Map.Sample(p.x, p.z) - s_Root.position.y;
        }

        /// <summary>
        /// The nearest shore (ground below 0.6 m above the sea) from the pad edge, searched in 32 directions out to
        /// reach metres. Returns false when the location is inland.
        /// </summary>
        static bool NearestShore(float reach, out Vector3 shore, out Vector3 direction)
        {
            shore = direction = Vector3.zero;
            float best = float.MaxValue;
            for (int k = 0; k < 32; k++)
            {
                float a = k / 32f * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 edge = PadEdge(d);
                for (float r = 0f; r <= reach && r < best; r += 2f)
                {
                    if (GroundAt(edge + d * r) + s_Root.position.y > 0.6f) continue;
                    best = r;
                    shore = edge + d * r;
                    direction = d;
                    break;
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>Where a ray from the pad centre leaves the pad.</summary>
        static Vector3 PadEdge(Vector3 direction)
        {
            float tx = Mathf.Abs(direction.x) > 1e-3f ? s_Location.Size.x * 0.5f / Mathf.Abs(direction.x) : float.MaxValue;
            float tz = Mathf.Abs(direction.z) > 1e-3f ? s_Location.Size.y * 0.5f / Mathf.Abs(direction.z) : float.MaxValue;
            return direction * Mathf.Min(tx, tz);
        }

        /// <summary>
        /// A pier from the nearest shore out to water about 3 m deep (at most maxLength), deck 1.4 m above the sea.
        /// Returns false (no pier) when no shore lies within 150 m of the pad.
        /// </summary>
        static bool SeaPier(float width, float maxLength, string name, out Vector3 start, out Vector3 end, out Vector3 dir)
        {
            end = Vector3.zero;
            if (!NearestShore(150f, out start, out dir))
            {
                Debug.Log($"[LocationBuilder] {s_Location.Name}: no shore near the pad, no {name}");
                return false;
            }
            start -= dir * 4f;
            float length = 20f;
            while (length < maxLength && GroundAt(start + dir * length) + s_Root.position.y > -3f) length += 5f;
            end = start + dir * length;
            var kit = new BuildingKit();
            float deck = 1.4f - s_Root.position.y;
            kit.Pier(start, end, width, deck, GroundAt);
            Boardwalk(kit, PadEdge(dir), start, width);
            Save(kit, name, Vector3.zero, 0f, collider: false);
            AddDeckCollider(start, end, width, deck);
            return true;
        }

        /// <summary>Deck boards on sleepers following the ground from a to b (pad edge down to a pier), 3 m segments.</summary>
        static void Boardwalk(BuildingKit kit, Vector3 a, Vector3 b, float width)
        {
            float length = Vector3.Distance(Flat(a), Flat(b));
            Vector3 u = (Flat(b) - Flat(a)) / Mathf.Max(length, 0.01f);
            float yaw = Mathf.Atan2(u.x, u.z) * Mathf.Rad2Deg;
            for (float t = 0f; t < length; t += 3f)
            {
                Vector3 p = Flat(a) + u * (t + 1.5f);
                kit.Push(new Vector3(p.x, GroundAt(p) + 0.1f, p.z), yaw);
                kit.Box(BuildingMaterials.Deck, Vector3.zero, new Vector3(width, 0.2f, 3.05f));
                kit.Pop();
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static void AddDeckCollider(Vector3 a, Vector3 b, float width, float deck)
        {
            var go = new GameObject("Pier Deck Collider");
            go.transform.SetParent(s_Root, false);
            go.transform.localPosition = (a + b) * 0.5f + Vector3.up * (deck - 0.15f);
            go.transform.localRotation = Quaternion.LookRotation(b - a);
            go.AddComponent<BoxCollider>().size = new Vector3(width, 0.3f, (b - a).magnitude);
        }

        static Material Pastel()
        {
            Color c = Pick(new Color(0.98f, 0.9f, 0.74f), new Color(0.95f, 0.72f, 0.6f), new Color(0.7f, 0.84f, 0.95f),
                new Color(0.74f, 0.92f, 0.8f), new Color(1f, 0.85f, 0.62f), new Color(0.96f, 0.96f, 0.92f));
            return M.Plaster($"{(int)(c.r * 100)}_{(int)(c.g * 100)}_{(int)(c.b * 100)}", c);
        }

        static void Columns(BuildingKit kit, Material material, float z, float y0, float height, params float[] xs)
        {
            foreach (float x in xs) kit.Cylinder(material, new Vector3(x, y0, z), 0.45f, height, 12);
        }

        // ── Shared structures ────────────────────────────────────────────────────

        /// <summary>Timber watchtower: four legs, a railed platform and a tin roof.</summary>
        static void Watchtower(Vector3 position, float height = 7f, Material wood = null)
        {
            wood ??= M.Deck;
            var kit = new BuildingKit();
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                kit.Box(wood, new Vector3(x * 1.7f, GroundAt(position) - 0.5f, z * 1.7f), new Vector3(0.3f, height + 3f - GroundAt(position) + 0.5f, 0.3f));
            }
            kit.Box(wood, new Vector3(0f, height, 0f), new Vector3(4.4f, 0.3f, 4.4f), bottom: true);
            kit.Box(wood, new Vector3(0f, height + 0.3f, -2.1f), new Vector3(4.4f, 1f, 0.15f));
            kit.Box(wood, new Vector3(0f, height + 0.3f, 2.1f), new Vector3(4.4f, 1f, 0.15f));
            kit.Box(wood, new Vector3(-2.1f, height + 0.3f, 0f), new Vector3(0.15f, 1f, 4.1f));
            kit.Box(wood, new Vector3(2.1f, height + 0.3f, 0f), new Vector3(0.15f, 1f, 4.1f));
            kit.Box(M.RustyIron, new Vector3(0f, height + 3f, 0f), new Vector3(5f, 0.15f, 5f), bottom: true);
            Save(kit, "Watchtower", position);
        }

        /// <summary>Open canopy on posts (fuel stations, market stalls, emergency bays).</summary>
        static void Canopy(Vector3 position, float yaw, float width, float depth, float height, Material roof, Material posts)
        {
            var kit = new BuildingKit();
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                kit.Box(posts, new Vector3(x * (width * 0.5f - 0.3f), 0f, z * (depth * 0.5f - 0.3f)), new Vector3(0.25f, height, 0.25f));
            kit.Box(roof, new Vector3(0f, height, 0f), new Vector3(width, 0.45f, depth), bottom: true);
            Save(kit, "Canopy", position, yaw);
        }

        /// <summary>Banded smokestack or chimney.</summary>
        static void Stack(Vector3 position, float height, float radius)
        {
            var kit = new BuildingKit();
            int bands = 8;
            for (int i = 0; i < bands; i++)
            {
                float y0 = i * height / bands, r0 = Mathf.Lerp(radius, radius * 0.7f, i / (float)bands), r1 = Mathf.Lerp(radius, radius * 0.7f, (i + 1f) / bands);
                kit.Cylinder(i >= bands - 2 ? (i % 2 == 0 ? M.RedPaint : M.WhitePaint) : M.DarkConcrete, new Vector3(0f, y0, 0f), r0, height / bands, 16, r1, cap: false);
            }
            Save(kit, "Smokestack", position);
        }

        static void Tank(BuildingKit kit, Vector3 position, float radius, float height, Material material)
        {
            kit.Cylinder(material, position, radius, height, 20, cap: false);
            kit.Dome(material, position + Vector3.up * height, radius, radius * 0.25f);
            kit.Cylinder(M.DarkConcrete, position + Vector3.down * 0.5f, radius + 0.4f, 0.6f, 20);
        }

        /// <summary>Low boundary wall around the pad (inset metres), with a gap for the gate on the south side.</summary>
        static void PerimeterWall(float inset, float height, Material material, float gate = 12f)
        {
            var kit = new BuildingKit();
            float hw = s_Location.Size.x * 0.5f - inset, hd = s_Location.Size.y * 0.5f - inset;
            float side = (2f * hw - gate) * 0.5f;
            kit.Box(material, new Vector3(-hw + side * 0.5f, 0f, -hd), new Vector3(side, height, 0.4f));
            kit.Box(material, new Vector3(hw - side * 0.5f, 0f, -hd), new Vector3(side, height, 0.4f));
            kit.Box(material, new Vector3(0f, 0f, hd), new Vector3(2f * hw, height, 0.4f));
            kit.Box(material, new Vector3(-hw, 0f, 0f), new Vector3(0.4f, height, 2f * hd));
            kit.Box(material, new Vector3(hw, 0f, 0f), new Vector3(0.4f, height, 2f * hd));
            var wall = Save(kit, "PerimeterWall", Vector3.zero, 0f, collider: false);
            // Box colliders per side (one bounds box would fence in the whole pad).
            foreach ((Vector3 c, Vector3 s) in new[]
            {
                (new Vector3(-hw + side * 0.5f, height * 0.5f, -hd), new Vector3(side, height, 0.4f)), (new Vector3(hw - side * 0.5f, height * 0.5f, -hd), new Vector3(side, height, 0.4f)),
                (new Vector3(0f, height * 0.5f, hd), new Vector3(2f * hw, height, 0.4f)), (new Vector3(-hw, height * 0.5f, 0f), new Vector3(0.4f, height, 2f * hd)),
                (new Vector3(hw, height * 0.5f, 0f), new Vector3(0.4f, height, 2f * hd)),
            })
            {
                var box = wall.AddComponent<BoxCollider>();
                box.center = c;
                box.size = s;
            }
        }

        // ── Locations ────────────────────────────────────────────────────────────

        /// <summary>Grand Paradise Resort sheet: grand hotel with portico on the pool, two wings, pool deck with cabanas, villas, beach club.</summary>
        static void Resort()
        {
            var hotel = new BuildingKit();
            Rooms(hotel, hotel.Block(64f, 18f, Enter(F(M.Stucco, 4, 3.4f, 3.4f, 1.6f, 2.1f), RoomKind.Hotel), BuildingKit.Roof.Hip, M.ClayTiles, 0.4f), RoomKind.Hotel);
            Columns(hotel, M.Stucco, -12.5f, 0f, 8f, -6f, -2f, 2f, 6f);
            hotel.Box(M.Stucco, new Vector3(0f, 8f, -11f), new Vector3(16f, 0.9f, 5f), bottom: true);
            hotel.Push(new Vector3(0f, 8.9f, -13.4f));
            hotel.Triangle(M.Stucco, new Vector3(-8f, 0f, 0f), new Vector3(8f, 0f, 0f), new Vector3(0f, 2.4f, 0f));
            hotel.Pop();
            Save(hotel, "GrandHotel", new Vector3(0f, 0f, 24f));
            Building("EastWing", new Vector3(48f, 0f, 14f), 270f, 30f, 16f, F(M.Stucco, 3, 3.4f, 3.4f, 1.5f, 2f), BuildingKit.Roof.Hip, M.ClayTiles, 0.4f, kind: RoomKind.Hotel);
            Building("WestWing", new Vector3(-48f, 0f, 14f), 90f, 30f, 16f, F(M.Stucco, 3, 3.4f, 3.4f, 1.5f, 2f), BuildingKit.Roof.Hip, M.ClayTiles, 0.4f, kind: RoomKind.Hotel);

            var pool = new BuildingKit();
            pool.Box(M.Stucco, new Vector3(0f, -0.2f, 0f), new Vector3(44f, 0.32f, 24f));
            pool.Box(M.PoolWater, new Vector3(0f, -0.2f, 0f), new Vector3(32f, 0.34f, 14f));
            for (int i = 0; i < 12; i++)
            {
                float x = -15f + i * 2.7f;
                pool.Box(M.WhitePaint, new Vector3(x, 0.12f, -9.5f), new Vector3(0.75f, 0.35f, 1.9f));
                pool.Box(M.WhitePaint, new Vector3(x, 0.12f, 9.5f), new Vector3(0.75f, 0.35f, 1.9f));
            }
            for (int k = -1; k <= 1; k += 2)
            for (int j = 0; j < 3; j++)
            {
                var c = new Vector3(k * 19f, 0.12f, -6f + j * 6f);
                for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    pool.Box(M.Deck, c + new Vector3(x * 1.4f, 0f, z * 1.4f), new Vector3(0.12f, 2.6f, 0.12f));
                pool.Box(M.WhiteCanvas, c + Vector3.up * 2.6f, new Vector3(3.2f, 0.12f, 3.2f), bottom: true);
            }
            Save(pool, "PoolDeck", new Vector3(0f, 0f, -6f), 0f, collider: false);

            foreach (float x in new[] { -58f, -38f, 38f, 58f })
                Building("Villa", new Vector3(x, 0f, -33f), 180f, 11f, 9f, F(Pastel(), 2, 3.2f, 3f, 1.4f, 1.8f), BuildingKit.Roof.Hip, M.ClayTiles, 0.45f, kind: RoomKind.House);
            Canopy(new Vector3(0f, 0f, -36f), 0f, 16f, 9f, 4f, M.Deck, M.Deck);
            Palms(new Vector3(-24f, 0f, -20f), new Vector3(24f, 0f, -20f), new Vector3(-24f, 0f, 8f), new Vector3(24f, 0f, 8f),
                new Vector3(-12f, 0f, -38f), new Vector3(12f, 0f, -38f), new Vector3(-66f, 0f, 0f), new Vector3(66f, 0f, 0f));
        }

        /// <summary>Luxury Marina sheet: clubhouse, marina market, fuel station, garage, security outpost, piers with moored yachts.</summary>
        static void Marina()
        {
            Building("Clubhouse", new Vector3(-16f, 0f, 12f), 0f, 30f, 14f, F(M.Stucco, 2, 4f, 4f, 2f, 2.6f, 0.6f, M.DarkTrim, ribbon: true), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Bar);
            Building("MarinaMarket", new Vector3(24f, 0f, 16f), 0f, 14f, 10f, F(M.Plaster("Sky", new Color(0.7f, 0.84f, 0.95f)), 1, 4f, 3.5f, shopfront: true), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Shop);
            Canopy(new Vector3(24f, 0f, -10f), 0f, 11f, 8f, 4.6f, M.RedPaint, M.WhitePaint);
            var pumps = new BuildingKit();
            pumps.Box(M.WhitePaint, new Vector3(-2f, 0f, 0f), new Vector3(0.8f, 1.6f, 0.6f));
            pumps.Box(M.WhitePaint, new Vector3(2f, 0f, 0f), new Vector3(0.8f, 1.6f, 0.6f));
            Save(pumps, "FuelPumps", new Vector3(24f, 0f, -10f));
            Building("Garage", new Vector3(-32f, 0f, -16f), 0f, 12f, 10f, F(M.Concrete, 1, 5f, 4f, 2.5f, 1.2f, 2.8f), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Garage);
            Watchtower(new Vector3(38f, 0f, -22f), 6f);

            Palms(new Vector3(-36f, 0f, 22f), new Vector3(4f, 0f, 22f), new Vector3(40f, 0f, 24f), new Vector3(8f, 0f, -24f));
            if (!SeaPier(4f, 90f, "MainPier", out Vector3 start, out Vector3 end, out Vector3 dir)) return;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            float length = (end - start).magnitude, deck = Mathf.Max(1.4f - s_Root.position.y, 0.2f);
            for (int i = 1; i <= 2; i++)
            {
                Vector3 root = start + dir * length * (0.45f + 0.3f * (i - 1));
                var finger = new BuildingKit();
                finger.Pier(root + side * 2f, root + side * 20f, 2.5f, deck, GroundAt);
                Save(finger, "FingerPier", Vector3.zero, 0f, collider: false);
                AddDeckCollider(root + side * 2f, root + side * 20f, 2.5f, deck);
                var yacht = new BuildingKit();
                yacht.Yacht(i == 1 ? 24f : 16f);
                float yaw = Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg;
                Save(yacht, "Yacht", root + side * 11f + dir * (i == 1 ? 6f : 5f) + Vector3.up * (-s_Root.position.y - 0.6f), yaw);
            }
        }

        /// <summary>Reef Bay sheet: beach bar, colourful beach huts, lifeguard tower, a jetty.</summary>
        static void ReefBay()
        {
            Building("BeachBar", new Vector3(0f, 0f, 8f), 180f, 12f, 8f, F(M.WhitePlanks, 1, 3.4f, 3f, 2.4f, 1.6f, 1.1f, shopfront: true), BuildingKit.Roof.Gable, M.ClayTiles, 0.5f, kind: RoomKind.Bar);
            for (int i = 0; i < 3; i++)
                Building("BeachHut", new Vector3(-24f + i * 9f, 0f, -12f), 0f, 5f, 4f, F(Pastel(), 1, 3f, 2.5f, 1.2f, 1.2f), BuildingKit.Roof.Gable, M.Corrugated, 0.6f, kind: RoomKind.House);
            Watchtower(new Vector3(24f, 0f, -14f), 4f, M.WhitePlanks);
            SeaPier(3f, 60f, "Jetty", out _, out _, out _);
            Palms(new Vector3(-30f, 0f, 14f), new Vector3(-14f, 0f, 18f), new Vector3(16f, 0f, 16f), new Vector3(30f, 0f, 6f));
        }

        /// <summary>Abandoned Coastal Town sheet: rows of pastel plaster houses with tile roofs, a church with a bell tower, market stalls, a waterfront pier.</summary>
        static void Town()
        {
            float hw = s_Location.Size.x * 0.5f, hd = s_Location.Size.y * 0.5f;
            foreach (float z in new[] { -hd + 12f, -hd + 42f, hd - 42f, hd - 12f })
            {
                float x = -hw + 4f;
                bool facingNorth = z < 0f && z > -hd + 20f || z > hd - 20f;
                while (x < hw - 10f)
                {
                    float w = Range(9f, 14f), d = Range(9f, 11f);
                    bool plaza = Mathf.Abs(x + w * 0.5f) < 24f && Mathf.Abs(z) < 30f;
                    if (!plaza)
                    {
                        int floors = s_Random.NextDouble() < 0.35 ? 3 : 2;
                        Material wall = s_Random.NextDouble() < 0.25 ? M.WornPlaster : Pastel();
                        var kit = new BuildingKit();
                        BuildingKit.Roof roof = s_Random.NextDouble() < 0.5 ? BuildingKit.Roof.Hip : BuildingKit.Roof.Gable;
                        Rooms(kit, kit.Block(w, d, Enter(F(wall, floors, 3.1f, 2.8f, 1.1f, 1.7f, 0.9f), RoomKind.House), roof, M.ClayTiles, 0.5f), RoomKind.House);
                        if (floors > 1) // first floor balcony
                        {
                            kit.Box(M.Concrete, new Vector3(0f, 3.1f, -d * 0.5f - 0.6f), new Vector3(w * 0.5f, 0.15f, 1.2f), bottom: true);
                            kit.Box(M.DarkTrim, new Vector3(0f, 3.25f, -d * 0.5f - 1.15f), new Vector3(w * 0.5f, 0.9f, 0.06f));
                        }
                        Save(kit, "House", new Vector3(x + w * 0.5f, 0f, z), facingNorth ? 180f : 0f);
                    }
                    x += w + Range(0.5f, 3f);
                }
            }

            var church = new BuildingKit();
            Rooms(church, church.Block(14f, 26f, Enter(F(M.Stucco, 1, 9f, 4f, 1.4f, 4.2f, 3f), RoomKind.Hall), BuildingKit.Roof.Gable, M.ClayTiles, 0.55f), RoomKind.Hall);
            church.Push(new Vector3(-9.5f, 0f, -10f));
            church.Block(5f, 5f, F(M.Stucco, 1, 18f, 5f, 1f, 1.6f, 15f, door: false), BuildingKit.Roof.Hip, M.ClayTiles, 1.2f);
            church.Pop();
            Save(church, "Church", new Vector3(0f, 0f, 6f));

            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                Canopy(new Vector3(Mathf.Cos(a) * 17f, 0f, -14f + Mathf.Sin(a) * 6f), Range(0f, 360f), 3.5f, 2.5f, 2.4f, M.Awning, M.Deck);
            }
            SeaPier(3.5f, 80f, "WaterfrontPier", out _, out _, out _);
            Palms(new Vector3(-20f, 0f, -24f), new Vector3(20f, 0f, -24f), new Vector3(-24f, 0f, 20f), new Vector3(24f, 0f, 22f));
        }

        /// <summary>Hospital sheet: glazed main tower with rooftop helipad and red cross, two wings, emergency canopy, rooftop plant.</summary>
        static void Hospital()
        {
            var tower = new BuildingKit();
            Rooms(tower, tower.Block(44f, 22f, Enter(F(M.Stucco, 4, 3.6f, 3.6f, 3f, 2.1f, 0.8f, M.DarkTrim, ribbon: true, shopfront: true), RoomKind.Ward), BuildingKit.Roof.Flat, M.RoofFlat), RoomKind.Ward);
            tower.Helipad(new Vector3(8f, 14.4f, 0f), 7f);
            tower.Box(M.RedPaint, new Vector3(-10f, 10.4f, -11.15f), new Vector3(3.2f, 0.9f, 0.1f));
            tower.Box(M.RedPaint, new Vector3(-10f, 9.25f, -11.15f), new Vector3(0.9f, 3.2f, 0.1f));
            for (int i = 0; i < 4; i++) tower.Box(M.Steel, new Vector3(-16f + i * 3f, 14.4f, 6f), new Vector3(2.2f, 1.8f, 2.2f));
            Save(tower, "MainTower", new Vector3(0f, 0f, 10f));
            Building("WestWing", new Vector3(-36f, 0f, 6f), 90f, 40f, 18f, F(M.Concrete, 3, 3.4f, 3.2f, 1.4f, 1.6f), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Ward);
            Building("EastWing", new Vector3(36f, 0f, 6f), 270f, 40f, 18f, F(M.Concrete, 3, 3.4f, 3.2f, 1.4f, 1.6f), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Ward);
            Canopy(new Vector3(0f, 0f, -8f), 0f, 18f, 9f, 4.2f, M.Trim, M.Steel);
            var sign = new BuildingKit();
            sign.Box(M.RedPaint, new Vector3(0f, 4.65f, -4.55f), new Vector3(10f, 0.8f, 0.1f));
            Save(sign, "EmergencySign", new Vector3(0f, 0f, -8f), 0f, collider: false);
            Palms(new Vector3(-14f, 0f, -26f), new Vector3(14f, 0f, -26f), new Vector3(-30f, 0f, -24f), new Vector3(30f, 0f, -24f));
        }

        /// <summary>Shopping District sheet: Island Plaza mall with glass dome, shop row, apartment block, parking garage, fountain plaza.</summary>
        static void Shopping()
        {
            var mall = new BuildingKit();
            Rooms(mall, mall.Block(72f, 44f, Enter(F(M.Stucco, 2, 6f, 6f, 5f, 3.4f, 1.4f, M.DarkTrim, ribbon: true, shopfront: true), RoomKind.Shop), BuildingKit.Roof.Flat, M.RoofFlat), RoomKind.Shop);
            mall.Cylinder(M.Stucco, new Vector3(0f, 12f, 0f), 10f, 1.4f, 32);
            mall.Dome(M.Glass, new Vector3(0f, 13.4f, 0f), 10f, 7.5f, 32);
            mall.Box(M.Glass, new Vector3(0f, 5.2f, -24f), new Vector3(14f, 0.15f, 3.6f), bottom: true); // entrance canopy
            mall.Box(M.Stucco, new Vector3(0f, 10f, -22.6f), new Vector3(16f, 1.6f, 1.8f));
            Save(mall, "IslandPlaza", new Vector3(0f, 0f, 22f));
            float hw = s_Location.Size.x * 0.5f, hd = s_Location.Size.y * 0.5f;
            foreach (float x in new[] { -hw + 14f, -hw + 34f, hw - 34f, hw - 14f })
                Building("ShopRow", new Vector3(x, 0f, -hd + 14f), 0f, 18f, 12f, F(Pastel(), 2, 4f, 3.6f, 1.6f, 1.8f, shopfront: true), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Shop);
            var flats = new BuildingKit();
            Rooms(flats, flats.Block(18f, 14f, Enter(F(M.Plaster("Cream", new Color(0.98f, 0.9f, 0.74f)), 5, 3f, 3.2f, 1.4f, 1.6f), RoomKind.House), BuildingKit.Roof.Flat, M.RoofFlat), RoomKind.House);
            for (int floor = 1; floor < 5; floor++)
            {
                flats.Box(M.Concrete, new Vector3(0f, floor * 3f, -7.7f), new Vector3(14f, 0.15f, 1.4f), bottom: true);
                flats.Box(M.Trim, new Vector3(0f, floor * 3f + 0.15f, -8.35f), new Vector3(14f, 0.9f, 0.08f));
            }
            Save(flats, "ApartmentBlock", new Vector3(hw - 14f, 0f, hd - 12f), 90f);
            var garage = new BuildingKit();
            for (int level = 1; level <= 3; level++) garage.Box(M.DarkConcrete, new Vector3(0f, level * 3f - 0.4f, 0f), new Vector3(30f, 0.4f, 22f), bottom: true);
            for (float x = -14f; x <= 14f; x += 7f)
            for (float z = -10f; z <= 10f; z += 10f)
                garage.Box(M.Concrete, new Vector3(x, 0f, z), new Vector3(0.6f, 9f, 0.6f));
            garage.Parapet(30f, 22f, 9f, M.Concrete, 1.1f);
            Save(garage, "ParkingGarage", new Vector3(-hw + 18f, 0f, hd - 14f));
            var fountain = new BuildingKit();
            fountain.Cylinder(M.Stucco, Vector3.zero, 5f, 0.6f, 24);
            fountain.Disc(M.PoolWater, new Vector3(0f, 0.62f, 0f), 4.6f);
            fountain.Cylinder(M.Stucco, Vector3.zero, 0.6f, 2.4f, 12);
            Save(fountain, "Fountain", new Vector3(0f, 0f, -14f));
            Palms(new Vector3(-12f, 0f, -14f), new Vector3(12f, 0f, -14f), new Vector3(-20f, 0f, -4f), new Vector3(20f, 0f, -4f));
        }

        /// <summary>Industrial Complex sheet: main factory, warehouses, control building, tank farm, smokestacks, perimeter wall.</summary>
        static void Industrial()
        {
            Building("MainFactory", new Vector3(-38f, 0f, 30f), 0f, 52f, 30f, F(M.Corrugated, 1, 12f, 6f, 4f, 2f, 8.5f, M.DarkTrim), BuildingKit.Roof.Gable, M.Corrugated, 0.22f, kind: RoomKind.Storage);
            Building("Warehouse", new Vector3(42f, 0f, 44f), 0f, 38f, 20f, F(M.RustyIron, 1, 8f, 6f, 3f, 1.2f, 6f, M.DarkTrim), BuildingKit.Roof.Gable, M.Corrugated, 0.2f, kind: RoomKind.Storage);
            Building("Warehouse", new Vector3(42f, 0f, 12f), 0f, 38f, 20f, F(M.RustyIron, 1, 8f, 6f, 3f, 1.2f, 6f, M.DarkTrim), BuildingKit.Roof.Gable, M.Corrugated, 0.2f, kind: RoomKind.Storage);
            Building("ControlCenter", new Vector3(-62f, 0f, -34f), 0f, 16f, 12f, F(M.Concrete, 3, 3.4f, 3f, 1.6f, 1.6f), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Office);
            var tanks = new BuildingKit();
            for (int i = 0; i < 6; i++) Tank(tanks, new Vector3((i % 3) * 13f, 0f, (i / 3) * 13f), 5f, 10f, i % 2 == 0 ? M.WhitePaint : M.Steel);
            Save(tanks, "TankFarm", new Vector3(10f, 0f, -48f));
            var pipes = new BuildingKit();
            for (int i = 0; i < 3; i++) pipes.Box(M.Steel, new Vector3(0f, 5f + i * 0.8f, 0f), new Vector3(0.5f, 0.5f, 50f));
            for (float z = -24f; z <= 24f; z += 8f) pipes.Box(M.RustyMetal, new Vector3(0f, 0f, z), new Vector3(0.4f, 7f, 0.4f));
            Save(pipes, "PipeRack", new Vector3(-6f, 0f, -14f), 90f, collider: false);
            Stack(new Vector3(-64f, 0f, 56f), 42f, 1.8f);
            Stack(new Vector3(-52f, 0f, 56f), 36f, 1.5f);
            PerimeterWall(3f, 2.6f, M.DarkConcrete, 16f);
        }

        /// <summary>Power plant: turbine hall, two cooling towers, chimney, transformer yard.</summary>
        static void PowerPlant()
        {
            Building("TurbineHall", new Vector3(-18f, 0f, 16f), 0f, 46f, 22f, F(M.Concrete, 1, 14f, 6f, 3f, 6f, 5f, M.DarkTrim), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Garage);
            var cooling = new BuildingKit();
            var profile = new List<Vector2>();
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                profile.Add(new Vector2(Mathf.Lerp(13f, 8f, Mathf.Sin(t * Mathf.PI * 0.78f)) + (t > 0.78f ? (t - 0.78f) * 6f : 0f), t * 38f));
            }
            cooling.Lathe(M.Concrete, Vector3.zero, profile, 32, capTop: false);
            Save(cooling, "CoolingTower", new Vector3(32f, 0f, 22f));
            var small = new BuildingKit();
            for (int i = 0; i < profile.Count; i++) profile[i] *= 0.8f;
            small.Lathe(M.Concrete, Vector3.zero, profile, 32, capTop: false);
            Save(small, "CoolingTower", new Vector3(36f, 0f, -24f));
            Stack(new Vector3(-46f, 0f, 36f), 50f, 2f);
            var yard = new BuildingKit();
            for (int i = 0; i < 6; i++) yard.Box(M.Steel, new Vector3((i % 3) * 6f, 0f, (i / 3) * 7f), new Vector3(3f, 3.2f, 4f));
            Save(yard, "TransformerYard", new Vector3(-28f, 0f, -30f));
            PerimeterWall(3f, 2.4f, M.DarkConcrete, 14f);
        }

        /// <summary>Rural Farm sheet: farmhouse with porch, red barn, silos, water tower, greenhouse, shed, animal pen, windmill.</summary>
        static void Farm()
        {
            var house = new BuildingKit();
            Rooms(house, house.Block(14f, 10f, Enter(F(M.WhitePlanks, 2, 3f, 2.8f, 1.1f, 1.5f), RoomKind.House), BuildingKit.Roof.Gable, M.GreyTiles, 0.8f), RoomKind.House);
            house.Box(M.Deck, new Vector3(0f, -0.1f, -7f), new Vector3(14f, 0.3f, 4f));
            for (float x = -6.5f; x <= 6.5f; x += 3.25f) house.Box(M.WhitePlanks, new Vector3(x, 0f, -8.8f), new Vector3(0.2f, 3f, 0.2f));
            house.Box(M.GreyTiles, new Vector3(0f, 3f, -7.2f), new Vector3(15f, 0.2f, 4.6f), bottom: true);
            house.Box(M.DarkConcrete, new Vector3(7.6f, -0.3f, 2f), new Vector3(1.2f, 10.8f, 1.2f)); // chimney on the gable wall
            Save(house, "Farmhouse", new Vector3(-42f, 0f, 32f));
            Building("Barn", new Vector3(22f, 0f, 26f), 90f, 22f, 14f, F(M.RedPlanks, 1, 7f, 7f, 1.2f, 1.2f, 4.6f), BuildingKit.Roof.Gable, M.RustyIron, 0.9f, kind: RoomKind.Barn);
            var silos = new BuildingKit();
            for (int i = 0; i < 2; i++)
            {
                silos.Cylinder(M.Corrugated, new Vector3(i * 8f, 0f, 0f), 3.5f, 16f, 20, cap: false);
                silos.Dome(M.Steel, new Vector3(i * 8f, 16f, 0f), 3.5f, 2f);
            }
            Save(silos, "Silos", new Vector3(44f, 0f, 46f));
            var water = new BuildingKit();
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                water.Box(M.Steel, new Vector3(x * 2f, 0f, z * 2f), new Vector3(0.3f, 12f, 0.3f));
            water.Cylinder(M.Deck, new Vector3(0f, 12f, 0f), 3f, 4f, 16);
            water.Lathe(M.RedPaint, new Vector3(0f, 16f, 0f), new[] { new Vector2(3.3f, 0f), new Vector2(0f, 1.8f) }, 16);
            Save(water, "WaterTower", new Vector3(-8f, 0f, 52f));
            var glass = new BuildingKit();
            var gf = F(M.Trim, 1, 3f, 2f, 1.8f, 2.6f, 0.3f, M.Trim, ribbon: true);
            gf.Glass = M.Glass;
            glass.Block(14f, 7f, gf, BuildingKit.Roof.Gable, M.Glass, 0.6f);
            Save(glass, "Greenhouse", new Vector3(-44f, 0f, -26f));
            Building("Shed", new Vector3(-14f, 0f, -30f), 0f, 6f, 5f, F(M.Deck, 1, 3f, 3f), BuildingKit.Roof.Shed, M.RustyIron, 0.4f, kind: RoomKind.Garage);
            var pen = new BuildingKit();
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                foreach (Vector3 p in new[] { new Vector3(-10f + 20f * t, 0f, -7f), new Vector3(-10f + 20f * t, 0f, 7f) }) pen.Box(M.Deck, p, new Vector3(0.18f, 1.4f, 0.18f));
                if (i <= 7) foreach (Vector3 p in new[] { new Vector3(-10f, 0f, -7f + 14f * i / 7f), new Vector3(10f, 0f, -7f + 14f * i / 7f) }) pen.Box(M.Deck, p, new Vector3(0.18f, 1.4f, 0.18f));
            }
            foreach (float y in new[] { 0.6f, 1.15f })
            {
                pen.Box(M.Deck, new Vector3(0f, y, -7f), new Vector3(20f, 0.12f, 0.08f));
                pen.Box(M.Deck, new Vector3(0f, y, 7f), new Vector3(20f, 0.12f, 0.08f));
                pen.Box(M.Deck, new Vector3(-10f, y, 0f), new Vector3(0.08f, 0.12f, 14f));
                pen.Box(M.Deck, new Vector3(10f, y, 0f), new Vector3(0.08f, 0.12f, 14f));
            }
            Save(pen, "AnimalPen", new Vector3(30f, 0f, -30f), 0f, collider: false);
            var mill = new BuildingKit();
            mill.Cylinder(M.Steel, Vector3.zero, 1.6f, 14f, 4, 0.35f);
            mill.Push(new Vector3(0f, 14f, -0.6f));
            for (int b = 0; b < 12; b++)
            {
                float a = b / 12f * Mathf.PI * 2f;
                var tip = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 3f;
                mill.Quad(M.Steel, tip * 0.15f + new Vector3(-0.15f, 0f, 0f), tip * 0.15f + new Vector3(0.15f, 0f, 0f), tip + new Vector3(0.25f, 0f, 0f), tip + new Vector3(-0.25f, 0f, 0f));
                mill.Quad(M.Steel, tip + new Vector3(-0.25f, 0f, 0f), tip + new Vector3(0.25f, 0f, 0f), tip * 0.15f + new Vector3(0.15f, 0f, 0f), tip * 0.15f + new Vector3(-0.15f, 0f, 0f));
            }
            mill.Pop();
            Save(mill, "Windmill", new Vector3(8f, 0f, 56f), 0f, collider: false);
        }

        /// <summary>Survivor Settlement sheet: walled compound with a gate, watchtowers, command center with rooftop helipad, barracks, medical tent, workshop.</summary>
        static void Settlement()
        {
            PerimeterWall(4f, 5f, M.RustyIron, 9f);
            float hw = s_Location.Size.x * 0.5f - 4f, hd = s_Location.Size.y * 0.5f - 4f;
            foreach (Vector3 corner in new[] { new Vector3(-hw, 0f, -hd), new Vector3(hw, 0f, -hd), new Vector3(-hw, 0f, hd), new Vector3(hw, 0f, hd), new Vector3(-7f, 0f, -hd - 1f), new Vector3(7f, 0f, -hd - 1f) })
                Watchtower(corner, 7f);
            var gate = new BuildingKit();
            gate.Box(M.Corrugated, new Vector3(-3.5f, 0f, -0.3f), new Vector3(4.2f, 5f, 0.3f));
            Save(gate, "GateLeaf", new Vector3(0f, 0f, -hd), 35f);
            var command = new BuildingKit();
            Rooms(command, command.Block(16f, 12f, Enter(F(M.Concrete, 2, 3.2f, 3f, 1.3f, 1.4f), RoomKind.Office), BuildingKit.Roof.Flat, M.RoofFlat), RoomKind.Office);
            command.Helipad(new Vector3(0f, 6.4f, 0f), 5.2f);
            command.Cylinder(M.Steel, new Vector3(6.5f, 6.4f, 4.5f), 0.12f, 8f, 6);
            Save(command, "CommandCenter", new Vector3(0f, 0f, 12f));
            for (int i = 0; i < 3; i++)
                Building("Barracks", new Vector3(-26f, 0f, -16f + i * 14f), 90f, 12f, 6f, F(M.RustyIron, 1, 3f, 3f, 1f, 1f, 1f), BuildingKit.Roof.Shed, M.Corrugated, 0.3f, kind: RoomKind.Barracks);
            var tent = new BuildingKit();
            tent.Push(new Vector3(0f, 0f, 0f));
            tent.Quad(M.WhiteCanvas, new Vector3(-4f, 0f, -2.5f), new Vector3(4f, 0f, -2.5f), new Vector3(4f, 3.2f, 0f), new Vector3(-4f, 3.2f, 0f));
            tent.Quad(M.WhiteCanvas, new Vector3(4f, 0f, 2.5f), new Vector3(-4f, 0f, 2.5f), new Vector3(-4f, 3.2f, 0f), new Vector3(4f, 3.2f, 0f));
            tent.Triangle(M.WhiteCanvas, new Vector3(-4f, 0f, 2.5f), new Vector3(-4f, 0f, -2.5f), new Vector3(-4f, 3.2f, 0f));
            tent.Triangle(M.WhiteCanvas, new Vector3(4f, 0f, -2.5f), new Vector3(4f, 0f, 2.5f), new Vector3(4f, 3.2f, 0f));
            tent.Box(M.RedPaint, new Vector3(0f, 1.55f, -1.32f), new Vector3(1.4f, 0.4f, 0.05f));
            tent.Pop();
            Save(tent, "MedicalTent", new Vector3(26f, 0f, 14f));
            Building("Workshop", new Vector3(26f, 0f, -12f), 270f, 10f, 8f, F(M.Corrugated, 1, 4f, 3.5f, 2.5f, 2.4f, 0.1f), BuildingKit.Roof.Shed, M.RustyIron, 0.3f, kind: RoomKind.Garage);
            var bags = new BuildingKit();
            for (int i = 0; i < 10; i++) bags.Box(M.Canvas, new Vector3(-9f + i * 2f, (i % 2) * 0.45f, 0f), new Vector3(1.8f, 0.45f, 0.9f));
            Save(bags, "Sandbags", new Vector3(0f, 0f, -hd + 4f), 0f, collider: false);
        }

        /// <summary>Research laboratory: a modern glazed block with rooftop plant and a dish, a concrete annex.</summary>
        static void Lab()
        {
            var lab = new BuildingKit();
            Rooms(lab, lab.Block(50f, 22f, Enter(F(M.Stucco, 3, 3.8f, 3.8f, 3f, 2.2f, 0.8f, M.DarkTrim, ribbon: true), RoomKind.Lab), BuildingKit.Roof.Flat, M.RoofFlat), RoomKind.Lab);
            for (int i = 0; i < 5; i++) lab.Box(M.Steel, new Vector3(-18f + i * 4f, 11.4f, 5f), new Vector3(2.6f, 2f, 2.6f));
            lab.Cylinder(M.Steel, new Vector3(16f, 11.4f, 0f), 0.25f, 3f, 8);
            lab.Push(new Vector3(16f, 14.4f, 0f));
            lab.Dome(M.WhitePaint, Vector3.zero, 2.6f, 0.9f, 20);
            lab.Pop();
            Save(lab, "ResearchLab", new Vector3(0f, 0f, 10f));
            Building("Annex", new Vector3(-28f, 0f, -18f), 0f, 18f, 14f, F(M.Concrete, 2, 3.4f, 3.2f, 1.4f, 1.4f), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Office);
            PerimeterWall(2f, 2.2f, M.Concrete, 10f);
        }

        /// <summary>Concrete bunker entrance with a steel blast door and vents.</summary>
        static void Bunker()
        {
            var kit = new BuildingKit();
            kit.Box(M.DarkConcrete, new Vector3(0f, -0.5f, 0f), new Vector3(12f, 4.5f, 8f));
            kit.Box(M.RustyMetal, new Vector3(0f, 0f, -4.05f), new Vector3(3.2f, 2.8f, 0.15f));
            kit.Box(M.YellowPaint, new Vector3(0f, 2.9f, -4.05f), new Vector3(4f, 0.3f, 0.12f));
            kit.Cylinder(M.Steel, new Vector3(4f, 4f, 2f), 0.4f, 1.6f, 10);
            kit.Cylinder(M.Steel, new Vector3(-4f, 4f, 2f), 0.4f, 1.6f, 10);
            Save(kit, "BunkerEntrance", Vector3.zero);
        }

        /// <summary>Helipad complex: marked pad, control hut, windsock.</summary>
        static void HelipadSite()
        {
            var kit = new BuildingKit();
            kit.Helipad(Vector3.zero, 13f);
            kit.Cylinder(M.Steel, new Vector3(18f, 0f, -18f), 0.1f, 6f, 6);
            kit.Lathe(M.RedPaint, new Vector3(18f, 5.2f, -17.4f), new[] { new Vector2(0.4f, 0f), new Vector2(0.15f, 0f) }, 8);
            Save(kit, "Helipad", Vector3.zero, 0f, collider: false);
            Building("ControlHut", new Vector3(17f, 0f, 17f), 225f, 6f, 5f, F(M.Stucco, 1, 3f, 2.5f, 1.4f, 1.2f), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Office);
        }

        /// <summary>Summit radio mast with red and white bands, a dish and an equipment hut.</summary>
        static void RadioTower()
        {
            var mast = new BuildingKit();
            const int bands = 8;
            for (int i = 0; i < bands; i++)
            {
                float r0 = Mathf.Lerp(1.8f, 0.3f, i / (float)bands), r1 = Mathf.Lerp(1.8f, 0.3f, (i + 1f) / bands);
                mast.Cylinder(i % 2 == 0 ? M.RedPaint : M.WhitePaint, new Vector3(0f, i * 6f, 0f), r0, 6f, 4, r1, cap: false);
            }
            mast.Push(new Vector3(0f, 24f, 1.6f));
            mast.Dome(M.WhitePaint, Vector3.zero, 1.6f, 0.6f, 16);
            mast.Pop();
            Save(mast, "RadioMast", new Vector3(5f, 0f, 0f));
            Building("EquipmentHut", new Vector3(-6f, 0f, -2f), 0f, 6f, 5f, F(M.Concrete, 1, 3f, 3f, 1f, 1f, 1.2f), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Garage);
        }

        /// <summary>Lighthouse: tapered white tower with red bands, gallery, glazed lantern, keeper's cottage.</summary>
        static void Lighthouse()
        {
            var kit = new BuildingKit();
            float[] heights = { 0f, 8f, 11f, 16f, 19f, 21f };
            for (int i = 0; i < heights.Length - 1; i++)
            {
                float r0 = Mathf.Lerp(3f, 2f, heights[i] / 21f), r1 = Mathf.Lerp(3f, 2f, heights[i + 1] / 21f);
                kit.Cylinder(i % 2 == 1 ? M.RedPaint : M.WhitePaint, new Vector3(0f, heights[i], 0f), r0, heights[i + 1] - heights[i], 20, r1, cap: false);
            }
            kit.Cylinder(M.DarkTrim, new Vector3(0f, 21f, 0f), 2.9f, 0.3f, 20);
            kit.Cylinder(M.Glass, new Vector3(0f, 21.3f, 0f), 1.6f, 2.6f, 16, cap: false);
            kit.Dome(M.RedPaint, new Vector3(0f, 23.9f, 0f), 1.9f, 1.4f, 16);
            Save(kit, "Lighthouse", new Vector3(-3f, 0f, 0f));
            Building("KeeperCottage", new Vector3(6f, 0f, 0f), 90f, 7f, 6f, F(M.Stucco, 1, 3f, 2.5f, 1.1f, 1.3f), BuildingKit.Roof.Gable, M.ClayTiles, 0.6f, kind: RoomKind.House);
        }
    }
}
