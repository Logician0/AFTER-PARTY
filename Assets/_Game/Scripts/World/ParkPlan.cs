using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// The tourist half of the old golf land (Owner, D-152): Monument Park, a level park round a lake with the monument on
    /// an island in the middle. Everything here is in pad local metres (x east, z north, 0 at the pad centre).
    /// </summary>
    public static class ParkPlan
    {
        public static readonly Vector2 k_Size = new Vector2(300f, 220f);
        public const float k_WaterLevel = -0.35f;  // lake surface under the paths
        public const float k_LakeDepth = 1.15f;    // lake bed under the paths: shallow enough to wade out by the steps
        public const float k_Curb = 0.8f;          // width of the lake's stone edge
        public const float k_Promenade = 6f;       // paved walk all round the lake
        public const float k_IslandRadius = 15f;
        public const float k_FenceInset = 4f;      // railings stand this far inside the pad edge

        /// <summary>Distance from the lake centre to its water edge in a direction (radians from east, towards north).</summary>
        public static float LakeRadius(float angle)
        {
            float c = Mathf.Cos(angle) / 74f, s = Mathf.Sin(angle) / 52f;
            return (1f + 0.07f * Mathf.Sin(3f * angle + 0.8f) + 0.04f * Mathf.Sin(5f * angle + 2.1f)) / Mathf.Sqrt(c * c + s * s);
        }

        /// <summary>Point on a ring round the lake, out metres beyond the water edge.</summary>
        public static Vector3 Around(float angle, float outside)
        {
            float r = LakeRadius(angle) + outside;
            return new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
        }

        /// <summary>Metres outside the water edge (negative in the lake), measured along the ray from the centre.</summary>
        public static float FromWater(float x, float z) => Mathf.Sqrt(x * x + z * z) - LakeRadius(Mathf.Atan2(z, x));

        /// <summary>Digs the lake into the levelled pad.</summary>
        public static void Dig(WorldPlan plan)
        {
            Location park = plan.Find(WorldPlan.k_Park);
            IslandMap map = plan.Map;
            float reach = 90f, floor = park.Position.y - k_LakeDepth;
            int i0 = Mathf.FloorToInt((park.Position.x - reach) / map.Spacing), i1 = Mathf.CeilToInt((park.Position.x + reach) / map.Spacing);
            int j0 = Mathf.FloorToInt((park.Position.z - reach) / map.Spacing), j1 = Mathf.CeilToInt((park.Position.z + reach) / map.Spacing);
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
                if (FromWater(i * map.Spacing - park.Position.x, j * map.Spacing - park.Position.z) < 1f) map.LowerTo(i, j, floor);
        }
    }

    /// <summary>The golf course on the southern half of the Golf Resort (D-152): six holes as world points.</summary>
    public static class GolfPlan
    {
        public const float k_FairwayHalf = 15f, k_GreenRadius = 10f, k_BunkerRadius = 6f, k_PathHalf = 1.3f;
        public const int k_Bunkers = 3;

        public static readonly (Vector2 tee, Vector2 green)[] k_Holes =
        {
            (new Vector2(1400f, 1135f), new Vector2(1335f, 985f)),
            (new Vector2(1345f, 930f), new Vector2(1490f, 905f)),
            (new Vector2(1530f, 935f), new Vector2(1440f, 1080f)),
            (new Vector2(1670f, 1150f), new Vector2(1745f, 960f)),
            (new Vector2(1365f, 1215f), new Vector2(1350f, 1400f)),
            (new Vector2(1400f, 1425f), new Vector2(1600f, 1415f)),
        };

        /// <summary>Levels the tees and greens into the map.</summary>
        public static void Level(IslandMap map)
        {
            foreach ((Vector2 tee, Vector2 green) in k_Holes)
            {
                map.FlattenBox(tee, 0f, Rect.MinMaxRect(-4f, -4f, 4f, 4f), map.Sample(tee.x, tee.y), 7f);
                map.FlattenBox(green, 0f, Rect.MinMaxRect(-k_GreenRadius, -k_GreenRadius, k_GreenRadius, k_GreenRadius), map.Sample(green.x, green.y), 12f);
            }
        }

        /// <summary>Metres outside the nearest mown ground (negative on a tee, fairway or green).</summary>
        public static float FromFairway(float x, float z)
        {
            float best = float.MaxValue;
            var p = new Vector2(x, z);
            foreach ((Vector2 tee, Vector2 green) in k_Holes)
                best = Mathf.Min(best, Mathf.Min(Geometry.DistanceToSegment(p, tee, green, out _) - k_FairwayHalf, Vector2.Distance(p, green) - k_GreenRadius - 9f));
            return best;
        }

        /// <summary>The sand bunkers of a hole: two beside the green, one at the edge of the fairway.</summary>
        public static Vector2 Bunker(int hole, int which)
        {
            (Vector2 tee, Vector2 green) = k_Holes[hole];
            Vector2 back = (tee - green).normalized, side = new Vector2(back.y, -back.x);
            if (which == 2) return Vector2.Lerp(tee, green, 0.58f) + side * (hole % 2 == 0 ? 12f : -12f);
            return green + back * (which == 0 ? 10f : 1f) + side * (which == 0 ? 14f : -18f);
        }

        /// <summary>Metres outside the nearest bunker's sand.</summary>
        public static float FromBunker(float x, float z)
        {
            float best = float.MaxValue;
            for (int h = 0; h < k_Holes.Length; h++)
                for (int b = 0; b < k_Bunkers; b++)
                {
                    Vector2 d = new Vector2(x, z) - Bunker(h, b);
                    float a = Mathf.Atan2(d.y, d.x), lobes = 1f + 0.17f * Mathf.Sin(a * 3f + h * 1.7f + b) + 0.1f * Mathf.Sin(a * 2f + h); // kidney shapes
                    best = Mathf.Min(best, d.magnitude - k_BunkerRadius * lobes);
                }
            return best;
        }

        /// <summary>Every other band of the mowing pattern, 7 m wide across the line of play.</summary>
        public static bool Stripe(float x, float z)
        {
            float best = float.MaxValue, along = 0f;
            foreach ((Vector2 tee, Vector2 green) in k_Holes)
            {
                float d = Geometry.DistanceToSegment(new Vector2(x, z), tee, green, out float t);
                if (d < best) { best = d; along = Vector2.Dot(new Vector2(x, z) - tee, (green - tee).normalized); }
            }
            return Mathf.Repeat(along, 14f) < 7f;
        }

        /// <summary>The cart path of a hole: beside the fairway from the tee to the green, on the side away from the fairway bunker.</summary>
        public static Vector2 Path(int hole, float t)
        {
            (Vector2 tee, Vector2 green) = k_Holes[hole];
            Vector2 back = (tee - green).normalized, side = new Vector2(back.y, -back.x) * (hole % 2 == 0 ? -1f : 1f);
            float out_ = Mathf.Lerp(5f, k_FairwayHalf + 4f, Mathf.Clamp01(Mathf.Min(t, 1f - t) * 5f)) + Mathf.Sin(t * 9f + hole) * 1.5f;
            return Vector2.Lerp(tee, green, Mathf.Lerp(0.02f, 0.86f, t)) + side * (t > 0.5f ? Mathf.Max(out_, k_FairwayHalf + 2f) : out_);
        }

        /// <summary>Metres outside the nearest cart path.</summary>
        public static float FromPath(float x, float z)
        {
            float best = float.MaxValue;
            var p = new Vector2(x, z);
            for (int h = 0; h < k_Holes.Length; h++)
            {
                if (Geometry.DistanceToSegment(p, k_Holes[h].tee, k_Holes[h].green, out _) > 40f) continue;
                for (int i = 0; i < 16; i++) best = Mathf.Min(best, Geometry.DistanceToSegment(p, Path(h, i / 16f), Path(h, (i + 1) / 16f), out _) - k_PathHalf);
            }
            return best;
        }
    }
}
