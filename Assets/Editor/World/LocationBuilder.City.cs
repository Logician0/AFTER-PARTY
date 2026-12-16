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

        /// <summary>Builds the whole city from plan.City. Returns the number of lots built.</summary>
        public static int BuildCity(WorldPlan plan)
        {
            s_Plan = plan;
            s_Prints = 0;
            AssetDatabase.DeleteAsset(k_CityFolder);
            System.IO.Directory.CreateDirectory(k_CityFolder);
            var library = new Dictionary<(LotKind, int), GameObject>();
            foreach (LotKind kind in System.Enum.GetValues(typeof(LotKind)))
                for (int v = 0; v < CityPlanner.k_Variants; v++) library[(kind, v)] = LibraryPrefab(kind, v);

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
                if (lot.Kind == LotKind.Parking && !(lot.Variant is 1 or 3 or 4 or 5)) // those carry a ready made building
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
        internal static string Trade(LotKind kind, int variant)
        {
            string[] list = kind switch
            {
                LotKind.Tower => SignArt.Towers,
                LotKind.Office => SignArt.Offices,
                LotKind.Hotel or LotKind.Inn => SignArt.Hotels,
                LotKind.MidRise or LotKind.Apartment => SignArt.Homes,
                LotKind.Shophouse => SignArt.ShopNames[variant % 4],
                LotKind.Restaurant => SignArt.Restaurants,
                LotKind.Warehouse or LotKind.Workshop => SignArt.Works,
                _ => null,
            };
            return list == null ? null : list[(variant * 3 + (int)kind) % list.Length];
        }

        /// <summary>Builds one kind of lot again; the island shows it at once, because every lot is an instance of its prefab.</summary>
        public static void RebuildLot(LotKind kind, int variant)
        {
            LibraryPrefab(kind, variant);
            AssetDatabase.SaveAssets();
        }

        static GameObject LibraryPrefab(LotKind kind, int variant)
        {
            string name = $"P_City_{kind}_{variant}";
            s_Location = new Location { Name = "CityLibrary", Size = CityPlanner.LotSize(kind) };
            s_Root = new GameObject(name).transform;
            s_Random = new System.Random(WorldBuilder.StableHash(name) ^ WorldBuilder.k_Seed);
            s_Count = (int)kind * 200 + variant * 30;
            s_SignText = Trade(kind, variant);
            Furniture.ShopStyle = kind == LotKind.Shophouse ? (SignArt.Style)(variant % 4) : SignArt.Style.Grocery;
            Vector2 size = CityPlanner.LotSize(kind);
            float w = size.x, d = size.y;
            Look look = LookOf(kind, variant);
            switch (kind)
            {
                case LotKind.Tower:
                {
                    int floors = new[] { 10, 14, 12, 11, 16, 19 }[variant];
                    Styled("Tower", look, w, d, floors, 3.4f, variant == 3 ? RoomKind.Hotel : RoomKind.Office, 2.4f, shop: true);
                    var entrance = new BuildingKit();
                    entrance.Box(M.WhitePaint, new Vector3(0f, 4f, -d * 0.5f - 3f), new Vector3(w * 0.7f, 0.4f, 6f), bottom: true);
                    Save(entrance, "EntranceRoof", Vector3.zero, 0f, collider: false);
                    Rooftop(w, d, floors * 3.4f, solar: false);
                    Crown(look, w, d, floors * 3.4f);
                    Sign(new Vector3(0f, 4.5f, -d * 0.5f - 6.05f), w * 0.6f);
                    EntranceBanners(w, d);
                    break;
                }
                case LotKind.Office:
                {
                    int floors = new[] { 5, 7, 6, 4, 5, 9 }[variant];
                    Styled("Office", look, w, d, floors, 3.6f, RoomKind.Office, 3f, shop: true);
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 2f), 0f, 10f, 4f, 4f, M.WhitePaint, M.Steel);
                    Sign(new Vector3(0f, 4.6f, -d * 0.5f - 0.35f), w * 0.5f);
                    Rooftop(w, d, floors * 3.6f, solar: true);
                    EntranceBanners(w, d);
                    Landscape(w, d, 2);
                    break;
                }
                case LotKind.Hotel:
                {
                    int floors = new[] { 6, 7, 4, 4, 5, 8 }[variant];
                    Styled("Hotel", look, w, d, floors, 3.3f, RoomKind.Hotel, 3.4f, shop: true);
                    if (look.Flat && look.Style != Arch.ArtDeco) Balconies(w, d, floors, 3.3f);
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 2.5f), 0f, 12f, 5f, 4.2f, M.Deck, M.Steel);
                    Sign(look.Flat ? new Vector3(0f, floors * 3.3f + 0.6f, -d * 0.5f - 0.35f) : new Vector3(0f, 4.7f, -d * 0.5f - 0.5f), w * 0.5f);
                    if (look.Flat) Rooftop(w, d, floors * 3.3f, solar: true);
                    EntranceBanners(w, d);
                    Landscape(w, d, 4);
                    break;
                }
                case LotKind.Inn:
                {
                    int floors = 2 + variant % 2;
                    Styled("Inn", look, w, d, floors, 3.3f, RoomKind.Hotel, 3.2f);
                    Sign(new Vector3(0f, 3.35f, -d * 0.5f - (look.Style == Arch.Colonial ? 2.35f : 0.45f)), w * 0.3f);
                    if (look.Flat) Rooftop(w, d, floors * 3.3f, solar: true);
                    LotFence(FenceStyle.Hedge, w * 0.5f + 0.7f, -d * 0.5f - 4f, -d * 0.5f, back: false);
                    break;
                }
                case LotKind.MidRise:
                case LotKind.Apartment:
                {
                    int floors = kind == LotKind.MidRise ? 5 + variant % 4 : 3 + variant % 3;
                    Styled(kind.ToString(), look, w, d, floors, 3.1f, RoomKind.House, 3.2f);
                    if (look.Style == Arch.Modern || look.Style == Arch.Glass) Balconies(w, d, floors, 3.1f);
                    Sign(new Vector3(0f, 3.2f, -d * 0.5f - 0.45f), w * 0.4f);
                    if (look.Flat) Rooftop(w, d, floors * 3.1f, solar: variant % 2 == 0);
                    if (look.Flat && variant % 2 == 1 && look.Style != Arch.ArtDeco) RoofHoarding(w, d, floors * 3.1f);
                    if (kind == LotKind.Apartment) LotFence(variant % 2 == 0 ? FenceStyle.WallAndRail : FenceStyle.Railing, w * 0.5f + 0.7f, -d * 0.5f - 4f, -d * 0.5f, back: false);
                    Landscape(w, d, 2);
                    break;
                }
                case LotKind.Townhouse:
                {
                    int floors = 2 + (variant + 1) % 2;
                    Styled("Townhouse", look, w, d, floors, 3.2f, RoomKind.House, 2.7f);
                    if (look.Flat) Rooftop(w, d, floors * 3.2f, solar: variant % 2 == 0);
                    LotFence(variant % 2 == 0 ? FenceStyle.Railing : FenceStyle.Picket, w * 0.5f + 0.6f, -d * 0.5f - 4f, -d * 0.5f, back: false);
                    break;
                }
                case LotKind.Shophouse:
                {
                    int floors = 2 + variant % 2;
                    Styled("Shophouse", look, w, d, floors, 3.6f, RoomKind.Shop, 3.4f, shop: true);
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 1.3f), 0f, w * 0.9f, 2.4f, 3f, M.Awning, M.Steel);
                    Sign(new Vector3(0f, 3.5f, -d * 0.5f - 0.35f), w * 0.7f);
                    if (look.Style == Arch.Modern) Balconies(w, d, floors, 3.6f);
                    if (look.Flat) Rooftop(w, d, floors * 3.6f, solar: false);
                    if (look.Flat && variant % 2 == 1 && look.Style != Arch.ArtDeco) RoofHoarding(w, d, floors * 3.6f);
                    StreetBits(w, d, poster: true);
                    break;
                }
                case LotKind.Restaurant:
                {
                    int floors = 1 + variant % 2;
                    Styled("Restaurant", look, w, d, floors, 3.8f, RoomKind.Bar, 3.6f, shop: true);
                    Sign(new Vector3(0f, 3.3f, -d * 0.5f - 0.35f), w * 0.7f);
                    Terrace(w, d);
                    if (look.Flat) Rooftop(w, d, floors * 3.8f, solar: false);
                    StreetBits(w, d, poster: false);
                    break;
                }
                case LotKind.Villa:
                {
                    const float deep = 11f;
                    Styled("Villa", look, w - 2f, deep, 2, 3.3f, RoomKind.House, 3.4f);
                    if (look.Style == Arch.Modern || look.Style == Arch.Glass) Balconies(w - 2f, deep, 2, 3.3f);
                    if (look.Flat) Rooftop(w - 2f, deep, 6.6f, solar: true);
                    Landscape(w - 2f, deep, 0);
                    Shift(-(d - deep) * 0.5f);
                    var pool = new BuildingKit();
                    pool.Box(M.Deck, new Vector3(0f, -0.2f, 0f), new Vector3(w - 1f, 0.3f, 6.4f));
                    pool.Box(M.PoolWater, new Vector3(0f, -0.2f, 0.3f), new Vector3(w - 6f, 0.32f, 3.2f));
                    foreach (float x in new[] { -1.4f, 1.4f }) // sun loungers
                    {
                        pool.Prop("sunchair", new Vector3(x, 0.1f, -2.4f), 180f + x * 8f);
                    }
                    pool.Prop("patio_parasol", new Vector3(0f, 0.1f, -2.5f));
                    Save(pool, "PoolTerrace", new Vector3(0f, 0f, d * 0.5f - 4f), 0f, collider: false);
                    TreePots(new Vector3(-w * 0.5f + 1.3f, 0f, d * 0.5f - 1.4f), new Vector3(w * 0.5f - 1.3f, 0f, d * 0.5f - 1.4f));
                    LotFence(new[] { FenceStyle.WallAndRail, FenceStyle.WallAndRail, FenceStyle.Hedge, FenceStyle.Picket, FenceStyle.Timber, FenceStyle.Railing }[variant], w * 0.5f + 0.2f, -d * 0.5f - 4f, d * 0.5f + 0.2f);
                    break;
                }
                case LotKind.House:
                {
                    const float deep = 9f;
                    int floors = 1 + variant % 2;
                    Styled("House", look, w - 2.6f, deep, floors, 3.2f, RoomKind.House, 2.8f);
                    if (look.Flat) Rooftop(w - 2.6f, deep, floors * 3.2f, solar: variant % 2 == 0);
                    Shift(-(d - deep) * 0.5f);
                    var yard = new BuildingKit(); // back yard: terrace, table, washing line, shed
                    float z0 = d * 0.5f - 3.6f;
                    yard.Box(M.Deck, new Vector3(0f, -0.1f, z0), new Vector3(w - 2f, 0.16f, 5f));
                    PicnicTable(yard, new Vector3(-2.2f, 0.06f, z0));
                    foreach (float x in new[] { 0.8f, 4f }) yard.Cylinder(M.Steel, new Vector3(x, 0f, z0 + 1.2f), 0.04f, 2f, 6);
                    yard.Box(M.WhitePaint, new Vector3(2.4f, 1.95f, z0 + 1.2f), new Vector3(3.2f, 0.015f, 0.015f), bottom: true);
                    for (int i = 0; i < 3; i++) yard.Box(Flower(variant + i), new Vector3(1.5f + i * 0.9f, 1.25f, z0 + 1.2f), new Vector3(0.6f, 0.7f, 0.02f), bottom: true);
                    Save(yard, "BackYard", Vector3.zero);
                    TreePots(new Vector3(w * 0.5f - 1.2f, 0f, d * 0.5f - 1.2f));
                    LotFence(new[] { FenceStyle.Timber, FenceStyle.Picket, FenceStyle.WallAndRail, FenceStyle.Picket, FenceStyle.Hedge, FenceStyle.Railing }[variant], w * 0.5f + 0.2f, -d * 0.5f - 4f, d * 0.5f + 0.2f);
                    break;
                }
                case LotKind.Warehouse:
                {
                    const float yardWide = 3f;
                    float bw = w - yardWide * 2f;
                    Material wall = new[] { M.Corrugated, M.RustyIron, M.Concrete, M.RedPlanks, M.Corrugated, M.DarkConcrete }[variant];
                    BuildingKit.Roof roof = variant % 3 == 2 ? BuildingKit.Roof.Flat : variant % 3 == 1 ? BuildingKit.Roof.Shed : BuildingKit.Roof.Gable;
                    Building("Warehouse", Vector3.zero, 0f, bw, d, F(wall, 1, 8f, 6f, 3.5f, 1.2f, 5.5f, M.DarkTrim), roof, roof == BuildingKit.Roof.Flat ? M.RoofFlat : M.Corrugated, 0.2f, kind: RoomKind.Storage);
                    var yard = new BuildingKit();
                    yard.Prop("shipping_container", new Vector3(bw * 0.5f + 1.7f, 0f, -d * 0.2f));
                    yard.Prop(variant % 2 == 0 ? "site_pipes" : "site_cement", new Vector3(bw * 0.5f + 1.5f, 0f, d * 0.2f), variant % 2 * 90f);
                    yard.Prop("site_reel", new Vector3(bw * 0.5f + 1.6f, 0f, d * 0.36f), variant * 40f);
                    yard.Prop("pallet_stack", new Vector3(-bw * 0.5f - 1.5f, 0f, d * 0.2f));
                    yard.Prop("pallet_pile", new Vector3(-bw * 0.5f - 1.5f, 0f, d * 0.32f), 12f);
                    foreach (float x in new[] { -bw * 0.5f - 1.2f, -bw * 0.5f - 1.9f }) yard.Prop("Barrel_01", new Vector3(x, 0f, -d * 0.1f), x * 90f);
                    RollDoor(yard, new Vector3(bw * 0.3f, 0f, -d * 0.5f), 4.6f, 4.4f);
                    Save(yard, "Yard", Vector3.zero);
                    Sign(new Vector3(0f, 6.5f, -d * 0.5f - 0.15f), w * 0.4f);
                    var banner = new BuildingKit();
                    int print = NextPrint();
                    banner.Board(SignArt.WideMaterial, new Vector3(-bw * 0.3f, 3.6f, -d * 0.5f - 0.02f), 8.8f, 1.1f, SignArt.Banner(print, SignArt.Stained(print)));
                    Save(banner, "WallBanner", Vector3.zero, 0f, collider: false);
                    LotFence(FenceStyle.Wire, w * 0.5f + 0.3f, -d * 0.5f - 4f, d * 0.5f + 0.4f);
                    break;
                }
                case LotKind.Workshop:
                {
                    float bw = w - 2.4f;
                    Material wall = new[] { M.Concrete, M.Corrugated, Pastel(), M.WhitePlanks, M.RustyIron, M.DarkConcrete }[variant];
                    BuildingKit.Roof roof = variant % 3 == 0 ? BuildingKit.Roof.Shed : variant % 3 == 1 ? BuildingKit.Roof.Gable : BuildingKit.Roof.Flat;
                    Building("Workshop", Vector3.zero, 0f, bw, d, F(wall, 1, 5f, 3.4f, 2.4f, 1.1f, 3.2f, M.DarkTrim), roof, roof == BuildingKit.Roof.Flat ? M.RoofFlat : M.Corrugated, 0.22f, kind: RoomKind.Garage);
                    var yard = new BuildingKit();
                    RollDoor(yard, new Vector3(-bw * 0.5f + 2.4f, 0f, -d * 0.5f), 3.4f, 3f);
                    for (int i = 0; i < 4; i++) yard.Cylinder(M.DarkTrim, new Vector3(bw * 0.5f - 0.9f, i * 0.22f, -d * 0.5f - 0.8f), 0.36f, 0.2f, 14); // tyres
                    yard.Prop("Barrel_01", new Vector3(bw * 0.5f - 1.8f, 0f, -d * 0.5f - 0.7f), variant * 50f);
                    yard.Prop("pallet_pile", new Vector3(bw * 0.5f - 3.4f, 0f, -d * 0.5f - 1f), variant * 12f);
                    Save(yard, "Yard", Vector3.zero);
                    Sign(new Vector3(0f, 4.3f, -d * 0.5f - 0.15f), w * 0.4f);
                    LotFence(FenceStyle.Wire, w * 0.5f + 0.2f, -d * 0.5f - 4f, d * 0.5f + 0.2f);
                    break;
                }
                case LotKind.Park: Park(w, d, variant); break;
                case LotKind.Playground: Playground(w, d); break;
                case LotKind.Plaza: Plaza(w, d, variant); break;
                default: if (!ReadyMade(variant)) Parking(w, d); break;
            }
            if (!CityPlanner.IsOpen(kind)) Forecourt(w, d);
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

        /// <summary>A closed steel roller door against a front wall, with wheel guards.</summary>
        static void RollDoor(BuildingKit kit, Vector3 at, float width, float height)
        {
            kit.Box(M.Steel, at + new Vector3(0f, 0f, -0.08f), new Vector3(width, height, 0.1f));
            for (float y = 0.25f; y < height; y += 0.25f) kit.Box(M.DarkTrim, at + new Vector3(0f, y, -0.14f), new Vector3(width, 0.03f, 0.03f), bottom: true);
            kit.Box(M.DarkTrim, at + new Vector3(0f, height, -0.2f), new Vector3(width + 0.4f, 0.45f, 0.4f), bottom: true);
            foreach (float s in new[] { -0.5f, 0.5f })
            {
                kit.Box(M.DarkTrim, at + new Vector3(s * (width + 0.15f), 0f, -0.1f), new Vector3(0.15f, height, 0.2f));
                kit.Cylinder(M.YellowPaint, at + new Vector3(s * (width + 0.5f), 0f, -0.6f), 0.1f, 0.9f, 10);
            }
        }

        /// <summary>A bin, a bench and a poster case in front of shops and cafes.</summary>
        static void StreetBits(float w, float d, bool poster)
        {
            var kit = new BuildingKit();
            Bin(kit, new Vector3(w * 0.5f - 0.6f, 0f, -d * 0.5f - 3.6f));
            Bench(kit, new Vector3(-w * 0.5f + 1.6f, 0f, -d * 0.5f - 3.8f), 0f);
            if (poster) PosterCase(kit, new Vector3(-w * 0.5f + 0.3f, 0f, -d * 0.5f - 0.35f), 0f, s_Random.Next(16));
            int extra = s_Random.Next(4);
            if (extra == 0) kit.Prop("fire_hydrant", new Vector3(w * 0.5f - 2f, 0f, -d * 0.5f - 3.9f));
            if (extra == 1) kit.Prop("trashbag", new Vector3(w * 0.5f - 0.62f, 0f, -d * 0.5f - 3.05f), Range(0f, 360f));
            if (extra == 3) kit.Prop("standing_chalkboard_01", new Vector3(w * 0.5f - 2.2f, 0f, -d * 0.5f - 3.6f), Range(-25f, 25f));
            if (extra == 2) kit.Prop("potted_plant_04", new Vector3(w * 0.5f - 2.1f, 0f, -d * 0.5f - 3.75f), Range(0f, 360f));
            Furniture.Clutter(kit, new Vector3(-w * 0.5f + 1.6f, 0.5f, -d * 0.5f - 3.85f), 0.4f, 0.1f, 2, Furniture.Mess.Cafe); // left on the bench
            Furniture.DroppedCan(kit, new Vector3(w * 0.5f - 1.15f, 0.02f, -d * 0.5f - 3.4f), 35f, s_Random.Next(32));            // missed the bin
            Save(kit, "StreetBits", Vector3.zero);
        }

        // Street furniture: Poly Haven models (Owner, D-153).
        static void Bin(BuildingKit kit, Vector3 at) => kit.Prop("metal_trash_can", at, Mathf.Repeat(at.x * 37f + at.z * 11f, 60f) - 30f);

        static void Bench(BuildingKit kit, Vector3 at, float yaw) => kit.Prop("park_bench", at, yaw);

        /// <summary>Flowers or ferns over a bed of w by d metres: patches of scanned plants (D-158), each turned another way.</summary>
        static void Planted(BuildingKit kit, string plants, Vector3 centre, float w, float d)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt(w / 1.15f)), nz = Mathf.Max(1, Mathf.RoundToInt(d / 0.85f));
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    kit.Prop(plants, centre + new Vector3(((i + 0.5f) / nx - 0.5f) * w, 0f, ((j + 0.5f) / nz - 0.5f) * d), (i + j) % 2 * 180f);
        }

        /// <summary>The flowers of bed number i.</summary>
        static string Blooms(int i) => i % 2 == 0 ? "bed_orange" : "bed_pink";

        /// <summary>A trimmed hedge along local x, or along local z.</summary>
        static void Hedge(BuildingKit kit, Vector3 centre, float length, bool alongZ = false)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(length / 1.2f));
            for (int i = 0; i < n; i++)
            {
                float t = ((i + 0.5f) / n - 0.5f) * length;
                kit.Prop("hedge_block", centre + (alongZ ? new Vector3(0f, 0f, t) : new Vector3(t, 0f, 0f)), (alongZ ? 90f : 0f) + i % 2 * 180f);
            }
        }

        /// <summary>The bronze in the middle of fountain number i.</summary>
        static string Bronze(int i) => new[] { "bronze_whale_statue", "bronze_ray_statue", "bronze_shark_statue" }[i % 3];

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

        static void Lamp(BuildingKit kit, Vector3 at) => kit.Prop("street_lamp_01", at);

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
            kit.Box(Pavers, new Vector3(0f, -0.3f, 0f), new Vector3(w, 0.32f, d));
            kit.Box(path, new Vector3(0f, -0.3f, 0f), new Vector3(2.6f, 0.34f, d));
            kit.Box(path, new Vector3(0f, -0.3f, 0f), new Vector3(w, 0.34f, 2.6f));
            kit.Cylinder(path, new Vector3(0f, -0.3f, 0f), 5.2f, 0.34f, 32);
            if (variant % 3 == 1) kit.Prop("gazebo_round", new Vector3(0f, 0.04f, 0f), 22.5f);
            else if (variant % 3 == 2) kit.Prop("fountain_tiered", new Vector3(0f, 0.04f, 0f));
            else
            {
                kit.Lathe(M.Concrete, Vector3.zero, new[] { new Vector2(3.4f, 0f), new Vector2(3.4f, 0.55f), new Vector2(3.1f, 0.55f), new Vector2(3.1f, 0.2f) }, 32, false);
                kit.Cylinder(M.PoolWater, new Vector3(0f, 0.38f, 0f), 3.1f, 0.02f, 32);
                kit.Lathe(Stone, Vector3.zero, new[] { new Vector2(0.95f, 0f), new Vector2(0.95f, 0.55f), new Vector2(0.75f, 0.75f), new Vector2(0f, 0.75f) }, 24);
                kit.Prop(Bronze(variant), Vector3.up * 0.75f, 25f);
            }
            for (int q = 0; q < 4; q++)
            {
                float sx = q % 2 == 0 ? -1f : 1f, sz = q < 2 ? -1f : 1f;
                Bench(kit, new Vector3(sx * 7f, 0f, sz * 1.9f), sz < 0 ? 180f : 0f);
                var bed = new Vector3(sx * (w * 0.25f + 1f), 0f, sz * (d * 0.25f + 1f));
                kit.Box(Stone, bed, new Vector3(5f, 0.3f, 3f));
                kit.Box(Soil, bed, new Vector3(4.6f, 0.32f, 2.6f));
                Hedge(kit, bed + new Vector3(0f, 0.3f, sz * 0.95f), 4.4f);
                Planted(kit, Blooms(q + variant), bed + new Vector3(0f, 0.32f, -sz * 0.4f), 4.4f, 1.7f);
                Lamp(kit, new Vector3(sx * 2.1f, 0f, sz * 9f));
                Bin(kit, new Vector3(sx * 2.1f, 0f, sz * 6.5f));
            }
            SignPost(kit, new Vector3(4f, 0f, -d * 0.5f + 0.8f), 0f, "CITY PARK");
            foreach (float s in new[] { -0.5f, 0.5f }) // railings, open at the end of every path
                foreach (float e in new[] { -1f, 1f })
                {
                    FenceRun(kit, variant % 2 == 0 ? FenceStyle.Railing : FenceStyle.WallAndRail, new Vector3(e * w * 0.5f, 0f, s * d), new Vector3(e * 2.6f, 0f, s * d));
                    FenceRun(kit, variant % 2 == 0 ? FenceStyle.Railing : FenceStyle.WallAndRail, new Vector3(s * w, 0f, e * d * 0.5f), new Vector3(s * w, 0f, e * 2.6f));
                }
            Save(kit, "Park", Vector3.zero);
            TreePots(new Vector3(-w * 0.4f, 0f, -d * 0.4f), new Vector3(w * 0.4f, 0f, -d * 0.4f), new Vector3(-w * 0.4f, 0f, d * 0.4f), new Vector3(w * 0.4f, 0f, d * 0.4f),
                new Vector3(-w * 0.15f, 0f, d * 0.42f), new Vector3(w * 0.15f, 0f, -d * 0.42f));
        }

        /// <summary>Fenced playground: climbing tower, swings, slide, arch, seesaw, carousel, sandbox and benches (models, D-158).</summary>
        static void Playground(float w, float d)
        {
            var kit = new BuildingKit();
            kit.Box(Soil, new Vector3(0f, -0.3f, 0f), new Vector3(w, 0.32f, d)); // bare earth, the only one in the city (Owner, D-152)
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
            kit.Prop("play_tower", new Vector3(w * 0.5f - 6.2f, 0.02f, d * 0.5f - 5f));
            kit.Prop("play_swings", new Vector3(-w * 0.5f + 3.4f, 0.02f, d * 0.5f - 2.4f));
            kit.Prop("play_arch", new Vector3(-w * 0.5f + 2.6f, 0.02f, 0.6f), 90f);
            kit.Prop("play_slide", new Vector3(-w * 0.5f + 8.2f, 0.02f, d * 0.5f - 3.4f));
            kit.Prop("play_carousel", new Vector3(-w * 0.25f - 0.6f, 0.02f, -d * 0.2f));
            kit.Prop("play_seesaw", new Vector3(-0.2f, 0.02f, -d * 0.08f), 90f);
            kit.Prop("football", new Vector3(1.2f, 0.02f, -d * 0.3f), 40f);
            Vector3 sb = new Vector3(w * 0.25f, 0f, -d * 0.22f);
            kit.Box(M.Wood, sb + new Vector3(0f, 0f, -1.5f), new Vector3(3.2f, 0.3f, 0.15f));
            kit.Box(M.Wood, sb + new Vector3(0f, 0f, 1.5f), new Vector3(3.2f, 0.3f, 0.15f));
            kit.Box(M.Wood, sb + new Vector3(-1.6f, 0f, 0f), new Vector3(0.15f, 0.3f, 3.1f));
            kit.Box(M.Wood, sb + new Vector3(1.6f, 0f, 0f), new Vector3(0.15f, 0.3f, 3.1f));
            kit.Box(M.Plain("M_B_Sand", new Color(0.86f, 0.78f, 0.58f), 0.05f), sb, new Vector3(3.1f, 0.2f, 2.9f));
            Bench(kit, new Vector3(-w * 0.5f + 2f, 0f, -d * 0.5f + 1.2f), 0f);
            Bench(kit, new Vector3(w * 0.5f - 2f, 0f, -d * 0.5f + 1.2f), 0f);
            Bin(kit, new Vector3(2.2f, 0f, -d * 0.5f + 0.8f));
            SignPost(kit, new Vector3(-3.5f, 0f, -d * 0.5f - 0.6f), 0f, "PLAYGROUND");
            Save(kit, "Playground", Vector3.zero);
            Palms(new Vector3(-w * 0.5f - 1.5f, 0f, d * 0.5f), new Vector3(w * 0.5f + 1.5f, 0f, d * 0.5f));
        }

        /// <summary>Paved plaza: a sculpture fountain, planters with palms, a kiosk, benches, lamps and poster cases.</summary>
        static void Plaza(float w, float d, int variant)
        {
            var kit = new BuildingKit();
            kit.Box(M.FloorTile, new Vector3(0f, -0.3f, 0f), new Vector3(w, 0.33f, d));
            if (variant % 2 == 0) kit.Prop("fountain_tiered", new Vector3(0f, 0.03f, 0f));
            else
            {
                kit.Cylinder(M.Concrete, Vector3.zero, 3f, 0.5f, 28);
                kit.Cylinder(M.PoolWater, new Vector3(0f, 0.5f, 0f), 2.7f, 0.02f, 28);
                kit.Cylinder(Stone, new Vector3(0f, 0.4f, 0f), 0.8f, 0.45f, 24);
                kit.Prop(Bronze(variant + 1), Vector3.up * 0.85f, -20f);
            }
            var palms = new List<Vector3>();
            for (int q = 0; q < 4; q++)
            {
                float sx = q % 2 == 0 ? -1f : 1f, sz = q < 2 ? -1f : 1f;
                Vector3 p = new Vector3(sx * (w * 0.5f - 3f), 0f, sz * (d * 0.5f - 3f));
                kit.Box(M.Concrete, p, new Vector3(3f, 0.6f, 3f));
                kit.Box(Soil, p + Vector3.up * 0.55f, new Vector3(2.7f, 0.07f, 2.7f));
                Planted(kit, "bed_green", p + Vector3.up * 0.62f, 2.4f, 2.4f);
                palms.Add(p + Vector3.up * 0.6f);
                Bench(kit, new Vector3(sx * 5.5f, 0f, sz * 0.2f), sx < 0 ? 90f : -90f);
                Lamp(kit, new Vector3(sx * 4.2f, 0f, sz * 4.2f));
            }
            // street food: a cart, a stall and tables under parasols
            Vector3 k0 = new Vector3(0f, 0.03f, d * 0.5f - 3.5f);
            kit.Prop("food_cart", k0);
            kit.Prop("street_stall", k0 + new Vector3(4.8f, 0f, -0.4f), 12f);
            foreach (float x in new[] { -6.2f, 6.2f }) kit.Prop("patio_set", new Vector3(x, 0.03f, -d * 0.5f + 6.4f), x * 9f);
            Bin(kit, k0 + new Vector3(2.6f, 0f, -0.8f));
            kit.Prop("standing_chalkboard_01", k0 + new Vector3(-2.6f, 0f, -1.4f), 20f);
            kit.Prop("CoffeeCart_01", k0 + new Vector3(-4.2f, 0f, 0.4f), 0f);
            PosterCase(kit, new Vector3(-w * 0.5f + 1.2f, 0f, 0f), 90f, variant);
            PosterCase(kit, new Vector3(w * 0.5f - 1.2f, 0f, 0f), -90f, variant + 1);
            SignPost(kit, new Vector3(0f, 0f, -d * 0.5f + 0.6f), 0f, "PLAZA");
            Save(kit, "Plaza", Vector3.zero);
            Palms(palms.ToArray());
        }

        /// <summary>
        /// Some car park lots carry a ready made building instead (Owner, D-158): brick corner shops, a block of flats, a
        /// stone studio beside a family house. Their doors are shut; every building of ours stays open to the player.
        /// </summary>
        static bool ReadyMade(int variant)
        {
            var kit = new BuildingKit();
            switch (variant)
            {
                case 1:
                case 5:
                    foreach (float x in new[] { -7.2f, 7.2f }) kit.Prop("house_brooklyn", new Vector3(x, -0.05f, 0f));
                    break;
                case 3: kit.Prop("tower_flats", new Vector3(0f, -0.05f, 0f)); break;
                case 4:
                    kit.Prop("house_atelier", new Vector3(-7.6f, -1.28f, -3f));
                    kit.Prop("house_gabled", new Vector3(7.6f, -0.4f, -2f));
                    break;
                default: return false;
            }
            Save(kit, "ReadyMade", Vector3.zero);
            Forecourt(CityPlanner.LotSize(LotKind.Parking).x, CityPlanner.LotSize(LotKind.Parking).y);
            return true;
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
            foreach ((Vector3 a, Vector3 b) in new[] { (new Vector3(-w * 0.5f, 0f, -d * 0.5f), new Vector3(-w * 0.5f, 0f, d * 0.5f)), (new Vector3(w * 0.5f, 0f, d * 0.5f), new Vector3(w * 0.5f, 0f, -d * 0.5f)), (new Vector3(-w * 0.5f, 0f, d * 0.5f), new Vector3(w * 0.5f, 0f, d * 0.5f)) })
                FenceRun(kit, FenceStyle.Railing, a, b);
            Save(kit, "Parking", Vector3.zero);
        }

        /// <summary>Open air terrace on the sidewalk: tables, chairs and parasols in front of the door.</summary>
        static void Terrace(float w, float d)
        {
            var kit = new BuildingKit();
            kit.Box(M.Deck, new Vector3(0f, -0.05f, -d * 0.5f - 1.9f), new Vector3(w, 0.12f, 3.6f));
            for (float x = -w * 0.5f + 2f; x <= w * 0.5f - 1.9f; x += 3.4f)
            {
                var c = new Vector3(x, 0.07f, -d * 0.5f - 1.9f);
                kit.Prop("patio_set", c, 45f + x * 20f);
                Furniture.Clutter(kit, c + Vector3.up * 0.715f, 0.24f, 0.24f, 5, Furniture.Mess.Cafe, 0.05f);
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
                    for (int side = -1; side <= 1; side += 2) Sidewalk(kit, plan, index - 1, a, b, na * side, nb * side, side > 0, L, inner, outer);
                    if (i % 2 == 0 && CityPlanner.FromOtherStreet(plan, index - 1, Vector3.Lerp(a, b, 0.3f)) > inner + 3f)
                    {
                        Vector3 c0 = L(a) + Vector3.up * 0.04f, c1 = L(Vector3.Lerp(a, b, 0.6f)) + Vector3.up * 0.04f;
                        Vector3 h = na * 0.08f;
                        kit.Soft(() => kit.Quad(M.WhitePaint, c0 - h, c1 - h, c1 + h, c0 + h));
                    }
                    if (i % 3 == 0)
                    {
                        float side = (i / 3) % 2 == 0 ? 1f : -1f;
                        if (CityPlanner.FromOtherStreet(plan, index - 1, a + na * side * (outer - 0.6f)) < inner + 1.5f) continue;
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
                foreach (ScatterPlanner.StreetPlant plant in ScatterPlanner.Along(plan, index - 1)) PlantBed(kit, plant, L);
                Furnish(kit, path, index, L, outer, inner);
                Save(kit, "Sidewalks", Vector3.zero);
            }
            VehicleAssets.PlaceStreetCars(plan, city);
        }

        /// <summary>
        /// One 10 m stretch of raised sidewalk, in short pieces: left out where another street's carriageway passes and, so
        /// that two never lie in each other, where a street built before has its own sidewalk (D-157).
        /// </summary>
        static void Sidewalk(BuildingKit kit, WorldPlan plan, int street, Vector3 a, Vector3 b, Vector3 na, Vector3 nb, bool right, System.Func<Vector3, Vector3> L, float inner, float outer)
        {
            const int pieces = 8;
            Vector3 up = Vector3.up * 0.15f, down = Vector3.down * 0.6f;
            bool Free(Vector3 p) => CityPlanner.FromOtherStreet(plan, street, p) > inner + 0.1f && CityPlanner.FromOtherStreet(plan, street, p, onlyBefore: true) > outer;
            Vector3 On(float t, float across)
            {
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.Lerp(na, nb, t) * across;
                p.y = Mathf.Max(p.y, plan.Map.Sample(p.x, p.z) + 0.04f);
                return p;
            }
            void Face(Material m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3) // seen from the same side left and right of the street
            {
                if (right) kit.Quad(m, p0, p1, p2, p3);
                else kit.Quad(m, p1, p0, p3, p2);
            }
            bool quiet = Free(On(0f, inner)) && Free(On(0f, outer)) && Free(On(1f, inner)) && Free(On(1f, outer)) && Free(On(0.5f, inner)) && Free(On(0.5f, outer));
            if (quiet && CityPlanner.FromOtherStreet(plan, street, On(0.5f, outer)) > 30f) // no crossing near: one piece
            {
                Piece(0f, 1f, false, false);
                return;
            }
            var free = new bool[pieces];
            for (int k = 0; k < pieces; k++)
            {
                float m = (k + 0.5f) / pieces;
                free[k] = Free(On(m, inner + 0.3f)) && Free(On(m, (inner + outer) * 0.5f)) && Free(On(m, outer - 0.3f));
            }
            for (int k = 0; k < pieces; k++)
                if (free[k]) Piece(k / (float)pieces, (k + 1f) / pieces, k > 0 && !free[k - 1], k < pieces - 1 && !free[k + 1]);

            void Piece(float t0, float t1, bool startFace, bool endFace)
            {
                Vector3 ai = L(On(t0, inner)), ao = L(On(t0, outer)), bi = L(On(t1, inner)), bo = L(On(t1, outer));
                Face(M.Concrete, ai + up, bi + up, bo + up, ao + up);
                Face(M.WhitePaint, ai + down, bi + down, bi + up, ai + up);
                Face(M.Concrete, bo + down, ao + down, ao + up, bo + up); // the back, so nobody gets under the slab
                if (startFace) Face(M.WhitePaint, ao + down, ai + down, ai + up, ao + up);
                if (endFace) Face(M.WhitePaint, bi + down, bo + down, bo + up, bi + up);
            }
        }

        /// <summary>A kerbed soil pit round a street tree, or a long planter for bushes (D-152).</summary>
        static void PlantBed(BuildingKit kit, ScatterPlanner.StreetPlant plant, System.Func<Vector3, Vector3> L)
        {
            kit.Push(L(plant.Position), Mathf.Atan2(plant.Along.x, plant.Along.z) * Mathf.Rad2Deg); // local +z runs along the street
            float halfX = plant.Bush ? 0.4f : 0.65f, halfZ = plant.Bush ? 1.25f : 0.65f, tall = plant.Bush ? 0.42f : 0.07f, wall = plant.Bush ? 0.09f : 0.12f;
            foreach (float s in new[] { -1f, 1f })
            {
                kit.Box(M.Concrete, new Vector3(s * (halfX - wall * 0.5f), -0.1f, 0f), new Vector3(wall, tall + 0.1f, halfZ * 2f));
                kit.Box(M.Concrete, new Vector3(0f, -0.1f, s * (halfZ - wall * 0.5f)), new Vector3(halfX * 2f - wall * 2f, tall + 0.1f, wall));
            }
            kit.Box(Soil, new Vector3(0f, -0.05f, 0f), new Vector3((halfX - wall) * 2f, tall, (halfZ - wall) * 2f));
            kit.Pop();
        }

        /// <summary>A spot near p that leaves every way into a building free, sliding along the street (D-152).</summary>
        static Vector3 OffDoors(Vector3 p, Vector3 dir)
        {
            foreach (float t in new[] { 0f, 3f, -3f, 7f, -7f })
                if (!s_Plan.InFront(p.x + dir.x * t, p.z + dir.z * t)) return dir * t;
            return Vector3.zero;
        }

        /// <summary>
        /// Street furniture along one street (D-147): bins, benches, fire hydrants, a bus stop, billboards, and at each
        /// end a street name sign, a traffic light and a zebra crossing.
        /// </summary>
        static void Furnish(BuildingKit kit, List<Vector3> path, int index, System.Func<Vector3, Vector3> L, float outer, float inner)
        {
            string name = SignArt.Streets[(index - 1) % SignArt.Streets.Length];
            float Facing(Vector3 towards) => Mathf.Atan2(towards.x, towards.z) * Mathf.Rad2Deg + 180f; // a board's face (-z) looks along towards
            Vector3 up = Vector3.up * 0.15f;
            for (int i = 1; i < path.Count - 1; i++)
            {
                Vector3 a = path[i], n = Side(path, i);
                Vector3 dir = (path[i + 1] - path[i - 1]); dir.y = 0f; dir.Normalize();
                float side = i % 2 == 0 ? 1f : -1f;
                Vector3 free = OffDoors(a + n * side * outer, dir);
                if (CityPlanner.FromOtherStreet(s_Plan, index - 1, a + n * side * outer + free) < inner + 3.5f || CityPlanner.FromOtherStreet(s_Plan, index - 1, a - n * side * outer) < inner + 3.5f) continue; // keep the crossings open
                Vector3 edge = L(a + n * side * (outer - 0.6f)) + up + free;
                if (i % 4 == 2)
                {
                    Bin(kit, edge + dir * 1.5f);
                    for (int c = 0; c < 1 + i / 4 % 3; c++) // cans that missed the bin
                        Furniture.DroppedCan(kit, edge + dir * (0.9f - c * 0.35f) - n * side * (0.3f + c * 0.45f), i * 47f + c * 80f, index + i + c * 7);
                }
                if (i % 6 == 4) Bench(kit, L(a + n * side * (outer - 0.5f)) + up + free, Facing(-n * side)); // seat faces the street
                if (i % 5 == 1)
                {
                    Vector3 h = L(a - n * side * (inner + 0.5f)) + up;
                    kit.Prop("fire_hydrant", h, Facing(n * side));
                }
                if (i == path.Count / 2 && path.Count > 16) // bus stop: glass shelter, bench, poster and sign
                {
                    kit.Push(L(a + n * (outer - 1.2f)) + up + OffDoors(a + n * outer, dir), Facing(-n)); // open side to the street
                    kit.Prop("bus_stop", new Vector3(0f, 0f, 0.35f));
                    if (index % 2 == 0) kit.Prop("vending_machine", new Vector3(2.7f, 0f, 0.6f));
                    kit.Cylinder(M.DarkTrim, new Vector3(-2.4f, 0f, -0.3f), 0.05f, 2.6f, 6);
                    kit.Board(SignArt.SignMaterial, new Vector3(-2.4f, 2.4f, -0.36f), 1.6f, 0.2f, SignArt.Board("BUS STOP"));
                    kit.Pop();
                }
                if (i % 25 == 12) // billboard on two posts behind the sidewalk
                {
                    kit.Push(L(a + n * side * (outer + 0.6f)) + up + free, Facing(-n * side));
                    foreach (float x in new[] { -1f, 1f }) kit.Box(M.DarkTrim, new Vector3(x, 0f, 0.1f), new Vector3(0.18f, 3f, 0.18f));
                    kit.Box(M.DarkTrim, new Vector3(0f, 3f, 0.1f), new Vector3(2.8f, 5.2f, 0.25f));
                    kit.Board(SignArt.PosterMaterial, new Vector3(0f, 5.6f, -0.03f), 2.5f, 5f, SignArt.Poster(index + i, SignArt.Stained(index + i)));
                    kit.Pop();
                }
                if (i % 25 == 22) // landscape hoarding, high enough to walk under
                {
                    kit.Push(L(a + n * side * (outer + 0.9f)) + up + free, Facing(-n * side));
                    kit.Prop("billboard_big", Vector3.zero);
                    foreach (float x in new[] { -1.63f, 1.63f }) // two adverts fill the board
                    {
                        int print = NextPrint();
                        kit.Board(SignArt.WideMaterial, new Vector3(x, 6.265f, -0.45f), 3.24f, 2.06f, SignArt.Hoarding(print, SignArt.Stained(print)));
                    }
                    kit.Pop();
                }
                if (path.Count > 14 && i % 40 == 9) // banner across the street
                    StreetBanner(kit, L(a - n * (outer - 0.3f)) + up, L(a + n * (outer - 0.3f)) + up, NextPrint());
            }
            for (int end = 0; end < 2; end++) // street ends: name sign, traffic light, zebra crossing
            {
                int i = end == 0 ? 1 : path.Count - 2;
                Vector3 a = path[i], n = Side(path, i);
                if (CityPlanner.FromOtherStreet(s_Plan, index - 1, a + n * outer) < inner + 1f || CityPlanner.FromOtherStreet(s_Plan, index - 1, a - n * outer) < inner + 1f) continue;
                Vector3 dir = path[i + 1] - path[i - 1]; dir.y = 0f; dir.Normalize();
                Vector3 toward = end == 0 ? dir : -dir; // into the street
                float lamp = end == 0 ? -1f : 1f; // the side from which the arm of the traffic light reaches over the street
                kit.Push(L(a - n * lamp * (outer - 0.4f)) + up, Facing(-toward));
                kit.Cylinder(M.DarkTrim, Vector3.zero, 0.05f, 3f, 6);
                kit.Box(M.DarkTrim, new Vector3(0f, 2.55f, 0f), new Vector3(2.5f, 0.36f, 0.05f));
                kit.Board(SignArt.SignMaterial, new Vector3(0f, 2.73f, -0.03f), 2.4f, 0.3f, SignArt.Board(name));
                kit.Pop();
                kit.Push(L(a + n * lamp * (inner + 0.5f)) + up, Facing(-toward));
                kit.Prop("traffic_light", new Vector3(1.75f, 0f, 0f)); // the post stands at the left end of the model
                kit.Pop();
                // Painted on the slope of the street: laid level it stood up to 0.9 m over the road and nobody could cross (D-157).
                Vector3 next = path[end == 0 ? i + 1 : i - 1];
                float stretch = new Vector2(next.x - a.x, next.z - a.z).magnitude;
                Vector3 c0 = L(Vector3.Lerp(a, next, 1.4f / stretch)) + Vector3.up * 0.04f, c1 = L(Vector3.Lerp(a, next, 4.6f / stretch)) + Vector3.up * 0.04f;
                kit.Soft(() =>
                {
                    for (float t = -inner + 0.6f; t < inner - 0.3f; t += 1.1f)
                    {
                        Vector3 c = n * t, h = (end == 0 ? n : -n) * 0.28f;
                        kit.Quad(M.WhitePaint, c0 + c - h, c1 + c - h, c1 + c + h, c0 + c + h);
                    }
                });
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
                // The wall has 10 degree pieces, so an opening is wider than the tunnel or stairs behind it: close the rest. One
                // could look, and fall, out of the world there (Owner, D-158).
                float reach = Mathf.Asin((CityPlanner.k_TunnelWidth * 0.5f + 1f) / r) * Mathf.Rad2Deg;
                for (int o = 0; o < openings.Count; o++)
                {
                    bool steps = o == openings.Count - 1;
                    float inner = steps ? r - 0.5f : r - 1f, halfWidth = steps ? 2.5f : CityPlanner.k_TunnelWidth * 0.5f;
                    Vector3 right = Dir(openings[o] + 90f);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        float edge = 0f;
                        for (int i = 0; i < sides; i++)
                            if (Mathf.Abs(Mathf.DeltaAngle(openings[o], (i + 0.5f) * 360f / sides)) < reach)
                                for (int e = 0; e <= 1; e++) edge = Mathf.Max(edge, s * Mathf.DeltaAngle(openings[o], (i + e) * 360f / sides));
                        Vector3 corner = Dir(openings[o]) * inner + right * s * (halfWidth - 0.02f), wallEnd = Dir(openings[o] + s * edge) * r;
                        Both(hall, wall, corner, wallEnd, wallEnd + Vector3.up * hgt, corner + Vector3.up * hgt);
                    }
                    if (!steps) continue;
                    Vector3 l = Dir(openings[o]) * inner - right * halfWidth, m = Dir(openings[o]) * inner + right * halfWidth;
                    Both(hall, wall, l + Vector3.up * 3.6f, m + Vector3.up * 3.6f, m + Vector3.up * hgt, l + Vector3.up * hgt);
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
            // Paving round the opening: the terrain is cut in 2 m squares, so the cut is wider than the stairs (D-157).
            float apron = CityPlanner.k_ApronHalf, back = CityPlanner.k_ApronBack, front = CityPlanner.k_ApronFront, strip = apron - hw;
            foreach (float s in new[] { -1f, 1f }) kit.Box(M.Concrete, new Vector3(s * (hw + strip * 0.5f), -0.5f, (back - front) * 0.5f), new Vector3(strip, 0.54f, back + front), bottom: true);
            kit.Box(M.Concrete, new Vector3(0f, -0.5f, -front * 0.5f - 0.02f), new Vector3(hw * 2f, 0.54f, front - 0.04f), bottom: true);
            kit.Box(M.Concrete, new Vector3(0f, -0.2f, (7f + back) * 0.5f), new Vector3(hw * 2f, 0.24f, back - 7f), bottom: true);
            kit.Box(accent, pillar, new Vector3(0.5f, 4.2f, 0.5f));
            kit.Box(M.DarkTrim, pillar + new Vector3(0f, 4.2f, 0f), new Vector3(2.6f, 0.45f, 0.2f));
            kit.Board(SignArt.SignMaterial, pillar + new Vector3(0f, 4.42f, -0.11f), 2.4f, 0.3f, SignArt.Board("METRO"));
            kit.Push(pillar + new Vector3(0f, 0f, 0f), 180f);
            kit.Board(SignArt.SignMaterial, new Vector3(0f, 4.42f, -0.11f), 2.4f, 0.3f, SignArt.Board("METRO"));
            kit.Pop();
            kit.Pop();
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
                hall.Push(Dir(angle) * (r - 0.5f), angle); // clear of the curved wall
                hall.Box(M.DarkTrim, new Vector3(0f, 5.05f, 0.05f), new Vector3(5.8f, 0.8f, 0.1f));
                hall.Board(SignArt.SignMaterial, new Vector3(0f, 5.45f, -0.01f), 5.6f, 0.7f, SignArt.Board("TO " + DistrictMap.DisplayName(to)));
                hall.Box(M.YellowPaint, new Vector3(0f, 0.005f, -0.8f), new Vector3(CityPlanner.k_TunnelWidth, 0.012f, 0.35f));
                hall.Pop();
            }
            float stairs = st.EntranceYaw + 180f;
            hall.Push(Dir(stairs) * (r - 0.6f), stairs);
            hall.Board(SignArt.SignMaterial, new Vector3(0f, 5.3f, 0f), 3.2f, 0.4f, SignArt.Board("EXIT"));
            hall.Pop();
            // Ticket gates across the way to the stairs, machines either side.
            hall.Push(Dir(stairs) * (r - 6f), stairs);
            for (float x = -4.8f; x <= 4.81f; x += 1.2f) hall.Prop("ticket_gate", new Vector3(x, 0f, 0f));
            foreach (float x in new[] { -8.6f, 8.6f }) hall.Prop("vending_machine", new Vector3(x, 0f, 1.2f));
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
                        hall.Board(SignArt.SignMaterial, new Vector3(0f, 3.6f, -0.22f), 4.8f, 0.6f, SignArt.Board(name));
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
