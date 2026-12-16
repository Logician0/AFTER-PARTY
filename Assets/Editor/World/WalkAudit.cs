using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.World;
using Unity.Collections;
using Unity.Jobs;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Looks for what a player trips over outdoors (D-157): ground one falls through, things standing in the
    /// carriageways, colliders with nothing to see, and things hanging in the air. Run with tools/unity.sh audit-walk after
    /// a world build; the full lists go to Logs/walk_audit.txt.
    /// </summary>
    public static class WalkAudit
    {
        public const string k_Report = "Logs/walk_audit.txt";
        const float k_Float = 0.3f; // a gap under a thing larger than this is seen

        static readonly List<string> s_Report = new List<string>();

        public static void Run()
        {
            s_Report.Clear();
            EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            foreach (string tile in Directory.GetFiles("Assets/_Game/Scenes/World/Tiles", "*.unity"))
                if (!Path.GetFileName(tile).StartsWith("._")) EditorSceneManager.OpenScene(tile, OpenSceneMode.Additive);
            Physics.SyncTransforms();
            var plan = new WorldPlan(WorldBuilder.k_Seed, WorldBuilder.k_HeightSamplesPerTile);
            LocationBuilder.PlanCatalogue(plan);
            plan.PlanCity();
            Holes(plan);
            Carriageways(plan);
            Unseen();
            Floating();
            File.WriteAllLines(k_Report, s_Report);
        }

        static void Say(string line)
        {
            Debug.Log("[WalkAudit] " + line);
            s_Report.Add("## " + line);
        }

        static string Trail(Transform t)
        {
            string s = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
            return s;
        }

        /// <summary>Every 2 m over the land, every 0.4 m round the metro entrances: is there ground to stand on?</summary>
        static void Holes(WorldPlan plan)
        {
            var points = new List<Vector3>();
            for (float z = 4f; z < WorldGrid.k_SizeZ - 4f; z += 2f)
            for (float x = 4f; x < WorldGrid.k_SizeX - 4f; x += 2f)
            {
                float y = plan.Map.Sample(x, z);
                if (y > 0.5f) points.Add(new Vector3(x + 0.37f, y, z + 0.11f)); // off the edges between two triangles, where a ray can slip through
            }
            int coarse = points.Count;
            foreach (MetroStation st in plan.City.Stations)
                for (float dz = -14f; dz <= 14f; dz += 0.4f)
                for (float dx = -14f; dx <= 14f; dx += 0.4f)
                    points.Add(new Vector3(st.Entrance.x + dx + 0.07f, plan.Map.Sample(st.Entrance.x + dx, st.Entrance.z + dz), st.Entrance.z + dz + 0.03f));
            var commands = new NativeArray<RaycastCommand>(points.Count, Allocator.TempJob);
            var hits = new NativeArray<RaycastHit>(points.Count, Allocator.TempJob);
            for (int i = 0; i < points.Count; i++)
                commands[i] = new RaycastCommand(points[i] + Vector3.up * 2.5f, Vector3.down, QueryParameters.Default, i < coarse ? 8f : 22f);
            RaycastCommand.ScheduleBatch(commands, hits, 256).Complete();
            int open = 0, openMetro = 0;
            for (int i = 0; i < points.Count; i++)
            {
                if (hits[i].collider != null) continue;
                if (i < coarse) open++; else openMetro++;
                s_Report.Add($"hole at {points[i]:F1}");
            }
            commands.Dispose();
            hits.Dispose();
            Say($"holes: {open} of {coarse} places on land, {openMetro} of {points.Count - coarse} round the metro entrances have no ground");
        }

        /// <summary>A body standing every 2 m across every street: what is in its way?</summary>
        static void Carriageways(WorldPlan plan)
        {
            var blockers = new Dictionary<string, (int n, string first)>();
            int places = 0, blocked = 0, steps = 0;
            void Street(List<Vector3> path, float half, string name)
            {
                for (int i = 1; i < path.Count - 1; i++)
                {
                    Vector3 d = path[i + 1] - path[i - 1];
                    d.y = 0f;
                    Vector3 side = Vector3.Cross(Vector3.up, d.normalized);
                    for (int part = 0; part < 4; part++)
                    {
                        Vector3 centre = Vector3.Lerp(path[i], path[i + 1], part / 4f);
                        float last = float.NaN;
                        for (float o = -half; o <= half; o += 1f)
                        {
                            Vector3 p = centre + side * o;
                            float y = plan.Map.Sample(p.x, p.z);
                            places++;
                            foreach (Collider c in Physics.OverlapCapsule(new Vector3(p.x, y + 0.85f, p.z), new Vector3(p.x, y + 1.45f, p.z), 0.33f, ~0, QueryTriggerInteraction.Ignore))
                            {
                                if (c is TerrainCollider) continue;
                                blocked++;
                                string kind = System.Text.RegularExpressions.Regex.Replace(c.name, @"\d+", "#") + " " + c.GetType().Name;
                                blockers.TryGetValue(kind, out (int n, string first) tally);
                                blockers[kind] = (tally.n + 1, tally.first ?? $"{Trail(c.transform)} at {p:F0}");
                                s_Report.Add($"blocked {name} at {p.x:F1} {y:F1} {p.z:F1} by {Trail(c.transform)}");
                                break;
                            }
                            // The surface under the feet, for kerbs and slabs lying across the way.
                            if (!Physics.Raycast(new Vector3(p.x, y + 1.9f, p.z), Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            if (!float.IsNaN(last) && Mathf.Abs(hit.point.y - last) > 0.3f)
                            {
                                steps++;
                                s_Report.Add($"step of {hit.point.y - last:F2} m on {name} at {p.x:F1} {hit.point.y:F1} {p.z:F1} ({hit.collider.name})");
                            }
                            last = hit.point.y;
                        }
                    }
                }
            }
            for (int s = 0; s < plan.City.Streets.Count; s++) Street(plan.City.Streets[s], CityPlanner.k_StreetHalf - 0.5f, "street " + (s + 1));
            for (int s = 0; s < plan.Roads.Count; s++) Street(plan.Roads[s], RoadPlanner.k_HalfWidth - 0.5f, "road " + (s + 1));
            Say($"carriageways: {blocked} of {places} places blocked, {steps} steps over 0.3 m");
            foreach (KeyValuePair<string, (int n, string first)> b in blockers.OrderByDescending(b => b.Value.n).Take(40)) Say($"  {b.Value.n} x {b.Key}, first {b.Value.first}");
        }

        /// <summary>Solid colliders of which nothing is drawn.</summary>
        static void Unseen()
        {
            var kinds = new Dictionary<string, (int n, string first)>();
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c.isTrigger || c is TerrainCollider || c is CharacterController) continue;
                bool seen = false;
                Bounds bounds = c.bounds;
                foreach (Renderer r in c.GetComponentsInChildren<Renderer>())
                    if (r.enabled && r.bounds.size.x * 1.35f + 0.3f >= bounds.size.x && r.bounds.size.y * 1.35f + 0.3f >= bounds.size.y && r.bounds.size.z * 1.35f + 0.3f >= bounds.size.z) { seen = true; break; }
                if (seen) continue;
                string kind = System.Text.RegularExpressions.Regex.Replace(c.name, @"\d+", "#");
                kinds.TryGetValue(kind, out (int n, string first) tally);
                kinds[kind] = (tally.n + 1, tally.first ?? $"{Trail(c.transform)} at {bounds.center:F0} size {bounds.size:F1}");
                s_Report.Add($"unseen {Trail(c.transform)} at {bounds.center:F1} size {bounds.size:F1}");
            }
            Say($"unseen colliders: {kinds.Values.Sum(k => k.n)}");
            foreach (KeyValuePair<string, (int n, string first)> k in kinds.OrderByDescending(k => k.Value.n).Take(30)) Say($"  {k.Value.n} x {k.Key}, first {k.Value.first}");
        }

        /// <summary>
        /// Splits every mesh into the parts that touch each other; a part whose underside has nothing below it and nothing
        /// beside it hangs in the air. Furniture inside buildings is checked once per kind of building.
        /// </summary>
        static void Floating()
        {
            var parts = new Dictionary<Mesh, List<Bounds>>();
            var kinds = new Dictionary<string, (int n, string first)>();
            var seenIndoors = new HashSet<string>();
            int total = 0, looked = 0;
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
                Mesh mesh = filter.sharedMesh;
                Transform t = r.transform;
                string trail = Trail(t);
                if (trail.StartsWith("Ocean") || trail.StartsWith("Rivers") || trail.StartsWith("Far Land") || trail.Contains("Waterfall") || t.name == "Glass") continue; // panes have an air gap to their frames
                if (trail.Contains("/Inside "))
                {
                    GameObject source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.root.gameObject);
                    string key = System.Text.RegularExpressions.Regex.Replace(trail, @"^.*?/City [^/]*/[^/]*/", "");
                    if (source == null && trail.StartsWith("City/") && !trail.StartsWith("City/Streets") && !trail.StartsWith("City/Metro") && !seenIndoors.Add(key + t.localPosition + t.parent.localPosition)) continue;
                }
                bool model = !AssetDatabase.GetAssetPath(mesh).StartsWith("Assets/_Game/Data");
                if (!parts.TryGetValue(mesh, out List<Bounds> list)) parts[mesh] = list = model || mesh.vertexCount > 3000000 ? new List<Bounds> { mesh.bounds } : Clusters(mesh);
                foreach (Bounds b in list)
                {
                    looked++;
                    Vector3 c = t.TransformPoint(b.center), e = Vector3.Scale(b.extents, t.lossyScale);
                    e = new Vector3(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z));
                    Quaternion q = t.rotation;
                    // Anything that touches it from outside (its own collider is skipped by asking below and beside)?
                    bool held = false;
                    for (int k = 0; k < 5 && !held; k++)
                    {
                        Vector3 foot = t.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3(k == 0 ? 0f : k < 3 ? -0.9f : 0.9f, 0f, k == 0 ? 0f : k % 2 == 0 ? -0.9f : 0.9f)));
                        foot.y = r.bounds.min.y + (b.min.y - mesh.bounds.min.y) * Mathf.Abs(t.lossyScale.y);
                        held = Physics.Raycast(foot + Vector3.up * 0.25f, Vector3.down, 0.25f + k_Float, ~0, QueryTriggerInteraction.Ignore);
                        if (!held && Physics.Raycast(foot + Vector3.up * 60f, Vector3.down, out RaycastHit ground, 120f, 1 << 0, QueryTriggerInteraction.Ignore) && ground.collider is TerrainCollider) held = ground.point.y > foot.y - k_Float;
                    }
                    if (held) continue;
                    foreach (Collider other in Physics.OverlapBox(c, e + Vector3.one * 0.08f, q, ~0, QueryTriggerInteraction.Ignore))
                        if (other.transform != t && other.transform != t.parent) { held = true; break; }
                    if (held) continue;
                    total++;
                    string kind = System.Text.RegularExpressions.Regex.Replace(model ? t.parent != null ? t.parent.name : t.name : t.name, @"\d+", "#");
                    kinds.TryGetValue(kind, out (int n, string first) tally);
                    kinds[kind] = (tally.n + 1, tally.first ?? $"{trail} part at {c:F1} size {e * 2f:F2}");
                    s_Report.Add($"floating {trail} part at {c:F1} size {e * 2f:F2}");
                }
            }
            Say($"floating: {total} of {looked} parts");
            foreach (KeyValuePair<string, (int n, string first)> k in kinds.OrderByDescending(k => k.Value.n).Take(50)) Say($"  {k.Value.n} x {k.Key}, first {k.Value.first}");
        }

        /// <summary>Boxes round the groups of triangles that touch or nearly touch (0.06 m).</summary>
        static List<Bounds> Clusters(Mesh mesh)
        {
            Vector3[] v = mesh.vertices;
            int[] tris = mesh.triangles;
            var root = new int[v.Length];
            for (int i = 0; i < root.Length; i++) root[i] = i;
            int Find(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
            var at = new Dictionary<Vector3Int, int>(v.Length);
            for (int i = 0; i < v.Length; i++)
            {
                var key = Vector3Int.RoundToInt(v[i] * 100f);
                if (at.TryGetValue(key, out int same)) root[Find(i)] = Find(same);
                else at[key] = i;
            }
            for (int i = 0; i < tris.Length; i += 3)
            {
                int a = Find(tris[i]);
                root[Find(tris[i + 1])] = a;
                root[Find(tris[i + 2])] = a;
            }
            var boxes = new Dictionary<int, Bounds>();
            foreach (int i in tris)
            {
                int k = Find(i);
                if (boxes.TryGetValue(k, out Bounds b)) { b.Encapsulate(v[i]); boxes[k] = b; }
                else boxes[k] = new Bounds(v[i], Vector3.zero);
            }
            // Join boxes that touch: sweep along x.
            List<Bounds> list = boxes.Values.OrderBy(b => b.min.x).ToList();
            var group = new int[list.Count];
            for (int i = 0; i < group.Length; i++) group[i] = i;
            int Top(int i) { while (group[i] != i) i = group[i] = group[group[i]]; return i; }
            for (int i = 0; i < list.Count; i++)
            {
                Bounds grown = list[i];
                grown.Expand(0.12f);
                for (int j = i + 1; j < list.Count && list[j].min.x <= grown.max.x; j++)
                    if (grown.Intersects(list[j])) group[Top(j)] = Top(i);
            }
            var joined = new Dictionary<int, Bounds>();
            for (int i = 0; i < list.Count; i++)
            {
                int k = Top(i);
                if (joined.TryGetValue(k, out Bounds b)) { b.Encapsulate(list[i]); joined[k] = b; }
                else joined[k] = list[i];
            }
            return joined.Values.ToList();
        }
    }
}
