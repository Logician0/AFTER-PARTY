using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>One river: centre line with the water surface height (y) and width per point.</summary>
    public class River
    {
        public List<Vector3> Path = new List<Vector3>();
        public List<float> Widths = new List<float>();
        /// <summary>0 for ordinary sloped banks, 1 for the steep walled gorge below a waterfall (D-152).</summary>
        public List<float> Gorge = new List<float>();
        /// <summary>Path points after which the water drops straight down to the next point.</summary>
        public List<int> Lips = new List<int>();
    }

    /// <summary>One vertical drop of a river (D-152).</summary>
    public struct Waterfall
    {
        public Vector3 Top;      // middle of the lip, at the upper water surface
        public Vector3 Forward;  // the way the water leaps (level)
        public float PoolY;      // water surface of the pool below
        public float Width;
        public float Drop => Top.y - PoolY;
    }

    /// <summary>
    /// Rivers (Bible 7.5): start high in the mountains, follow the cheapest mostly downhill way on a coarse grid to the sea
    /// (through the lowest pass of any hollow, never through the keep dry area), get smoothed, then carve a bed and banks into the map. The water
    /// surface never rises downstream. Deterministic from the map.
    /// </summary>
    public static class RiverPlanner
    {
        const int k_Step = 10;            // map samples per coarse cell (about 19.5 m)
        const float k_MinSourceGap = 700f;

        static readonly Vector2Int[] k_Dirs =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1),
        };

        public static List<River> Plan(IslandMap map, int count, System.Func<Vector2, bool> keepDry, float minSourceHeight = 110f)
        {
            int step = Mathf.Max(1, k_Step * map.SamplesPerTile / 256);
            int w = (map.Width - 1) / step + 1, d = (map.Depth - 1) / step + 1;
            float H(Vector2Int c) => map[c.x * step, c.y * step];

            // Sources: highest coarse cells, spaced apart.
            var candidates = new List<Vector2Int>();
            for (int j = 0; j < d; j++)
            for (int i = 0; i < w; i++)
                if (map[i * step, j * step] > minSourceHeight) candidates.Add(new Vector2Int(i, j));
            candidates.Sort((a, b) => H(b).CompareTo(H(a)) != 0 ? H(b).CompareTo(H(a)) : (a.x * 10000 + a.y).CompareTo(b.x * 10000 + b.y));

            var rivers = new List<River>();
            var used = new Dictionary<Vector2Int, float>(); // cell -> water surface of the river through it
            var sources = new List<Vector2>();
            foreach (Vector2Int source in candidates)
            {
                if (rivers.Count >= count) break;
                var p = new Vector2(source.x * step * map.Spacing, source.y * step * map.Spacing);
                if (sources.Exists(s => Vector2.Distance(s, p) < k_MinSourceGap)) continue;
                List<Vector2Int> cells = Trace(source, w, d, H, used, c => keepDry(new Vector2(c.x * step * map.Spacing, c.y * step * map.Spacing)));
                if (cells == null) continue;
                sources.Add(p);
                River river = Build(cells, step, map);
                // Chaikin (3 passes) makes about 8 points per cell.
                for (int i = 0; i < cells.Count; i++)
                    if (!used.ContainsKey(cells[i])) used[cells[i]] = river.Path[Mathf.Min(i * 8, river.Path.Count - 1)].y;
                rivers.Add(river);
            }
            return rivers;
        }

        /// <summary>
        /// Cheapest way down to the sea (or into an earlier river): Dijkstra where climbing costs far more than
        /// distance, so the path follows valleys and crosses a hollow at its lowest pass instead of filling it.
        /// </summary>
        static List<Vector2Int> Trace(Vector2Int start, int w, int d, System.Func<Vector2Int, float> height, Dictionary<Vector2Int, float> otherRivers, System.Func<Vector2Int, bool> blocked)
        {
            var cost = new Dictionary<Vector2Int, float> { [start] = 0f };
            var parent = new Dictionary<Vector2Int, Vector2Int>();
            var open = new SortedSet<(float, int, int)> { (0f, start.x, start.y) };
            while (open.Count > 0 && cost.Count < 200000)
            {
                (float c, int cx, int cy) = open.Min;
                open.Remove(open.Min);
                var current = new Vector2Int(cx, cy);
                if (c > cost[current]) continue;
                if (height(current) < -1f || (current != start && otherRivers.ContainsKey(current)))
                {
                    var path = new List<Vector2Int>();
                    for (Vector2Int k = current; ; k = parent[k]) { path.Add(k); if (k == start) break; }
                    path.Reverse();
                    return path.Count > 20 ? path : null;
                }
                foreach (Vector2Int dir in k_Dirs)
                {
                    Vector2Int next = current + dir;
                    if (next.x < 0 || next.y < 0 || next.x >= w || next.y >= d || blocked(next)) continue;
                    // Join another river only where its water is lower than the ground here; never cross it.
                    if (otherRivers.TryGetValue(next, out float theirs) && theirs > height(current) - 1f) continue;
                    float rise = height(next) - height(current);
                    float step = (dir.x != 0 && dir.y != 0 ? 1.4142f : 1f) + Mathf.Max(0f, rise) * 40f + Mathf.Max(0f, -rise) * 0.05f;
                    float total = c + step;
                    if (cost.TryGetValue(next, out float old) && old <= total) continue;
                    cost[next] = total;
                    parent[next] = current;
                    open.Add((total, next.x, next.y));
                }
            }
            return null;
        }

        static River Build(List<Vector2Int> cells, int step, IslandMap map)
        {
            var points = new List<Vector3>();
            foreach (Vector2Int c in cells) points.Add(new Vector3(c.x * step * map.Spacing, 0f, c.y * step * map.Spacing));
            points = Geometry.Smooth(points, 3);

            var river = new River();
            float surface = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                float fraction = i / (float)(points.Count - 1);
                float width = Mathf.Lerp(4f, 18f, fraction * fraction);
                // Lowest ground across the bed and both banks (near and 20 m out): water never sits above a bank,
                // on hillsides or on the ridge crest where a river starts; there the channel cuts a notch.
                Vector3 forward = points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)];
                Vector3 across = Vector3.Cross(Vector3.up, forward.normalized);
                float ground = map.Sample(points[i].x, points[i].z);
                foreach (float reach in new[] { width * 0.5f + 8f, width * 0.5f + 20f })
                foreach (float sign in new[] { -1f, 1f })
                    ground = Mathf.Min(ground, map.Sample(points[i].x + across.x * reach * sign, points[i].z + across.z * reach * sign));
                surface = Mathf.Max(WorldGrid.k_SeaLevel, Mathf.Min(surface, ground - 0.6f));
                river.Path.Add(new Vector3(points[i].x, surface, points[i].z));
                river.Widths.Add(width);
                river.Gorge.Add(0f);
            }
            return river;
        }

        /// <summary>How far past the lip point the rock still stands at the upper level; the water leaps from there.</summary>
        public const float k_LipReach = 2f;

        /// <summary>
        /// Turns the steepest wild reach of all rivers into a real waterfall in two drops (Owner, D-152): the river keeps
        /// its level up to a lip, falls into an upper pool, and from that pool's lip into a wide plunge pool. Levels only
        /// go down from the planned surface, so the ground is cut into a gorge and water never stands above its banks.
        /// Returns the index of the river, or -1 when no reach falls at least 12 m. foot is the path point below the pool.
        /// </summary>
        public static int CutFalls(List<River> rivers, System.Func<Vector3, bool> allowed, List<Waterfall> falls, out int foot)
        {
            int river = -1, from = 0;
            foot = 0;
            float best = 12f;
            for (int r = 0; r < rivers.Count; r++)
            {
                List<Vector3> path = rivers[r].Path;
                float start = 0f;
                for (int a = 0; a < path.Count - 2; a++)
                {
                    if (a > 0) start += Flat(path[a] - path[a - 1]).magnitude;
                    if (start < 300f || !allowed(path[a])) continue; // a stream needs some length before it can feed a fall
                    float run = 0f;
                    for (int b = a + 1; b < path.Count - 20; b++)
                    {
                        run += Flat(path[b] - path[b - 1]).magnitude;
                        if (run > 80f) break;
                        if (run < 60f || !allowed(path[b])) continue;
                        float drop = path[a].y - path[b].y;
                        if (drop > best + 0.01f) { best = drop; river = r; from = a; foot = b; }
                    }
                }
            }
            if (river < 0) return -1;

            River cut = rivers[river];
            int middle = from + Mathf.RoundToInt((foot - from) * 0.4f);
            float upper = cut.Path[middle].y, lower = cut.Path[foot].y;
            for (int i = from + 1; i <= foot; i++)
            {
                bool first = i <= middle;
                cut.Path[i] = new Vector3(cut.Path[i].x, first ? upper : lower, cut.Path[i].z);
                float t = first ? (i - from) / (float)(middle - from) : (i - middle) / (float)(foot - middle);
                cut.Widths[i] = Mathf.Max(cut.Widths[i], first ? Mathf.Lerp(10f, 9f, t) + 4f * Mathf.Sin(t * Mathf.PI) : Mathf.Lerp(14f, 7f, t) + 9f * Mathf.Sin(t * Mathf.PI));
                cut.Gorge[i] = 1f;
            }
            for (int k = 0; k < 8 && from - k >= 0; k++) cut.Widths[from - k] = Mathf.Max(cut.Widths[from - k], Mathf.Lerp(8f, 5f, k / 8f));
            for (int k = 1; k <= 14 && foot + k < cut.Path.Count; k++) cut.Gorge[foot + k] = 1f - k / 15f;
            foreach (int lip in new[] { from, middle })
            {
                cut.Lips.Add(lip);
                Vector3 forward = Flat(cut.Path[lip + 1] - cut.Path[lip]).normalized;
                falls.Add(new Waterfall { Top = cut.Path[lip] + forward * k_LipReach, Forward = forward, PoolY = cut.Path[lip + 1].y, Width = cut.Widths[lip] });
            }
            return river;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Height of the bank over the water edge, d metres out: a gentle slope, or a ledge and then a cliff in a gorge.</summary>
        static float Bank(float d, float gorge) => Mathf.Lerp(d * 0.45f, Mathf.Min(d, 5f) * 0.2f + Mathf.Max(0f, d - 5f) * 2f, gorge);

        /// <summary>
        /// Lowers the map along the river: bed under the water, sloped banks beside it. Each sample takes its shape
        /// from the nearest stretch of river only, so a steep reach never cuts into the banks just upstream.
        /// </summary>
        public static void Carve(IslandMap map, River river, FeatureMask wetMask)
        {
            var nearest = new Dictionary<int, (float dist, float target)>();
            for (int s = 0; s < river.Path.Count - 1; s++)
            {
                Vector3 a3 = river.Path[s], b3 = river.Path[s + 1];
                Vector2 a = new Vector2(a3.x, a3.z), b = new Vector2(b3.x, b3.z);
                float reach = Mathf.Max(river.Widths[s], river.Widths[s + 1]) * 0.5f + Mathf.Lerp(25f, 40f, Mathf.Max(river.Gorge[s], river.Gorge[s + 1]));
                bool lip = river.Lips.Contains(s);
                float length = Vector2.Distance(a, b);
                int i0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach) / map.Spacing), i1 = Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach) / map.Spacing);
                int j0 = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - reach) / map.Spacing), j1 = Mathf.CeilToInt((Mathf.Max(a.y, b.y) + reach) / map.Spacing);
                for (int j = Mathf.Max(0, j0); j <= Mathf.Min(map.Depth - 1, j1); j++)
                for (int i = Mathf.Max(0, i0); i <= Mathf.Min(map.Width - 1, i1); i++)
                {
                    float dist = Geometry.DistanceToSegment(new Vector2(i * map.Spacing, j * map.Spacing), a, b, out float t);
                    int k = j * map.Width + i;
                    if (dist > reach || (nearest.TryGetValue(k, out var best) && best.dist <= dist)) continue;
                    float half = Mathf.Lerp(river.Widths[s], river.Widths[s + 1], t) * 0.5f;
                    if (lip) half = (t * length < k_LipReach ? river.Widths[s] : river.Widths[s + 1]) * 0.5f;
                    float surface = lip ? (t * length < k_LipReach ? a3.y : b3.y) : Mathf.Lerp(a3.y, b3.y, t);
                    float gorge = lip ? (t * length < k_LipReach ? river.Gorge[s] : 1f) : Mathf.Lerp(river.Gorge[s], river.Gorge[s + 1], t);
                    float bed = surface - Mathf.Lerp(1.2f, 2.5f, s / (float)river.Path.Count);
                    float target = dist <= half ? Mathf.Lerp(bed, surface - 0.3f, Mathf.Pow(dist / half, 4f)) : surface - 0.3f + Bank(dist - half, gorge);
                    nearest[k] = (dist, target);
                }
            }
            foreach (KeyValuePair<int, (float dist, float target)> entry in nearest)
                map.LowerTo(entry.Key % map.Width, entry.Key / map.Width, entry.Value.target);
            wetMask.Paint(river.Path, s => river.Widths[s] * 0.5f + 1.5f, 5f);
        }
    }
}
