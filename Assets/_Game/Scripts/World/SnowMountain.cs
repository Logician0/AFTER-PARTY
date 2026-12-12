using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// The snow mountain that fills the empty south east (Owner, D-154): a bent summit ridge with spurs, roughened with
    /// ridged noise and then worn by thousands of simulated water drops, so gullies, buttresses and scree fans form the way
    /// they do on real mountains. It reaches past the old coast: its ridges end as headlands and cliffs in the sea. Deterministic. The climate part (Cold) needs no height data, so the game uses it too.
    /// </summary>
    public sealed class SnowMountain
    {
        public const float k_Summit = 268f;                 // m above the sea
        public static readonly Vector2 k_Peak = new Vector2(3825f, 745f);
        /// <summary>World box that holds the whole mountain.</summary>
        public static readonly Rect k_Area = Rect.MinMaxRect(3240f, 110f, 4440f, 1260f);
        const float k_Cell = 2f;

        /// <summary>Ridge lines as (x, z, share of the summit height, half width of the flank in metres).</summary>
        static readonly Vector4[][] k_Ridges =
        {
            new[] { new Vector4(3480f, 1010f, 0.2f, 200f), new Vector4(3590f, 960f, 0.42f, 270f), new Vector4(3700f, 880f, 0.68f, 340f), new Vector4(3825f, 745f, 1f, 420f),
                    new Vector4(3930f, 700f, 0.78f, 350f), new Vector4(4040f, 620f, 0.6f, 300f), new Vector4(4150f, 520f, 0.36f, 240f), new Vector4(4230f, 440f, 0.16f, 170f) },
            new[] { new Vector4(3825f, 745f, 1f, 420f), new Vector4(3800f, 610f, 0.7f, 310f), new Vector4(3760f, 480f, 0.46f, 250f), new Vector4(3700f, 360f, 0.24f, 190f) },
            new[] { new Vector4(3930f, 700f, 0.78f, 350f), new Vector4(4000f, 820f, 0.56f, 290f), new Vector4(4090f, 920f, 0.36f, 230f), new Vector4(4180f, 1000f, 0.18f, 170f) },
            new[] { new Vector4(3590f, 960f, 0.42f, 270f), new Vector4(3500f, 860f, 0.28f, 200f), new Vector4(3440f, 780f, 0.12f, 150f) },
            new[] { new Vector4(3800f, 610f, 0.7f, 310f), new Vector4(3910f, 500f, 0.48f, 250f), new Vector4(3980f, 380f, 0.26f, 190f) },
        };

        static readonly Dictionary<int, SnowMountain> s_Built = new Dictionary<int, SnowMountain>();

        readonly int m_Width, m_Depth;
        readonly float[] m_Added; // metres on top of the island's own ground

        /// <summary>The mountain of an island. Ground gives the island's height without it, land its landness.</summary>
        public static SnowMountain For(int seed, System.Func<float, float, float> ground, System.Func<float, float, float> land)
        {
            lock (s_Built)
            {
                if (!s_Built.TryGetValue(seed, out SnowMountain mountain)) s_Built[seed] = mountain = new SnowMountain(seed, ground, land);
                return mountain;
            }
        }

        SnowMountain(int seed, System.Func<float, float, float> ground, System.Func<float, float, float> land)
        {
            m_Width = Mathf.RoundToInt(k_Area.width / k_Cell) + 1;
            m_Depth = Mathf.RoundToInt(k_Area.height / k_Cell) + 1;
            var below = new float[m_Width * m_Depth];
            var h = new float[m_Width * m_Depth];
            var mask = new float[m_Width * m_Depth];
            var room = new float[m_Width * m_Depth]; // metres to the nearest ground the mountain must leave alone
            for (int j = 0; j < m_Depth; j++)
            for (int i = 0; i < m_Width; i++)
            {
                float x = k_Area.xMin + i * k_Cell, z = k_Area.yMin + j * k_Cell;
                int k = j * m_Width + i;
                below[k] = ground(x, z);
                // Not buildable: the cities and their fence, and what lies beyond the ragged outline.
                room[k] = DistrictMap.CityDepth(x, z) > -40f - Bays(x, z) || Reach(x, z) < 0.03f ? 0f : float.MaxValue;
            }
            Spread(room);
            for (int j = 0; j < m_Depth; j++)
            for (int i = 0; i < m_Width; i++)
            {
                float x = k_Area.xMin + i * k_Cell, z = k_Area.yMin + j * k_Cell;
                int k = j * m_Width + i;
                mask[k] = Smooth(0f, 45f, room[k]);
                // No higher than a natural flank from the edge of its land allows: gentle at the foot, steeper above.
                float d = room[k] * (0.82f + 0.36f * Fbm(x * 0.011f + 5f, z * 0.011f, 3));
                float flank = d * (0.34f + 0.0026f * d) * (0.7f + 0.6f * Ridged(x * 0.011f + 3f, z * 0.011f)), shape = Shape(x, z);
                float t = Mathf.Clamp01(0.5f + (flank - shape) / 70f);
                // In the sea the rock first rises out of the water, then stands up as a cliff along stretches of the shore.
                float cliff = Smooth(0.42f, 0.62f, Noise(x * 0.009f + 21f, z * 0.009f)) * 26f * Smooth(10f, 34f, d) * (1f - Smooth(0.05f, 0.25f, land(x, z)));
                h[k] = below[k] + (Mathf.Max(0f, 3f - below[k]) * Smooth(0f, 30f, d) + cliff) * (land(x, z) < 0.08f ? 1f : 0f) + Mathf.Max(0f, Mathf.Lerp(flank, shape, t) - 35f * t * (1f - t)) * mask[k];
            }
            Erode(h, mask, seed, 230000);
            Crumble(h, mask, 1.45f * k_Cell, 40); // steps the 2 m ground grid cannot show slide down: no sawteeth
            Drift(h, mask, 9);
            float top = 0f;
            foreach (float v in h) top = Mathf.Max(top, v);
            m_Added = new float[h.Length];
            for (int k = 0; k < h.Length; k++)
            {
                float added = h[k] - below[k];
                // Scale to the summit height; the wear below the old ground stays shallow.
                m_Added[k] = mask[k] <= 0f ? 0f : added > 0f ? added * (k_Summit - 12f) / Mathf.Max(1f, top - 12f) : Mathf.Max(added, -6f) * mask[k];
            }
        }

        /// <summary>Turns a grid of 0 (edge) and MaxValue into distances in metres (two chamfer passes).</summary>
        void Spread(float[] d)
        {
            const float side = k_Cell, diagonal = k_Cell * 1.41421f;
            for (int i = 0; i < m_Width; i++) d[i] = d[(m_Depth - 1) * m_Width + i] = 0f;
            for (int j = 0; j < m_Depth; j++) d[j * m_Width] = d[j * m_Width + m_Width - 1] = 0f;
            for (int pass = 0; pass < 2; pass++)
                for (int jj = 1; jj < m_Depth - 1; jj++)
                for (int ii = 1; ii < m_Width - 1; ii++)
                {
                    int i = pass == 0 ? ii : m_Width - 1 - ii, j = pass == 0 ? jj : m_Depth - 1 - jj, s = pass == 0 ? -1 : 1, k = j * m_Width + i;
                    float best = Mathf.Min(d[k], d[k + s] + side);
                    best = Mathf.Min(best, d[k + s * m_Width] + side);
                    best = Mathf.Min(best, d[k + s * m_Width + s] + diagonal);
                    d[k] = Mathf.Min(best, d[k + s * m_Width - s] + diagonal);
                }
        }

        /// <summary>Metres the mountain adds at a point (bicubic, so its faces have no grid creases).</summary>
        public float Added(float x, float z)
        {
            float fx = (x - k_Area.xMin) / k_Cell, fz = (z - k_Area.yMin) / k_Cell;
            int i = Mathf.FloorToInt(fx), j = Mathf.FloorToInt(fz);
            if (i < 1 || j < 1 || i >= m_Width - 2 || j >= m_Depth - 2) return 0f;
            float tx = fx - i, tz = fz - j;
            float Row(int r) => Cubic(m_Added[r * m_Width + i - 1], m_Added[r * m_Width + i], m_Added[r * m_Width + i + 1], m_Added[r * m_Width + i + 2], tx);
            return Cubic(Row(j - 1), Row(j), Row(j + 1), Row(j + 2), tz);
        }

        static float Cubic(float a, float b, float c, float d, float t) =>
            b + 0.5f * t * (c - a + t * (2f * a - 5f * b + 4f * c - d + t * (3f * (b - c) + d - a)));

        // ── Climate ──────────────────────────────────────────────────────────────

        /// <summary>0..1 inside the mountain's land: 0 in and near the cities and beyond its ragged outline.</summary>
        public static float Reach(float x, float z) => Reach(x, z, 0.75f, 1.12f);

        static float Reach(float x, float z, float from, float to)
        {
            if (!k_Area.Contains(new Vector2(x, z))) return 0f;
            float dx = (x - 3810f) / 500f, dz = (z - 690f) / 490f;
            float r = Mathf.Sqrt(dx * dx + dz * dz) + (Noise(x * 0.006f, z * 0.006f) - 0.5f) * 0.4f;
            return (1f - Smooth(from, to, r)) * Smooth(25f, 110f, -DistrictMap.CityDepth(x, z) - Bays(x, z));
        }

        /// <summary>Metres the foot of the mountain draws back from the city line here: deep uneven bays, so it never runs along the fence.</summary>
        static float Bays(float x, float z) =>
            150f * Smooth(0.36f, 0.66f, Fbm(x * 0.0062f + 4f, z * 0.0062f + 81f, 3)) + 26f * Noise(x * 0.03f, z * 0.03f + 17f);

        /// <summary>How cold a point is, 0 (tropical) to 1 (deep snow): rises with height inside the mountain's land.</summary>
        public static float Cold(float x, float y, float z)
        {
            if (!k_Area.Contains(new Vector2(x, z)) || y < 0.5f) return 0f;
            float line = y + (Noise(x * 0.012f + 40f, z * 0.012f) - 0.5f) * 34f + (Noise(x * 0.05f, z * 0.05f + 70f) - 0.5f) * 10f;
            float reach = Reach(x, z, 1f, 1.45f); // past the shore, so the headlands are white too
            // Towards the sea the snow comes down to the water; on the city side it keeps to the heights, so its edge follows the slopes.
            float seaward = Smooth(90f, 330f, -DistrictMap.CityDepth(x, z) - 0.5f * Bays(x, z));
            return Smooth(0f, 0.35f, reach) * Smooth(26f, 84f, line + 62f * seaward * Smooth(0.35f, 0.95f, reach));
        }

        /// <summary>Cold above this is frosted ground, above k_SnowFrom lasting snow.</summary>
        public const float k_FrostFrom = 0.18f, k_SnowFrom = 0.58f;

        // ── Shape ────────────────────────────────────────────────────────────────

        static float Shape(float x, float z)
        {
            // The ridge lines wander instead of running straight from point to point.
            float wx = x + (Fbm(x * 0.0075f + 11f, z * 0.0075f, 4) - 0.5f) * 130f, wz = z + (Fbm(x * 0.0075f, z * 0.0075f + 57f, 4) - 0.5f) * 130f;
            float best = 0f;
            foreach (Vector4[] ridge in k_Ridges)
                for (int s = 0; s < ridge.Length - 1; s++)
                {
                    Vector4 a = ridge[s], b = ridge[s + 1];
                    float d = Geometry.DistanceToSegment(new Vector2(wx, wz), new Vector2(a.x, a.y), new Vector2(b.x, b.y), out float t);
                    float crest = Mathf.Lerp(a.z, b.z, t), width = Mathf.Lerp(a.w, b.w, t);
                    float u = Mathf.Clamp01(1f - d / width);
                    best = SmoothMax(best, crest * Mathf.Pow(u, 1.28f), 0.06f); // concave flanks: gentle foot, steep head
                }
            float rugged = Ridged(x * 0.0085f, z * 0.0085f);
            float h = best * (0.78f + 0.36f * rugged) + best * (Ridged(x * 0.03f + 9f, z * 0.03f) - 0.5f) * 0.07f;
            return h * 285f;
        }

        static float SmoothMax(float a, float b, float k)
        {
            float t = Mathf.Clamp01(0.5f + 0.5f * (a - b) / k);
            return Mathf.Lerp(b, a, t) + k * t * (1f - t);
        }

        /// <summary>
        /// Hydraulic wear: each drop runs downhill, picks up ground where it is fast and drops it where it slows
        /// (the well known droplet method), with a soft brush so it cuts valleys and not wires.
        /// </summary>
        void Erode(float[] h, float[] mask, int seed, int drops)
        {
            const int life = 80, brush = 3;
            const float inertia = 0.06f, capacity = 5f, deposit = 0.25f, wear = 0.32f, dry = 0.015f, gravity = 4f, minimum = 0.01f;
            var offsets = new List<(int dx, int dz, float w)>();
            float total = 0f;
            for (int dz = -brush; dz <= brush; dz++)
            for (int dx = -brush; dx <= brush; dx++)
            {
                float w = brush - Mathf.Sqrt(dx * dx + dz * dz);
                if (w > 0f) { offsets.Add((dx, dz, w)); total += w; }
            }
            var random = new System.Random(seed ^ 0x5107);
            for (int n = 0; n < drops; n++)
            {
                float px = 5f + (float)random.NextDouble() * (m_Width - 11), pz = 5f + (float)random.NextDouble() * (m_Depth - 11);
                if (mask[(int)pz * m_Width + (int)px] < 0.05f) continue;
                float vx = 0f, vz = 0f, speed = 1f, water = 1f, sediment = 0f;
                for (int step = 0; step < life; step++)
                {
                    int i = (int)px, j = (int)pz, k = j * m_Width + i;
                    float u = px - i, v = pz - j;
                    float a = h[k], b = h[k + 1], c = h[k + m_Width], d = h[k + m_Width + 1];
                    float gx = (b - a) * (1f - v) + (d - c) * v, gz = (c - a) * (1f - u) + (d - b) * u;
                    float here = a * (1f - u) * (1f - v) + b * u * (1f - v) + c * (1f - u) * v + d * u * v;
                    vx = vx * inertia - gx * (1f - inertia);
                    vz = vz * inertia - gz * (1f - inertia);
                    float length = Mathf.Sqrt(vx * vx + vz * vz);
                    if (length < 1e-5f) break;
                    vx /= length; vz /= length;
                    px += vx; pz += vz;
                    if (px < 4f || pz < 4f || px >= m_Width - 5 || pz >= m_Depth - 5) break;
                    int i2 = (int)px, j2 = (int)pz, k2 = j2 * m_Width + i2;
                    float u2 = px - i2, v2 = pz - j2;
                    float next = h[k2] * (1f - u2) * (1f - v2) + h[k2 + 1] * u2 * (1f - v2) + h[k2 + m_Width] * (1f - u2) * v2 + h[k2 + m_Width + 1] * u2 * v2;
                    float fall = next - here;
                    float carry = Mathf.Max(-fall * 0.08f * speed * water * capacity, minimum);
                    if (sediment > carry || fall > 0f)
                    {
                        float leave = fall > 0f ? Mathf.Min(fall, sediment) : (sediment - carry) * deposit;
                        leave *= mask[k] > 0f ? 1f : 0f;
                        sediment -= leave;
                        h[k] += leave * (1f - u) * (1f - v); h[k + 1] += leave * u * (1f - v);
                        h[k + m_Width] += leave * (1f - u) * v; h[k + m_Width + 1] += leave * u * v;
                    }
                    else
                    {
                        float take = Mathf.Min((carry - sediment) * wear, -fall) * Mathf.Clamp01(mask[k] * 3f);
                        foreach ((int dx, int dz, float w) in offsets) h[k + dz * m_Width + dx] -= take * w / total;
                        sediment += take;
                    }
                    speed = Mathf.Min(6f, Mathf.Sqrt(Mathf.Max(0f, speed * speed - fall * gravity * 0.1f)));
                    water *= 1f - dry;
                }
            }
        }

        /// <summary>Snow drifts fill hollows and gully floors and leave crests sharp.</summary>
        void Drift(float[] h, float[] mask, int passes)
        {
            var bare = (float[])h.Clone();
            for (int p = 0; p < passes; p++)
                for (int j = 1; j < m_Depth - 1; j++)
                for (int i = 1; i < m_Width - 1; i++)
                {
                    int k = j * m_Width + i;
                    if (mask[k] <= 0f) continue;
                    float mean = (h[k - 1] + h[k + 1] + h[k - m_Width] + h[k + m_Width]) * 0.25f;
                    h[k] = mean > h[k] ? Mathf.Min(Mathf.Lerp(h[k], mean, 0.7f), bare[k] + 3f) : Mathf.Lerp(h[k], mean, 0.03f);
                }
        }

        /// <summary>Loose ground slides until no step between neighbours is higher than most metres.</summary>
        void Crumble(float[] h, float[] mask, float most, int passes)
        {
            int[] near = { 1, -1, m_Width, -m_Width };
            for (int p = 0; p < passes; p++)
                for (int j = 1; j < m_Depth - 1; j++)
                for (int i = 1; i < m_Width - 1; i++)
                {
                    int k = j * m_Width + i;
                    if (mask[k] <= 0f) continue;
                    foreach (int o in near)
                    {
                        float over = h[k] - h[k + o] - most;
                        if (over <= 0f) continue;
                        h[k] -= over * 0.3f;
                        h[k + o] += over * 0.3f;
                    }
                }
        }

        // ── Noise (own value noise: the same numbers in the editor, tests and game) ──

        static float Smooth(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        static float Hash(int x, int z)
        {
            uint h = (uint)x * 0x85EBCA77u ^ (uint)z * 0xC2B2AE3Du ^ 0x9E3779B1u;
            h ^= h >> 15; h *= 0x2C1B3C6Du;
            h ^= h >> 12; h *= 0x297A2D39u;
            h ^= h >> 15;
            return (h & 0xFFFFFF) / 16777215f;
        }

        /// <summary>Gradient noise, 0..1 about 0.5.</summary>
        public static float Noise(float x, float z)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z);
            float u = x - i, v = z - j;
            float G(int dx, int dz)
            {
                float a = Hash(i + dx, j + dz) * Mathf.PI * 2f;
                return Mathf.Cos(a) * (u - dx) + Mathf.Sin(a) * (v - dz);
            }
            float s = u * u * u * (u * (u * 6f - 15f) + 10f), t = v * v * v * (v * (v * 6f - 15f) + 10f);
            return Mathf.Clamp01(0.5f + 0.72f * Mathf.Lerp(Mathf.Lerp(G(0, 0), G(1, 0), s), Mathf.Lerp(G(0, 1), G(1, 1), s), t));
        }

        static float Fbm(float x, float z, int octaves)
        {
            float sum = 0f, amplitude = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += amplitude * Noise(x + o * 19.7f, z - o * 7.3f);
                norm += amplitude;
                amplitude *= 0.5f; x *= 2.03f; z *= 2.03f;
            }
            return sum / norm;
        }

        static float Ridged(float x, float z)
        {
            float sum = 0f, amplitude = 0.5f, norm = 0f, weight = 1f;
            for (int o = 0; o < 5; o++)
            {
                float n = 1f - Mathf.Abs(2f * Noise(x + o * 31.1f, z + o * 11.9f) - 1f);
                n = n * n * weight;
                weight = Mathf.Clamp01(n * 1.8f);
                sum += amplitude * n; norm += amplitude;
                amplitude *= 0.5f; x *= 2.07f; z *= 2.07f;
            }
            return sum / norm;
        }
    }
}
