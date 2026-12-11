using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>Kinds of scattered trees and rocks. The world builder has one or more terrain tree prototypes per kind.</summary>
    public enum ScatterKind { Palm, CanopyTree, SmallTree, MangroveTree, Boulder, RockFace, Understory }

    /// <summary>One scattered prop in world space.</summary>
    public struct ScatterInstance
    {
        public ScatterKind Kind;
        public int Variant;  // 0..255: picks one of the kind's prototypes
        public Vector3 Position;
        public float Yaw;    // radians
        public float Scale;
        public bool Street;  // planted along a city sidewalk (D-146)
    }

    /// <summary>
    /// Tree and rock scatter by biome (Bible 7.5, D-123): a jittered 6 m grid, one draw per cell from a per-biome
    /// table, hashed from the seed and the global cell so every tile is reproducible on its own. Nothing on
    /// roads, rivers, the sea, location pads or steep slopes; rocks tolerate steeper ground and cliff rocks need it.
    /// Ground cover (grass, ferns, plants) is painted by the world builder as terrain detail, not here.
    /// </summary>
    public static class ScatterPlanner
    {
        public const float k_Cell = 6f;
        const float k_PadMargin = 12f;

        /// <summary>Chance per cell for each kind, by biome (index = Biome).</summary>
        static readonly (ScatterKind kind, float chance)[][] k_Table =
        {
            new (ScatterKind, float)[0],                                                                                       // Ocean
            new[] { (ScatterKind.Palm, 0.06f), (ScatterKind.Boulder, 0.004f) },                                                 // Beach
            new[] { (ScatterKind.CanopyTree, 0.2f), (ScatterKind.Palm, 0.09f), (ScatterKind.SmallTree, 0.1f), (ScatterKind.Understory, 0.3f), (ScatterKind.Boulder, 0.008f) }, // Jungle
            new[] { (ScatterKind.Palm, 0.025f), (ScatterKind.SmallTree, 0.02f), (ScatterKind.Boulder, 0.006f) },               // Grassland
            new[] { (ScatterKind.CanopyTree, 0.27f), (ScatterKind.SmallTree, 0.1f), (ScatterKind.Understory, 0.2f), (ScatterKind.Palm, 0.02f), (ScatterKind.Boulder, 0.02f), (ScatterKind.RockFace, 0.012f) }, // Highland
            new[] { (ScatterKind.Boulder, 0.04f), (ScatterKind.RockFace, 0.03f), (ScatterKind.SmallTree, 0.01f) },             // Peak
            new[] { (ScatterKind.Palm, 0.012f), (ScatterKind.SmallTree, 0.008f) },                                             // Farmland
            new[] { (ScatterKind.MangroveTree, 0.16f), (ScatterKind.SmallTree, 0.06f), (ScatterKind.Understory, 0.06f), (ScatterKind.Palm, 0.03f) },            // Mangrove
        };

        /// <summary>City lawns: a few palms and garden trees, no jungle (D-146).</summary>
        static readonly (ScatterKind kind, float chance)[] k_Urban = { (ScatterKind.Palm, 0.02f), (ScatterKind.SmallTree, 0.012f) };

        public static bool IsRock(ScatterKind kind) => kind == ScatterKind.Boulder || kind == ScatterKind.RockFace;

        /// <summary>All instances whose position lies inside the tile, in a fixed order.</summary>
        public static List<ScatterInstance> ForTile(WorldPlan plan, Vector2Int tile)
        {
            var result = new List<ScatterInstance>();
            Vector3 origin = WorldGrid.TileOrigin(tile);
            int c0x = Mathf.FloorToInt(origin.x / k_Cell) - 1, c1x = Mathf.CeilToInt((origin.x + WorldGrid.k_TileSize) / k_Cell);
            int c0z = Mathf.FloorToInt(origin.z / k_Cell) - 1, c1z = Mathf.CeilToInt((origin.z + WorldGrid.k_TileSize) / k_Cell);
            uint seed = (uint)plan.Generator.Seed;

            for (int cz = c0z; cz <= c1z; cz++)
            for (int cx = c0x; cx <= c1x; cx++)
            {
                float x = (cx + Hash01(seed, cx, cz, 0)) * k_Cell, z = (cz + Hash01(seed, cx, cz, 1)) * k_Cell;
                if (x < origin.x || z < origin.z || x >= origin.x + WorldGrid.k_TileSize || z >= origin.z + WorldGrid.k_TileSize) continue;
                if (x < 0f || z < 0f || x >= WorldGrid.k_SizeX || z >= WorldGrid.k_SizeZ || plan.TryGetPad(x, z, k_PadMargin, out _) || plan.InPlace(x, z, 4f)) continue;

                float h = plan.Map.Sample(x, z);
                if (h < 1.5f) continue;
                Biome biome = plan.Generator.BiomeAt(x, z, h);
                bool urban = biome != Biome.Beach && CityPlanner.IsUrban(plan, x, z); // beaches keep their palms
                if (!TryPick(urban ? k_Urban : k_Table[(int)biome], Hash01(seed, cx, cz, 2), out ScatterKind kind)) continue;
                if (plan.RoadMask.Sample(x, z) > 0.02f || plan.WetMask.Sample(x, z) > 0.05f) continue;
                float slope = Slope(plan.Map, x, z);
                if (slope > (kind == ScatterKind.RockFace ? 75f : IsRock(kind) ? 55f : 32f) || (kind == ScatterKind.RockFace && slope < 22f)) continue;

                float variety = Hash01(seed, cx, cz, 3);
                result.Add(new ScatterInstance
                {
                    Kind = kind,
                    Variant = (int)(Hash01(seed, cx, cz, 5) * 256f),
                    Position = new Vector3(x, h, z),
                    Yaw = Hash01(seed, cx, cz, 4) * Mathf.PI * 2f,
                    Scale = IsRock(kind) ? Mathf.Lerp(0.6f, 1.6f, variety * variety) : Mathf.Lerp(0.75f, 1.3f, variety),
                });
            }
            StreetPalms(plan, origin, result);
            return result;
        }

        /// <summary>Palms along the outer edge of city sidewalks, every 16 m on both sides.</summary>
        static void StreetPalms(WorldPlan plan, Vector3 origin, List<ScatterInstance> result)
        {
            uint seed = (uint)plan.Generator.Seed;
            int n = 0;
            foreach (List<Vector3> street in plan.City.Streets)
            {
                n++;
                float total = (street.Count - 1) * 10f;
                for (float s = 8f; s < total - 4f; s += 16f)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 a = CityPlanner.At(street, s), d = CityPlanner.At(street, s + 2f) - CityPlanner.At(street, s - 2f);
                    var right = new Vector3(d.z, 0f, -d.x).normalized;
                    Vector3 p = a + right * side * (CityPlanner.k_StreetHalf + CityPlanner.k_Sidewalk - 0.9f);
                    if (p.x < origin.x || p.z < origin.z || p.x >= origin.x + WorldGrid.k_TileSize || p.z >= origin.z + WorldGrid.k_TileSize) continue;
                    if (plan.InPlace(p.x, p.z, 1f)) continue;
                    int cx = n * 7 + side, cz = (int)s;
                    result.Add(new ScatterInstance
                    {
                        Kind = ScatterKind.Palm, Variant = (int)(Hash01(seed, cx, cz, 5) * 256f), Position = new Vector3(p.x, a.y + 0.15f, p.z),
                        Yaw = Hash01(seed, cx, cz, 4) * Mathf.PI * 2f, Scale = Mathf.Lerp(0.85f, 1.15f, Hash01(seed, cx, cz, 3)), Street = true,
                    });
                }
            }
        }

        static bool TryPick((ScatterKind kind, float chance)[] table, float roll, out ScatterKind kind)
        {
            float sum = 0f;
            foreach ((ScatterKind k, float chance) in table)
            {
                sum += chance;
                if (roll < sum) { kind = k; return true; }
            }
            kind = default;
            return false;
        }

        public static float Slope(IslandMap map, float x, float z)
        {
            float d = map.Spacing;
            float dx = map.Sample(x + d, z) - map.Sample(x - d, z);
            float dz = map.Sample(x, z + d) - map.Sample(x, z - d);
            return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz) / (2f * d)) * Mathf.Rad2Deg;
        }

        /// <summary>Stable hash of (seed, cell, channel) to 0..1.</summary>
        static float Hash01(uint seed, int x, int z, uint channel)
        {
            uint h = seed * 0x9E3779B1u ^ (uint)x * 0x85EBCA77u ^ (uint)z * 0xC2B2AE3Du ^ channel * 0x27D4EB2Fu;
            h ^= h >> 15; h *= 0x2C1B3C6Du;
            h ^= h >> 12; h *= 0x297A2D39u;
            h ^= h >> 15;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}
