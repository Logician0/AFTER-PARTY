using System.Collections.Generic;
using Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>The wire fence between the cities and the jungle, and the garden and yard fences of city lots (Owner, D-152).</summary>
    public static partial class LocationBuilder
    {
        const int k_ChunkPanels = 18; // about 54 m of fence per mesh

        /// <summary>Wire mesh you can see through, both faces, one tile per 0.4 m.</summary>
        static Material ChainLink()
        {
            const string path = "Assets/_Game/Art/World/Fences/M_ChainLink.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", NatureAssets.Texture("Assets/_Game/Art/World/Fences/T_ChainLink.png", false, true, 512));
            material.SetTextureScale("_BaseMap", Vector2.one / 0.4f);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.4f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Smoothness", 0.35f);
            material.SetFloat("_Metallic", 0.3f);
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.doubleSidedGI = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Builds plan.Fence: wire panels on concrete posts with barbed wire, warning signs and gates.</summary>
        public static void BuildFences(WorldPlan plan)
        {
            s_Plan = plan;
            s_Location = new Location { Name = "JungleFence" };
            s_Root = new GameObject("Jungle Fence").transform;
            s_Random = new System.Random(WorldBuilder.k_Seed + 152);
            s_Count = 0;
            Material wire = ChainLink();
            string[] warnings = { "DANGER JUNGLE", "WILD ANIMALS", "KEEP OUT" };
            float length = 0f;
            int signs = 0;
            foreach (List<Vector3> run in plan.Fence.Runs)
                for (int from = 0; from < run.Count - 1; from += k_ChunkPanels)
                {
                    int to = Mathf.Min(from + k_ChunkPanels, run.Count - 1);
                    Vector3 origin = run[(from + to) / 2];
                    var kit = new BuildingKit();
                    var wall = new BuildingKit();
                    for (int i = from; i <= to; i++)
                    {
                        Vector3 a = run[i] - origin;
                        kit.Box(M.Concrete, a + Vector3.down * 0.5f, new Vector3(0.14f, FencePlanner.k_Height + 0.55f, 0.14f));
                        if (i == to) break;
                        Vector3 b = run[i + 1] - origin;
                        length += Vector3.Distance(a, b);
                        Vector3 out_ = Outward(run[i], run[i + 1]);
                        // A kerb that follows the ground, the wire, a top rail and three strands leaning out over the jungle.
                        Ribbon(kit, M.Concrete, a, b, -0.4f, 0.22f, 0.09f);
                        float length01 = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                        kit.Quad(wire, a + Vector3.up * 0.2f, b + Vector3.up * 0.2f, b + Vector3.up * FencePlanner.k_Height, a + Vector3.up * FencePlanner.k_Height, i * FencePlanner.k_Panel % 1.2f, 0f);
                        Ribbon(kit, M.Steel, a, b, FencePlanner.k_Height - 0.03f, FencePlanner.k_Height + 0.03f, 0.03f);
                        for (int s = 1; s <= 3; s++)
                        {
                            Vector3 lift = Vector3.up * (FencePlanner.k_Height + s * 0.13f) + out_ * (s * 0.12f);
                            kit.Quad(M.Steel, a + lift, b + lift, b + lift + Vector3.up * 0.015f, a + lift + Vector3.up * 0.015f);
                            kit.Quad(M.Steel, b + lift, a + lift, a + lift + Vector3.up * 0.015f, b + lift + Vector3.up * 0.015f);
                        }
                        Ribbon(wall, M.Concrete, a, b, -0.4f, FencePlanner.k_Height + 0.4f, 0.1f); // what you bump into
                        if (i % 15 == 7)
                        {
                            Vector3 mid = (a + b) * 0.5f;
                            float yaw = Mathf.Atan2(out_.x, out_.z) * Mathf.Rad2Deg;
                            string text = warnings[signs++ % warnings.Length];
                            kit.Push(mid - out_ * 0.1f + Vector3.up * 1.45f, yaw); // faces the city
                            kit.Box(M.YellowPaint, new Vector3(0f, -0.05f, 0f), new Vector3(1.7f, 0.32f, 0.03f), bottom: true);
                            kit.Board(SignArt.SignMaterial, new Vector3(0f, 0.11f, -0.025f), 1.6f, 0.2f, SignArt.Board(text));
                            kit.Pop();
                        }
                    }
                    GameObject go = Save(kit, "Fence", origin, 0f, collider: false);
                    go.GetComponent<LODGroup>().SetLODs(new[] { new LOD(0.02f, go.GetComponentsInChildren<Renderer>()) });
                    Mesh solid = wall.ToMesh("FenceCollider");
                    AssetDatabase.AddObjectToAsset(solid, go.GetComponent<MeshFilter>().sharedMesh);
                    go.AddComponent<MeshCollider>().sharedMesh = solid;
                }
            int roads = 0;
            foreach (FenceGate gate in plan.Fence.Gates)
            {
                if (gate.Road) roads++;
                Gate(gate, wire);
            }
            Debug.Log($"[LocationBuilder] jungle fence: {length / 1000f:F1} km in {plan.Fence.Runs.Count} runs, {roads} road gates, {plan.Fence.Gates.Count - roads} foot gates");
        }

        /// <summary>The side of a fence panel that looks into the jungle.</summary>
        static Vector3 Outward(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            var n = new Vector3(-d.z, 0f, d.x).normalized;
            Vector3 m = (a + b) * 0.5f;
            return DistrictMap.CityDepth(m.x + n.x * 4f, m.z + n.z * 4f) < DistrictMap.CityDepth(m.x - n.x * 4f, m.z - n.z * 4f) ? n : -n;
        }

        /// <summary>A thin standing slab from a to b whose foot and top follow the slope between them.</summary>
        static void Ribbon(BuildingKit kit, Material material, Vector3 a, Vector3 b, float y0, float y1, float half)
        {
            Vector3 d = b - a;
            Vector3 n = new Vector3(d.z, 0f, -d.x).normalized * half, lo = Vector3.up * y0, hi = Vector3.up * y1;
            kit.Quad(material, a + n + lo, b + n + lo, b + n + hi, a + n + hi);
            kit.Quad(material, b - n + lo, a - n + lo, a - n + hi, b - n + hi);
            kit.Quad(material, a + n + hi, b + n + hi, b - n + hi, a - n + hi);
            kit.Quad(material, a - n + lo, a + n + lo, a + n + hi, a - n + hi);
            kit.Quad(material, b + n + lo, b - n + lo, b - n + hi, b + n + hi);
        }

        /// <summary>
        /// A way through the fence. Roads get two pillars with a beam high over the traffic, boards on both faces and open
        /// gate leaves; foot gates get a frame with the door standing open.
        /// </summary>
        static void Gate(FenceGate gate, Material wire)
        {
            var kit = new BuildingKit();
            float half = gate.Width * 0.5f;
            float Ground(float x, float z)
            {
                Vector3 p = gate.Position + Quaternion.Euler(0f, gate.Yaw, 0f) * new Vector3(x, 0f, z);
                return s_Plan.Map.Sample(p.x, p.z) - gate.Position.y;
            }
            if (gate.Road)
            {
                float top = Mathf.Max(Ground(-half, 0f), Ground(half, 0f), 0f) + 5.6f;
                foreach (float x in new[] { -half, half })
                {
                    float foot = Ground(x, 0f);
                    kit.Box(M.Concrete, new Vector3(x, foot - 0.6f, 0f), new Vector3(0.7f, top - foot + 0.6f, 0.7f));
                    kit.Box(M.YellowPaint, new Vector3(x, foot + 0.6f, 0f), new Vector3(0.74f, 0.25f, 0.74f));
                    kit.Box(M.DarkTrim, new Vector3(x, foot + 1.1f, 0f), new Vector3(0.74f, 0.25f, 0.74f));
                    // Open leaf, swung back against the fence on the city side.
                    float inward = -Mathf.Sign(x);
                    Vector3 hinge = new Vector3(x - inward * 0.2f, foot + 0.1f, -0.5f), end = new Vector3(x - inward * 1.2f, foot + 0.1f, -4f);
                    Vector3 up = Vector3.up * 2.3f;
                    kit.Quad(wire, hinge, end, end + up, hinge + up);
                    Ribbon(kit, M.Steel, hinge, end, 0f, 0.07f, 0.035f);
                    Ribbon(kit, M.Steel, hinge, end, 2.26f, 2.33f, 0.035f);
                    kit.Box(M.Steel, end, new Vector3(0.07f, 2.33f, 0.07f));
                }
                kit.Box(M.DarkTrim, new Vector3(0f, top - 0.9f, 0f), new Vector3(gate.Width, 1f, 0.3f), bottom: true);
                float w = Mathf.Min(gate.Width - 1f, 6.8f);
                kit.Board(SignArt.SignMaterial, new Vector3(0f, top - 0.4f, -0.16f), w, w / 8f, SignArt.Board("JUNGLE ROAD"));
                kit.Push(Vector3.zero, 180f);
                kit.Board(SignArt.SignMaterial, new Vector3(0f, top - 0.4f, -0.16f), w, w / 8f, SignArt.Board("WELCOME TO THE CITY"));
                kit.Pop();
            }
            else
            {
                float foot = Mathf.Min(Ground(-half, 0f), Ground(half, 0f), 0f);
                foreach (float x in new[] { -half, half }) kit.Box(M.YellowPaint, new Vector3(x, foot - 0.4f, 0f), new Vector3(0.16f, 3.2f, 0.16f));
                kit.Box(M.YellowPaint, new Vector3(0f, foot + 2.65f, 0f), new Vector3(gate.Width + 0.16f, 0.15f, 0.16f), bottom: true);
                Vector3 hinge = new Vector3(half - 0.1f, foot + 0.15f, -0.1f), end = new Vector3(half + 0.5f, foot + 0.15f, -1.6f);
                kit.Quad(wire, hinge, end, end + Vector3.up * 2f, hinge + Vector3.up * 2f);
                Ribbon(kit, M.Steel, hinge, end, 0f, 0.06f, 0.03f);
                Ribbon(kit, M.Steel, hinge, end, 1.97f, 2.03f, 0.03f);
                kit.Box(M.DarkTrim, new Vector3(0f, foot + 2.8f, 0f), new Vector3(2.5f, 0.36f, 0.06f));
                kit.Board(SignArt.SignMaterial, new Vector3(0f, foot + 2.98f, -0.035f), 2.4f, 0.3f, SignArt.Board("JUNGLE TRAIL"));
            }
            kit.SolidMesh = true;
            Save(kit, gate.Road ? "RoadGate" : "FootGate", gate.Position, gate.Yaw);
        }

        // ── Fences round city lots ───────────────────────────────────────────────

        enum FenceStyle { Picket, Railing, WallAndRail, Hedge, Wire, Timber }

        /// <summary>
        /// A garden or yard fence round a lot: both sides, the back, and the front with a wide opening before the door.
        /// front and rear are the z of those lines, half the x of the sides.
        /// </summary>
        static void LotFence(FenceStyle style, float half, float front, float rear, bool back = true)
        {
            var kit = new BuildingKit();
            const float open0 = -2.8f, open1 = 4.4f; // the door stands at x 0 to 1.8
            Run(new Vector3(-half, 0f, front), new Vector3(-half, 0f, rear));
            Run(new Vector3(half, 0f, rear), new Vector3(half, 0f, front));
            if (back) Run(new Vector3(-half, 0f, rear), new Vector3(half, 0f, rear));
            Run(new Vector3(-half, 0f, front), new Vector3(open0, 0f, front));
            Run(new Vector3(open1, 0f, front), new Vector3(half, 0f, front));
            foreach (float x in new[] { open0, open1 })
            {
                Material post = style == FenceStyle.Picket ? M.WhitePaint : style == FenceStyle.Timber ? M.Wood : M.Concrete;
                kit.Box(post, new Vector3(x, -0.3f, front), new Vector3(0.34f, 1.75f, 0.34f));
                kit.Box(M.DarkTrim, new Vector3(x, 1.45f, front), new Vector3(0.42f, 0.08f, 0.42f));
            }
            kit.SolidMesh = true;
            Save(kit, "LotFence", Vector3.zero);

            void Run(Vector3 a, Vector3 b) => FenceRun(kit, style, a, b);
        }

        /// <summary>A straight length of fence from a to b.</summary>
        static void FenceRun(BuildingKit kit, FenceStyle style, Vector3 a, Vector3 b)
        {
            float length = Vector3.Distance(a, b);
            if (length < 0.5f) return;
            kit.Push(a, Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg); // local +z runs along the fence
            Vector3 mid = new Vector3(0f, 0f, length * 0.5f);
            switch (style)
            {
                case FenceStyle.Picket:
                    foreach (float y in new[] { 0.3f, 0.8f }) kit.Box(M.WhitePaint, mid + Vector3.up * y, new Vector3(0.04f, 0.08f, length), bottom: true);
                    for (float z = 0.1f; z < length; z += 0.22f) kit.Box(M.WhitePaint, new Vector3(0.03f, -0.1f, z), new Vector3(0.03f, 1.15f, 0.11f));
                    break;
                case FenceStyle.Railing:
                    foreach (float y in new[] { 0.15f, 1.25f }) kit.Box(M.DarkTrim, mid + Vector3.up * y, new Vector3(0.05f, 0.05f, length), bottom: true);
                    for (float z = 0.12f; z < length; z += 0.24f) kit.Box(M.DarkTrim, new Vector3(0f, -0.1f, z), new Vector3(0.025f, 1.5f, 0.025f));
                    break;
                case FenceStyle.WallAndRail:
                    kit.Box(M.Stucco, mid + Vector3.down * 0.4f, new Vector3(0.2f, 1.05f, length));
                    for (float z = 0f; z <= length + 0.01f; z += Mathf.Max(length / Mathf.Max(1, Mathf.Round(length / 2.4f)), 0.5f)) kit.Box(M.Stucco, new Vector3(0f, 0.6f, z), new Vector3(0.26f, 0.8f, 0.26f));
                    foreach (float y in new[] { 0.85f, 1.1f }) kit.Box(M.DarkTrim, mid + Vector3.up * y, new Vector3(0.04f, 0.05f, length), bottom: true);
                    break;
                case FenceStyle.Hedge:
                    kit.Box(M.Concrete, mid + Vector3.down * 0.4f, new Vector3(0.7f, 0.6f, length));
                    kit.Box(M.Plain("M_B_Hedge", new Color(0.18f, 0.36f, 0.14f), 0.1f), mid + Vector3.up * 0.2f, new Vector3(0.55f, 1.1f, length));
                    break;
                case FenceStyle.Wire:
                {
                    Vector3 end = new Vector3(0f, 0f, length);
                    kit.Quad(ChainLink(), Vector3.zero, end, end + Vector3.up * 2f, Vector3.up * 2f);
                    kit.Box(M.Steel, mid + Vector3.up * 1.98f, new Vector3(0.05f, 0.05f, length), bottom: true);
                    for (float z = 0f; z <= length + 0.01f; z += Mathf.Max(length / Mathf.Max(1, Mathf.Round(length / 3f)), 0.5f)) kit.Box(M.Steel, new Vector3(0f, -0.3f, z), new Vector3(0.07f, 2.35f, 0.07f));
                    break;
                }
                default: // horizontal boards
                    for (int i = 0; i < 5; i++) kit.Box(M.Wood, mid + Vector3.up * (0.12f + i * 0.27f), new Vector3(0.04f, 0.2f, length), bottom: true);
                    for (float z = 0f; z <= length + 0.01f; z += Mathf.Max(length / Mathf.Max(1, Mathf.Round(length / 2f)), 0.5f)) kit.Box(M.Wood, new Vector3(0.05f, -0.3f, z), new Vector3(0.1f, 1.75f, 0.1f));
                    break;
            }
            kit.Pop();
        }
    }
}
