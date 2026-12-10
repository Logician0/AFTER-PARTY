using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>Kinds of scattered nature props. The world builder has one terrain tree prototype per kind.</summary>
    public enum ScatterKind { Conifer, Broadleaf, Bush, Cactus, Rock, Boulder, DeadTree }

    /// <summary>One scattered prop in world space.</summary>
    public struct ScatterInstance
    {
        public ScatterKind Kind;
        public Vector3 Position;
        public float Yaw;   // radians
        public float Scale;
    }

    /// <summary>
    /// Vegetation and rock scatter by biome (Bible 7.5): a jittered 6 m grid, one draw per cell from a per-biome
    /// table, hashed from the seed and the global cell so every tile is reproducible on its own. Nothing on
    /// roads, rivers, the sea, the mansion pad or steep slopes (rocks tolerate steeper ground).
    /// </summary>
    public static class ScatterPlanner
    {
        public const float k_Cell = 6f;
        const float k_PadMargin = 12f;

        /// <summary>Chance per cell for each kind, by biome (index = Biome).</summary>
        static readonly (ScatterKind kind, float chance)[][] k_Table =
        {
            new (ScatterKind, float)[0],                                                                                     // Ocean
            new[] { (ScatterKind.Broadleaf, 0.01f), (ScatterKind.Bush, 0.03f), (ScatterKind.Rock, 0.012f) },                   // Coast
            new[] { (ScatterKind.Conifer, 0.21f), (ScatterKind.Broadleaf, 0.13f), (ScatterKind.Bush, 0.14f), (ScatterKind.Rock, 0.015f) }, // Forest
            new[] { (ScatterKind.Broadleaf, 0.02f), (ScatterKind.Bush, 0.05f), (ScatterKind.Rock, 0.008f) },                   // Grassland
            new[] { (ScatterKind.Conifer, 0.06f), (ScatterKind.Rock, 0.05f), (ScatterKind.Boulder, 0.012f) },                  // Mountain
            new[] { (ScatterKind.Conifer, 0.008f), (ScatterKind.Rock, 0.03f), (ScatterKind.Boulder, 0.008f) },                 // Snow
            new[] { (ScatterKind.Cactus, 0.025f), (ScatterKind.Bush, 0.015f), (ScatterKind.Rock, 0.03f), (ScatterKind.Boulder, 0.006f) }, // Desert
            new[] { (ScatterKind.DeadTree, 0.06f), (ScatterKind.Broadleaf, 0.05f), (ScatterKind.Bush, 0.12f) },                // Swamp
        };

        public static bool IsRock(ScatterKind kind) => kind == ScatterKind.Rock || kind == ScatterKind.Boulder;

        /// <summary>All instances whose position lies inside the tile, in a fixed order.</summary>
        public static List<ScatterInstance> ForTile(WorldPlan plan, Vector2Int tile)
        {
            var result = new List<ScatterInstance>();
            Vector3 origin = WorldGrid.TileOrigin(tile);
            Rect pad = new Rect(plan.Pad.xMin - k_PadMargin, plan.Pad.yMin - k_PadMargin, plan.Pad.width + 2f * k_PadMargin, plan.Pad.height + 2f * k_PadMargin);
            int c0x = Mathf.FloorToInt(origin.x / k_Cell) - 1, c1x = Mathf.CeilToInt((origin.x + WorldGrid.k_TileSize) / k_Cell);
            int c0z = Mathf.FloorToInt(origin.z / k_Cell) - 1, c1z = Mathf.CeilToInt((origin.z + WorldGrid.k_TileSize) / k_Cell);
            uint seed = (uint)plan.Generator.Seed;

            for (int cz = c0z; cz <= c1z; cz++)
            for (int cx = c0x; cx <= c1x; cx++)
            {
                float x = (cx + Hash01(seed, cx, cz, 0)) * k_Cell, z = (cz + Hash01(seed, cx, cz, 1)) * k_Cell;
                if (x < origin.x || z < origin.z || x >= origin.x + WorldGrid.k_TileSize || z >= origin.z + WorldGrid.k_TileSize) continue;
                if (x < 0f || z < 0f || x >= WorldGrid.k_SizeX || z >= WorldGrid.k_SizeZ || pad.Contains(new Vector2(x, z))) continue;

                float h = plan.Map.Sample(x, z);
                if (h < 1.5f) continue;
                Biome biome = plan.Generator.BiomeAt(x, z, h);
                if (!TryPick(k_Table[(int)biome], Hash01(seed, cx, cz, 2), out ScatterKind kind)) continue;
                if (plan.RoadMask.Sample(x, z) > 0.02f || plan.WetMask.Sample(x, z) > 0.05f) continue;
                if (Slope(plan.Map, x, z) > (IsRock(kind) ? 45f : 32f)) continue;

                float variety = Hash01(seed, cx, cz, 3);
                result.Add(new ScatterInstance
                {
                    Kind = kind,
                    Position = new Vector3(x, h, z),
                    Yaw = Hash01(seed, cx, cz, 4) * Mathf.PI * 2f,
                    Scale = IsRock(kind) ? Mathf.Lerp(0.6f, 1.6f, variety * variety) : Mathf.Lerp(0.75f, 1.3f, variety),
                });
            }
            return result;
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
