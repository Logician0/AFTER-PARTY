using System.Collections.Generic;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Finds the way to a place on a grid of crossing costs: roads are cheap, open land dearer, buildings and water a
    /// last resort, so there is always a way. Pure and free of Unity objects, so it runs on a worker thread.
    /// </summary>
    public static class MapRoute
    {
        public const byte k_Road = 1, k_Trail = 2, k_City = 5, k_Wild = 8, k_Steep = 24, k_River = 50, k_Building = 70, k_Sea = 250;

        static readonly (int x, int y, float cost)[] k_Steps =
        {
            (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f), (1, 1, 1.4142f), (-1, 1, 1.4142f), (1, -1, 1.4142f), (-1, -1, 1.4142f),
        };

        /// <summary>Way from one world point to another as world points (both ends included).</summary>
        public static List<Vector2> Find(byte[] costs, int width, float cell, Vector2 from, Vector2 to)
        {
            int height = costs.Length / width;
            int Cell(Vector2 p) => Mathf.Clamp((int)(p.y / cell), 0, height - 1) * width + Mathf.Clamp((int)(p.x / cell), 0, width - 1);
            int start = Cell(from), goal = Cell(to), gx = goal % width, gy = goal / width;
            var known = new float[costs.Length];
            var back = new int[costs.Length];
            for (int i = 0; i < known.Length; i++) known[i] = float.MaxValue;
            var open = new Heap();
            known[start] = 0f;
            back[start] = -1;
            open.Push(start, 0f);
            while (open.Count > 0)
            {
                int at = open.Pop(out float order);
                if (at == goal) break;
                int x = at % width, y = at / width;
                if (order > known[at] + Left(x, y) + 0.01f) continue; // found again cheaper since
                foreach ((int dx, int dy, float step) in k_Steps)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                    int next = ny * width + nx;
                    float cost = known[at] + step * 0.5f * (costs[at] + costs[next]);
                    if (cost >= known[next]) continue;
                    known[next] = cost;
                    back[next] = at;
                    open.Push(next, cost + Left(nx, ny));
                }
            }

            var path = new List<Vector2> { to };
            for (int at = back[goal]; at >= 0 && at != start; at = back[at]) path.Add(new Vector2((at % width + 0.5f) * cell, (at / width + 0.5f) * cell));
            path.Add(from);
            path.Reverse();
            return Smooth(Simplify(path, cell * 0.6f));

            float Left(int x, int y)
            {
                int dx = Mathf.Abs(x - gx), dy = Mathf.Abs(y - gy);
                return Mathf.Max(dx, dy) + 0.4142f * Mathf.Min(dx, dy); // never more than by road
            }
        }

        /// <summary>Drops points that lie within tolerance of the line between their neighbours (Douglas and Peucker).</summary>
        public static List<Vector2> Simplify(List<Vector2> path, float tolerance)
        {
            if (path.Count < 3) return path;
            var keep = new bool[path.Count];
            keep[0] = keep[path.Count - 1] = true;
            var spans = new Stack<(int a, int b)>();
            spans.Push((0, path.Count - 1));
            while (spans.Count > 0)
            {
                (int a, int b) = spans.Pop();
                float worst = tolerance;
                int at = -1;
                for (int i = a + 1; i < b; i++)
                {
                    float d = Distance(path[i], path[a], path[b], out _);
                    if (d > worst) (worst, at) = (d, i);
                }
                if (at < 0) continue;
                keep[at] = true;
                spans.Push((a, at));
                spans.Push((at, b));
            }
            var kept = new List<Vector2>();
            for (int i = 0; i < path.Count; i++) if (keep[i]) kept.Add(path[i]);
            return kept;
        }

        /// <summary>Cuts the corners once so that the line bends instead of breaking.</summary>
        static List<Vector2> Smooth(List<Vector2> path)
        {
            if (path.Count < 3) return path;
            const float cut = 6f; // metres
            var round = new List<Vector2> { path[0] };
            for (int i = 1; i < path.Count - 1; i++)
            {
                float a = Mathf.Min(0.5f, cut / Mathf.Max(0.1f, Vector2.Distance(path[i], path[i - 1]))), b = Mathf.Min(0.5f, cut / Mathf.Max(0.1f, Vector2.Distance(path[i], path[i + 1])));
                Vector2 into = Vector2.Lerp(path[i], path[i - 1], a), off = Vector2.Lerp(path[i], path[i + 1], b);
                round.Add(into);
                round.Add((into + off) * 0.25f + path[i] * 0.5f);
                round.Add(off);
            }
            round.Add(path[path.Count - 1]);
            return round;
        }

        /// <summary>Nearest point of the path: its distance, the segment it is on and the point itself.</summary>
        public static float Nearest(IReadOnlyList<Vector2> path, Vector2 p, out int segment, out Vector2 point)
        {
            float best = float.MaxValue;
            segment = 0;
            point = p;
            for (int i = 0; i < path.Count - 1; i++)
            {
                float d = Distance(p, path[i], path[i + 1], out float t);
                if (d >= best) continue;
                (best, segment, point) = (d, i, Vector2.Lerp(path[i], path[i + 1], t));
            }
            return best;
        }

        static float Distance(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a;
            float length = ab.sqrMagnitude;
            t = length < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / length);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Smallest first queue.</summary>
        class Heap
        {
            readonly List<(int item, float order)> m_Items = new List<(int, float)>(4096);

            public int Count => m_Items.Count;

            public void Push(int item, float order)
            {
                m_Items.Add((item, order));
                int i = m_Items.Count - 1;
                while (i > 0 && m_Items[(i - 1) / 2].order > m_Items[i].order)
                {
                    (m_Items[i], m_Items[(i - 1) / 2]) = (m_Items[(i - 1) / 2], m_Items[i]);
                    i = (i - 1) / 2;
                }
            }

            public int Pop(out float order)
            {
                (int item, float first) = m_Items[0];
                order = first;
                int last = m_Items.Count - 1;
                m_Items[0] = m_Items[last];
                m_Items.RemoveAt(last);
                for (int i = 0; ;)
                {
                    int small = i, left = i * 2 + 1;
                    if (left < last && m_Items[left].order < m_Items[small].order) small = left;
                    if (left + 1 < last && m_Items[left + 1].order < m_Items[small].order) small = left + 1;
                    if (small == i) break;
                    (m_Items[i], m_Items[small]) = (m_Items[small], m_Items[i]);
                    i = small;
                }
                return item;
            }
        }
    }
}
