using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Dirt roads (Bible 7.5): A* over a coarse grid that prefers gentle slopes and avoids the sea and river
    /// beds (it fords a river only when it must), smoothed, with a smoothed height profile that the map is
    /// flattened to. Deterministic.
    /// </summary>
    public static class RoadPlanner
    {
        public const float k_HalfWidth = 3f;
        public const float k_Shoulder = 7f;
        const int k_Step = 10;

        public static List<Vector3> Plan(IslandMap map, FeatureMask wetMask, Vector3 from, Vector3 to)
        {
            int step = Mathf.Max(1, k_Step * map.SamplesPerTile / 256);
            float cell = step * map.Spacing;
            int w = (map.Width - 1) / step + 1, d = (map.Depth - 1) / step + 1;
            var start = new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(from.x / cell), 0, w - 1), Mathf.Clamp(Mathf.RoundToInt(from.z / cell), 0, d - 1));
            var goal = new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(to.x / cell), 0, w - 1), Mathf.Clamp(Mathf.RoundToInt(to.z / cell), 0, d - 1));

            float H(int i, int j) => map[i * step, j * step];
            var cost = new float[w * d];
            var parent = new int[w * d];
            for (int k = 0; k < cost.Length; k++) { cost[k] = float.MaxValue; parent[k] = -1; }
            var open = new MinHeap();
            int startIndex = start.y * w + start.x, goalIndex = goal.y * w + goal.x;
            cost[startIndex] = 0f;
            open.Push(startIndex, 0f);

            while (open.Count > 0)
            {
                int current = open.Pop(out float _);
                if (current == goalIndex) break;
                int ci = current % w, cj = current / w;
                for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    int ni = ci + di, nj = cj + dj;
                    if (ni < 0 || nj < 0 || ni >= w || nj >= d) continue;
                    float h = H(ni, nj);
                    if (h < 0.8f) continue; // never into the sea
                    float run = cell * (di != 0 && dj != 0 ? 1.4142f : 1f);
                    float slope = Mathf.Abs(h - H(ci, cj)) / run;
                    float step01 = run * (1f + 150f * slope * slope)
                                   + (wetMask.Sample(ni * cell, nj * cell) > 0.5f ? 400f : 0f)  // ford only if needed
                                   + Mathf.Max(0f, h - 120f) * 2f;                              // stay out of the mountains
                    int next = nj * w + ni;
                    float total = cost[current] + step01;
                    if (total >= cost[next]) continue;
                    cost[next] = total;
                    parent[next] = current;
                    float heuristic = Vector2.Distance(new Vector2(ni, nj), goal) * cell;
                    open.Push(next, total + heuristic);
                }
            }
            if (parent[goalIndex] < 0 && goalIndex != startIndex) return null;

            var points = new List<Vector3>();
            for (int k = goalIndex; k >= 0; k = parent[k]) points.Add(new Vector3(k % w * cell, 0f, k / w * cell));
            points.Reverse();
            points[0] = new Vector3(from.x, 0f, from.z);
            points[points.Count - 1] = new Vector3(to.x, 0f, to.z);
            points = Geometry.Smooth(points, 3);

            // Height profile: ground height, smoothed along the road so it does not follow every bump.
            var heights = new float[points.Count];
            for (int i = 0; i < points.Count; i++) heights[i] = map.Sample(points[i].x, points[i].z);
            for (int i = 0; i < points.Count; i++)
            {
                float sum = 0f;
                int n = 0;
                for (int k = Mathf.Max(0, i - 10); k <= Mathf.Min(points.Count - 1, i + 10); k++) { sum += heights[k]; n++; }
                points[i] = new Vector3(points[i].x, Mathf.Max(0.6f, sum / n) + 0.05f, points[i].z);
            }
            return points;
        }

        /// <summary>Flattens the map to the road: exact under the road, blended over the shoulder.</summary>
        public static void Flatten(IslandMap map, List<Vector3> road, FeatureMask roadMask) => Flatten(map, road, roadMask, k_HalfWidth, k_Shoulder);

        /// <summary>Flattens to a road of the given half width and shoulder (city streets are wider, D-146).</summary>
        public static void Flatten(IslandMap map, List<Vector3> road, FeatureMask roadMask, float halfWidth, float shoulder)
        {
            float reach = halfWidth + shoulder;
            for (int s = 0; s < road.Count - 1; s++)
            {
                Vector3 a3 = road[s], b3 = road[s + 1];
                Vector2 a = new Vector2(a3.x, a3.z), b = new Vector2(b3.x, b3.z);
                int i0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach) / map.Spacing), i1 = Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach) / map.Spacing);
                int j0 = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - reach) / map.Spacing), j1 = Mathf.CeilToInt((Mathf.Max(a.y, b.y) + reach) / map.Spacing);
                for (int j = Mathf.Max(0, j0); j <= Mathf.Min(map.Depth - 1, j1); j++)
                for (int i = Mathf.Max(0, i0); i <= Mathf.Min(map.Width - 1, i1); i++)
                {
                    float dist = Geometry.DistanceToSegment(new Vector2(i * map.Spacing, j * map.Spacing), a, b, out float t);
                    if (dist >= reach) continue;
                    float weight = dist <= halfWidth ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (dist - halfWidth) / shoulder);
                    map.BlendTo(i, j, Mathf.Lerp(a3.y, b3.y, t) - 0.05f, weight);
                }
            }
            roadMask.Paint(road, _ => halfWidth, 2.5f);
        }

        /// <summary>Binary min heap of (index, priority).</summary>
        sealed class MinHeap
        {
            readonly List<(int index, float priority)> m_Items = new List<(int, float)>();
            public int Count => m_Items.Count;

            public void Push(int index, float priority)
            {
                m_Items.Add((index, priority));
                int c = m_Items.Count - 1;
                while (c > 0)
                {
                    int p = (c - 1) / 2;
                    if (m_Items[p].priority <= m_Items[c].priority) break;
                    (m_Items[p], m_Items[c]) = (m_Items[c], m_Items[p]);
                    c = p;
                }
            }

            public int Pop(out float priority)
            {
                (int index, float pr) top = m_Items[0];
                int last = m_Items.Count - 1;
                m_Items[0] = m_Items[last];
                m_Items.RemoveAt(last);
                int c = 0;
                while (true)
                {
                    int l = c * 2 + 1, r = l + 1, m = c;
                    if (l < m_Items.Count && m_Items[l].priority < m_Items[m].priority) m = l;
                    if (r < m_Items.Count && m_Items[r].priority < m_Items[m].priority) m = r;
                    if (m == c) break;
                    (m_Items[m], m_Items[c]) = (m_Items[c], m_Items[m]);
                    c = m;
                }
                priority = top.pr;
                return top.index;
            }
        }
    }
}
