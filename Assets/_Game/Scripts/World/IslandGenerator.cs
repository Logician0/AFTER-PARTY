using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Deterministic island generator (Bible 7.1, 7.5, first pass). Shape: a domain warped ellipse, longer east
    /// to west, with seeded peninsulas, noisy bays and coves, and three offshore islets; the coast threshold is
    /// solved so land area hits the target (at least 8.0 km²). Heights: lowlands, hills, a ridged mountain
    /// range in the north east, a swamp basin in the south east. Same seed, same island.
    /// Rivers, roads, erosion and the Owner's biome mask PNG come in later passes (BACKLOG).
    /// </summary>
    public class IslandGenerator
    {
        public const float k_DefaultTargetArea = 8.15e6f; // m², above the 8.0 km² floor with margin

        const float k_CentreX = WorldGrid.k_SizeX * 0.5f;
        const float k_CentreZ = WorldGrid.k_SizeZ * 0.5f;
        const float k_RadiusX = 1720f;
        const float k_RadiusZ = 1040f;

        readonly int m_Seed;
        readonly Vector2[] m_Offsets = new Vector2[8];
        readonly Vector3[] m_Lobes = new Vector3[3];   // x, z, radius
        readonly Vector3[] m_Islets = new Vector3[3];  // x, z, radius
        readonly Vector2 m_MountainCentre, m_SwampCentre, m_FarmCentre, m_CliffCentre;

        readonly SnowMountain m_Snow;

        /// <summary>Coast threshold on the shape field; solved in the constructor.</summary>
        public float Threshold { get; private set; }

        public int Seed => m_Seed;

        public IslandGenerator(int seed, float targetArea = k_DefaultTargetArea)
        {
            m_Seed = seed;
            var random = new System.Random(seed);
            for (int i = 0; i < m_Offsets.Length; i++)
                m_Offsets[i] = new Vector2((float)random.NextDouble() * 10000f, (float)random.NextDouble() * 10000f);

            for (int i = 0; i < m_Lobes.Length; i++)
            {
                float angle = (i / (float)m_Lobes.Length + (float)random.NextDouble() * 0.2f) * Mathf.PI * 2f;
                m_Lobes[i] = new Vector3(k_CentreX + Mathf.Cos(angle) * k_RadiusX * 1.08f,
                    k_CentreZ + Mathf.Sin(angle) * k_RadiusZ * 1.08f, 200f + (float)random.NextDouble() * 140f);
            }
            for (int i = 0; i < m_Islets.Length; i++)
            {
                float angle = (0.15f + i / (float)m_Islets.Length + (float)random.NextDouble() * 0.15f) * Mathf.PI * 2f;
                m_Islets[i] = new Vector3(k_CentreX + Mathf.Cos(angle) * (k_RadiusX + 120f),
                    k_CentreZ + Mathf.Sin(angle) * (k_RadiusZ + 90f), 55f + (float)random.NextDouble() * 45f);
            }

            m_MountainCentre = new Vector2(k_CentreX + 450f, k_CentreZ + 380f);
            m_SwampCentre = new Vector2(k_CentreX + 1000f, k_CentreZ - 620f);
            m_FarmCentre = new Vector2(k_CentreX + 1250f, k_CentreZ + 0f);
            m_CliffCentre = new Vector2(k_CentreX - 1650f, k_CentreZ + 0f); // central west coast: the mansion cliffs
            Threshold = SolveThreshold(targetArea);
            m_Snow = SnowMountain.For(seed, Ground, Coast);
        }

        // ── Shape ────────────────────────────────────────────────────────────────

        float Fbm(float x, float z, int offset, int octaves)
        {
            float sum = 0f, amplitude = 0.5f, frequency = 1f;
            Vector2 o = m_Offsets[offset];
            for (int i = 0; i < octaves; i++)
            {
                sum += amplitude * Mathf.PerlinNoise(x * frequency + o.x, z * frequency + o.y);
                amplitude *= 0.5f;
                frequency *= 2.03f;
            }
            return sum; // about 0..1
        }

        static float Gauss(float x, float z, Vector3 blob)
        {
            float dx = x - blob.x, dz = z - blob.y;
            return Mathf.Exp(-(dx * dx + dz * dz) / (blob.z * blob.z));
        }

        /// <summary>Shape field without islets: higher is more inland.</summary>
        float Shape(float x, float z)
        {
            float wx = x + 650f * (Fbm(x * 0.0004f, z * 0.0004f, 0, 3) - 0.45f) * 2f;
            float wz = z + 450f * (Fbm(x * 0.0004f, z * 0.0004f, 1, 3) - 0.45f) * 2f;
            float nx = (wx - k_CentreX) / k_RadiusX;
            float nz = (wz - k_CentreZ) / k_RadiusZ;
            float field = 1f - Mathf.Sqrt(nx * nx + nz * nz);
            foreach (Vector3 lobe in m_Lobes) field += 0.3f * Gauss(x, z, lobe);    // peninsulas
            field += 0.7f * (Fbm(x * 0.0012f, z * 0.0012f, 2, 3) - 0.45f);   // big bays and headlands
            field += 0.25f * (Fbm(x * 0.0035f, z * 0.0035f, 3, 3) - 0.45f);  // coves
            field += 0.06f * (Fbm(x * 0.012f, z * 0.012f, 4, 2) - 0.45f);    // breaks straight runs
            // Always open sea near the world edge (Bible 7.1).
            // The fade itself is noisy so the world edge never shows as a straight coast.
            float edge = Mathf.Min(Mathf.Min(x, WorldGrid.k_SizeX - x), Mathf.Min(z, WorldGrid.k_SizeZ - z));
            edge += 170f * (Fbm(x * 0.0045f, z * 0.0045f, 4, 3) - 0.45f) * 2f;
            field -= 1.5f * (1f - Smooth(40f, 300f, edge));
            return field;
        }

        float IsletLand(float x, float z)
        {
            float best = -1f;
            foreach (Vector3 islet in m_Islets)
            {
                float dx = x - islet.x, dz = z - islet.y;
                float r = Mathf.Sqrt(dx * dx + dz * dz) / islet.z;
                float noisy = r + 0.25f * (Fbm(x * 0.02f, z * 0.02f, 4, 2) - 0.45f);
                best = Mathf.Max(best, 0.06f * (1f - noisy));
            }
            return best;
        }

        /// <summary>Signed "landness": above 0 is land. About -0.1 is open sea.</summary>
        public float Landness(float x, float z)
        {
            float land = Coast(x, z);
            return land < 0.03f && Ground(x, z) + m_Snow.Added(x, z) > 0f ? Mathf.Max(land, 0.03f) : land; // the mountain's own shore
        }

        /// <summary>Landness of the island without the snow mountain.</summary>
        float Coast(float x, float z) => Mathf.Max(Shape(x, z) - Threshold, IsletLand(x, z));

        float SolveThreshold(float targetArea)
        {
            const float step = 20f;
            int nx = (int)(WorldGrid.k_SizeX / step), nz = (int)(WorldGrid.k_SizeZ / step);
            var shape = new float[nx * nz];
            var islet = new bool[nx * nz];
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                float x = (i + 0.5f) * step, z = (j + 0.5f) * step;
                shape[j * nx + i] = Shape(x, z);
                islet[j * nx + i] = IsletLand(x, z) > 0f;
            }
            float lo = -0.5f, hi = 0.8f;
            for (int iteration = 0; iteration < 30; iteration++)
            {
                float mid = (lo + hi) * 0.5f;
                int count = 0;
                for (int k = 0; k < shape.Length; k++)
                    if (shape[k] > mid || islet[k]) count++;
                if (count * step * step > targetArea) lo = mid; else hi = mid;
            }
            return (lo + hi) * 0.5f;
        }

        // ── Height and biome ─────────────────────────────────────────────────────

        static float Smooth(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        float RegionWeight(float x, float z, Vector2 centre, float radius)
        {
            // Domain warp so regions have ragged, natural borders instead of circles.
            float dx = x + 320f * (Fbm(x * 0.0016f, z * 0.0016f, 5, 3) - 0.45f) * 2f - centre.x;
            float dz = z + 320f * (Fbm(x * 0.0016f, z * 0.0016f, 7, 3) - 0.45f) * 2f - centre.y;
            return Mathf.Exp(-(dx * dx + dz * dz) / (radius * radius));
        }

        float Ridged(float x, float z)
        {
            float sum = 0f, amplitude = 0.55f, frequency = 1f;
            Vector2 o = m_Offsets[6];
            for (int i = 0; i < 5; i++)
            {
                float n = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * frequency + o.x, z * frequency + o.y) - 1f);
                sum += amplitude * n * n;
                amplitude *= 0.5f;
                frequency *= 2.1f;
            }
            return sum;
        }

        /// <summary>Terrain height in metres at a world position (sea level 0).</summary>
        public float Height(float x, float z) => Mathf.Clamp(Ground(x, z) + m_Snow.Added(x, z), WorldGrid.k_MinHeight, WorldGrid.k_MaxHeight);

        /// <summary>Height of the island without the snow mountain.</summary>
        float Ground(float x, float z)
        {
            float land = Coast(x, z);
            // Shallow sandy shelf first (the turquoise lagoon), then the drop to open sea.
            if (land <= 0f) return Mathf.Max(WorldGrid.k_MinHeight, land * 110f - 0.4f + Mathf.Min(0f, land + 0.03f) * 500f);

            // Wide, low beaches: under 3 m for the first 50 m or so, then the rise inland.
            float coastRise = 0.5f * Smooth(0f, 0.035f, land) + 0.5f * Smooth(0.025f, 0.07f, land);
            float inland = Smooth(0.03f, 0.42f, land);
            float h = 0.5f + 2.6f * Smooth(0f, 0.035f, land) + 3f * Smooth(0.025f, 0.07f, land) + 45f * inland;
            // Granite cliffs along stretches of coast: the ground leaps up within a few metres of the water.
            h += 26f * CliffWeight(x, z) * Smooth(0.002f, 0.03f, land);
            h += 22f * (Fbm(x * 0.004f, z * 0.004f, 7, 4) - 0.4f) * Smooth(0.03f, 0.08f, land); // rolling ground, not on the beach

            float mountain = RegionWeight(x, z, m_MountainCentre, 720f) * Smooth(0.03f, 0.2f, land);
            h += mountain * 240f * Ridged(x * 0.0022f, z * 0.0022f);

            float swamp = RegionWeight(x, z, m_SwampCentre, 460f);
            h = Mathf.Lerp(h, 1.2f + 2.5f * coastRise, Smooth(0.35f, 0.75f, swamp));

            // Round the summit off below the height limit instead of clipping it flat.
            const float knee = 215f, room = WorldGrid.k_MaxHeight - 8f - knee;
            if (h > knee) h = knee + room * (1f - Mathf.Exp(-(h - knee) / room));
            return Mathf.Clamp(h, WorldGrid.k_MinHeight, WorldGrid.k_MaxHeight);
        }

        /// <summary>0..1: how strongly the coast here is a cliff (the west coast always; elsewhere in stretches).</summary>
        public float CliffWeight(float x, float z)
        {
            float stretches = Smooth(0.5f, 0.6f, Fbm(x * 0.0021f, z * 0.0021f, 3, 2));
            return Mathf.Max(stretches, Smooth(0.25f, 0.6f, RegionWeight(x, z, m_CliffCentre, 650f)));
        }

        /// <summary>Biome at a position given its height (pass Height(x, z)).</summary>
        public Biome BiomeAt(float x, float z, float height)
        {
            if (height < WorldGrid.k_SeaLevel) return Biome.Ocean;
            float cold = SnowMountain.Cold(x, height, z);
            if (cold > SnowMountain.k_FrostFrom) return cold > SnowMountain.k_SnowFrom ? Biome.Snow : Biome.Frost;
            bool mangrove = RegionWeight(x, z, m_SwampCentre, 460f) > 0.55f;
            if (height < 4f) return mangrove ? Biome.Mangrove : Biome.Beach;
            if (height > 185f) return Biome.Peak;
            if (RegionWeight(x, z, m_MountainCentre, 720f) > 0.45f && height > 60f) return Biome.Highland;
            if (mangrove) return Biome.Mangrove;
            if (RegionWeight(x, z, m_FarmCentre, 480f) > 0.5f) return Biome.Farmland;
            float meadow = Fbm(x * 0.0009f, z * 0.0009f, 5, 3) + (k_CentreZ - z) * 0.00012f;
            if (meadow > 0.52f) return Biome.Grassland;
            return Biome.Jungle;
        }

        /// <summary>Highest land point in a search box (the radio tower summit).</summary>
        public Vector3 FindPeak(Rect area, float step = 15f)
        {
            Vector3 best = new Vector3(area.center.x, float.MinValue, area.center.y);
            for (float z = area.yMin; z <= area.yMax; z += step)
            for (float x = area.xMin; x <= area.xMax; x += step)
            {
                float h = Height(x, z);
                if (h > best.y) best = new Vector3(x, h, z);
            }
            return best;
        }

        /// <summary>Highest point within a few tens of metres of the water in a search box (lighthouse headlands).</summary>
        public Vector3 FindHeadland(Rect area, float step = 10f)
        {
            Vector3 best = new Vector3(area.center.x, float.MinValue, area.center.y);
            for (float z = area.yMin; z <= area.yMax; z += step)
            for (float x = area.xMin; x <= area.xMax; x += step)
            {
                float land = Landness(x, z);
                if (land <= 0.004f || land > 0.03f) continue;
                float h = Height(x, z);
                if (h > best.y) best = new Vector3(x, h, z);
            }
            return best;
        }

        /// <summary>Land area in m² sampled at the given spacing (coarse check for tests and logs).</summary>
        public float LandArea(float step = 20f)
        {
            int count = 0;
            for (float z = step * 0.5f; z < WorldGrid.k_SizeZ; z += step)
            for (float x = step * 0.5f; x < WorldGrid.k_SizeX; x += step)
                if (Landness(x, z) > 0f) count++;
            return count * step * step;
        }

        /// <summary>
        /// Best flat-ish building site in a search box: on land, height in range, far enough from the coast,
        /// lowest local slope. Used to place the mansion deterministically.
        /// </summary>
        public Vector3 FindSite(Rect area, float minHeight, float maxHeight, float probe = 40f, System.Func<Vector2, bool> blocked = null)
        {
            Vector3 best = new Vector3(area.center.x, Height(area.center.x, area.center.y), area.center.y);
            float bestScore = float.MaxValue;
            for (float z = area.yMin; z <= area.yMax; z += 25f)
            for (float x = area.xMin; x <= area.xMax; x += 25f)
            {
                float h = Height(x, z);
                if (h < minHeight || h > maxHeight || Landness(x, z) < 0.04f || (blocked != null && blocked(new Vector2(x, z)))) continue;
                float slope = 0f;
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI * 0.25f;
                    slope = Mathf.Max(slope, Mathf.Abs(Height(x + Mathf.Cos(a) * probe, z + Mathf.Sin(a) * probe) - h));
                }
                if (slope < bestScore)
                {
                    bestScore = slope;
                    best = new Vector3(x, h, z);
                }
            }
            return best;
        }
    }
}
