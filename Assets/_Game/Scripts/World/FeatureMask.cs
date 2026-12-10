using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// A 0..1 weight per map sample (roads, river beds), painted from polylines with a solid core and a soft
    /// edge. Same grid as the IslandMap, so tiles, splats and scatter all read the same answer.
    /// </summary>
    public class FeatureMask
    {
        readonly IslandMap m_Map;
        readonly float[] m_Weights;

        public FeatureMask(IslandMap map)
        {
            m_Map = map;
            m_Weights = new float[map.Width * map.Depth];
        }

        /// <summary>Paints a polyline: weight 1 within core metres, fading to 0 at core + falloff.</summary>
        public void Paint(IReadOnlyList<Vector3> path, System.Func<int, float> coreAt, float falloff)
        {
            for (int s = 0; s < path.Count - 1; s++)
            {
                Vector2 a = new Vector2(path[s].x, path[s].z), b = new Vector2(path[s + 1].x, path[s + 1].z);
                float core = coreAt(s), reach = core + falloff;
                int i0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach) / m_Map.Spacing), i1 = Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach) / m_Map.Spacing);
                int j0 = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - reach) / m_Map.Spacing), j1 = Mathf.CeilToInt((Mathf.Max(a.y, b.y) + reach) / m_Map.Spacing);
                for (int j = Mathf.Max(0, j0); j <= Mathf.Min(m_Map.Depth - 1, j1); j++)
                for (int i = Mathf.Max(0, i0); i <= Mathf.Min(m_Map.Width - 1, i1); i++)
                {
                    float d = Geometry.DistanceToSegment(new Vector2(i * m_Map.Spacing, j * m_Map.Spacing), a, b, out _);
                    if (d >= reach) continue;
                    float w = d <= core ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (d - core) / falloff);
                    int k = j * m_Map.Width + i;
                    if (w > m_Weights[k]) m_Weights[k] = w;
                }
            }
        }

        /// <summary>Bilinear weight at a world position.</summary>
        public float Sample(float x, float z)
        {
            float fx = Mathf.Clamp(x / m_Map.Spacing, 0f, m_Map.Width - 1.001f), fz = Mathf.Clamp(z / m_Map.Spacing, 0f, m_Map.Depth - 1.001f);
            int i = (int)fx, j = (int)fz;
            float tx = fx - i, tz = fz - j;
            float a = m_Weights[j * m_Map.Width + i], b = m_Weights[j * m_Map.Width + i + 1];
            float c = m_Weights[(j + 1) * m_Map.Width + i], d = m_Weights[(j + 1) * m_Map.Width + i + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
        }
    }

    /// <summary>Small geometry helpers shared by the planners.</summary>
    public static class Geometry
    {
        /// <summary>Distance from p to segment ab; t is the position along the segment (0..1).</summary>
        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a;
            float lengthSq = ab.sqrMagnitude;
            t = lengthSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Chaikin corner cutting: smooths a polyline, keeping its end points.</summary>
        public static List<Vector3> Smooth(List<Vector3> points, int iterations)
        {
            for (int n = 0; n < iterations && points.Count > 2; n++)
            {
                var next = new List<Vector3>(points.Count * 2) { points[0] };
                for (int i = 0; i < points.Count - 1; i++)
                {
                    next.Add(Vector3.Lerp(points[i], points[i + 1], 0.25f));
                    next.Add(Vector3.Lerp(points[i], points[i + 1], 0.75f));
                }
                next.Add(points[points.Count - 1]);
                points = next;
            }
            return points;
        }

        public static float Length(IReadOnlyList<Vector3> path)
        {
            float length = 0f;
            for (int i = 0; i < path.Count - 1; i++)
                length += Vector2.Distance(new Vector2(path[i].x, path[i].z), new Vector2(path[i + 1].x, path[i + 1].z));
            return length;
        }
    }
}
