using System.Collections.Generic;
using Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>
    /// The central leisure land (Owner, D-152): Monument Park with its lake, the golf course, and the waterfall terrace.
    /// </summary>
    public static partial class LocationBuilder
    {
        /// <summary>Paved walks and building plots of Monument Park in pad local metres (x, z).</summary>
        sealed class ParkLayout
        {
            public WorldPlan Plan;
            public readonly List<(Vector2 at, Vector2 inward)> Gates = new List<(Vector2, Vector2)>();
            public readonly List<(Vector2 a, Vector2 b, float half)> Walks = new List<(Vector2, Vector2, float)>();
            public readonly List<Rect> Plots = new List<Rect>();

            /// <summary>True on grass, at least margin metres from walks, plots, the lake walk and the fence.</summary>
            public bool Lawn(Vector2 p, float margin)
            {
                Vector2 half = ParkPlan.k_Size * 0.5f;
                float inset = ParkPlan.k_FenceInset + margin * 0.5f;
                if (Mathf.Abs(p.x) > half.x - inset || Mathf.Abs(p.y) > half.y - inset) return false;
                if (ParkPlan.FromWater(p.x, p.y) < ParkPlan.k_Curb + ParkPlan.k_Promenade + margin) return false;
                foreach ((Vector2 a, Vector2 b, float w) in Walks) if (Geometry.DistanceToSegment(p, a, b, out _) < w + margin) return false;
                foreach (Rect r in Plots) if (p.x > r.xMin - margin && p.x < r.xMax + margin && p.y > r.yMin - margin && p.y < r.yMax + margin) return false;
                return true;
            }
        }

        static ParkLayout s_Park;

        internal static bool ParkLawn(WorldPlan plan, Vector2 local) => Layout(plan).Lawn(local, 0.5f);

        /// <summary>Where the island's roads meet a pad: points on its edge and the way in.</summary>
        static List<(Vector2 at, Vector2 inward)> RoadGates(WorldPlan plan, Location l)
        {
            var gates = new List<(Vector2, Vector2)>();
            Vector2 half = l.Size * 0.5f;
            foreach (List<Vector3> road in plan.Roads)
                foreach (Vector3 end in new[] { road[0], road[road.Count - 1] })
                {
                    var p = new Vector2(end.x - l.Position.x, end.z - l.Position.z);
                    if (Mathf.Abs(p.x) > half.x + 9f || Mathf.Abs(p.y) > half.y + 9f) continue;
                    bool side = Mathf.Abs(p.x) / half.x > Mathf.Abs(p.y) / half.y;
                    Vector2 inward = side ? new Vector2(-Mathf.Sign(p.x), 0f) : new Vector2(0f, -Mathf.Sign(p.y));
                    Vector2 at = side ? new Vector2(Mathf.Sign(p.x) * half.x, Mathf.Clamp(p.y, -half.y, half.y)) : new Vector2(Mathf.Clamp(p.x, -half.x, half.x), Mathf.Sign(p.y) * half.y);
                    if (!gates.Exists(g => Vector2.Distance(g.Item1, at) < 12f)) gates.Add((at, inward));
                }
            return gates;
        }

        static ParkLayout Layout(WorldPlan plan)
        {
            if (s_Park != null && s_Park.Plan == plan) return s_Park;
            var layout = new ParkLayout { Plan = plan };
            Vector2 half = ParkPlan.k_Size * 0.5f;
            foreach ((Vector2 at, Vector2 inward) in RoadGates(plan, plan.Find(WorldPlan.k_Park)))
            {
                var along = new Vector2(inward.y, -inward.x);
                // Keep the gate clear of the corners.
                Vector2 gate = at + along * 0f;
                if (inward.x != 0f) gate.y = Mathf.Clamp(gate.y, -half.y + 34f, half.y - 34f);
                else gate.x = Mathf.Clamp(gate.x, -half.x + 62f, half.x - 62f);
                layout.Gates.Add((gate, inward));
                Vector2 court = gate + inward * 24f;
                layout.Walks.Add((gate - inward * 2f, court, 13f));  // entrance forecourt
                layout.Walks.Add((court, ToLake(court), 3.5f));      // avenue to the lake
            }
            float x = half.x - 14f, z = half.y - 14f;                // jogging loop
            layout.Walks.Add((new Vector2(-x, -z), new Vector2(x, -z), 1.5f));
            layout.Walks.Add((new Vector2(x, -z), new Vector2(x, z), 1.5f));
            layout.Walks.Add((new Vector2(x, z), new Vector2(-x, z), 1.5f));
            layout.Walks.Add((new Vector2(-x, z), new Vector2(-x, -z), 1.5f));
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f }) // corner buildings, doors towards the lake
                {
                    layout.Plots.Add(new Rect(sx * 106f - 13f, sz > 0f ? 68f : -87f, 26f, 19f));
                    var door = new Vector2(sx * 106f + sz * -0.8f, sz * 68f);
                    layout.Walks.Add((door, ToLake(door), 1.8f));
                }
                layout.Plots.Add(new Rect(sx * 116f - 7f, -7f, 14f, 14f)); // pavilions
                layout.Walks.Add((new Vector2(sx * 109f, 0f), ToLake(new Vector2(sx * 109f, 0f)), 1.8f));
                layout.Walks.Add((new Vector2(sx * 123f, 0f), new Vector2(sx * x, 0f), 1.5f));
            }
            return s_Park = layout;
        }

        /// <summary>The point of the lake promenade on the way from a point to the lake centre.</summary>
        static Vector2 ToLake(Vector2 from)
        {
            Vector3 p = ParkPlan.Around(Mathf.Atan2(from.y, from.x), ParkPlan.k_Curb + ParkPlan.k_Promenade * 0.5f);
            return new Vector2(p.x, p.z);
        }

        static Material Pavers => M.Textured("M_B_ParkPavers", "city_paving", new Color(1.08f, 1f, 0.88f), 4f, 0.15f);
        static Material Stone => M.Textured("M_B_ParkStone", "concrete_wall_008", new Color(0.95f, 0.92f, 0.86f), 3f, 0.2f);
        static Material Gold => M.Plain("M_B_Gold", new Color(0.95f, 0.72f, 0.28f), 0.75f, 0.9f);
        static Material Flower(int i) => M.Fabric(new[] { new Color(0.85f, 0.2f, 0.3f), new Color(0.95f, 0.8f, 0.2f), new Color(0.6f, 0.3f, 0.8f), new Color(0.95f, 0.5f, 0.2f) }[i % 4]);

        /// <summary>Yaw that turns a piece's front (-z) towards a direction.</summary>
        static float Face(Vector3 towards) => Mathf.Atan2(towards.x, towards.z) * Mathf.Rad2Deg + 180f;

        static Vector3 V(Vector2 p, float y = 0f) => new Vector3(p.x, y, p.y);

        static void MonumentPark()
        {
            ParkLayout layout = Layout(s_Plan);
            Walks(layout);
            Lake();
            Monument();
            foreach ((Vector2 at, Vector2 inward) in layout.Gates) SecurityEntrance(at, inward);
            ParkFence(layout);
            ParkBuildings();
            ParkFurniture(layout);
            ParkTrees(layout);
            Debug.Log($"[LocationBuilder] Monument Park: {layout.Gates.Count} security entrances");
        }

        /// <summary>Paved avenues and paths with stone kerbs, laid a few centimetres over the lawn.</summary>
        static void Walks(ParkLayout layout)
        {
            var kit = new BuildingKit();
            float y = 0.03f;
            foreach ((Vector2 a, Vector2 b, float half) in layout.Walks)
            {
                Vector2 d = (b - a).normalized, n = new Vector2(d.y, -d.x) * half;
                float length = Vector2.Distance(a, b);
                kit.Push(V(a, y), Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);
                kit.Quad(Pavers, new Vector3(-half, 0f, -half * 0.3f), new Vector3(half, 0f, -half * 0.3f), new Vector3(half, 0f, length), new Vector3(-half, 0f, length));
                kit.Pop();
                y += 0.002f; // crossing walks must not flicker
            }
            Save(kit, "Walks", Vector3.zero, 0f, collider: false);
        }

        static void Lake()
        {
            const int sides = 96;
            float Angle(int k) => k / (float)sides * Mathf.PI * 2f;
            // The water itself.
            var vertices = new List<Vector3> { new Vector3(0f, ParkPlan.k_WaterLevel, 0f) };
            var uvs = new List<Vector2> { Vector2.zero };
            var triangles = new List<int>();
            for (int k = 0; k < sides; k++)
            {
                Vector3 p = ParkPlan.Around(Angle(k), 0.3f);
                vertices.Add(new Vector3(p.x, ParkPlan.k_WaterLevel, p.z));
                uvs.Add(new Vector2(p.x, p.z) / 100f);
                triangles.AddRange(new[] { 0, 1 + (k + 1) % sides, 1 + k });
            }
            var mesh = new Mesh { name = "Lake", vertices = vertices.ToArray(), uv = uvs.ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            const string path = "Assets/_Game/Data/World/Water/Lake.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var water = new GameObject("Lake Water", typeof(MeshFilter), typeof(MeshRenderer));
            water.transform.SetParent(s_Root, false);
            water.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = water.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = WorldBuilder.WaterMaterial("Assets/_Game/Data/World/Water/M_Lake.mat", null, new Color(0.14f, 0.4f, 0.42f, 0.82f), WorldBuilder.WaterNormal(), 34f);
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            var kit = new BuildingKit();
            for (int k = 0; k < sides; k++)
            {
                float a = Angle(k + 1), b = Angle(k); // this way round the walk faces up and the wall faces the water
                Vector3 a0 = ParkPlan.Around(a, 0f), b0 = ParkPlan.Around(b, 0f), a1 = ParkPlan.Around(a, ParkPlan.k_Curb), b1 = ParkPlan.Around(b, ParkPlan.k_Curb);
                Vector3 a2 = ParkPlan.Around(a, ParkPlan.k_Curb + ParkPlan.k_Promenade), b2 = ParkPlan.Around(b, ParkPlan.k_Curb + ParkPlan.k_Promenade);
                Vector3 low = Vector3.down * 1.6f, top = Vector3.up * 0.2f, deck = Vector3.up * 0.055f;
                kit.Quad(Stone, a0 + low, b0 + low, b0 + top, a0 + top);     // wall down into the water
                kit.Quad(Stone, a0 + top, b0 + top, b1 + top, a1 + top);     // flat edge to sit on
                kit.Quad(Stone, b1 + deck, a1 + deck, a1 + top, b1 + top);
                kit.Quad(Pavers, a1 + deck, b1 + deck, b2 + deck, a2 + deck);
                kit.Quad(Stone, b2 - deck, a2 - deck, a2 + deck, b2 + deck); // outer edge
                // Railing on the edge, open at the two bridges and the two jetties.
                float mid = (a + b) * 0.5f;
                if (Opening(mid)) continue;
                Vector3 ra = ParkPlan.Around(a, 0.4f) + top, rb = ParkPlan.Around(b, 0.4f) + top;
                foreach (float y in new[] { 0.35f, 0.65f, 0.95f }) Ribbon(kit, M.Steel, ra, rb, y, y + 0.045f, 0.022f);
                kit.Box(M.DarkTrim, ra, new Vector3(0.08f, 1.02f, 0.08f));
                kit.Box(M.DarkTrim, rb, new Vector3(0.08f, 1.02f, 0.08f));
                kit.Quad(M.Glass, ra + Vector3.up * 0.1f, rb + Vector3.up * 0.1f, rb + Vector3.up * 0.9f, ra + Vector3.up * 0.9f);
            }
            Save(kit, "LakeWalk", Vector3.zero);

            foreach (int side in new[] { -1, 1 }) // boat jetties east and west, with steps into the water beside them
            {
                float a = side > 0 ? 0f : Mathf.PI;
                Vector3 edge = ParkPlan.Around(a, 0f);
                var jetty = new BuildingKit();
                jetty.Push(edge, side > 0 ? -90f : 90f); // local +z runs out over the water
                jetty.Box(M.Deck, new Vector3(1.1f, 0.06f, 8f), new Vector3(2.2f, 0.14f, 17f), bottom: true);
                for (float z = 2f; z < 17f; z += 4f) foreach (float x in new[] { 0.1f, 2.1f }) jetty.Cylinder(M.Wood, new Vector3(x, -1.6f, z), 0.12f, 2.3f, 8);
                for (int i = 0; i < 5; i++) jetty.Box(Stone, new Vector3(-1.3f, -1.7f, 0.2f + i * 0.4f), new Vector3(2f, 1.7f - i * 0.27f, 0.42f));
                for (int i = 0; i < 3; i++) // pedal boats
                {
                    jetty.Push(new Vector3(3.6f, ParkPlan.k_WaterLevel - 0.15f, 4f + i * 4.4f), 4f * i);
                    Material hull = i == 0 ? M.RedPaint : i == 1 ? M.YellowPaint : M.Plain("M_B_PlayBlue", new Color(0.15f, 0.4f, 0.8f), 0.4f);
                    jetty.Box(hull, Vector3.zero, new Vector3(1.6f, 0.45f, 3f));
                    jetty.Box(M.WhitePaint, new Vector3(0f, 0.45f, 0.3f), new Vector3(1.4f, 0.12f, 0.6f));
                    jetty.Box(M.WhitePaint, new Vector3(0f, 0.5f, 0.65f), new Vector3(1.4f, 0.6f, 0.1f));
                    foreach (float x in new[] { -0.7f, 0.7f }) foreach (float z in new[] { -0.7f, 0.9f }) jetty.Cylinder(M.Steel, new Vector3(x, 0.45f, z), 0.025f, 1.4f, 6);
                    jetty.Box(M.WhiteCanvas, new Vector3(0f, 1.85f, 0.1f), new Vector3(1.6f, 0.06f, 1.9f), bottom: true);
                    jetty.Pop();
                }
                SignPost(jetty, new Vector3(-1.6f, 0.06f, -2.2f), 0f, side > 0 ? "BOAT RIDES" : "NO SWIMMING");
                jetty.Pop();
                Save(jetty, "Jetty", Vector3.zero);
            }
            foreach (float x in new[] { -42f, 42f }) WaterfallBuilder.Fountain(s_Root, new Vector3(x, ParkPlan.k_WaterLevel, 0f), 7f);
        }

        /// <summary>Openings in the lake railing: the north and south bridges and the east and west jetties.</summary>
        static bool Opening(float angle)
        {
            Vector3 p = ParkPlan.Around(angle, 0f);
            return Mathf.Abs(p.x) < 2.6f || Mathf.Abs(p.z) < 3f;
        }

        /// <summary>The monument: an obelisk in a ring of columns on a stone island, reached by two arched bridges.</summary>
        static void Monument()
        {
            float r = ParkPlan.k_IslandRadius;
            var kit = new BuildingKit();
            kit.Lathe(Stone, new Vector3(0f, -1.7f, 0f), new[] { new Vector2(r + 0.5f, 0f), new Vector2(r, 1.75f), new Vector2(r, 1.95f) }, 48);
            kit.Disc(Pavers, new Vector3(0f, 0.262f, 0f), r - 0.6f, 0f, 48);
            for (int i = 0; i < 4; i++) kit.Cylinder(Stone, new Vector3(0f, 0.25f, 0f), 5.2f - i * 0.5f, 0.18f * (i + 1), 32);
            kit.Box(M.DarkConcrete, new Vector3(0f, 0.97f, 0f), new Vector3(4.2f, 2.2f, 4.2f));
            kit.Box(Stone, new Vector3(0f, 3.17f, 0f), new Vector3(4.6f, 0.3f, 4.6f));
            kit.Push(Vector3.zero, 45f);
            kit.Lathe(Stone, new Vector3(0f, 3.47f, 0f), new[] { new Vector2(2.1f, 0f), new Vector2(1.25f, 15f) }, 4, false);
            kit.Lathe(Gold, new Vector3(0f, 18.47f, 0f), new[] { new Vector2(1.25f, 0f), new Vector2(0f, 2f) }, 4);
            kit.Pop();
            for (int i = 0; i < 4; i++) // lettered plaques with a gold frame on all four faces
            {
                kit.Push(Vector3.zero, i * 90f);
                kit.Box(Gold, new Vector3(0f, 1.75f, -2.12f), new Vector3(3.5f, 0.62f, 0.06f));
                kit.Board(SignArt.SignMaterial, new Vector3(0f, 2.06f, -2.17f), 3.3f, 0.41f, SignArt.Board("ISLAND MONUMENT"));
                foreach (float y in new[] { 7.5f, 11.5f }) kit.Box(Gold, new Vector3(0f, y, -1.6f + (y - 3.47f) * 0.04f), new Vector3(2.2f - (y - 3.47f) * 0.08f, 0.18f, 0.2f));
                kit.Pop();
            }
            const int columns = 12;
            const float ring = 10.6f;
            for (int i = 0; i < columns; i++)
            {
                float a = (i + 0.5f) / columns * Mathf.PI * 2f; // the gaps face the bridges
                var at = new Vector3(Mathf.Cos(a) * ring, 0.25f, Mathf.Sin(a) * ring);
                kit.Box(Stone, at, new Vector3(1.3f, 0.4f, 1.3f));
                kit.Lathe(Stone, at + Vector3.up * 0.4f, new[] { new Vector2(0.48f, 0f), new Vector2(0.4f, 5.4f), new Vector2(0.62f, 5.9f) }, 14);
            }
            kit.Lathe(Stone, new Vector3(0f, 6.5f, 0f), new[] { new Vector2(ring - 0.7f, 0f), new Vector2(ring + 0.7f, 0f), new Vector2(ring + 0.8f, 0.8f), new Vector2(ring - 0.7f, 0.8f), new Vector2(ring - 0.7f, 0f) }, 48, false);
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                kit.Push(d * 7.8f + Vector3.up * 0.25f, Face(-d));
                kit.Box(Stone, Vector3.zero, new Vector3(3.2f, 0.45f, 1.1f));
                kit.Box(Flower(i), new Vector3(0f, 0.45f, 0f), new Vector3(2.9f, 0.22f, 0.85f));
                kit.Pop();
                foreach (float o in new[] { -0.42f, 0.42f })
                {
                    float b = a + o;
                    var e = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                    Bench(kit, e * 13.2f + Vector3.up * 0.25f, Face(-e));
                }
                Lamp(kit, d * 13.4f + Vector3.up * 0.25f);
            }
            // Rail round the island, open at the bridges.
            for (int k = 0; k < 48; k++)
            {
                float a = k / 48f * Mathf.PI * 2f, b = (k + 1) / 48f * Mathf.PI * 2f;
                Vector3 pa = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r - 0.25f) + Vector3.up * 0.25f, pb = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * (r - 0.25f) + Vector3.up * 0.25f;
                if (Mathf.Abs((pa.x + pb.x) * 0.5f) < 2.4f) continue;
                foreach (float y in new[] { 0.35f, 0.65f, 0.95f }) Ribbon(kit, M.Steel, pa, pb, y, y + 0.045f, 0.022f);
                kit.Box(M.DarkTrim, pa, new Vector3(0.08f, 1.02f, 0.08f));
            }
            Save(kit, "Monument", Vector3.zero);

            foreach (float side in new[] { -1f, 1f })
            {
                var bridge = new BuildingKit();
                float from = ParkPlan.LakeRadius(side * Mathf.PI * 0.5f) + 0.7f, to = r - 0.8f;
                const int steps = 14;
                Vector3 At(int i)
                {
                    float t = i / (float)steps;
                    return new Vector3(0f, 0.2f + 0.06f * t + 1.5f * Mathf.Sin(t * Mathf.PI), side * Mathf.Lerp(from, to, t));
                }
                for (int i = 0; i < steps; i++)
                {
                    Vector3 a = At(i), b = At(i + 1);
                    Ribbon(bridge, M.Deck, a, b, -0.28f, 0.02f, 1.9f);
                    foreach (float x in new[] { -1.8f, 1.8f })
                    {
                        Vector3 o = Vector3.right * x;
                        Ribbon(bridge, M.WhitePaint, a + o, b + o, -0.5f, 0.1f, 0.12f);
                        foreach (float y in new[] { 0.5f, 1f }) Ribbon(bridge, M.WhitePaint, a + o, b + o, y, y + 0.08f, 0.04f);
                        bridge.Box(M.WhitePaint, a + o, new Vector3(0.1f, 1.08f, 0.1f));
                    }
                }
                foreach (int i in new[] { 4, 10 }) foreach (float x in new[] { -1.4f, 1.4f })
                {
                    Vector3 foot = At(i);
                    bridge.Box(Stone, new Vector3(x, -1.7f, foot.z), new Vector3(0.5f, foot.y + 1.45f, 0.7f));
                }
                Save(bridge, "Bridge", Vector3.zero);
            }
        }

        /// <summary>
        /// Guarded park gate: a name arch over a car lane with a raised barrier, walk-through scanners with a bag table on
        /// both sides, two guard booths, cameras, rules and opening hours.
        /// </summary>
        static void SecurityEntrance(Vector2 at, Vector2 inward)
        {
            Vector3 origin = V(at + inward * ParkPlan.k_FenceInset);
            float yaw = Mathf.Atan2(inward.x, inward.y) * Mathf.Rad2Deg; // local -z faces the visitors outside
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            var kit = new BuildingKit();
            Material blue = M.Plain("M_B_Security", new Color(0.08f, 0.16f, 0.34f), 0.4f);
            foreach (float x in new[] { -13.5f, 13.5f })
            {
                kit.Box(Stone, new Vector3(x, -0.4f, 0f), new Vector3(1.6f, 8f, 1.6f));
                kit.Box(Gold, new Vector3(x, 7.6f, 0f), new Vector3(1.9f, 0.3f, 1.9f));
                kit.Dome(Gold, new Vector3(x, 7.9f, 0f), 0.7f, 0.9f, 16);
            }
            kit.Box(Stone, new Vector3(0f, 5.6f, 0f), new Vector3(26f, 1.9f, 0.9f), bottom: true);
            foreach (float face in new[] { 0f, 180f })
            {
                kit.Push(Vector3.zero, face);
                kit.Board(SignArt.SignMaterial, new Vector3(0f, 6.55f, -0.47f), 11.2f, 1.4f, SignArt.Board("MONUMENT PARK"));
                kit.Pop();
            }
            // Car lane: raised arm, stop line, bollards to the walks.
            kit.Box(M.Steel, new Vector3(-3.9f, 0f, 0f), new Vector3(0.45f, 1.15f, 0.45f));
            kit.PushTurned(new Vector3(-3.9f, 1.1f, 0f), Quaternion.Euler(0f, 0f, 72f));
            for (int i = 0; i < 8; i++) kit.Box(i % 2 == 0 ? M.RedPaint : M.WhitePaint, new Vector3(0.45f + i * 0.85f, -0.06f, 0f), new Vector3(0.85f, 0.14f, 0.08f), bottom: true);
            kit.Pop();
            kit.Box(M.WhitePaint, new Vector3(0f, 0.05f, -4f), new Vector3(7f, 0.012f, 0.4f));
            foreach (float x in new[] { -4.5f, 4.5f })
                for (float z = -6f; z <= 6.1f; z += 2f)
                {
                    if (Mathf.Abs(z) < 0.5f && x < 0f) continue;
                    kit.Cylinder(M.DarkTrim, new Vector3(x, 0f, z), 0.11f, 0.9f, 10);
                    kit.Cylinder(M.YellowPaint, new Vector3(x, 0.7f, z), 0.115f, 0.1f, 10);
                }
            foreach (float s in new[] { -1f, 1f })
            {
                // Scanner arch and the bag belt beside it.
                var lane = new Vector3(s * 6.3f, 0.04f, 0f);
                foreach (float x in new[] { -0.55f, 0.55f }) kit.Box(blue, lane + new Vector3(x, 0f, 0f), new Vector3(0.16f, 2.25f, 0.6f));
                kit.Box(blue, lane + new Vector3(0f, 2.25f, 0f), new Vector3(1.26f, 0.3f, 0.6f), bottom: true);
                kit.Box(Emissive("M_B_LightGreenOn", new Color(0.1f, 1f, 0.3f), 2f), lane + new Vector3(0f, 2.35f, -0.31f), new Vector3(0.5f, 0.08f, 0.02f));
                Vector3 belt = new Vector3(s * 8.2f, 0.04f, 0f);
                kit.Box(M.Steel, belt, new Vector3(0.9f, 0.75f, 4.2f));
                kit.Box(M.DarkTrim, belt + Vector3.up * 0.75f, new Vector3(0.75f, 0.04f, 4.2f));
                kit.Box(blue, belt + Vector3.up * 0.79f, new Vector3(1f, 0.85f, 1.5f));
                for (int i = 0; i < 2; i++) kit.Box(i == 0 ? M.Plain("M_B_PlayBlue", new Color(0.15f, 0.4f, 0.8f), 0.4f) : M.Cardboard, belt + new Vector3(0f, 0.79f, -1.4f + i * 3f), new Vector3(0.45f, 0.22f, 0.6f)); // trays and a bag
                // Rope queue in front of the scanner.
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = new Vector3(s * 5.3f, 0.04f, -2.2f - i * 1.7f);
                    foreach (float x in new[] { 0f, s * 2f })
                    {
                        kit.Cylinder(Gold, p + new Vector3(x, 0f, 0f), 0.16f, 0.04f, 12);
                        kit.Cylinder(Gold, p + new Vector3(x, 0f, 0f), 0.025f, 1f, 8);
                        if (i < 3) Ribbon(kit, M.RedPaint, p + new Vector3(x, 0f, 0f), p + new Vector3(x, 0f, -1.7f), 0.82f, 0.88f, 0.02f);
                    }
                }
                // Camera pole.
                Vector3 pole = new Vector3(s * 11.8f, 0f, -5f);
                kit.Cylinder(M.DarkTrim, pole, 0.07f, 4.6f, 8);
                foreach (float z in new[] { -0.35f, 0.35f }) kit.Box(M.WhitePaint, pole + new Vector3(-s * 0.25f, 4.3f, z), new Vector3(0.2f, 0.18f, 0.45f));
            }
            SignPost(kit, new Vector3(-9.6f, 0f, -8.6f), 0f, "SECURITY CHECK");
            SignPost(kit, new Vector3(9.6f, 0f, -8.6f), 0f, "OPEN 6 AM TO 10 PM");
            SignPost(kit, new Vector3(-9.8f, 0f, 8.5f), 180f, "WAY OUT");
            SignPost(kit, new Vector3(9.8f, 0f, 14f), 0f, "INFORMATION");
            MapBoard(kit, new Vector3(9.8f, 0f, 16f), 0f);
            PosterCase(kit, new Vector3(-10.5f, 0f, 16f), 0f, 4);
            Bin(kit, new Vector3(-8.2f, 0f, 14f));
            Bin(kit, new Vector3(7f, 0f, 16f));
            kit.SolidMesh = true;
            Save(kit, "SecurityEntrance", origin, yaw);
            foreach (float s in new[] { -1f, 1f })
                Building("GuardBooth", origin + q * new Vector3(s * 10.8f, 0.05f, 5.5f), yaw + (s > 0f ? 90f : -90f), 5f, 4f,
                    F(M.WhitePaint, 1, 2.9f, 2.4f, 1.5f, 1.2f, 1f, blue), BuildingKit.Roof.Flat, M.RoofFlat, kind: RoomKind.Office);
        }

        /// <summary>The island map on two posts, for visitors.</summary>
        static void MapBoard(BuildingKit kit, Vector3 at, float yaw)
        {
            kit.Push(at, yaw);
            foreach (float x in new[] { -1.6f, 1.6f }) kit.Box(M.Wood, new Vector3(x, 0f, 0f), new Vector3(0.14f, 2.5f, 0.14f));
            kit.Box(M.Wood, new Vector3(0f, 0.75f, 0f), new Vector3(3.2f, 1.7f, 0.08f), bottom: true);
            kit.Board(SignArt.MapMaterial, new Vector3(0f, 1.6f, -0.045f), 2.4f, 1.6f, new Rect(0f, 0f, 1f, 1f));
            kit.Box(M.ClayTiles, new Vector3(0f, 2.5f, 0f), new Vector3(3.8f, 0.1f, 0.8f), bottom: true);
            kit.Pop();
        }

        /// <summary>Iron railings round the park between its gates.</summary>
        static void ParkFence(ParkLayout layout)
        {
            float x = ParkPlan.k_Size.x * 0.5f - ParkPlan.k_FenceInset, z = ParkPlan.k_Size.y * 0.5f - ParkPlan.k_FenceInset;
            Vector2[] corners = { new Vector2(-x, -z), new Vector2(x, -z), new Vector2(x, z), new Vector2(-x, z) };
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % 4], d = (b - a).normalized;
                float length = Vector2.Distance(a, b);
                var kit = new BuildingKit();
                float from = 0f;
                var gaps = new List<float>();
                foreach ((Vector2 at, Vector2 inward) in layout.Gates)
                {
                    Vector2 p = at + inward * ParkPlan.k_FenceInset;
                    if (Geometry.DistanceToSegment(p, a, b, out _) < 1f) gaps.Add(Vector2.Dot(p - a, d));
                }
                gaps.Sort();
                foreach (float gap in gaps) { FenceRun(kit, FenceStyle.Railing, V(a + d * from), V(a + d * (gap - 13.5f))); from = gap + 13.5f; }
                FenceRun(kit, FenceStyle.Railing, V(a + d * from), V(b));
                for (float t = 0f; t < length; t += 15f)
                    if (!gaps.Exists(g => Mathf.Abs(g - t) < 14f))
                    {
                        kit.Box(Stone, V(a + d * t, -0.3f), new Vector3(0.6f, 2.1f, 0.6f));
                        kit.Box(Stone, V(a + d * t, 1.8f), new Vector3(0.75f, 0.12f, 0.75f));
                    }
                Save(kit, "ParkFence", Vector3.zero);
            }
        }

        static void ParkBuildings()
        {
            // Corner buildings look at the lake: gift shop, café, park office, first aid.
            (float x, float z, string sign, RoomKind kind, Material wall)[] houses =
            {
                (106f, -80f, "GIFT SHOP", RoomKind.Shop, M.Stucco), (-106f, -80f, "PARK CAFE", RoomKind.Bar, M.Plaster("Park", new Color(0.95f, 0.85f, 0.7f))),
                (106f, 80f, "PARK OFFICE", RoomKind.Office, M.Plaster("Park", new Color(0.95f, 0.85f, 0.7f))), (-106f, 80f, "FIRST AID", RoomKind.Ward, M.Stucco),
            };
            Furniture.ShopStyle = SignArt.Style.Fashion;
            foreach ((float x, float z, string sign, RoomKind kind, Material wall) in houses)
            {
                float yaw = z < 0f ? 180f : 0f;
                var at = new Vector3(x, 0.05f, z);
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                var court = new BuildingKit();
                court.Box(Pavers, new Vector3(0f, -0.5f, -2.5f), new Vector3(24f, 0.52f, 17f));
                Save(court, "Court", at, yaw);
                Building(sign.Replace(" ", ""), at, yaw, 20f, 11f, F(wall, 1, 3.8f, 3.4f, 2.2f, 2.3f, 0.5f, M.DarkTrim, shopfront: kind == RoomKind.Shop || kind == RoomKind.Bar), BuildingKit.Roof.Hip, M.ClayTiles, 0.5f, kind: kind);
                var porch = new BuildingKit();
                foreach (float px in new[] { -8f, -4f, 5.2f, 9f }) porch.Cylinder(M.WhitePaint, new Vector3(px, 0f, -8f), 0.16f, 3f, 12);
                porch.Box(M.Deck, new Vector3(0.5f, 3f, -6.8f), new Vector3(19f, 0.14f, 2.9f), bottom: true);
                porch.Box(M.DarkTrim, new Vector3(0.6f, 3.16f, -8.2f), new Vector3(6.2f, 0.95f, 0.12f), bottom: true);
                porch.Board(SignArt.SignMaterial, new Vector3(0.6f, 3.63f, -8.27f), 6f, 0.75f, SignArt.Board(sign));
                if (kind == RoomKind.Bar)
                    foreach (float px in new[] { -9.5f, -6f, 7f })
                    {
                        PicnicTable(porch, new Vector3(px, 0f, -10f));
                    }
                Save(porch, "Porch", at, yaw);
            }
            foreach (float s in new[] { -1f, 1f }) // round garden pavilions
            {
                var kit = new BuildingKit();
                kit.Cylinder(Stone, new Vector3(0f, -0.3f, 0f), 5.4f, 0.48f, 24);
                for (int i = 0; i < 8; i++)
                {
                    float a = (i + 0.5f) / 8f * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    kit.Cylinder(M.WhitePaint, d * 4.7f + Vector3.up * 0.18f, 0.15f, 3f, 10);
                    if (i % 4 == 0 || i % 4 == 3) continue; // open towards the two walks
                    Bench(kit, d * 4f + Vector3.up * 0.18f, Face(-d));
                }
                kit.Lathe(M.ClayTiles, new Vector3(0f, 3.18f, 0f), new[] { new Vector2(5.7f, 0f), new Vector2(1f, 1.9f), new Vector2(0f, 3f) }, 16);
                kit.Lathe(M.Deck, new Vector3(0f, 3.16f, 0f), new[] { new Vector2(0.01f, 0f), new Vector2(5.7f, 0f) }, 16, false);
                kit.Cylinder(Stone, new Vector3(0f, 0.18f, 0f), 0.5f, 0.75f, 12);
                kit.Cylinder(Stone, new Vector3(0f, 0.93f, 0f), 0.9f, 0.08f, 16);
                Save(kit, "GardenPavilion", new Vector3(s * 116f, 0f, 0f));
            }
        }

        static void PicnicTable(BuildingKit kit, Vector3 at, float yaw = 0f)
        {
            kit.Prop("wooden_picnic_table", at, yaw + 90f);
            Furniture.Clutter(kit, at + Vector3.up * 0.755f, 0.5f, 0.25f, 4, Furniture.Mess.Cafe);
        }

        /// <summary>Benches, lamps, bins, flower beds and boards round the lake and along the avenues, picnic lawns, kiosks.</summary>
        static void ParkFurniture(ParkLayout layout)
        {
            var kit = new BuildingKit();
            string[] boards = { "LAKE WALK", "VIEW POINT", "KEEP THE PARK CLEAN", "NO SWIMMING" };
            const int places = 44;
            int board = 0;
            for (int k = 0; k < places; k++)
            {
                float a = (k + 0.5f) / places * Mathf.PI * 2f;
                Vector3 rim = ParkPlan.Around(a, ParkPlan.k_Curb + ParkPlan.k_Promenade - 0.7f), outside = ParkPlan.Around(a, ParkPlan.k_Curb + ParkPlan.k_Promenade + 1.4f);
                Vector3 d = rim.normalized;
                bool mouth = false; // a walk joins the promenade here
                foreach ((Vector2 wa, Vector2 wb, float half) in layout.Walks) mouth |= Geometry.DistanceToSegment(new Vector2(rim.x, rim.z), wa, wb, out _) < half + 1.6f;
                if (mouth) continue;
                kit.Push(Vector3.up * 0.055f);
                switch (k % 4)
                {
                    case 0:
                    case 2:
                        Bench(kit, rim, Face(-d)); // looks over the water
                        Bin(kit, rim + new Vector3(-d.z, 0f, d.x) * 1.5f);
                        break;
                    case 1: Lamp(kit, rim); break;
                    default: if (k % 8 == 3) SignPost(kit, rim, Face(-d), boards[board++ % boards.Length]); break;
                }
                kit.Pop();
                kit.Push(outside, Face(-d)); // flower bed behind
                kit.Box(Stone, new Vector3(0f, -0.2f, 0f), new Vector3(4.6f, 0.45f, 1.3f));
                kit.Box(Flower(k), new Vector3(0f, 0.25f, 0f), new Vector3(4.3f, 0.18f, 1f));
                kit.Pop();
            }
            for (int g = 0; g < layout.Gates.Count; g++)
            {
                (Vector2 at, Vector2 inward) = layout.Gates[g];
                Vector2 court = at + inward * 24f, lake = ToLake(court), d = (lake - court).normalized, n = new Vector2(d.y, -d.x);
                float length = Vector2.Distance(court, lake) - ParkPlan.k_Promenade;
                for (float t = 3f; t < length; t += 6f)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector2 edge = court + d * t + n * s * 3f;
                        if ((int)(t / 6f) % 2 == 0) Lamp(kit, V(edge, 0.03f));
                        else Bench(kit, V(edge, 0.03f), Face(V(-n * s)));
                    }
                // Ice cream and drinks beside the forecourt.
                kit.Push(V(court + n * 10f, 0.03f), Face(V(-n)));
                kit.Box(M.WhitePaint, Vector3.zero, new Vector3(3.4f, 1.1f, 1.8f));
                kit.Box(M.Wood, Vector3.up * 1.1f, new Vector3(3.6f, 0.06f, 2f));
                foreach (float x in new[] { -1.65f, 1.65f }) kit.Box(M.Steel, new Vector3(x, 1.1f, 0.8f), new Vector3(0.06f, 1.4f, 0.06f));
                kit.Box(M.Awning, new Vector3(0f, 2.5f, 0f), new Vector3(4f, 0.1f, 2.8f), bottom: true);
                kit.Board(SignArt.SignMaterial, new Vector3(0f, 0.62f, -0.92f), 3f, 0.38f, SignArt.Board("ICE CREAM"));
                Stock(kit, 3f, 0.2f, 1.16f, 0.3f);
                kit.Pop();
            }
            // Picnic lawns.
            foreach (Vector2 c in new[] { new Vector2(128f, 42f), new Vector2(-128f, 42f), new Vector2(128f, -42f), new Vector2(-128f, -42f) })
            {
                SignPost(kit, V(c + new Vector2(0f, -10f)), 0f, "PICNIC AREA");
                for (int i = 0; i < 4; i++)
                {
                    Vector2 p = c + new Vector2(i % 2 * 7f - 3.5f, i / 2 * 8f - 4f);
                    if (layout.Lawn(p, 1.2f)) PicnicTable(kit, V(p), i * 25f);
                }
                if (layout.Lawn(c, 0.5f)) Bin(kit, V(c));
            }
            Save(kit, "ParkFurniture", Vector3.zero);
        }

        static void ParkTrees(ParkLayout layout)
        {
            void Tree(string id, Vector2 p, float scale)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Art/World/Generated/P_Tree_{id}.prefab");
                if (prefab == null) return;
                var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, s_Root);
                tree.transform.localPosition = V(p, -0.05f);
                tree.transform.localRotation = Quaternion.Euler(0f, Range(0f, 360f), 0f);
                tree.transform.localScale = Vector3.one * scale;
                GameObjectUtility.SetStaticEditorFlags(tree, StaticEditorFlags.BatchingStatic);
            }
            var planted = new List<Vector2>();
            foreach ((Vector2 at, Vector2 inward) in layout.Gates) // an avenue of palms
            {
                Vector2 court = at + inward * 24f, lake = ToLake(court), d = (lake - court).normalized, n = new Vector2(d.y, -d.x);
                for (float t = 2f; t < Vector2.Distance(court, lake) - 6f; t += 8f)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector2 p = court + d * t + n * s * 5.4f;
                        if (!layout.Lawn(p, 1f)) continue;
                        Tree("palm_" + s_Random.Next(5), p, Range(0.95f, 1.15f));
                        planted.Add(p);
                    }
            }
            string[] ids = { "broadleaf_0", "broadleaf_3", "broadleaf_4", "broadleaf_5", "palm_0", "palm_2", "palm_coconut_twin", "bush_0", "palm_bush_0", "palm_bush_1", "monstera_0" };
            for (int i = 0; i < 900 && planted.Count < 190; i++)
            {
                var p = new Vector2(Range(-146f, 146f), Range(-106f, 106f));
                string id = ids[s_Random.Next(ids.Length)];
                bool bush = id.Contains("bush") || id.Contains("monstera");
                if (!layout.Lawn(p, bush ? 1.4f : 2.6f) || planted.Exists(o => Vector2.Distance(o, p) < (bush ? 4f : 7.5f))) continue;
                if (Mathf.Abs(Mathf.Abs(p.x) - 128f) < 9f && Mathf.Abs(Mathf.Abs(p.y) - 42f) < 9f) continue; // picnic lawns stay open
                Tree(id, p, bush ? Range(0.8f, 1.2f) : Range(0.75f, 1.05f));
                planted.Add(p);
            }
        }

        // ── Golf course ──────────────────────────────────────────────────────────

        /// <summary>Greens, flags, tee boxes with hole numbers and cart-side benches of the six holes (world points, GolfPlan).</summary>
        static void GolfHoles()
        {
            Material green = Turf();
            for (int h = 0; h < GolfPlan.k_Holes.Length; h++)
            {
                (Vector2 teeAt, Vector2 greenAt) = GolfPlan.k_Holes[h];
                Vector3 Local(Vector2 p) => new Vector3(p.x, s_Plan.Map.Sample(p.x, p.y), p.y) - s_Root.position;
                Vector3 to = V((greenAt - teeAt).normalized);
                var kit = new BuildingKit();
                kit.Disc(green, new Vector3(0f, 0.035f, 0f), GolfPlan.k_GreenRadius, 0f, 40);
                kit.Cylinder(M.DarkTrim, new Vector3(2f, 0.036f, 1f), 0.06f, 0.005f, 12);
                kit.Cylinder(M.WhitePaint, new Vector3(2f, 0f, 1f), 0.02f, 2.3f, 6);
                kit.Box(h % 2 == 0 ? M.RedPaint : M.YellowPaint, new Vector3(2.32f, 1.85f, 1f), new Vector3(0.6f, 0.4f, 0.015f), bottom: true);
                kit.Dome(M.WhitePaint, new Vector3(-1.5f, 0.035f, -2f), 0.03f, 0.03f, 8);
                Save(kit, "Green", Local(greenAt), 0f, collider: false);
                var tee = new BuildingKit();
                tee.Box(green, new Vector3(0f, -0.3f, 0f), new Vector3(5f, 0.42f, 6f));
                foreach (float x in new[] { -1.8f, 1.8f }) tee.Dome(M.RedPaint, new Vector3(x, 0.12f, 1f), 0.1f, 0.1f, 10);
                SignPost(tee, new Vector3(3.8f, 0f, -1.5f), 0f, "HOLE " + (h + 1));
                Bench(tee, new Vector3(-3.8f, 0f, -1f), -90f);
                Bin(tee, new Vector3(-3.8f, 0f, 0.6f));
                Save(tee, "Tee", Local(teeAt), Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            }
        }

        /// <summary>Close mown turf of greens, tees and practice mats: photographed grass, finely scaled and evenly green.</summary>
        static Material Turf()
        {
            Material material = M.Plain("M_B_GolfGreen", new Color(0.64f, 0.98f, 0.66f), 0.08f);
            const string folder = "Assets/_Game/Art/World/Terrain/leafy_grass/leafy_grass_";
            material.SetTexture("_BaseMap", NatureAssets.Texture(folder + "diff_2k.jpg", false, false, 2048));
            material.SetTexture("_BumpMap", NatureAssets.Texture(folder + "nor_gl_2k.jpg", true, false, 2048));
            material.EnableKeyword("_NORMALMAP");
            material.SetTextureScale("_BaseMap", Vector2.one / 1.4f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Roofed practice bays looking out over the course, with a rack of balls in each and distance boards beyond.</summary>
        static void DrivingRange(Vector3 at)
        {
            Material mat = Turf();
            var kit = new BuildingKit();
            const int bays = 6;
            const float w = 3.4f, half = bays * w * 0.5f;
            kit.Box(Pavers, new Vector3(0f, -0.5f, 0f), new Vector3(half * 2f + 1.6f, 0.55f, 6f));
            kit.Box(M.WhitePlanks, new Vector3(0f, 0.05f, 2.6f), new Vector3(half * 2f, 2.5f, 0.12f));
            kit.Box(M.ClayTiles, new Vector3(0f, 2.75f, 0f), new Vector3(half * 2f + 1.2f, 0.14f, 6.4f), bottom: true);
            for (int i = 0; i <= bays; i++)
            {
                float x = -half + i * w;
                kit.Box(M.Wood, new Vector3(x, 0.05f, -2.5f), new Vector3(0.16f, 2.7f, 0.16f));
                if (i > 0 && i < bays) kit.Box(M.WhitePlanks, new Vector3(x, 0.05f, 0.6f), new Vector3(0.06f, 1.2f, 2.6f));
                if (i == bays) break;
                float c = x + w * 0.5f;
                kit.Box(mat, new Vector3(c, 0.05f, -1.2f), new Vector3(1.7f, 0.03f, 1.7f));
                kit.Box(M.DarkTrim, new Vector3(c + 1.1f, 0.05f, -1.2f), new Vector3(0.35f, 0.16f, 0.5f));
                for (int b = 0; b < 9; b++) kit.Dome(M.WhitePaint, new Vector3(c + 1.01f + b % 3 * 0.09f, 0.21f, -1.36f + b / 3 * 0.15f), 0.035f, 0.04f, 8);
                kit.Cylinder(M.Steel, new Vector3(c - 1.2f, 0.05f, 0.4f), 0.16f, 0.85f, 10); // club bag
                for (int b = 0; b < 3; b++) kit.Box(M.Steel, new Vector3(c - 1.26f + b * 0.06f, 0.9f, 0.4f), new Vector3(0.02f, 0.25f + b * 0.05f, 0.02f));
            }
            SignPost(kit, new Vector3(-half - 2f, 0f, 1f), 180f, "DRIVING RANGE");
            Bench(kit, new Vector3(half + 1.8f, 0f, 1.6f), 0f);
            Bin(kit, new Vector3(half + 1.8f, 0f, -0.4f));
            kit.SolidMesh = true;
            Save(kit, "DrivingRange", at, 0f);
        }

        // ── Waterfall terrace ────────────────────────────────────────────────────

        /// <summary>Viewing terrace by the plunge pool: paving, railings towards the water, benches, boards and a shelter.</summary>
        static void FallsTerrace()
        {
            Vector2 half = s_Location.Size * 0.5f;
            List<(Vector2 at, Vector2 inward)> gates = RoadGates(s_Plan, s_Location);
            var kit = new BuildingKit();
            kit.Box(Pavers, new Vector3(0f, -0.6f, 0f), new Vector3(s_Location.Size.x, 0.63f, s_Location.Size.y));
            Vector2[] corners = { new Vector2(-half.x, -half.y), new Vector2(half.x, -half.y), new Vector2(half.x, half.y), new Vector2(-half.x, half.y) };
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % 4], d = (b - a).normalized;
                float from = 0.2f;
                foreach ((Vector2 at, Vector2 _) in gates)
                {
                    if (Geometry.DistanceToSegment(at, a, b, out _) > 1f) continue;
                    float t = Vector2.Dot(at - a, d);
                    if (t - 5f > from) FenceRun(kit, FenceStyle.Railing, V(a + d * from), V(a + d * (t - 5f)));
                    from = t + 5f;
                }
                if (Vector2.Distance(a, b) - 0.2f > from + 0.5f) FenceRun(kit, FenceStyle.Railing, V(a + d * from), V(b - d * 0.2f));
            }
            Vector3 fall = s_Plan.Falls.Count > 0 ? s_Plan.Falls[s_Plan.Falls.Count - 1].Top - s_Root.position : Vector3.forward;
            fall.y = 0f;
            Vector3 to = fall.normalized, side = new Vector3(to.z, 0f, -to.x);
            Vector3 front = to * (half.x - 2.5f);
            for (int i = -1; i <= 1; i++) Bench(kit, front * 0.75f + side * i * 4.2f + Vector3.up * 0.03f, Face(to));
            foreach (float s in new[] { -1f, 1f })
            {
                Lamp(kit, front * 0.75f + side * s * 6.6f);
                // Coin telescopes at the rail.
                Vector3 p = front * 0.98f + side * s * 2.1f;
                kit.Cylinder(M.Steel, p, 0.06f, 1.2f, 8);
                kit.Push(p + Vector3.up * 1.25f, Face(to));
                kit.Box(M.DarkTrim, Vector3.zero, new Vector3(0.22f, 0.2f, 0.5f), bottom: true);
                kit.Pop();
            }
            Bin(kit, front * 0.75f + side * 2.2f + Vector3.up * 0.03f);
            MapBoard(kit, -front * 0.55f + side * 3f, Face(to));
            SignPost(kit, -front * 0.55f - side * 2.5f, Face(to), "WATERFALL VIEW");
            Save(kit, "FallsTerrace", Vector3.zero);
        }
    }
}
