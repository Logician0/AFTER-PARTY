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
            AssetDatabase.DeleteAsset(k_CityFolder);
            System.IO.Directory.CreateDirectory(k_CityFolder);
            var library = new Dictionary<(LotKind, int), GameObject>();
            foreach (LotKind kind in System.Enum.GetValues(typeof(LotKind)))
                for (int v = 0; v < k_Variants; v++) library[(kind, v)] = LibraryPrefab(kind, v);

            var root = new GameObject("City").transform;
            var districts = new Dictionary<District, Transform>();
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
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
                go.transform.SetPositionAndRotation(lot.Position, Quaternion.Euler(0f, lot.Yaw, 0f));
                if (lot.Drop > 0.15f)
                {
                    var plinth = new GameObject("Plinth", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
                    plinth.transform.SetParent(go.transform, false);
                    plinth.transform.localPosition = new Vector3(0f, -(lot.Drop + 0.6f) * 0.5f, 0f);
                    plinth.transform.localScale = new Vector3(lot.Size.x + 1f, lot.Drop + 0.6f, lot.Size.y + 1f);
                    plinth.GetComponent<MeshFilter>().sharedMesh = cube;
                    plinth.GetComponent<MeshRenderer>().sharedMaterial = M.Concrete;
                    GameObjectUtility.SetStaticEditorFlags(plinth, StaticEditorFlags.BatchingStatic);
                }
            }
            Streets(plan, root);
            Metro(plan, root);
            Debug.Log($"[LocationBuilder] city: {plan.City.Streets.Count} streets, {count} buildings, {plan.City.Stations.Count} metro stations, {plan.City.Tunnels.Count} tunnels");
            return count;
        }

        // ── Building library ─────────────────────────────────────────────────────

        static GameObject LibraryPrefab(LotKind kind, int variant)
        {
            string name = $"P_City_{kind}_{variant}";
            s_Location = new Location { Name = "CityLibrary", Size = CityPlanner.LotSize(kind) };
            s_Root = new GameObject(name).transform;
            s_Random = new System.Random(WorldBuilder.StableHash(name) ^ WorldBuilder.k_Seed);
            s_Count = (int)kind * 100 + variant * 20;
            Vector2 size = CityPlanner.LotSize(kind);
            float w = size.x, d = size.y;
            switch (kind)
            {
                case LotKind.Tower:
                {
                    int floors = 10 + variant * 3;
                    Building("Tower", Vector3.zero, 0f, w, d, F(variant % 2 == 0 ? M.DarkTrim : M.Concrete, floors, 3.4f, 2.4f, 2.1f, 2.7f, 0.35f, M.Steel, ribbon: true),
                        BuildingKit.Roof.Flat, M.RoofFlat);
                    var fins = new BuildingKit();
                    for (float x = -w * 0.5f; x <= w * 0.5f + 0.01f; x += w / 6f)
                        fins.Box(M.WhitePaint, new Vector3(x, 0f, -d * 0.5f - 0.25f), new Vector3(0.25f, floors * 3.4f, 0.5f));
                    fins.Box(M.Glass, new Vector3(0f, floors * 3.4f, 0f), new Vector3(w * 0.7f, 4f, d * 0.7f));
                    fins.Box(M.WhitePaint, new Vector3(0f, 0f, -d * 0.5f - 3f), new Vector3(w * 0.7f, 0.4f, 6f), bottom: true);
                    Save(fins, "Fins", Vector3.zero);
                    Rooftop(w, d, floors * 3.4f + 4f, solar: false);
                    Sign(new Vector3(0f, 4.4f, -d * 0.5f - 0.6f), w * 0.5f);
                    break;
                }
                case LotKind.Office:
                {
                    int floors = 5 + variant * 2;
                    Building("Office", Vector3.zero, 0f, w, d, F(Pick(M.Concrete, M.Stucco), floors, 3.6f, 3f, 2.6f, 2.4f, 0.4f, M.DarkTrim, ribbon: true, shopfront: true),
                        BuildingKit.Roof.Flat, M.RoofFlat);
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 2f), 0f, 10f, 4f, 4f, M.WhitePaint, M.Steel);
                    Sign(new Vector3(0f, 4.6f, -d * 0.5f - 0.2f), w * 0.5f);
                    Rooftop(w, d, floors * 3.6f, solar: true);
                    Landscape(w, d, 2);
                    break;
                }
                case LotKind.Hotel:
                {
                    int floors = 5 + variant;
                    Building("Hotel", Vector3.zero, 0f, w, d, F(Pick(M.Stucco, M.Plaster("Hotel", new Color(0.96f, 0.93f, 0.86f))), floors, 3.3f, 3.4f, 2.2f, 2.3f, 0.3f, M.DarkTrim, ribbon: true),
                        BuildingKit.Roof.Flat, M.RoofFlat);
                    Balconies(w, d, floors, 3.3f);
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 2.5f), 0f, 12f, 5f, 4.2f, M.Deck, M.Steel);
                    Sign(new Vector3(0f, floors * 3.3f + 0.6f, -d * 0.5f - 0.2f), w * 0.4f);
                    Rooftop(w, d, floors * 3.3f, solar: true);
                    Landscape(w, d, 4);
                    break;
                }
                case LotKind.MidRise:
                case LotKind.Apartment:
                {
                    int floors = kind == LotKind.MidRise ? 4 + variant : 3 + variant % 3;
                    Building(kind.ToString(), Vector3.zero, 0f, w, d, F(Pastel(), floors, 3.1f, 3.2f, 1.8f, 2f, 0.6f, M.DarkTrim, ribbon: variant % 2 == 1),
                        BuildingKit.Roof.Flat, M.RoofFlat);
                    Balconies(w, d, floors, 3.1f);
                    Rooftop(w, d, floors * 3.1f, solar: variant % 2 == 0);
                    Landscape(w, d, 2);
                    break;
                }
                case LotKind.Shophouse:
                {
                    int floors = 2 + variant % 2;
                    Building("Shophouse", Vector3.zero, 0f, w, d, F(Pastel(), floors, 3.6f, 3.4f, 1.6f, 1.9f, 0.8f, M.DarkTrim, shopfront: true),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Shop);
                    Canopy(new Vector3(0f, 0f, -d * 0.5f - 1.3f), 0f, w * 0.9f, 2.4f, 3f, M.Awning, M.Steel);
                    Sign(new Vector3(0f, 3.3f, -d * 0.5f - 0.15f), w * 0.6f);
                    Balconies(w, d, floors, 3.6f);
                    Rooftop(w, d, floors * 3.6f, solar: false);
                    break;
                }
                case LotKind.Restaurant:
                {
                    int floors = 1 + variant % 2;
                    Building("Restaurant", Vector3.zero, 0f, w, d, F(Pastel(), floors, 3.8f, 3.6f, 2.4f, 2.4f, 0.5f, M.DarkTrim, shopfront: true),
                        BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Bar);
                    Sign(new Vector3(0f, 3.5f, -d * 0.5f - 0.15f), w * 0.6f);
                    Terrace(w, d);
                    Rooftop(w, d, floors * 3.8f, solar: false);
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
                default: // Warehouse
                {
                    Building("Warehouse", Vector3.zero, 0f, w, d, F(Pick(M.Corrugated, M.RustyIron), 1, 8f, 6f, 3.5f, 1.2f, 5.5f, M.DarkTrim),
                        BuildingKit.Roof.Gable, M.Corrugated, 0.2f);
                    var yard = new BuildingKit();
                    for (int i = 0; i < 3; i++) yard.Box(Pick(M.RedPaint, M.YellowPaint, M.Steel), new Vector3(w * 0.5f + 1.8f, i * 1.3f, -d * 0.25f + i * 0.2f), new Vector3(2.4f, 1.3f, 6f));
                    Save(yard, "Containers", Vector3.zero);
                    Sign(new Vector3(0f, 6.5f, -d * 0.5f - 0.15f), w * 0.4f);
                    break;
                }
            }
            // City blocks stay out of the GPU light bake (829 furnished buildings overflow it); they use real-time light.
            foreach (Transform t in s_Root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, GameObjectUtility.GetStaticEditorFlags(t.gameObject) & ~StaticEditorFlags.ContributeGI);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(s_Root.gameObject, $"{k_CityFolder}/{name}.prefab");
            Object.DestroyImmediate(s_Root.gameObject);
            return prefab;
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
                    }
                }
                Save(kit, "Sidewalks", Vector3.zero, 0f, collider: false);
            }
            VehicleAssets.PlaceStreetCars(plan, city);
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
                foreach (MetroTunnel t in plan.City.Tunnels)
                {
                    if (t.From == k) openings.Add(Heading(t.Path[0] - centre));
                    if (t.To == k) openings.Add(Heading(t.Path[t.Path.Count - 1] - centre));
                }
                openings.Add(st.EntranceYaw + 180f);
                float r = CityPlanner.k_HallRadius, hgt = CityPlanner.k_HallHeight;
                var hall = new BuildingKit();
                const int sides = 36;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * 360f / sides, a1 = (i + 1) * 360f / sides;
                    Vector3 p0 = Dir(a0) * r, p1 = Dir(a1) * r;
                    Both(hall, floor, Vector3.zero, p0, p1, p1);
                    Both(hall, wall, Vector3.up * hgt, p1 + Vector3.up * hgt, p0 + Vector3.up * hgt, p0 + Vector3.up * hgt);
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
                    hall.Box(M.Wood, Dir(i * 45f) * 12.5f, new Vector3(1.6f, 0.45f, 0.5f));
                }
                hall.Cylinder(light, Vector3.up * (hgt - 0.12f), 6f, 0.1f, 32, 6f, cap: true);
                hall.Box(accent, Vector3.up * 3.2f, new Vector3(0.3f, 2.2f, 1.6f)); // central map pillar
                hall.SolidMesh = true;
                Save(hall, "Hall", Vector3.zero);
                foreach (float x in new[] { -6f, 6f })
                {
                    var lamp = new GameObject("Light").AddComponent<Light>();
                    lamp.transform.SetParent(s_Root, false);
                    lamp.transform.localPosition = new Vector3(x, hgt - 1f, 0f);
                    lamp.type = LightType.Point;
                    lamp.range = 22f;
                    lamp.intensity = 2.5f;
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
            // Street level: glass balustrades, a canopy over the opening and a blue M pillar.
            foreach (float s in new[] { -1f, 1f })
                kit.Box(M.Glass, top + side * s * (hw + 0.1f) + dir * 3.5f, new Vector3(0.05f, 1.1f, 0.05f) + Abs(dir) * 7f);
            kit.Box(M.Glass, top + dir * 3.5f + Vector3.up * 3.4f, new Vector3(0.05f, 0.08f, 0.05f) + Abs(dir) * 7.6f + Abs(side) * (hw * 2f + 1f));
            Vector3 pillar = top - side * (hw + 1.2f) - dir * 0.5f;
            kit.Box(accent, pillar, new Vector3(0.5f, 4.2f, 0.5f));
            kit.Box(M.WhitePaint, pillar + Vector3.up * 3.3f, new Vector3(0.9f, 0.9f, 0.9f));
            kit.SolidMesh = true;
            Save(kit, "Entrance", Vector3.zero);
        }

        static float Heading(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        static Vector3 Dir(float degrees) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad));

        /// <summary>A quad seen from both sides.</summary>
        static void Both(BuildingKit kit, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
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
