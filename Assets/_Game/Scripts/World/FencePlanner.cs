using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>A way through the jungle fence: wide where an island road passes, narrow for people on foot.</summary>
    public struct FenceGate
    {
        public Vector3 Position;
        public float Yaw;      // local +z looks out into the jungle
        public float Width;
        public bool Road;
    }

    /// <summary>The fence between the cities and the jungle: unbroken runs of posts and the gates between them.</summary>
    public class FencePlan
    {
        public readonly List<List<Vector3>> Runs = new List<List<Vector3>>(); // post feet about k_Panel apart
        public readonly List<FenceGate> Gates = new List<FenceGate>();
    }

    /// <summary>
    /// Fences the jungle off from every city (Owner, D-152). The line follows each city's soft edge k_FenceOut metres out
    /// (marching squares over DistrictMap.CityDepth). It stops at the sea, rivers, cliffs and building pads, opens with a gate
    /// where an island road passes and leaves a foot gate about every 200 m, so nobody is ever shut in. Pure and deterministic.
    /// </summary>
    public static class FencePlanner
    {
        public const float k_Panel = 3f;
        public const float k_Height = 2.6f;
        const float k_Cell = 10f;
        const int k_FootGateEvery = 66;  // panels between two foot gates
        const float k_RoadClear = 7f;    // island road half width plus shoulder and gate posts

        public static FencePlan Plan(WorldPlan plan)
        {
            var result = new FencePlan();
            foreach (List<Vector2> line in Contours())
            {
                List<Vector2> posts = Resample(line);
                var run = new List<Vector3>();
                int since = k_FootGateEvery / 2;
                bool onRoad = false;
                Vector2 roadIn = default;
                for (int i = 0; i < posts.Count; i++)
                {
                    Vector2 p = posts[i];
                    bool road = NearRoad(plan, p, k_RoadClear);
                    if (road != onRoad)
                    {
                        if (road) roadIn = i > 0 ? posts[i - 1] : p;
                        else AddGate(plan, result, roadIn, p, true);
                        onRoad = road;
                    }
                    if (road || !Stands(plan, p)) { End(); continue; }
                    var foot = new Vector3(p.x, plan.Map.Sample(p.x, p.y), p.y);
                    if (run.Count > 0 && Mathf.Abs(foot.y - run[run.Count - 1].y) > k_Panel * 1.1f) End(); // a cliff is fence enough
                    run.Add(foot);
                    if (++since < k_FootGateEvery || run.Count < 4 || i + 1 >= posts.Count || !Stands(plan, posts[i + 1]) || NearRoad(plan, posts[i + 1], k_RoadClear)) continue;
                    if (Mathf.Abs(plan.Map.Sample(posts[i + 1].x, posts[i + 1].y) - foot.y) > 0.8f) continue; // not on a slope
                    AddGate(plan, result, p, posts[i + 1], false);
                    End();
                    since = 0;
                }
                End();

                void End()
                {
                    if (run.Count >= 2) result.Runs.Add(run);
                    run = new List<Vector3>();
                }
            }
            return result;
        }

        /// <summary>Dry, open ground where a post can stand.</summary>
        static bool Stands(WorldPlan plan, Vector2 p) =>
            plan.Map.Sample(p.x, p.y) > 1.2f && plan.WetMask.Sample(p.x, p.y) < 0.05f && !plan.TryGetPad(p.x, p.y, 3f, out _) && !plan.InPlace(p.x, p.y, 1.5f)
            && !plan.InFront(p.x, p.y) && !DistrictMap.InCityCore(p.x, p.y);

        static bool NearRoad(WorldPlan plan, Vector2 p, float within)
        {
            if (plan.RoadMask.Sample(p.x, p.y) > 0.3f) return true; // a city street that runs out through the fence
            foreach (List<Vector3> road in plan.Roads)
                for (int i = 0; i < road.Count; i++)
                {
                    float dx = road[i].x - p.x, dz = road[i].z - p.y;
                    if (dx * dx + dz * dz < within * within) return true;
                }
            return false;
        }

        static void AddGate(WorldPlan plan, FencePlan result, Vector2 a, Vector2 b, bool road)
        {
            Vector2 mid = (a + b) * 0.5f, along = b - a;
            float width = along.magnitude;
            if (width < 1f || width > 60f) return;
            var normal = new Vector2(-along.y, along.x) / width;
            if (DistrictMap.CityDepth(mid.x + normal.x * 3f, mid.y + normal.y * 3f) > DistrictMap.CityDepth(mid.x, mid.y)) normal = -normal;
            result.Gates.Add(new FenceGate
            {
                Position = new Vector3(mid.x, plan.Map.Sample(mid.x, mid.y), mid.y), Yaw = Mathf.Atan2(normal.x, normal.y) * Mathf.Rad2Deg, Width = width, Road = road,
            });
        }

        /// <summary>Lines of CityDepth = -k_FenceOut over the whole island, joined end to end.</summary>
        static List<List<Vector2>> Contours()
        {
            int w = Mathf.CeilToInt(WorldGrid.k_SizeX / k_Cell) + 1, h = Mathf.CeilToInt(WorldGrid.k_SizeZ / k_Cell) + 1;
            var v = new float[w, h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
                v[i, j] = i == 0 || j == 0 || i == w - 1 || j == h - 1 ? -1f : DistrictMap.CityDepth(i * k_Cell, j * k_Cell) + DistrictMap.k_FenceOut;

            // Each crossed grid edge is a point; each cell joins its crossed edges in pairs.
            var points = new Dictionary<long, Vector2>();
            var links = new Dictionary<long, List<long>>();
            long Edge(int i, int j, bool up)
            {
                long key = ((long)j * w + i) * 2 + (up ? 1 : 0);
                if (!points.ContainsKey(key))
                {
                    float a = v[i, j], b = up ? v[i, j + 1] : v[i + 1, j], t = a / (a - b);
                    points[key] = new Vector2(i + (up ? 0f : t), j + (up ? t : 0f)) * k_Cell;
                    links[key] = new List<long>();
                }
                return key;
            }
            void Join(long a, long b) { links[a].Add(b); links[b].Add(a); }
            for (int j = 0; j < h - 1; j++)
            for (int i = 0; i < w - 1; i++)
            {
                var crossed = new List<long>();
                if (v[i, j] >= 0f != v[i + 1, j] >= 0f) crossed.Add(Edge(i, j, false));
                if (v[i + 1, j] >= 0f != v[i + 1, j + 1] >= 0f) crossed.Add(Edge(i + 1, j, true));
                if (v[i, j + 1] >= 0f != v[i + 1, j + 1] >= 0f) crossed.Add(Edge(i, j + 1, false));
                if (v[i, j] >= 0f != v[i, j + 1] >= 0f) crossed.Add(Edge(i, j, true));
                for (int k = 0; k + 1 < crossed.Count; k += 2) Join(crossed[k], crossed[k + 1]);
            }

            var lines = new List<List<Vector2>>();
            var seen = new HashSet<long>();
            var keys = new List<long>(points.Keys);
            keys.Sort();
            foreach (long start in keys)
            {
                if (!seen.Add(start)) continue;
                var line = new List<Vector2> { points[start] };
                long at = start;
                while (true)
                {
                    long next = -1;
                    foreach (long n in links[at]) if (seen.Add(n)) { next = n; break; }
                    if (next < 0) break;
                    line.Add(points[next]);
                    at = next;
                }
                if (links[at].Contains(start)) line.Add(points[start]); // close the loop
                if (line.Count > 4) lines.Add(line);
            }
            return lines;
        }

        /// <summary>Points k_Panel apart along a line.</summary>
        static List<Vector2> Resample(List<Vector2> line)
        {
            var result = new List<Vector2> { line[0] };
            float left = k_Panel;
            for (int i = 1; i < line.Count; i++)
            {
                Vector2 a = line[i - 1], b = line[i];
                float length = Vector2.Distance(a, b), t = 0f;
                while (length - t >= left)
                {
                    t += left;
                    result.Add(Vector2.Lerp(a, b, t / length));
                    left = k_Panel;
                }
                left -= length - t;
            }
            return result;
        }
    }
}
