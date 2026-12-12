using System.Collections.Generic;
using Game.World;
using UnityEditor;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>
    /// The island city (D-146): a library of modern building prefabs (each built and furnished once, then reused on
    /// every lot), street dressing (sidewalks, kerbs, lane lines, lamps) and the metro (stations, stairs, tunnels).
    /// </summary>
    public static partial class LocationBuilder
    {
        const string k_CityFolder = "Assets/_Game/Data/World/City";
        const int k_Variants = 4;

        /// <summary>Builds the whole city from plan.City. Returns the number of lots built.</summary>
        public static int BuildCity(WorldPlan plan)
        {
            s_Plan = plan;
            s_Prints = 0;
            AssetDatabase.DeleteAsset(k_CityFolder);
            System.IO.Directory.CreateDirectory(k_CityFolder);
            var library = new Dictionary<(LotKind, int), GameObject>();
            foreach (LotKind kind in System.Enum.GetValues(typeof(LotKind)))
                for (int v = 0; v < k_Variants; v++) library[(kind, v)] = LibraryPrefab(kind, v);

            var root = new GameObject("City").transform;
            var districts = new Dictionary<District, Transform>();
            var parked = new List<(Vector3, float)>();
            int count = 0;
            foreach (CityLot lot in plan.City.Lots)
            {
                if (!districts.TryGetValue(lot.District, out Transform parent))
                {
                    parent = new GameObject("City " + DistrictMap.DisplayName(lot.District)).transform;
                    parent.SetParent(root, false);
                    districts[lot.District] = parent;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(library[(lot.Kind, lot.Variant)], parent);
                go.name = $"{lot.Kind} {++count}";
                Quaternion q = Quaternion.Euler(0f, lot.Yaw, 0f);
                go.transform.SetPositionAndRotation(lot.Position, q);
                Footing(plan, go.transform, lot);
                if (lot.Kind == LotKind.Parking)
                    for (int i = 0; i < 9; i++)
                        if ((WorldBuilder.StableHash(go.name) >> i & 3) == 0) // about one bay in four holds an abandoned car
                            parked.Add((go.transform.TransformPoint(new Vector3(-12f + i * 3f, 0f, -5.2f + (i % 2) * 10.4f)), lot.Yaw + (i % 2) * 180f));
            }
            HidePalmsInBuildings(plan);
            VehicleAssets.PlaceParked(plan, root, parked);
            Streets(plan, root);
            Metro(plan, root);
            Debug.Log($"[LocationBuilder] city: {plan.City.Streets.Count} streets, {count} lots, {plan.City.Stations.Count} metro stations, {plan.City.Tunnels.Count} tunnels");
            return count;
        }

        /// <summary>A garden palm of one lot or listed place can stand inside the building next door: switch those off.</summary>
        static void HidePalmsInBuildings(WorldPlan plan)
        {
            var cells = new Dictionary<Vector2Int, List<CityLot>>();
            foreach (CityLot lot in plan.City.Lots)
            {
                if (CityPlanner.IsOpen(lot.Kind)) continue;
                var cell = new Vector2Int((int)(lot.Position.x / 50f), (int)(lot.Position.z / 50f));
                if (!cells.TryGetValue(cell, out List<CityLot> list)) cells[cell] = list = new List<CityLot>();
                list.Add(lot);
            }
            int hidden = 0;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith("P_Tree_palm")) continue;
                var cell = new Vector2Int((int)(t.position.x / 50f), (int)(t.position.z / 50f));
                bool inside = false;
                for (int dx = -1; dx <= 1 && !inside; dx++)
                for (int dz = -1; dz <= 1 && !inside; dz++)
                    if (cells.TryGetValue(cell + new Vector2Int(dx, dz), out List<CityLot> list))
                        foreach (CityLot lot in list)
                        {
                            Vector3 p = Quaternion.Euler(0f, -lot.Yaw, 0f) * (t.position - lot.Position);
                            if (Mathf.Abs(p.x) < lot.Size.x * 0.5f + 0.4f && Mathf.Abs(p.z) < lot.Size.y * 0.5f + 0.4f) { inside = true; break; }
                        }
                if (!inside) continue;
                t.gameObject.SetActive(false);
                hidden++;
            }
            Debug.Log($"[LocationBuilder] {hidden} garden palms hidden inside neighbouring buildings");
        }

        /// <summary>A plinth where the ground drops under a lot, and steps up from the ground in front when it is lower.</summary>
        static void Footing(WorldPlan plan, Transform lotRoot, CityLot lot)
        {
            float lowest = float.MaxValue;
            for (int cx = -1; cx <= 1; cx++)
            for (int cz = -1; cz <= 1; cz++)
            {
                Vector3 p = lotRoot.TransformPoint(new Vector3(cx * lot.Size.x * 0.5f, 0f, cz * lot.Size.y * 0.5f));
                lowest = Mathf.Min(lowest, plan.Map.Sample(p.x, p.z));
            }
            float drop = lot.Position.y - lowest;
            s_Location = new Location { Name = "CityFootings" };
            s_Root = lotRoot;
            if (drop >= 0.2f)
            {
                var plinth = new BuildingKit();
                plinth.Box(M.Concrete, new Vector3(0f, -drop - 0.6f, 0f), new Vector3(lot.Size.x + 1f, drop + 0.6f, lot.Size.y + 1f));
                Save(plinth, "Plinth", Vector3.zero);
            }
            if (!CityPlanner.IsOpen(lot.Kind)) FrontSteps(new Vector3(0f, 0f, -lot.Size.y * 0.5f - 4.5f), 0f, Mathf.Min(lot.Size.x, 8f));
            else FrontSteps(new Vector3(0f, 0f, -lot.Size.y * 0.5f), 0f, Mathf.Min(lot.Size.x, 8f));
        }

        // ── Building library ─────────────────────────────────────────────────────

        /// <summary>The trade written on a city building's sign, by kind and variant.</summary>
        static string Trade(LotKind kind, int variant)
        {
            string[] list = kind switch
            {
                LotKind.Tower => SignArt.Towers,
                LotKind.Office => SignArt.Offices,
                LotKind.Hotel => SignArt.Hotels,
                LotKind.MidRise or LotKind.Apartment => SignArt.Homes,
                LotKind.Shophouse => SignArt.ShopNames[variant % 4],
                LotKind.Restaurant => SignArt.Restaurants,
                LotKind.Warehouse => SignArt.Works,
                _ => null,
            };
            return list == null ? null : list[(variant * 3 + (int)kind) % list.Length];
        }

        static GameObject LibraryPrefab(LotKind kind, int variant)
        {
            string name = $"P_City_{kind}_{variant}";
            s_Location = new Location { Name = "CityLibrary", Size = CityPlanner.LotSize(kind) };
            s_Root = new GameObject(name).transform;
            s_Random = new System.Random(WorldBuilder.StableHash(name) ^ WorldBuilder.k_Seed);
            s_Count = (int)kind * 100 + variant * 20;
            s_SignText = Trade(kind, variant);
            Furniture.ShopStyle = kind == LotKind.Shophouse ? (SignArt.Style)(variant % 4) : SignArt.Style.Grocery;
            Vector2 size = CityPlanner.LotSize(kind);
            float w = size.x, d = size.y;
            if (!CityPlanner.IsOpen(kind)) Forecourt(w, d);
            switch (kind)
            {
                case LotKind.Tower:
                {
                    int floors = 10 + variant * 3;
                    Building("Tower", Vector3.zero, 0f, w, d, F(variant % 2 == 0 ? M.DarkTrim : M.Concrete, floors, 3.4f, 2.4f, 2.1f, 2.7f, 0.35f, M.Steel, ribbon: true, shopfront: true),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: variant == 3 ? RoomKind.Hotel : RoomKind.Office);
                    var fins = new BuildingKit();
                    for (float x = -w * 0.5f; x <= w * 0.5f + 0.01f; x += w / 6f)
                        fins.Box(M.WhitePaint, new Vector3(x, 4f, -d * 0.5f - 0.25f), new Vector3(0.25f, floors * 3.4f - 4f, 0.5f));
                    fins.Box(M.Glass, new Vector3(0f, floors * 3.4f, 0f), new Vector3(w * 0.7f, 4f, d * 0.7f));
                    fins.Box(M.WhitePaint, new Vector3(0f, 4f, -d * 0.5f - 3f), new Vector3(w * 0.7f, 0.4f, 6f), bottom: true);
                    Save(fins, "Fins", Vector3.zero, 0f, collider: false);
                    Rooftop(w, d, floors * 3.4f + 4f, solar: false);
                    Sign(new Vector3(0f, 4.5f, -d * 0.5f - 6.05f), w * 0.6f);
                    EntranceBanners(w, d);
                    break;
                }
                case LotKind.Office:
                {
                    int floors = 5 + variant * 2;
                    Building("Office", Vector3.zero, 0f, w, d, F(Pick(M.Concrete, M.Stucco), floors, 3.6f, 3f, 2.6f, 2.4f, 0.4f, M.DarkTrim, ribbon: true, shopfront: true),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Office);
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 2f), 0f, 10f, 4f, 4f, M.WhitePaint, M.Steel);
                    Sign(new Vector3(0f, 4.6f, -d * 0.5f - 0.2f), w * 0.5f);
                    Rooftop(w, d, floors * 3.6f, solar: true);
                    EntranceBanners(w, d);
                    Landscape(w, d, 2);
                    break;
                }
                case LotKind.Hotel:
                {
                    int floors = 5 + variant;
                    Building("Hotel", Vector3.zero, 0f, w, d, F(Pick(M.Stucco, M.Plaster("Hotel", new Color(0.96f, 0.93f, 0.86f))), floors, 3.3f, 3.4f, 2.2f, 2.3f, 0.3f, M.DarkTrim, ribbon: true),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Hotel);
                    Balconies(w, d, floors, 3.3f);
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 2.5f), 0f, 12f, 5f, 4.2f, M.Deck, M.Steel);
                    Sign(new Vector3(0f, floors * 3.3f + 0.6f, -d * 0.5f - 0.2f), w * 0.5f);
                    Rooftop(w, d, floors * 3.3f, solar: true);
                    EntranceBanners(w, d);
                    Landscape(w, d, 4);
                    break;
                }
                case LotKind.MidRise:
                case LotKind.Apartment:
                {
                    int floors = kind == LotKind.MidRise ? 4 + variant : 3 + variant % 3;
                    Building(kind.ToString(), Vector3.zero, 0f, w, d, F(Pastel(), floors, 3.1f, 3.2f, 1.8f, 2f, 0.6f, M.DarkTrim, ribbon: variant % 2 == 1),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.House);
                    Balconies(w, d, floors, 3.1f);
                    Sign(new Vector3(0f, 3.2f, -d * 0.5f - 0.15f), w * 0.4f);
                    Rooftop(w, d, floors * 3.1f, solar: variant % 2 == 0);
                    if (variant % 2 == 1) RoofHoarding(w, d, floors * 3.1f);
                    Landscape(w, d, 2);
                    break;
                }
                case LotKind.Shophouse:
                {
                    int floors = 2 + variant % 2;
                    Building("Shophouse", Vector3.zero, 0f, w, d, F(Pastel(), floors, 3.6f, 3.4f, 1.6f, 1.9f, 0.8f, M.DarkTrim, shopfront: true),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Shop);
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 1.3f), 0f, w * 0.9f, 2.4f, 3f, M.Awning, M.Steel);
                    Sign(new Vector3(0f, 3.1f, -d * 0.5f - 0.15f), w * 0.7f);
                    Balconies(w, d, floors, 3.6f);
                    Rooftop(w, d, floors * 3.6f, solar: false);
                    if (variant % 2 == 1) RoofHoarding(w, d, floors * 3.6f);
                    StreetBits(w, d, poster: true);
                    break;
                }
                case LotKind.Restaurant:
                {
                    int floors = 1 + variant % 2;
                    Building("Restaurant", Vector3.zero, 0f, w, d, F(Pastel(), floors, 3.8f, 3.6f, 2.4f, 2.4f, 0.5f, M.DarkTrim, shopfront: true),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Bar);
                    Sign(new Vector3(0f, 3.4f, -d * 0.5f - 0.15f), w * 0.7f);
                    Terrace(w, d);
                    Rooftop(w, d, floors * 3.8f, solar: false);
                    StreetBits(w, d, poster: false);
                    break;
                }
                case LotKind.Villa:
                {
                    Building("Villa", Vector3.zero, 0f, w - 2f, 12f, F(Pick(M.Stucco, Pastel()), 2, 3.3f, 3.4f, 2.4f, 2.3f, 0.3f, M.DarkTrim, ribbon: true),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.House);
                    Balconies(w - 2f, 12f, 2, 3.3f);
                    Rooftop(w - 2f, 12f, 6.6f, solar: true);
                    var pool = new BuildingKit();
                    pool.Box(M.Deck, new Vector3(0f, -0.2f, 0f), new Vector3(w - 2f, 0.3f, 5f));
                    pool.Box(M.PoolWater, new Vector3(0f, -0.2f, 0.3f), new Vector3(w - 6f, 0.32f, 3f));
                    Save(pool, "PoolTerrace", new Vector3(0f, 0f, 8.6f), 0f, collider: false);
                    Landscape(w - 2f, 12f, 3);
                    break;
                }
                case LotKind.Warehouse:
                {
                    Building("Warehouse", Vector3.zero, 0f, w, d, F(Pick(M.Corrugated, M.RustyIron), 1, 8f, 6f, 3.5f, 1.2f, 5.5f, M.DarkTrim),
                        BuildingKit.Roof.Gable, M.Corrugated, 0.2f, kind: RoomKind.Storage);
                    var yard = new BuildingKit();
                    for (int i = 0; i < 3; i++) yard.Box(Pick(M.RedPaint, M.YellowPaint, M.Steel), new Vector3(w * 0.5f + 1.8f, i * 1.3f, -d * 0.25f + i * 0.2f), new Vector3(2.4f, 1.3f, 6f));
                    Save(yard, "Containers", Vector3.zero);
                    Sign(new Vector3(0f, 6.5f, -d * 0.5f - 0.15f), w * 0.4f);
                    var banner = new BuildingKit();
                    int print = NextPrint();
                    banner.Board(SignArt.WideMaterial, new Vector3(-w * 0.28f, 3.6f, -d * 0.5f - 0.02f), 9.6f, 1.2f, SignArt.Banner(print, SignArt.Stained(print)));
                    Save(banner, "WallBanner", Vector3.zero, 0f, collider: false);
                    break;
                }
                case LotKind.Park: Park(w, d, variant); break;
                case LotKind.Playground: Playground(w, d); break;
                case LotKind.Plaza: Plaza(w, d, variant); break;
                default: Parking(w, d); break;
            }
            s_SignText = null;
            // City blocks stay out of the GPU light bake (they overflow it); they use real-time light.
            foreach (Transform t in s_Root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, GameObjectUtility.GetStaticEditorFlags(t.gameObject) & ~StaticEditorFlags.ContributeGI);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(s_Root.gameObject, $"{k_CityFolder}/{name}.prefab");
            Object.DestroyImmediate(s_Root.gameObject);
            return prefab;
        }

        /// <summary>Paving from the front door out to the sidewalk, level with the floor, with a path down the middle.</summary>
        static void Forecourt(float w, float d)
        {
            var kit = new BuildingKit();
            kit.Box(M.Concrete, new Vector3(0f, -0.4f, -d * 0.5f - 2.25f), new Vector3(w + 2f, 0.42f, 4.5f));
            kit.Box(M.FloorTile, new Vector3(0f, -0.4f, -d * 0.5f - 2.25f), new Vector3(3f, 0.43f, 4.5f));
            Save(kit, "Forecourt", Vector3.zero);
        }

        /// <summary>A bin, a bench and a poster case in front of shops and cafes.</summary>
        static void StreetBits(float w, float d, bool poster)
        {
            var kit = new BuildingKit();
            Bin(kit, new Vector3(w * 0.5f - 0.6f, 0f, -d * 0.5f - 3.6f));
            Bench(kit, new Vector3(-w * 0.5f + 1.6f, 0f, -d * 0.5f - 3.8f), 0f);
            if (poster) PosterCase(kit, new Vector3(-w * 0.5f + 0.3f, 0f, -d * 0.5f - 0.35f), 0f, s_Random.Next(16));
            Furniture.Clutter(kit, new Vector3(-w * 0.5f + 1.6f, 0.48f, -d * 0.5f - 3.85f), 0.7f, 0.12f, 2, Furniture.Mess.Cafe); // left on the bench
            Furniture.DroppedCan(kit, new Vector3(w * 0.5f - 1.15f, 0.02f, -d * 0.5f - 3.4f), 35f, s_Random.Next(32));            // missed the bin
            kit.SolidMesh = true; // collide with the pieces, not their bounding box
            Save(kit, "StreetBits", Vector3.zero);
        }

        static void Bin(BuildingKit kit, Vector3 at)
        {
            kit.Cylinder(M.Plain("M_B_BinGreen", new Color(0.12f, 0.32f, 0.2f), 0.3f), at, 0.28f, 0.85f, 12);
            kit.Cylinder(M.DarkTrim, at + Vector3.up * 0.85f, 0.3f, 0.06f, 12);
            kit.Box(M.DarkTrim, at + new Vector3(0f, 0.6f, -0.27f), new Vector3(0.22f, 0.12f, 0.04f));
        }

        static void Bench(BuildingKit kit, Vector3 at, float yaw)
        {
            kit.Push(at, yaw);
            foreach (float x in new[] { -0.75f, 0.75f }) kit.Box(M.DarkTrim, new Vector3(x, 0f, 0f), new Vector3(0.08f, 0.45f, 0.5f));
            for (int i = 0; i < 3; i++) kit.Box(M.Wood, new Vector3(0f, 0.43f, -0.18f + i * 0.17f), new Vector3(1.7f, 0.05f, 0.13f));
            for (int i = 0; i < 2; i++) kit.Box(M.Wood, new Vector3(0f, 0.6f + i * 0.2f, 0.24f), new Vector3(1.7f, 0.13f, 0.05f));
            kit.Pop();
        }

        /// <summary>Back lit advertising case on a post, poster on both faces.</summary>
        static void PosterCase(BuildingKit kit, Vector3 at, float yaw, int poster)
        {
            kit.Push(at, yaw);
            kit.Box(M.DarkTrim, Vector3.zero, new Vector3(1.4f, 2.4f, 0.2f));
            kit.Board(SignArt.PosterMaterial, new Vector3(0f, 1.25f, -0.105f), 1.15f, 2.1f, SignArt.Poster(poster, SignArt.Stained(poster)));
            kit.Push(Vector3.zero, 180f);
            kit.Board(SignArt.PosterMaterial, new Vector3(0f, 1.25f, -0.105f), 1.15f, 2.1f, SignArt.Poster(poster + 3, SignArt.Stained(poster + 3)));
            kit.Pop();
            kit.Pop();
        }

        static void Lamp(BuildingKit kit, Vector3 at)
        {
            kit.Cylinder(M.DarkTrim, at, 0.08f, 4.2f, 8);
            kit.Box(M.Plain("M_B_LampGlow", new Color(1f, 0.85f, 0.6f), 0.5f), at + Vector3.up * 4.2f, new Vector3(0.45f, 0.2f, 0.45f));
        }

        static void SignPost(BuildingKit kit, Vector3 at, float yaw, string text)
        {
            kit.Push(at, yaw);
            foreach (float x in new[] { -1.1f, 1.1f }) kit.Cylinder(M.DarkTrim, new Vector3(x, 0f, 0f), 0.05f, 2.4f, 6);
            kit.Box(M.DarkTrim, new Vector3(0f, 1.9f, 0f), new Vector3(2.5f, 0.42f, 0.06f));
            kit.Board(SignArt.SignMaterial, new Vector3(0f, 2.11f, -0.035f), 2.4f, 0.3f, SignArt.Board(text));
            kit.Pop();
        }

        // ── Open lots ────────────────────────────────────────────────────────────

        /// <summary>City park: cross paths, a fountain, benches, flower beds, lamps, bins and palms.</summary>
        static void Park(float w, float d, int variant)
        {
            var kit = new BuildingKit();
            Material path = M.Plain("M_B_ParkPath", new Color(0.78f, 0.72f, 0.62f), 0.15f);
            kit.Box(path, new Vector3(0f, -0.3f, 0f), new Vector3(2.6f, 0.34f, d));
            kit.Box(path, new Vector3(0f, -0.3f, 0f), new Vector3(w, 0.34f, 2.6f));
            kit.Cylinder(path, new Vector3(0f, -0.3f, 0f), 5.2f, 0.34f, 32);
            kit.Lathe(M.Concrete, Vector3.zero, new[] { new Vector2(3.4f, 0f), new Vector2(3.4f, 0.55f), new Vector2(3.1f, 0.55f), new Vector2(3.1f, 0.2f) }, 32, false);
            kit.Cylinder(M.PoolWater, new Vector3(0f, 0.38f, 0f), 3.1f, 0.02f, 32);
            kit.Cylinder(M.Concrete, Vector3.zero, 0.35f, 1.6f, 12);
            kit.Lathe(M.Concrete, new Vector3(0f, 1.6f, 0f), new[] { new Vector2(0.2f, 0f), new Vector2(1.1f, 0.25f), new Vector2(1.1f, 0.35f) }, 20);
            Material[] flowers = { M.Fabric(new Color(0.85f, 0.2f, 0.3f)), M.Fabric(new Color(0.95f, 0.8f, 0.2f)), M.Fabric(new Color(0.6f, 0.3f, 0.8f)) };
            Material green = M.Plain("M_B_Hedge", new Color(0.18f, 0.36f, 0.14f), 0.1f);
            for (int q = 0; q < 4; q++)
            {
                float sx = q % 2 == 0 ? -1f : 1f, sz = q < 2 ? -1f : 1f;
                Bench(kit, new Vector3(sx * 7f, 0f, sz * 1.9f), sz < 0 ? 180f : 0f);
                kit.Box(green, new Vector3(sx * (w * 0.25f + 1f), 0f, sz * (d * 0.25f + 1f)), new Vector3(5f, 0.4f, 3f));
                kit.Box(flowers[(q + variant) % 3], new Vector3(sx * (w * 0.25f + 1f), 0.4f, sz * (d * 0.25f + 1f)), new Vector3(4.6f, 0.15f, 2.6f));
                Lamp(kit, new Vector3(sx * 2.1f, 0f, sz * 9f));
                Bin(kit, new Vector3(sx * 2.1f, 0f, sz * 6.5f));
            }
            SignPost(kit, new Vector3(4f, 0f, -d * 0.5f + 0.8f), 0f, "CITY PARK");
            kit.SolidMesh = true;
            Save(kit, "Park", Vector3.zero);
            Palms(new Vector3(-w * 0.4f, 0f, -d * 0.4f), new Vector3(w * 0.4f, 0f, -d * 0.4f), new Vector3(-w * 0.4f, 0f, d * 0.4f), new Vector3(w * 0.4f, 0f, d * 0.4f),
                new Vector3(-w * 0.15f, 0f, d * 0.42f), new Vector3(w * 0.15f, 0f, -d * 0.42f));
        }

        /// <summary>Fenced playground: swings, a slide tower, seesaw, sandbox, spring riders and benches.</summary>
        static void Playground(float w, float d)
        {
            var kit = new BuildingKit();
            Material soft = M.Plain("M_B_PlaySurface", new Color(0.72f, 0.25f, 0.2f), 0.05f), blue = M.Plain("M_B_PlayBlue", new Color(0.15f, 0.4f, 0.8f), 0.4f);
            kit.Box(soft, new Vector3(0f, -0.3f, 0f), new Vector3(w - 1f, 0.33f, d - 1f));
            // fence with a gate gap at the front
            for (float x = -w * 0.5f; x <= w * 0.5f; x += 2f)
            {
                kit.Box(M.Steel, new Vector3(x, 0f, d * 0.5f), new Vector3(0.06f, 1.1f, 0.06f));
                if (Mathf.Abs(x) > 1.5f) kit.Box(M.Steel, new Vector3(x, 0f, -d * 0.5f), new Vector3(0.06f, 1.1f, 0.06f));
            }
            for (float z = -d * 0.5f; z <= d * 0.5f; z += 2f)
                foreach (float x in new[] { -w * 0.5f, w * 0.5f }) kit.Box(M.Steel, new Vector3(x, 0f, z), new Vector3(0.06f, 1.1f, 0.06f));
            foreach (float y in new[] { 0.5f, 1.05f })
            {
                kit.Box(M.Steel, new Vector3(0f, y, d * 0.5f), new Vector3(w, 0.05f, 0.05f));
                kit.Box(M.Steel, new Vector3(-w * 0.25f - 0.75f, y, -d * 0.5f), new Vector3(w * 0.5f - 1.5f, 0.05f, 0.05f));
                kit.Box(M.Steel, new Vector3(w * 0.25f + 0.75f, y, -d * 0.5f), new Vector3(w * 0.5f - 1.5f, 0.05f, 0.05f));
                foreach (float x in new[] { -w * 0.5f, w * 0.5f }) kit.Box(M.Steel, new Vector3(x, y, 0f), new Vector3(0.05f, 0.05f, d));
            }
            // swings
            Vector3 sw = new Vector3(-w * 0.25f, 0f, d * 0.2f);
            foreach (float x in new[] { -2.2f, 2.2f })
            {
                kit.Box(blue, sw + new Vector3(x, 0f, -0.8f), new Vector3(0.1f, 2.6f, 0.1f));
                kit.Box(blue, sw + new Vector3(x, 0f, 0.8f), new Vector3(0.1f, 2.6f, 0.1f));
            }
            kit.Box(blue, sw + new Vector3(0f, 2.5f, 0f), new Vector3(4.6f, 0.12f, 0.12f));
            for (int i = -1; i <= 1; i++)
            {
                foreach (float o in new[] { -0.22f, 0.22f }) kit.Box(M.Steel, sw + new Vector3(i * 1.4f + o, 0.5f, 0f), new Vector3(0.02f, 2f, 0.02f));
                kit.Box(M.DarkTrim, sw + new Vector3(i * 1.4f, 0.45f, 0f), new Vector3(0.5f, 0.05f, 0.22f));
            }
            // slide tower
            Vector3 st = new Vector3(w * 0.25f, 0f, d * 0.2f);
            foreach (float x in new[] { -0.7f, 0.7f }) foreach (float z in new[] { -0.7f, 0.7f }) kit.Box(M.YellowPaint, st + new Vector3(x, 0f, z), new Vector3(0.12f, 2.6f, 0.12f));
            kit.Box(M.Wood, st + new Vector3(0f, 1.5f, 0f), new Vector3(1.5f, 0.08f, 1.5f), bottom: true);
            kit.Lathe(M.RedPaint, st + new Vector3(0f, 2.6f, 0f), new[] { new Vector2(1.1f, 0f), new Vector2(0.05f, 0.8f) }, 4);
            for (int i = 0; i < 5; i++) kit.Box(M.Steel, st + new Vector3(0f, 0.3f * i, 0.85f + 0.12f * i), new Vector3(0.6f, 0.04f, 0.06f));
            Vector3 s0 = st + new Vector3(-0.45f, 1.55f, -0.75f), s1 = st + new Vector3(-0.45f, 0.35f, -3.6f), s2 = st + new Vector3(0.45f, 0.35f, -3.6f), s3 = st + new Vector3(0.45f, 1.55f, -0.75f);
            kit.Quad(blue, s0, s3, s2, s1);
            kit.Quad(blue, s1, s2, s3, s0);
            // seesaw, sandbox and spring riders
            Vector3 ss = new Vector3(-w * 0.25f, 0f, -d * 0.2f);
            kit.Box(M.DarkTrim, ss, new Vector3(0.3f, 0.45f, 0.3f));
            kit.Box(M.YellowPaint, ss + new Vector3(0f, 0.45f, 0f), new Vector3(3.2f, 0.06f, 0.3f));
            Vector3 sb = new Vector3(w * 0.25f, 0f, -d * 0.22f);
            kit.Box(M.Wood, sb + new Vector3(0f, 0f, -1.5f), new Vector3(3.2f, 0.3f, 0.15f));
            kit.Box(M.Wood, sb + new Vector3(0f, 0f, 1.5f), new Vector3(3.2f, 0.3f, 0.15f));
            kit.Box(M.Wood, sb + new Vector3(-1.6f, 0f, 0f), new Vector3(0.15f, 0.3f, 3.1f));
            kit.Box(M.Wood, sb + new Vector3(1.6f, 0f, 0f), new Vector3(0.15f, 0.3f, 3.1f));
            kit.Box(M.Plain("M_B_Sand", new Color(0.86f, 0.78f, 0.58f), 0.05f), sb, new Vector3(3.1f, 0.2f, 2.9f));
            for (int i = 0; i < 2; i++)
            {
                Vector3 r = new Vector3(-1.5f + i * 3f, 0f, -d * 0.5f + 2.5f);
                kit.Cylinder(M.Steel, r, 0.08f, 0.4f, 8);
                kit.Box(i == 0 ? M.RedPaint : blue, r + new Vector3(0f, 0.4f, 0f), new Vector3(0.3f, 0.35f, 0.8f));
            }
            Bench(kit, new Vector3(-w * 0.5f + 2f, 0f, -d * 0.5f + 1.2f), 0f);
            Bench(kit, new Vector3(w * 0.5f - 2f, 0f, -d * 0.5f + 1.2f), 0f);
            Bin(kit, new Vector3(2.2f, 0f, -d * 0.5f + 0.8f));
            SignPost(kit, new Vector3(-3.5f, 0f, -d * 0.5f - 0.6f), 0f, "PLAYGROUND");
            kit.SolidMesh = true;
            Save(kit, "Playground", Vector3.zero);
            Palms(new Vector3(-w * 0.5f - 1.5f, 0f, d * 0.5f), new Vector3(w * 0.5f + 1.5f, 0f, d * 0.5f));
        }

        /// <summary>Paved plaza: a sculpture fountain, planters with palms, a kiosk, benches, lamps and poster cases.</summary>
        static void Plaza(float w, float d, int variant)
        {
            var kit = new BuildingKit();
            kit.Box(M.FloorTile, new Vector3(0f, -0.3f, 0f), new Vector3(w, 0.33f, d));
            kit.Cylinder(M.Concrete, Vector3.zero, 3f, 0.5f, 28);
            kit.Cylinder(M.PoolWater, new Vector3(0f, 0.5f, 0f), 2.7f, 0.02f, 28);
            kit.Lathe(M.Steel, new Vector3(0f, 0.5f, 0f), new[] { new Vector2(0.6f, 0f), new Vector2(0.2f, 1.5f), new Vector2(0.9f, 3.2f), new Vector2(0.05f, 3.6f) }, 12);
            Material green = M.Plain("M_B_Hedge", new Color(0.18f, 0.36f, 0.14f), 0.1f);
            var palms = new List<Vector3>();
            for (int q = 0; q < 4; q++)
            {
                float sx = q % 2 == 0 ? -1f : 1f, sz = q < 2 ? -1f : 1f;
                Vector3 p = new Vector3(sx * (w * 0.5f - 3f), 0f, sz * (d * 0.5f - 3f));
                kit.Box(M.Concrete, p, new Vector3(3f, 0.6f, 3f));
                kit.Box(green, p + Vector3.up * 0.6f, new Vector3(2.7f, 0.1f, 2.7f));
                palms.Add(p + Vector3.up * 0.6f);
                Bench(kit, new Vector3(sx * 5.5f, 0f, sz * 0.2f), sx < 0 ? 90f : -90f);
                Lamp(kit, new Vector3(sx * 4.2f, 0f, sz * 4.2f));
            }
            // kiosk
            Vector3 k0 = new Vector3(0f, 0f, d * 0.5f - 3.5f);
            kit.Box(M.WhitePaint, k0, new Vector3(3.4f, 1.1f, 2.2f));
            kit.Box(M.Wood, k0 + Vector3.up * 1.1f, new Vector3(3.5f, 0.05f, 2.3f));
            foreach (float x in new[] { -1.6f, 1.6f }) kit.Box(M.Steel, k0 + new Vector3(x, 1.15f, 1f), new Vector3(0.06f, 1.3f, 0.06f));
            kit.Box(M.Awning, k0 + new Vector3(0f, 2.45f, 0f), new Vector3(4f, 0.12f, 3f));
            kit.Push(k0 + new Vector3(0f, 0f, -1.12f));
            Stock(kit, 3f, 0.2f, 1.15f, 0.3f);
            kit.Pop();
            Bin(kit, k0 + new Vector3(2.4f, 0f, -0.8f));
            PosterCase(kit, new Vector3(-w * 0.5f + 1.2f, 0f, 0f), 90f, variant);
            PosterCase(kit, new Vector3(w * 0.5f - 1.2f, 0f, 0f), -90f, variant + 1);
            SignPost(kit, new Vector3(0f, 0f, -d * 0.5f + 0.6f), 0f, "PLAZA");
            kit.SolidMesh = true;
            Save(kit, "Plaza", Vector3.zero);
            Palms(palms.ToArray());
        }

        /// <summary>Kiosk stock: snacks and drinks along its counter.</summary>
        static void Stock(BuildingKit kit, float width, float depth, float y, float clear)
        {
            var rng = new System.Random(s_Random.Next());
            for (float x = -width * 0.5f + 0.1f; x < width * 0.5f - 0.1f; x += 0.2f)
            {
                int cat = rng.Next(2) == 0 ? 3 : 0;
                Rect art = SignArt.Product(cat, rng.Next(32));
                if (cat == 0) kit.ProductCylinder(art, new Vector3(x, y, 0f), 0.034f, 0.12f);
                else kit.ProductBox(art, new Vector3(x, y, 0f), new Vector3(0.17f, Mathf.Min(0.24f, clear), 0.06f));
            }
        }

        /// <summary>Car park: asphalt, marked bays both sides, wheel stops, a pay machine and lamps.</summary>
        static void Parking(float w, float d)
        {
            var kit = new BuildingKit();
            kit.Box(M.DarkConcrete, new Vector3(0f, -0.3f, 0f), new Vector3(w, 0.32f, d));
            for (int row = -1; row <= 1; row += 2)
            {
                for (int i = 0; i <= 9; i++)
                    kit.Box(M.WhitePaint, new Vector3(-13.5f + i * 3f, 0.02f, row * 7.2f), new Vector3(0.12f, 0.01f, 5f));
                for (int i = 0; i < 9; i++)
                    kit.Box(M.Concrete, new Vector3(-12f + i * 3f, 0.02f, row * 9.3f), new Vector3(1.6f, 0.15f, 0.2f));
            }
            kit.Box(M.YellowPaint, new Vector3(0f, 0.02f, 0f), new Vector3(w - 4f, 0.01f, 0.12f));
            kit.Box(M.DarkTrim, new Vector3(w * 0.5f - 1.5f, 0f, -d * 0.5f + 1f), new Vector3(0.5f, 1.6f, 0.35f));
            kit.Box(M.Plain("M_B_Screen", new Color(0.2f, 0.6f, 0.9f), 0.8f), new Vector3(w * 0.5f - 1.5f, 1.1f, -d * 0.5f + 0.82f), new Vector3(0.3f, 0.22f, 0.01f));
            foreach (float x in new[] { -w * 0.5f + 1f, w * 0.5f - 1f }) Lamp(kit, new Vector3(x, 0f, 0f));
            SignPost(kit, new Vector3(-w * 0.5f + 3f, 0f, -d * 0.5f + 0.5f), 0f, "PARKING");
            kit.SolidMesh = true;
            Save(kit, "Parking", Vector3.zero);
        }

        /// <summary>Open air terrace on the sidewalk: tables, chairs and parasols in front of the door.</summary>
        static void Terrace(float w, float d)
        {
            var kit = new BuildingKit();
            kit.Box(M.Deck, new Vector3(0f, -0.05f, -d * 0.5f - 1.9f), new Vector3(w, 0.12f, 3.6f));
            Material canvas = Pick(M.WhiteCanvas, M.Awning);
            for (float x = -w * 0.5f + 2f; x <= w * 0.5f - 1.9f; x += 3.4f)
            {
                var c = new Vector3(x, 0.07f, -d * 0.5f - 1.9f);
                kit.Cylinder(M.DarkTrim, c, 0.06f, 0.72f, 8);
                kit.Cylinder(M.WhitePaint, c + Vector3.up * 0.72f, 0.45f, 0.04f, 16);
                Furniture.Clutter(kit, c + Vector3.up * 0.76f, 0.28f, 0.28f, 5, Furniture.Mess.Cafe, 0.04f);
                foreach (float o in new[] { -0.75f, 0.75f })
                {
                    kit.Box(M.Wood, c + new Vector3(o, 0f, 0f), new Vector3(0.42f, 0.45f, 0.42f));
                    kit.Box(M.Wood, c + new Vector3(o * 1.25f, 0.45f, 0f), new Vector3(0.06f, 0.45f, 0.42f));
                }
                kit.Cylinder(M.Steel, c, 0.03f, 2.3f, 6);
                kit.Lathe(canvas, c + Vector3.up * 2.1f, new[] { new Vector2(1.3f, 0f), new Vector2(0.05f, 0.5f) }, 12);
            }
            kit.Box(M.DarkTrim, new Vector3(-w * 0.5f, 0.07f, -d * 0.5f - 1.9f), new Vector3(0.05f, 0.9f, 3.6f));
            kit.Box(M.DarkTrim, new Vector3(w * 0.5f, 0.07f, -d * 0.5f - 1.9f), new Vector3(0.05f, 0.9f, 3.6f));
            Save(kit, "Terrace", Vector3.zero, 0f, collider: false);
        }

        // ── Streets ──────────────────────────────────────────────────────────────

        /// <summary>Raised sidewalks with kerbs, dashed centre lines and lamps along every street, plus parked wrecks.</summary>
        static void Streets(WorldPlan plan, Transform city)
        {
            var parent = new GameObject("Streets").transform;
            parent.SetParent(city, false);
            s_Location = new Location { Name = "CityStreets" };
            s_Count = 0;
            float inner = CityPlanner.k_StreetHalf, outer = CityPlanner.k_StreetHalf + CityPlanner.k_Sidewalk;
            Material glow = M.Plain("M_B_LampGlow", new Color(1f, 0.85f, 0.6f), 0.5f);
            int index = 0;
            foreach (List<Vector3> path in plan.City.Streets)
            {
                s_Root = new GameObject("Street " + ++index).transform;
                s_Root.SetParent(parent, false);
                s_Root.position = path[0];
                s_Random = new System.Random(index * 7919 + WorldBuilder.k_Seed);
                var kit = new BuildingKit();
                Vector3 L(Vector3 p) => p - path[0];
                for (int i = 0; i < path.Count - 1; i++)
                {
                    Vector3 a = path[i], b = path[i + 1];
                    Vector3 na = Side(path, i), nb = Side(path, i + 1);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 ai = L(a + na * side * inner), ao = L(a + na * side * outer), bi = L(b + nb * side * inner), bo = L(b + nb * side * outer);
                        Vector3 up = Vector3.up * 0.15f;
                        if (side > 0) kit.Quad(M.Concrete, ai + up, bi + up, bo + up, ao + up);
                        else kit.Quad(M.Concrete, ao + up, bo + up, bi + up, ai + up);
                        if (side > 0) kit.Quad(M.WhitePaint, ai, bi, bi + up, ai + up);
                        else kit.Quad(M.WhitePaint, bi, ai, ai + up, bi + up);
                    }
                    if (i % 2 == 0)
                    {
                        Vector3 c0 = L(a) + Vector3.up * 0.04f, c1 = L(Vector3.Lerp(a, b, 0.6f)) + Vector3.up * 0.04f;
                        Vector3 h = na * 0.08f;
                        kit.Quad(M.WhitePaint, c0 - h, c1 - h, c1 + h, c0 + h);
                    }
                    if (i % 3 == 0)
                    {
                        float side = (i / 3) % 2 == 0 ? 1f : -1f;
                        Vector3 foot = L(a + na * side * (outer - 0.6f)) + Vector3.up * 0.15f;
                        kit.Cylinder(M.DarkTrim, foot, 0.09f, 6f, 8);
                        kit.Box(M.DarkTrim, foot + new Vector3(0f, 6f, 0f) - na * side * 0.9f, new Vector3(0.2f, 0.12f, 0.2f) + Abs(na) * 1.6f);
                        kit.Box(glow, foot + new Vector3(0f, 5.85f, 0f) - na * side * 1.6f, new Vector3(0.45f, 0.15f, 0.45f));
                        if (i % 6 == 0) // every other lamp carries a cloth banner over the sidewalk, faces along the street
                        {
                            Vector3 over = -na * side;
                            ClothBanner(kit, foot, Mathf.Atan2(-over.z, over.x) * Mathf.Rad2Deg, 5.1f, 0.8f, NextPrint(), pole: false);
                        }
                    }
                }
                Furnish(kit, path, index, L, outer, inner);
                kit.SolidMesh = true; // kerbs, bins, benches and poles collide
                Save(kit, "Sidewalks", Vector3.zero);
            }
            VehicleAssets.PlaceStreetCars(plan, city);
        }

        /// <summary>
        /// Street furniture along one street (D-147): bins, benches, fire hydrants, a bus stop, billboards, and at each
        /// end a street name sign, a traffic light and a zebra crossing.
        /// </summary>
        static void Furnish(BuildingKit kit, List<Vector3> path, int index, System.Func<Vector3, Vector3> L, float outer, float inner)
        {
            Material red = Emissive("M_B_LightRed", new Color(1f, 0.12f, 0.08f), 2.5f), amber = M.Plain("M_B_LightAmber", new Color(0.45f, 0.3f, 0.05f), 0.6f);
            Material green = M.Plain("M_B_LightGreen", new Color(0.05f, 0.3f, 0.12f), 0.6f), hydrant = M.Plain("M_B_Hydrant", new Color(0.8f, 0.1f, 0.08f), 0.4f);
            string name = SignArt.Streets[(index - 1) % SignArt.Streets.Length];
            float Facing(Vector3 towards) => Mathf.Atan2(towards.x, towards.z) * Mathf.Rad2Deg + 180f; // a board's face (-z) looks along towards
            Vector3 up = Vector3.up * 0.15f;
            for (int i = 1; i < path.Count - 1; i++)
            {
                Vector3 a = path[i], n = Side(path, i);
                Vector3 dir = (path[i + 1] - path[i - 1]); dir.y = 0f; dir.Normalize();
                float side = i % 2 == 0 ? 1f : -1f;
                Vector3 edge = L(a + n * side * (outer - 0.6f)) + up;
                if (i % 4 == 2)
                {
                    Bin(kit, edge + dir * 1.5f);
                    for (int c = 0; c < 1 + i / 4 % 3; c++) // cans that missed the bin
                        Furniture.DroppedCan(kit, edge + dir * (0.9f - c * 0.35f) - n * side * (0.3f + c * 0.45f), i * 47f + c * 80f, index + i + c * 7);
                }
                if (i % 6 == 4) Bench(kit, L(a + n * side * (outer - 0.5f)) + up, Facing(-n * side)); // seat faces the street
                if (i % 5 == 1)
                {
                    Vector3 h = L(a - n * side * (inner + 0.5f)) + up;
                    kit.Cylinder(hydrant, h, 0.12f, 0.6f, 10);
                    kit.Dome(hydrant, h + Vector3.up * 0.6f, 0.13f, 0.12f, 10);
                    kit.Box(hydrant, h + Vector3.up * 0.35f, new Vector3(0.36f, 0.08f, 0.08f));
                }
                if (i == path.Count / 2 && path.Count > 16) // bus stop: glass shelter, bench, poster and sign
                {
                    kit.Push(L(a + n * (outer - 1.2f)) + up, Facing(-n)); // open side to the street
                    kit.Box(M.Glass, new Vector3(0f, 0f, 0.9f), new Vector3(3.6f, 2.3f, 0.04f));
                    foreach (float x in new[] { -1.8f, 1.8f }) kit.Box(M.Steel, new Vector3(x, 0f, 0.9f), new Vector3(0.08f, 2.5f, 0.08f));
                    kit.Box(M.Steel, new Vector3(0f, 2.5f, 0.3f), new Vector3(3.8f, 0.1f, 1.6f));
                    kit.Board(SignArt.PosterMaterial, new Vector3(1.2f, 1.25f, 0.86f), 1f, 2f, SignArt.Poster(index, SignArt.Stained(index)));
                    Bench(kit, new Vector3(-0.6f, 0f, 0.55f), 0f);
                    kit.Cylinder(M.DarkTrim, new Vector3(-2.4f, 0f, -0.3f), 0.05f, 2.6f, 6);
                    kit.Board(SignArt.SignMaterial, new Vector3(-2.4f, 2.4f, -0.36f), 1.6f, 0.2f, SignArt.Board("BUS STOP"));
                    kit.Pop();
                }
                if (i % 25 == 12) // billboard on two posts behind the sidewalk
                {
                    kit.Push(L(a + n * side * (outer + 0.6f)) + up, Facing(-n * side));
                    foreach (float x in new[] { -1f, 1f }) kit.Box(M.DarkTrim, new Vector3(x, 0f, 0.1f), new Vector3(0.18f, 3f, 0.18f));
                    kit.Box(M.DarkTrim, new Vector3(0f, 3f, 0.1f), new Vector3(2.8f, 5.2f, 0.25f));
                    kit.Board(SignArt.PosterMaterial, new Vector3(0f, 5.6f, -0.03f), 2.5f, 5f, SignArt.Poster(index + i, SignArt.Stained(index + i)));
                    kit.Pop();
                }
                if (i % 25 == 22) // landscape hoarding, high enough to walk under
                    HoardingBoard(kit, L(a + n * side * (outer + 0.5f)) + up, Facing(-n * side), 6f, 3.2f, NextPrint());
                if (path.Count > 14 && i % 40 == 9) // banner across the street
                    StreetBanner(kit, L(a - n * (outer - 0.3f)) + up, L(a + n * (outer - 0.3f)) + up, NextPrint());
            }
            for (int end = 0; end < 2; end++) // street ends: name sign, traffic light, zebra crossing
            {
                int i = end == 0 ? 1 : path.Count - 2;
                Vector3 a = path[i], n = Side(path, i);
                Vector3 dir = path[i + 1] - path[i - 1]; dir.y = 0f; dir.Normalize();
                Vector3 toward = end == 0 ? dir : -dir; // into the street
                kit.Push(L(a + n * (outer - 0.4f)) + up, Facing(-toward));
                kit.Cylinder(M.DarkTrim, Vector3.zero, 0.05f, 3f, 6);
                kit.Box(M.DarkTrim, new Vector3(0f, 2.55f, 0f), new Vector3(2.5f, 0.36f, 0.05f));
                kit.Board(SignArt.SignMaterial, new Vector3(0f, 2.73f, -0.03f), 2.4f, 0.3f, SignArt.Board(name));
                kit.Pop();
                kit.Push(L(a - n * (outer - 0.4f)) + up, Facing(-toward));
                kit.Cylinder(M.DarkTrim, Vector3.zero, 0.08f, 3.6f, 8);
                kit.Box(M.DarkTrim, new Vector3(0f, 2.4f, 0f), new Vector3(0.36f, 1.1f, 0.3f));
                kit.Push(new Vector3(0f, 0f, -0.16f), 0f);
                kit.Board(red, new Vector3(0f, 3.25f, 0f), 0.2f, 0.2f, new Rect(0f, 0f, 1f, 1f));
                kit.Board(amber, new Vector3(0f, 2.95f, 0f), 0.2f, 0.2f, new Rect(0f, 0f, 1f, 1f));
                kit.Board(green, new Vector3(0f, 2.65f, 0f), 0.2f, 0.2f, new Rect(0f, 0f, 1f, 1f));
                kit.Pop();
                kit.Pop();
                Vector3 zc = L(a + toward * 3f) + Vector3.up * 0.04f;
                for (float t = -inner + 0.6f; t < inner - 0.3f; t += 1.1f)
                {
                    Vector3 c = zc + n * t, h = n * 0.28f, len = dir * 1.6f;
                    kit.Quad(M.WhitePaint, c - h - len, c + h - len, c + h + len, c - h + len);
                }
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>Horizontal unit vector to the right of a street at sample i.</summary>
        static Vector3 Side(List<Vector3> path, int i)
        {
            Vector3 d = path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)];
            d.y = 0f;
            return Vector3.Cross(Vector3.up, d.normalized);
        }

        // ── Metro ────────────────────────────────────────────────────────────────

        /// <summary>Stations (round halls with columns, benches and gates), entrance stairs and lit tunnels. No trains.</summary>
        static void Metro(WorldPlan plan, Transform city)
        {
            var parent = new GameObject("Metro (no trains)").transform;
            parent.SetParent(city, false);
            s_Location = new Location { Name = "CityMetro" };
            s_Count = 0;
            Material wall = M.Plain("M_B_MetroTile", new Color(0.86f, 0.88f, 0.9f), 0.6f);
            Material floor = M.FloorTile;
            Material light = Emissive("M_B_MetroLight", new Color(1f, 0.97f, 0.9f), 2.2f);
            Material accent = M.Plain("M_B_MetroAccent", new Color(0.1f, 0.45f, 0.85f), 0.4f);
            SignArt.BuildMap(plan);

            for (int k = 0; k < plan.City.Stations.Count; k++)
            {
                MetroStation st = plan.City.Stations[k];
                s_Root = new GameObject("Metro Station " + DistrictMap.DisplayName(st.District)).transform;
                s_Root.SetParent(parent, false);
                Vector3 centre = new Vector3(st.Surface.x, st.Floor, st.Surface.z);
                s_Root.position = centre;
                s_Random = new System.Random(k * 31 + WorldBuilder.k_Seed);
                // Openings in the hall wall: every tunnel and the stairs.
                var openings = new List<float>();
                var tunnels = new List<(float angle, District to)>();
                foreach (MetroTunnel t in plan.City.Tunnels)
                {
                    if (t.From == k) tunnels.Add((Heading(t.Path[0] - centre), plan.City.Stations[t.To].District));
                    if (t.To == k) tunnels.Add((Heading(t.Path[t.Path.Count - 1] - centre), plan.City.Stations[t.From].District));
                }
                foreach (var tunnel in tunnels) openings.Add(tunnel.angle);
                openings.Add(st.EntranceYaw + 180f);
                float r = CityPlanner.k_HallRadius, hgt = CityPlanner.k_HallHeight;
                var hall = new BuildingKit();
                const int sides = 36;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * 360f / sides, a1 = (i + 1) * 360f / sides;
                    Vector3 p0 = Dir(a0) * r, p1 = Dir(a1) * r;
                    Both(hall, floor, Vector3.zero, p0, p1, p1);
                    Both(hall, M.Ceiling, Vector3.up * hgt, p1 + Vector3.up * hgt, p0 + Vector3.up * hgt, p0 + Vector3.up * hgt);
                    float mid = (a0 + a1) * 0.5f;
                    bool open = openings.Exists(o => Mathf.Abs(Mathf.DeltaAngle(o, mid)) < Mathf.Asin((CityPlanner.k_TunnelWidth * 0.5f + 1f) / r) * Mathf.Rad2Deg);
                    if (!open) Both(hall, wall, p0, p1, p1 + Vector3.up * hgt, p0 + Vector3.up * hgt);
                    else Both(hall, wall, p0 + Vector3.up * CityPlanner.k_TunnelHeight, p1 + Vector3.up * CityPlanner.k_TunnelHeight, p1 + Vector3.up * hgt, p0 + Vector3.up * hgt);
                    if (!open) Both(hall, accent, p0 * 0.995f + Vector3.up * 2.2f, p1 * 0.995f + Vector3.up * 2.2f, p1 * 0.995f + Vector3.up * 2.6f, p0 * 0.995f + Vector3.up * 2.6f);
                }
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = Dir(i * 45f + 22.5f) * 10f;
                    hall.Cylinder(wall, c, 0.45f, hgt, 12);
                    hall.Cylinder(accent, c + Vector3.up * 2.2f, 0.47f, 0.4f, 12);
                    if (i % 2 == 0) Bin(hall, c + Dir(i * 45f + 22.5f) * 0.9f);
                }
                hall.Cylinder(light, Vector3.up * (hgt - 0.12f), 6f, 0.1f, 32, 6f, cap: true);
                for (int i = 0; i < 12; i++) hall.Box(light, Dir(i * 30f) * 13f + Vector3.up * (hgt - 0.1f), new Vector3(1.4f, 0.06f, 1.4f), bottom: true);
                StationDetail(hall, st, plan, openings, tunnels, accent);
                hall.SolidMesh = true;
                Save(hall, "Hall", Vector3.zero);
                foreach (Vector3 at in new[] { Vector3.zero, Dir(0f) * 9f, Dir(90f) * 9f, Dir(180f) * 9f, Dir(270f) * 9f })
                {
                    var lamp = new GameObject("Light").AddComponent<Light>();
                    lamp.transform.SetParent(s_Root, false);
                    lamp.transform.localPosition = at + Vector3.up * (hgt - 1f);
                    lamp.type = LightType.Point;
                    lamp.range = 20f;
                    lamp.intensity = 6f;
                    lamp.lightmapBakeType = LightmapBakeType.Realtime; // the city is not in the bake: light it in real time
                    lamp.color = new Color(1f, 0.95f, 0.88f);
                    lamp.shadows = LightShadows.None;
                }
                Stairs(st, centre, wall, floor, accent, light);
            }

            int n = 0;
            foreach (MetroTunnel t in plan.City.Tunnels)
            {
                s_Root = new GameObject($"Metro Tunnel {++n}").transform;
                s_Root.SetParent(parent, false);
                s_Root.position = t.Path[0];
                var kit = new BuildingKit();
                float hw = CityPlanner.k_TunnelWidth * 0.5f, ht = CityPlanner.k_TunnelHeight;
                for (int i = 0; i < t.Path.Count - 1; i++)
                {
                    Vector3 a = t.Path[i] - t.Path[0], b = t.Path[i + 1] - t.Path[0];
                    Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized).normalized;
                    Vector3 al = a - side * hw, ar = a + side * hw, bl = b - side * hw, br = b + side * hw, up = Vector3.up * ht;
                    Both(kit, floor, al, bl, br, ar);
                    Both(kit, wall, al, al + up, bl + up, bl);
                    Both(kit, wall, ar, br, br + up, ar + up);
                    Both(kit, wall, al + up, ar + up, br + up, bl + up);
                    Vector3 lift = Vector3.up * 0.08f;
                    foreach (float o in new[] { -2.9f, -1.5f, 1.5f, 2.9f })
                        Both(kit, M.Steel, a + side * (o - 0.05f) + lift, b + side * (o - 0.05f) + lift, b + side * (o + 0.05f) + lift, a + side * (o + 0.05f) + lift);
                    Vector3 drop = up - Vector3.up * 0.05f;
                    Both(kit, light, a - side * 0.3f + drop, b - side * 0.3f + drop, b + side * 0.3f + drop, a + side * 0.3f + drop);
                    Both(kit, accent, al + Vector3.up * 1.2f + side * 0.02f, bl + Vector3.up * 1.2f + side * 0.02f, bl + Vector3.up * 1.6f + side * 0.02f, al + Vector3.up * 1.6f + side * 0.02f);
                    if (i % 10 == 5) // direction boards on both walls and a lit exit sign
                    {
                        kit.Push(al + side * 0.06f + Vector3.up * 2.7f, Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg);
                        kit.Board(SignArt.SignMaterial, Vector3.zero, 4f, 0.5f, SignArt.Board("TO " + DistrictMap.DisplayName(plan.City.Stations[t.To].District)));
                        kit.Pop();
                        kit.Push(ar - side * 0.06f + Vector3.up * 2.7f, Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg);
                        kit.Board(SignArt.SignMaterial, Vector3.zero, 4f, 0.5f, SignArt.Board("TO " + DistrictMap.DisplayName(plan.City.Stations[t.From].District)));
                        kit.Board(SignArt.SignMaterial, new Vector3(3.5f, 1.2f, 0f), 1.6f, 0.2f, SignArt.Board("EXIT"));
                        kit.Pop();
                    }
                }
                kit.SolidMesh = true;
                Save(kit, "Tunnel", Vector3.zero);
            }
        }

        /// <summary>Entrance: glass canopy and sign at street level, stairs (ramp collider) down a lit passage to the hall.</summary>
        static void Stairs(MetroStation st, Vector3 centre, Material wall, Material floor, Material accent, Material light)
        {
            var kit = new BuildingKit();
            float yawRad = st.EntranceYaw * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 top = st.Entrance - centre;
            Vector3 bottom = -dir * (CityPlanner.k_HallRadius - 0.5f);
            bottom.y = 0f;
            float hw = 2.5f, head = 3.6f;
            Vector3 tl = top - side * hw, tr = top + side * hw, bl = bottom - side * hw, br = bottom + side * hw, up = Vector3.up * head;
            Both(kit, floor, tl, bl, br, tr);
            Both(kit, wall, tl, tl + up, bl + up, bl);
            Both(kit, wall, tr, br, br + up, tr + up);
            Both(kit, wall, tl + up + dir * 7f, tr + up + dir * 7f, br + up, bl + up); // roof starts where the passage goes under ground
            int steps = Mathf.CeilToInt(Vector3.Distance(top, bottom) / 0.32f);
            for (int i = 0; i < steps; i++)
            {
                Vector3 p = Vector3.Lerp(top, bottom, (i + 0.5f) / steps);
                kit.Box(floor, p - Vector3.up * 0.2f, new Vector3(hw * 2f - 0.2f, 0.2f, 0.32f) + Abs(dir) * 0f);
            }
            Both(kit, light, tl + up - Vector3.up * 0.05f + side * 2.2f + dir * 7f, bl + up - Vector3.up * 0.05f + side * 2.2f, bl + up - Vector3.up * 0.05f + side * 2.8f, tl + up - Vector3.up * 0.05f + side * 2.8f + dir * 7f);
            // Street level, in the stair's own frame (x across, z down the stairs): glass balustrades, a glass canopy
            // with the station's name, and a blue METRO pillar.
            kit.Push(top, st.EntranceYaw);
            foreach (float s in new[] { -1f, 1f })
            {
                kit.Box(M.Glass, new Vector3(s * (hw + 0.1f), 0f, 3.5f), new Vector3(0.05f, 1.1f, 7f));
                kit.Box(M.Steel, new Vector3(s * (hw + 0.1f), 1.1f, 3.5f), new Vector3(0.08f, 0.06f, 7f));
                foreach (float z in new[] { -0.5f, 6.9f }) kit.Box(M.Steel, new Vector3(s * (hw + 0.3f), 0f, z), new Vector3(0.12f, 3.3f, 0.12f));
            }
            kit.Box(M.Glass, new Vector3(0f, 3.25f, 3.2f), new Vector3(hw * 2f + 1f, 0.08f, 7.6f), bottom: true);
            kit.Box(M.Steel, new Vector3(0f, 3.2f, -0.55f), new Vector3(hw * 2f + 1f, 0.6f, 0.1f));
            kit.Board(SignArt.SignMaterial, new Vector3(0f, 3.5f, -0.61f), 4.8f, 0.6f, SignArt.Board(DistrictMap.DisplayName(st.District)));
            Vector3 pillar = new Vector3(-(hw + 1.4f), 0f, -0.5f);
            kit.Box(accent, pillar, new Vector3(0.5f, 4.2f, 0.5f));
            kit.Box(M.DarkTrim, pillar + new Vector3(0f, 4.2f, 0f), new Vector3(2.6f, 0.45f, 0.2f));
            kit.Board(SignArt.SignMaterial, pillar + new Vector3(0f, 4.42f, -0.11f), 2.4f, 0.3f, SignArt.Board("METRO"));
            kit.Push(pillar + new Vector3(0f, 0f, 0f), 180f);
            kit.Board(SignArt.SignMaterial, new Vector3(0f, 4.42f, -0.11f), 2.4f, 0.3f, SignArt.Board("METRO"));
            kit.Pop();
            kit.Pop();
            kit.SolidMesh = true;
            Save(kit, "Entrance", Vector3.zero);
        }

        /// <summary>
        /// Inside a station hall: a lit name board on the walls, a direction board over every tunnel mouth with a
        /// yellow safety line, an exit sign over the stairs, the network map, posters, ticket machines, ticket gates
        /// and benches facing the centre.
        /// </summary>
        static void StationDetail(BuildingKit hall, MetroStation st, WorldPlan plan, List<float> openings, List<(float angle, District to)> tunnels, Material accent)
        {
            float r = CityPlanner.k_HallRadius, half = Mathf.Asin((CityPlanner.k_TunnelWidth * 0.5f + 1f) / r) * Mathf.Rad2Deg;
            string name = DistrictMap.DisplayName(st.District);
            foreach ((float angle, District to) in tunnels)
            {
                hall.Push(Dir(angle) * (r - 0.25f), angle);
                hall.Box(M.DarkTrim, new Vector3(0f, 5.05f, 0.05f), new Vector3(5.8f, 0.8f, 0.1f));
                hall.Board(SignArt.SignMaterial, new Vector3(0f, 5.45f, -0.01f), 5.6f, 0.7f, SignArt.Board("TO " + DistrictMap.DisplayName(to)));
                hall.Box(M.YellowPaint, new Vector3(0f, 0.005f, -0.8f), new Vector3(CityPlanner.k_TunnelWidth, 0.012f, 0.35f));
                hall.Pop();
            }
            float stairs = st.EntranceYaw + 180f;
            hall.Push(Dir(stairs) * (r - 0.25f), stairs);
            hall.Board(SignArt.SignMaterial, new Vector3(0f, 5.3f, 0f), 3.2f, 0.4f, SignArt.Board("EXIT"));
            hall.Pop();
            // Ticket gates across the way to the stairs, machines either side.
            hall.Push(Dir(stairs) * (r - 6f), stairs);
            for (float x = -4.4f; x <= 4.41f; x += 1.1f)
            {
                hall.Box(M.Steel, new Vector3(x, 0f, 0f), new Vector3(0.25f, 1f, 1.4f));
                hall.Box(M.Glass, new Vector3(x, 1f, 0f), new Vector3(0.22f, 0.04f, 1.3f));
                hall.Box(M.Plain("M_B_GateLight", new Color(0.1f, 0.8f, 0.3f), 0.7f), new Vector3(x, 1.02f, -0.6f), new Vector3(0.12f, 0.02f, 0.12f));
            }
            foreach (float x in new[] { -7f, 7f })
            {
                hall.Box(M.DarkTrim, new Vector3(x, 0f, 1.2f), new Vector3(1f, 1.8f, 0.55f));
                hall.Box(M.Plain("M_B_Screen", new Color(0.2f, 0.6f, 0.9f), 0.8f), new Vector3(x, 1.15f, 0.92f), new Vector3(0.6f, 0.4f, 0.01f));
                hall.Board(SignArt.SignMaterial, new Vector3(x, 2.05f, 0.9f), 1.6f, 0.2f, SignArt.Board("TICKETS"));
            }
            hall.Pop();
            // Wall boards between the openings: the map first, then the station name and posters in turn.
            int board = 0;
            for (float a = 15f; a < 360f; a += 30f)
            {
                if (openings.Exists(o => Mathf.Abs(Mathf.DeltaAngle(o, a)) < half + 12f)) continue;
                hall.Push(Dir(a) * (r - 0.07f), a);
                switch (board++ % 3)
                {
                    case 0 when board == 1:
                        hall.Box(M.DarkTrim, new Vector3(0f, 0.55f, 0.03f), new Vector3(2.8f, 2.8f, 0.04f));
                        hall.Board(SignArt.MapMaterial, new Vector3(0f, 1.95f, -0.01f), 2.6f, 2.6f, new Rect(0f, 0f, 1f, 1f));
                        break;
                    case 1:
                        hall.Box(M.DarkTrim, new Vector3(0f, 0.3f, 0.03f), new Vector3(1.4f, 2.6f, 0.04f));
                        hall.Board(SignArt.PosterMaterial, new Vector3(0f, 1.6f, -0.01f), 1.25f, 2.45f, SignArt.Poster(board + (int)st.District));
                        break;
                    default:
                        hall.Board(SignArt.SignMaterial, new Vector3(0f, 3.6f, -0.01f), 4.8f, 0.6f, SignArt.Board(name));
                        Bench(hall, new Vector3(0f, 0f, -0.9f), 0f);
                        break;
                }
                hall.Pop();
            }
        }

        static float Heading(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        static Vector3 Dir(float degrees) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad));

        /// <summary>A quad seen from both sides.</summary>
        static void Both(BuildingKit kit, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            // A quad with two equal corners is a triangle; drawn as a quad its reverse face would get no normal (black).
            if ((c - d).sqrMagnitude < 1e-6f) { kit.Triangle(m, a, b, c); kit.Triangle(m, c, b, a); return; }
            if ((b - c).sqrMagnitude < 1e-6f) { kit.Triangle(m, a, c, d); kit.Triangle(m, a, d, c); return; }
            kit.Quad(m, a, b, c, d);
            kit.Quad(m, d, c, b, a);
        }

        static Material Emissive(string name, Color color, float strength)
        {
            Material m = M.Plain(name, color, 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * strength);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
