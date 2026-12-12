using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>Kinds of scattered trees and rocks. The world builder has one or more terrain tree prototypes per kind.</summary>
    public enum ScatterKind
    {
        Palm, CanopyTree, SmallTree, MangroveTree, Boulder, RockFace, Understory,
        // The snow mountain's own kinds come last, so other tiles need not load them (D-154).
        Fir, YoungFir, SnowBoulder, SnowCliff, DeadLog,
    }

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
            new[] { (ScatterKind.Fir, 0.1f), (ScatterKind.YoungFir, 0.09f), (ScatterKind.SnowBoulder, 0.03f), (ScatterKind.DeadLog, 0.012f), (ScatterKind.SmallTree, 0.02f), (ScatterKind.SnowCliff, 0.2f) }, // Frost
            new[] { (ScatterKind.Fir, 0.24f), (ScatterKind.YoungFir, 0.14f), (ScatterKind.SnowBoulder, 0.045f), (ScatterKind.DeadLog, 0.014f), (ScatterKind.SnowCliff, 0.3f) },              // Snow
        };

        /// <summary>True for the kinds that only grow or lie on the snow mountain.</summary>
        public static bool IsCold(ScatterKind kind) => kind >= ScatterKind.Fir;

        /// <summary>Golf course and airfield lawns: a few palms and garden trees, no jungle (D-146).</summary>
        static readonly (ScatterKind kind, float chance)[] k_Urban = { (ScatterKind.Palm, 0.02f), (ScatterKind.SmallTree, 0.012f) };

        /// <summary>Between the golf holes: belts of garden trees and bushes that frame the fairways.</summary>
        static readonly (ScatterKind kind, float chance)[] k_Links = { (ScatterKind.SmallTree, 0.15f), (ScatterKind.Palm, 0.08f), (ScatterKind.Understory, 0.14f), (ScatterKind.Boulder, 0.01f) };

        /// <summary>Open land between the houses of a city (D-155): garden trees, palms and bushes in loose groups.</summary>
        static readonly (ScatterKind kind, float chance)[] k_CityLand = { (ScatterKind.SmallTree, 0.07f), (ScatterKind.Palm, 0.035f), (ScatterKind.Understory, 0.09f), (ScatterKind.Boulder, 0.008f) };

        /// <summary>Steep city ground: bushes, small trees and stones hold the bank.</summary>
        static readonly (ScatterKind kind, float chance)[] k_Bank = { (ScatterKind.Understory, 0.3f), (ScatterKind.SmallTree, 0.09f), (ScatterKind.Palm, 0.04f), (ScatterKind.Boulder, 0.07f) };

        public static bool IsRock(ScatterKind kind) => kind == ScatterKind.Boulder || kind == ScatterKind.RockFace || kind == ScatterKind.SnowBoulder || kind == ScatterKind.SnowCliff;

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
                if (plan.OnSoil(x, z)) continue;
                bool city = plan.CityLand(x, z, h) > 0f, bank = city && Slope(plan.Map, x, z) > 27f;
                if (city && (plan.InFront(x, z) || OtherStreet(plan, -1, new Vector3(x, h, z)))) continue;
                float fairway = GolfPlan.FromFairway(x, z);
                if (fairway < 3f || GolfPlan.FromPath(x, z) < 1.5f) continue;
                bool urban = biome != Biome.Beach && CityPlanner.IsUrban(plan, x, z); // beaches keep their palms
                if (!TryPick(biome == Biome.Beach ? k_Table[(int)biome] : bank ? k_Bank : city ? k_CityLand : fairway < 17f ? k_Links : urban ? k_Urban : k_Table[(int)biome], Hash01(seed, cx, cz, 2), out ScatterKind kind)) continue;
                bool cold = biome == Biome.Snow || biome == Biome.Frost;
                if (cold && !ColdGround(plan, ref kind, x, z, h, Hash01(seed, cx, cz, 6))) continue;
                if (plan.RoadMask.Sample(x, z) > 0.02f || plan.WetMask.Sample(x, z) > 0.05f) continue;
                float slope = Slope(plan.Map, x, z);
                if (cold ? !ColdSlope(kind, slope) : slope > (kind == ScatterKind.RockFace ? 75f : IsRock(kind) ? 55f : bank ? 46f : 32f) || (kind == ScatterKind.RockFace && slope < 22f)) continue;

                float variety = Hash01(seed, cx, cz, 3);
                result.Add(new ScatterInstance
                {
                    Kind = kind,
                    Variant = (int)(Hash01(seed, cx, cz, 5) * 256f),
                    Position = new Vector3(x, h, z),
                    Yaw = kind == ScatterKind.SnowCliff ? Downhill(plan.Map, x, z) + (Hash01(seed, cx, cz, 4) - 0.5f) * 0.9f : Hash01(seed, cx, cz, 4) * Mathf.PI * 2f,
                    Scale = kind == ScatterKind.SnowCliff ? Mathf.Lerp(0.75f, 1.7f, variety) : IsRock(kind) ? Mathf.Lerp(0.6f, 1.6f, variety * variety) : Mathf.Lerp(0.75f, 1.3f, variety),
                });
            }
            StreetPlants(plan, origin, result);
            return result;
        }

        /// <summary>
        /// Where things stand on the snow mountain: firs in groves with clearings, thinning out towards the tree line and
        /// near the surf; on steep ground photographed rock walls instead of trees.
        /// </summary>
        static bool ColdGround(WorldPlan plan, ref ScatterKind kind, float x, float z, float h, float roll)
        {
            if (plan.TrailMask.Sample(x, z) > 0.02f) return false;
            float slope = Slope(plan.Map, x, z);
            if (slope > 43f) { kind = ScatterKind.SnowCliff; return roll < 0.62f && Backed(plan.Map, x, z, h); }
            if (kind == ScatterKind.SnowCliff) return false;
            if (kind != ScatterKind.Fir && kind != ScatterKind.YoungFir) return true;
            float grove = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.58f, SnowMountain.Noise(x * 0.02f + 3f, z * 0.02f + 51f)));
            float line = 1f - Mathf.InverseLerp(150f, 215f, h + (SnowMountain.Noise(x * 0.03f, z * 0.03f) - 0.5f) * 40f);
            if (kind == ScatterKind.Fir && h > 175f) kind = ScatterKind.YoungFir; // wind keeps them small up there
            return roll < (0.12f + 0.88f * grove) * line * Mathf.InverseLerp(2f, 7f, h);
        }

        /// <summary>True where the hill goes on rising behind a rock wall and beside it, so no thin edge stands against the sky.</summary>
        static bool Backed(IslandMap map, float x, float z, float h)
        {
            float a = Downhill(map, x, z), dx = Mathf.Sin(a), dz = Mathf.Cos(a);
            for (float d = 5f; d <= 15f; d += 5f)
                if (map.Sample(x - dx * d, z - dz * d) - h < d * 0.8f) return false;
            foreach (float s in new[] { -8f, 8f })
                if (map.Sample(x + dz * s - dx * 3f, z - dx * s - dz * 3f) - h < -2.5f) return false;
            return true;
        }

        static bool ColdSlope(ScatterKind kind, float slope) => kind switch
        {
            ScatterKind.SnowCliff => slope < 80f, ScatterKind.SnowBoulder => slope < 43f, ScatterKind.DeadLog => slope < 18f, _ => slope < 37f,
        };

        /// <summary>Heading of the fall line in radians (0 = north, as terrain trees turn).</summary>
        public static float Downhill(IslandMap map, float x, float z)
        {
            float d = map.Spacing * 2f;
            return Mathf.Atan2(map.Sample(x - d, z) - map.Sample(x + d, z), map.Sample(x, z - d) - map.Sample(x, z + d));
        }

        /// <summary>Distance between two plantings along a sidewalk; they stand midway between lamps, benches and bins.</summary>
        public const float k_PlantStep = 10f;

        /// <summary>One planting place on a city sidewalk: a tree in a pit or bushes in a long planter.</summary>
        public struct StreetPlant
        {
            public Vector3 Position; // on the sidewalk
            public Vector3 Along;    // unit vector along the street
            public bool Bush;
            public ScatterKind Kind;
        }

        /// <summary>
        /// Trees and bushes by turns along both sidewalks of a street (Owner, D-152), never in the way out of a building.
        /// Every street has its own kind of tree.
        /// </summary>
        public static List<StreetPlant> Along(WorldPlan plan, int streetIndex)
        {
            var result = new List<StreetPlant>();
            List<Vector3> street = plan.City.Streets[streetIndex];
            uint seed = (uint)plan.Generator.Seed;
            bool palms = Hash01(seed, streetIndex, 3, 7) < 0.5f;
            float total = (street.Count - 1) * 10f;
            for (int side = -1; side <= 1; side += 2)
            {
                int n = side > 0 ? 1 : 0;
                for (float s = k_PlantStep * 0.5f; s < total - 4f; s += k_PlantStep)
                {
                    n++;
                    Vector3 a = CityPlanner.At(street, s), d = CityPlanner.At(street, s + 2f) - CityPlanner.At(street, s - 2f);
                    d.y = 0f;
                    d.Normalize();
                    Vector3 p = a + new Vector3(d.z, 0f, -d.x) * side * (CityPlanner.k_StreetHalf + CityPlanner.k_Sidewalk - 0.8f);
                    if (plan.InPlace(p.x, p.z, 1f) || plan.InFront(p.x, p.z) || plan.TryGetPad(p.x, p.z, 1f, out _)) continue;
                    if (OtherStreet(plan, streetIndex, p) || plan.WetMask.Sample(p.x, p.z) > 0.05f || a.y < 1f) continue;
                    bool beach = plan.Generator.BiomeAt(p.x, p.z, a.y + 0.15f) == Biome.Beach; // only palms grow in beach sand
                    bool bush = n % 2 == 0 && !beach;
                    result.Add(new StreetPlant
                    {
                        Position = new Vector3(p.x, a.y + 0.15f, p.z), Along = d, Bush = bush,
                        Kind = bush ? ScatterKind.Understory : palms || beach ? ScatterKind.Palm : ScatterKind.SmallTree,
                    });
                }
            }
            return result;
        }

        /// <summary>True when the point lies on another street or on an island road.</summary>
        static bool OtherStreet(WorldPlan plan, int own, Vector3 p)
        {
            const float clear = CityPlanner.k_StreetHalf + 2f;
            for (int k = 0; k < plan.City.Streets.Count; k++)
                if (k != own && Near(plan.City.Streets[k], p, clear)) return true;
            foreach (List<Vector3> road in plan.Roads)
                if (Near(road, p, RoadPlanner.k_HalfWidth + 1.5f)) return true;
            return false;
        }

        static bool Near(List<Vector3> path, Vector3 p, float within)
        {
            var q = new Vector2(p.x, p.z);
            for (int i = 1; i < path.Count; i++)
            {
                if (Mathf.Abs(path[i].x - p.x) > 30f || Mathf.Abs(path[i].z - p.z) > 30f) continue;
                if (Geometry.DistanceToSegment(q, new Vector2(path[i - 1].x, path[i - 1].z), new Vector2(path[i].x, path[i].z), out _) < within) return true;
            }
            return false;
        }

        static void StreetPlants(WorldPlan plan, Vector3 origin, List<ScatterInstance> result)
        {
            uint seed = (uint)plan.Generator.Seed;
            foreach (StreetPlant plant in plan.StreetPlants)
            {
                for (int k = 0; k < (plant.Bush ? 3 : 1); k++)
                {
                    Vector3 p = plant.Position + plant.Along * (plant.Bush ? (k - 1) * 0.75f : 0f);
                    if (p.x < origin.x || p.z < origin.z || p.x >= origin.x + WorldGrid.k_TileSize || p.z >= origin.z + WorldGrid.k_TileSize) continue;
                    int cx = (int)(p.x * 4f), cz = (int)(p.z * 4f);
                    result.Add(new ScatterInstance
                    {
                        Kind = plant.Kind, Variant = (int)(Hash01(seed, cx, cz, 5) * 256f), Position = p, Yaw = Hash01(seed, cx, cz, 4) * Mathf.PI * 2f,
                        Scale = plant.Bush ? Mathf.Lerp(0.45f, 0.7f, Hash01(seed, cx, cz, 3)) : Mathf.Lerp(0.85f, 1.15f, Hash01(seed, cx, cz, 3)), Street = true,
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
