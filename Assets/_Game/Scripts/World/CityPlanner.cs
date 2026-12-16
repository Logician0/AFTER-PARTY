using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>Building types of the city lots (D-146).</summary>
    public enum LotKind { Tower, Office, Hotel, MidRise, Apartment, Shophouse, Restaurant, Villa, Warehouse, House, Townhouse, Inn, Workshop, Park, Playground, Plaza, Parking }

    /// <summary>One building lot facing a city street.</summary>
    public struct CityLot
    {
        public Vector3 Position;  // footprint centre; y is the floor, level with the street in front (D-147)
        public float Yaw;         // local -z faces the street
        public Vector2 Size;
        public LotKind Kind;
        public int Variant;
        public District District;
    }

    /// <summary>An underground metro station under a district centre (no trains, D-146).</summary>
    public struct MetroStation
    {
        public District District;
        public Vector3 Surface;   // ground point above the hall centre
        public float Floor;       // hall floor height
        public Vector3 Entrance;  // top of the entrance stairs (ground)
        public float EntranceYaw; // stairs run down along this heading toward the hall
    }

    /// <summary>A walkable metro tunnel between two stations: floor points from hall edge to hall edge.</summary>
    public struct MetroTunnel
    {
        public int From, To;
        public List<Vector3> Path;
    }

    /// <summary>Streets, lots and metro of the island city.</summary>
    public class CityPlan
    {
        public readonly List<List<Vector3>> Streets = new List<List<Vector3>>();
        public readonly List<CityLot> Lots = new List<CityLot>();
        public readonly List<MetroStation> Stations = new List<MetroStation>();
        public readonly List<MetroTunnel> Tunnels = new List<MetroTunnel>();
    }

    /// <summary>
    /// The modern island city (Owner, D-146): every district but the Forest Reserve is urban. Districts other than the
    /// airfield and golf course get a street grid; lots line both sides of every street with buildings picked by the
    /// district's character; a metro (stations and walkable tunnels, no trains) joins every district centre.
    /// Pure and deterministic.
    /// </summary>
    public static class CityPlanner
    {
        public const float k_Block = 120f;          // street spacing
        public const float k_StreetHalf = 6f;       // carriageway half width
        public const float k_Sidewalk = 3.5f;
        public const float k_HallRadius = 18f;
        public const float k_HallHeight = 7f;
        public const float k_TunnelWidth = 9f;
        public const float k_TunnelHeight = 6f;
        public const float k_StationDepth = 15f;    // hall floor below ground
        public const float k_StairSlope = 0.55f;    // rise over run of the entrance stairs
        public const float k_ApronHalf = 5.5f, k_ApronFront = 3f, k_ApronBack = 12f; // paving round the top of the stairs, over the cut in the terrain
        public const int k_Variants = 6;            // architectures per lot kind (D-152)

        /// <summary>City ground (no jungle): inside a district's core, away from the jungle belts (D-146).</summary>
        public static bool IsUrban(WorldPlan plan, float x, float z) => DistrictMap.InCityCore(x, z);

        /// <summary>Streets run in city cores except the airfield and the golf course.</summary>
        public static bool HasStreets(WorldPlan plan, float x, float z)
        {
            return DistrictMap.InCityCore(x, z) && IsStreetDistrict(plan.DistrictAt(x, z));
        }

        /// <summary>Districts whose core is a street city with paved ground: all boxed ones but the airfield and the golf and park land.</summary>
        public static bool IsStreetDistrict(District d) => k_Mix.ContainsKey(d);

        /// <summary>
        /// What each district builds (Owner, D-152): homes in the west, hotels and inns by the beach and the marina, works
        /// and offices in the service district, towers, shops and restaurants downtown.
        /// </summary>
        static readonly Dictionary<District, (LotKind kind, float weight)[]> k_Mix = new Dictionary<District, (LotKind, float)[]>
        {
            { District.EntertainmentDistrict, new[] { (LotKind.Tower, 0.22f), (LotKind.Office, 0.17f), (LotKind.Hotel, 0.13f), (LotKind.MidRise, 0.1f), (LotKind.Restaurant, 0.18f), (LotKind.Shophouse, 0.2f) } },
            { District.YachtMarina, new[] { (LotKind.Hotel, 0.26f), (LotKind.Inn, 0.16f), (LotKind.Apartment, 0.2f), (LotKind.Restaurant, 0.18f), (LotKind.Shophouse, 0.12f), (LotKind.Tower, 0.08f) } },
            { District.BeachResort, new[] { (LotKind.Hotel, 0.36f), (LotKind.Inn, 0.24f), (LotKind.Apartment, 0.14f), (LotKind.Restaurant, 0.15f), (LotKind.Shophouse, 0.11f) } },
            { District.ServiceDistrict, new[] { (LotKind.Warehouse, 0.36f), (LotKind.Workshop, 0.22f), (LotKind.Office, 0.2f), (LotKind.MidRise, 0.12f), (LotKind.Shophouse, 0.05f), (LotKind.Restaurant, 0.05f) } },
            { District.MillionaireVillas, new[] { (LotKind.Villa, 0.6f), (LotKind.House, 0.22f), (LotKind.Apartment, 0.06f), (LotKind.Restaurant, 0.06f), (LotKind.Shophouse, 0.06f) } },
            { District.GrandMansion, new[] { (LotKind.Villa, 0.38f), (LotKind.House, 0.24f), (LotKind.Townhouse, 0.2f), (LotKind.Apartment, 0.08f), (LotKind.Restaurant, 0.05f), (LotKind.Shophouse, 0.05f) } },
        };

        /// <summary>What fills a gap the picked kind is too big for, tried in order.</summary>
        static readonly Dictionary<District, LotKind[]> k_Fill = new Dictionary<District, LotKind[]>
        {
            { District.EntertainmentDistrict, new[] { LotKind.MidRise, LotKind.Restaurant, LotKind.Shophouse } },
            { District.YachtMarina, new[] { LotKind.Hotel, LotKind.Apartment, LotKind.Inn, LotKind.Restaurant } },
            { District.BeachResort, new[] { LotKind.Hotel, LotKind.Inn, LotKind.Restaurant } },
            { District.ServiceDistrict, new[] { LotKind.Office, LotKind.Workshop, LotKind.Workshop } },
            { District.MillionaireVillas, new[] { LotKind.Villa, LotKind.House } },
            { District.GrandMansion, new[] { LotKind.Villa, LotKind.Townhouse, LotKind.House } },
        };

        /// <summary>Footprint of a lot kind (frontage x depth).</summary>
        public static Vector2 LotSize(LotKind kind) => kind switch
        {
            LotKind.Tower => new Vector2(22f, 22f),
            LotKind.Office => new Vector2(30f, 22f),
            LotKind.Hotel => new Vector2(36f, 20f),
            LotKind.MidRise => new Vector2(26f, 18f),
            LotKind.Apartment => new Vector2(24f, 16f),
            LotKind.Shophouse => new Vector2(14f, 12f),
            LotKind.Restaurant => new Vector2(16f, 12f),
            LotKind.Villa => new Vector2(18f, 20f),
            LotKind.Warehouse => new Vector2(32f, 22f),
            LotKind.House => new Vector2(14f, 17f),
            LotKind.Townhouse => new Vector2(11f, 13f),
            LotKind.Inn => new Vector2(22f, 14f),
            LotKind.Workshop => new Vector2(17f, 13f),
            LotKind.Park => new Vector2(30f, 30f),
            LotKind.Playground => new Vector2(24f, 20f),
            LotKind.Plaza => new Vector2(26f, 26f),
            _ => new Vector2(30f, 22f),
        };

        /// <summary>Parks, playgrounds, plazas and car parks: open lots without a building.</summary>
        public static bool IsOpen(LotKind kind) => kind >= LotKind.Park;

        /// <summary>Angle of a district's street grid (each district its own, D-146).</summary>
        public static float GridAngle(District d) =>
            (10f + Hash01((uint)d + 1u, 7u, 3u) * 30f) * (Hash01((uint)d + 1u, 8u, 3u) < 0.5f ? -1f : 1f);

        /// <summary>
        /// Lays the street grid into the map (flattened, painted on the road mask). Called by WorldPlan after the
        /// island roads and before pads are levelled again.
        /// </summary>
        public static void PlanStreets(WorldPlan plan)
        {
            Rect estate = Grow(plan.Find(WorldPlan.k_Mansion).Pad, 110f);
            foreach (District d in System.Enum.GetValues(typeof(District)))
            {
                if (d == District.NorthernAirfield || d == District.GolfResort || !DistrictMap.TryCore(d, out Rect core)) continue;
                // Each district has its own grid angle, and every street bends gently (Owner: no straight splits).
                float angle = GridAngle(d);
                Quaternion rot = Quaternion.Euler(0f, angle, 0f);
                Vector2 centre = core.center;
                float reach = Mathf.Max(core.width, core.height) * 0.5f + 2f * DistrictMap.k_WarpAmplitude;
                for (int axis = 0; axis < 2; axis++)
                for (float v = -reach + k_Block * 0.5f; v < reach; v += k_Block)
                {
                    float phase = Hash01((uint)d + 1u, (uint)(v + 5000f), (uint)axis) * 6.283f;
                    var run = new List<Vector3>();
                    for (float u = -reach; u <= reach; u += 10f)
                    {
                        float bend = Mathf.Sin(u * 0.005f + phase) * 22f + Mathf.Sin(u * 0.013f + phase * 2f) * 6f;
                        Vector3 local = axis == 0 ? new Vector3(v + bend, 0f, u) : new Vector3(u, 0f, v + bend);
                        Vector3 w = rot * local;
                        float x = centre.x + w.x, z = centre.y + w.z;
                        bool ok = x > 0f && z > 0f && x < WorldGrid.k_SizeX && z < WorldGrid.k_SizeZ
                                  && plan.Map.Sample(x, z) > 2.5f && Dry(plan, x, z) && !estate.Contains(new Vector2(x, z))
                                  && !plan.TryGetPad(x, z, 8f, out _) && HasStreets(plan, x, z) && plan.DistrictAt(x, z) == d;
                        if (ok) run.Add(new Vector3(x, plan.Map.Sample(x, z), z));
                        else { AddRuns(plan, run); run = new List<Vector3>(); }
                    }
                    AddRuns(plan, run);
                }
            }
            LevelCrossings(plan);
            foreach (List<Vector3> street in plan.City.Streets)
                RoadPlanner.Flatten(plan.Map, street, plan.RoadMask, k_StreetHalf + k_Sidewalk, 5f);
        }

        /// <summary>
        /// Where two streets cross, or a street meets an island road, both must lie at the same height, or one runs over
        /// the other's kerbs on a bank (D-157). Crossings take the mean height (a road's own where there is one), the
        /// street is level across each, and the stretches between are smoothed again.
        /// </summary>
        static void LevelCrossings(WorldPlan plan)
        {
            List<List<Vector3>> streets = plan.City.Streets;
            float level = k_StreetHalf + k_Sidewalk + 3f;
            var meets = new List<(int a, float sa, int b, float sb, float fixedY)>(); // streets and the distance along them; b is -1 for a road
            for (int a = 0; a < streets.Count; a++)
            {
                for (int b = a + 1; b < streets.Count; b++)
                    Meet(streets[a], streets[b], level, (sa, sb, _) => meets.Add((a, sa, b, sb, 0f)));
                foreach (List<Vector3> road in plan.Roads)
                    Meet(streets[a], road, k_StreetHalf + k_Sidewalk + RoadPlanner.k_HalfWidth, (sa, _, y) => meets.Add((a, sa, -1, 0f, y)));
            }
            var heights = new float[streets.Count][];
            var natural = new float[streets.Count][];
            for (int s = 0; s < streets.Count; s++)
            {
                heights[s] = new float[streets[s].Count];
                for (int i = 0; i < heights[s].Length; i++) heights[s][i] = streets[s][i].y;
                natural[s] = (float[])heights[s].Clone();
            }
            float HeightAt(float[] h, float s)
            {
                float f = Mathf.Clamp(s / 10f, 0f, h.Length - 1.001f);
                return Mathf.Lerp(h[(int)f], h[(int)f + 1], f - (int)f);
            }
            void Set(float[] h, float s, float y)
            {
                for (int i = Mathf.Max(0, Mathf.FloorToInt((s - level) / 10f)); i <= Mathf.Min(h.Length - 1, Mathf.CeilToInt((s + level) / 10f)); i++)
                    if (Mathf.Abs(i * 10f - s) <= level + 2f) h[i] = y;
            }
            for (int round = 0; round < 300; round++) // the last rounds only settle crossings that lie close together
            {
                if (round < 60) foreach (float[] h in heights) // smooth, held lightly to the ground
                {
                    int s = System.Array.IndexOf(heights, h);
                    for (int i = 1; i < h.Length - 1; i++) h[i] = Mathf.Lerp(Mathf.Lerp(h[i], (h[i - 1] + h[i + 1]) * 0.5f, 0.6f), natural[s][i], 0.04f);
                }
                foreach ((int a, float sa, int b, float sb, float fixedY) in meets)
                {
                    if (b < 0 && round > 200) continue; // a sloping road under two streets: the streets agree with each other
                    float y = b < 0 ? fixedY : (HeightAt(heights[a], sa) + HeightAt(heights[b], sb)) * 0.5f;
                    Set(heights[a], sa, y);
                    if (b >= 0) Set(heights[b], sb, y);
                }
            }
            for (int s = 0; s < streets.Count; s++)
                for (int i = 0; i < heights[s].Length; i++) streets[s][i] = new Vector3(streets[s][i].x, heights[s][i], streets[s][i].z);
        }

        /// <summary>Calls found(distance along a, distance along b, height of b) for each place where two paths cross or one ends at the other.</summary>
        static void Meet(List<Vector3> a, List<Vector3> b, float reach, System.Action<float, float, float> found)
        {
            float last = float.MinValue;
            for (int i = 1; i < a.Count; i++)
            {
                Vector2 a0 = Plane(a[i - 1]), a1 = Plane(a[i]);
                float lengthA = Vector2.Distance(a0, a1);
                for (int j = 1; j < b.Count; j++)
                {
                    Vector2 b0 = Plane(b[j - 1]), b1 = Plane(b[j]);
                    float lengthB = Vector2.Distance(b0, b1);
                    if (Mathf.Abs(a0.x - b0.x) < lengthA + lengthB + reach && Mathf.Abs(a0.y - b0.y) < lengthA + lengthB + reach)
                    {
                        Vector2 r = a1 - a0, q = b1 - b0;
                        float cross = r.x * q.y - r.y * q.x, t = -1f, u = -1f;
                        if (Mathf.Abs(cross) > 1e-4f)
                        {
                            Vector2 w = b0 - a0;
                            t = (w.x * q.y - w.y * q.x) / cross;
                            u = (w.x * r.y - w.y * r.x) / cross;
                        }
                        bool crosses = t >= 0f && t <= 1f && u >= 0f && u <= 1f;
                        if (!crosses) // an end that stops at the other path
                        {
                            t = u = -1f;
                            if (i == 1 && Geometry.DistanceToSegment(a0, b0, b1, out float e) < reach) { t = 0f; u = e; }
                            else if (i == a.Count - 1 && Geometry.DistanceToSegment(a1, b0, b1, out e) < reach) { t = 1f; u = e; }
                            else if (j == 1 && Geometry.DistanceToSegment(b0, a0, a1, out e) < reach) { t = e; u = 0f; }
                            else if (j == b.Count - 1 && Geometry.DistanceToSegment(b1, a0, a1, out e) < reach) { t = e; u = 1f; }
                        }
                        float at = (i - 1 + t) * 10f; // as CityPlanner.At counts
                        if (t >= 0f && (crosses || Mathf.Abs(at - last) > 5f))
                        {
                            last = at;
                            found(at, (j - 1 + u) * 10f, Mathf.Lerp(b[j - 1].y, b[j].y, u));
                        }
                    }
                }
            }
        }

        static Vector2 Plane(Vector3 p) => new Vector2(p.x, p.z);

        /// <summary>Distance from a point to the middle of the nearest street other than own (islands roads count from their edge as if as wide), or a large number.</summary>
        public static float FromOtherStreet(WorldPlan plan, int own, Vector3 p, bool onlyBefore = false)
        {
            float best = 1000f;
            for (int k = 0; k < (onlyBefore ? own : plan.City.Streets.Count); k++)
                if (k != own) best = Mathf.Min(best, Away(plan.City.Streets[k], p));
            if (!onlyBefore)
                foreach (List<Vector3> road in plan.Roads) best = Mathf.Min(best, Away(road, p) + k_StreetHalf - RoadPlanner.k_HalfWidth - 0.5f);
            return best;
        }

        static float Away(List<Vector3> path, Vector3 p)
        {
            float best = 1000f;
            for (int i = 1; i < path.Count; i++)
                if (Mathf.Abs(path[i].x - p.x) < 30f && Mathf.Abs(path[i].z - p.z) < 30f)
                    best = Mathf.Min(best, Geometry.DistanceToSegment(Plane(p), Plane(path[i - 1]), Plane(path[i]), out _));
            return best;
        }

        /// <summary>No river or wet ground within 25 m (streets must not cut river banks).</summary>
        static bool Dry(WorldPlan plan, float x, float z)
        {
            for (int k = 0; k < 9; k++)
            {
                float dx = (k % 3 - 1) * 25f, dz = (k / 3 - 1) * 25f;
                if (plan.WetMask.Sample(x + dx, z + dz) > 0.05f) return false;
            }
            return true;
        }

        /// <summary>Smooths a run's heights and splits it where the grade is too steep; keeps pieces of 60 m or more.</summary>
        static void AddRuns(WorldPlan plan, List<Vector3> run)
        {
            if (run.Count < 7) return;
            var smooth = new List<Vector3>();
            for (int i = 0; i < run.Count; i++)
            {
                float sum = 0f;
                int n = 0;
                for (int k = Mathf.Max(0, i - 4); k <= Mathf.Min(run.Count - 1, i + 4); k++) { sum += run[k].y; n++; }
                smooth.Add(new Vector3(run[i].x, sum / n + 0.05f, run[i].z));
            }
            var piece = new List<Vector3> { smooth[0] };
            for (int i = 1; i < smooth.Count; i++)
            {
                if (Mathf.Abs(smooth[i].y - smooth[i - 1].y) / 10f > 0.12f || Mathf.Abs(smooth[i].y - run[i].y) > 6f)
                {
                    if (piece.Count >= 7) plan.City.Streets.Add(piece);
                    piece = new List<Vector3>();
                }
                piece.Add(smooth[i]);
            }
            if (piece.Count >= 7) plan.City.Streets.Add(piece);
        }

        /// <summary>
        /// Fills both sides of every street with building lots, then fills the rest of each district's city with
        /// more buildings, parks, playgrounds, plazas and car parks (Owner: no empty land in the city, D-147). Every
        /// lot is levelled to its street (front) or its own ground, so doors open at ground level.
        /// </summary>
        public static void PlanLots(WorldPlan plan)
        {
            var taken = new List<(Vector2 c, float r)>();
            var built = new Dictionary<(District, LotKind), int>();
            var buckets = new Dictionary<int, List<int>>();
            int Key(float x, float z) => Mathf.FloorToInt(z / 60f) * 1000 + Mathf.FloorToInt(x / 60f);
            bool Clear(Vector2 p, float r)
            {
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    if (buckets.TryGetValue(Key(p.x + dx * 60f, p.y + dz * 60f), out List<int> list))
                        foreach (int i in list)
                            if ((taken[i].c - p).sqrMagnitude < (taken[i].r + r + 1.5f) * (taken[i].r + r + 1.5f)) return false;
                return true;
            }
            void Accept(Vector2 centre, float yaw, LotKind kind, District district, int variant, float floor)
            {
                Vector2 size = LotSize(kind);
                plan.Map.FlattenBox(centre, yaw, Rect.MinMaxRect(-size.x * 0.5f - 1f, -size.y * 0.5f - 4.3f, size.x * 0.5f + 1f, size.y * 0.5f + 1f), floor, 5f, keep: plan.RoadMask);
                plan.City.Lots.Add(new CityLot { Position = new Vector3(centre.x, floor, centre.y), Yaw = yaw, Size = size, Kind = kind, Variant = variant, District = district });
                built[(district, kind)] = built.TryGetValue((district, kind), out int n) ? n + 1 : 1;
                taken.Add((centre, size.magnitude * 0.5f));
                int key = Key(centre.x, centre.y);
                if (!buckets.TryGetValue(key, out List<int> list)) buckets[key] = list = new List<int>();
                list.Add(taken.Count - 1);
            }

            // Kinds of a district, the one furthest behind its share first: big buildings are placed while there is room
            // for them and small ones fill the gaps, instead of small ones winning every tight spot.
            LotKind[] Wanted(District d, float roll)
            {
                (LotKind kind, float weight)[] mix = k_Mix[d];
                var score = new float[mix.Length];
                var kinds = new LotKind[mix.Length];
                for (int i = 0; i < mix.Length; i++)
                {
                    kinds[i] = mix[i].kind;
                    built.TryGetValue((d, mix[i].kind), out int n);
                    score[i] = (n + Mathf.Repeat(roll * 7f + i * 0.618f, 1f)) / mix[i].weight;
                }
                System.Array.Sort(score, kinds);
                return kinds;
            }

            uint street = 0;
            foreach (List<Vector3> path in plan.City.Streets)
            {
                street++;
                float total = (path.Count - 1) * 10f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float s = 8f;
                    uint n = 0;
                    while (s < total - 8f)
                    {
                        n++;
                        District district = plan.DistrictAt(At(path, s).x, At(path, s).z);
                        if (!k_Mix.ContainsKey(district)) { s += 10f; continue; }
                        float step = 6f;
                        foreach (LotKind kind in Wanted(district, Hash01(street, n, (uint)(side + 2))))
                        {
                            Vector2 size = LotSize(kind);
                            float along = s + size.x * 0.5f;
                            if (along + size.x * 0.5f > total - 6f) continue;
                            Vector3 at = At(path, along);
                            Vector3 dir3 = At(path, along + 5f) - At(path, along - 5f);
                            var normal = new Vector2(-dir3.z, dir3.x).normalized;
                            float setback = k_StreetHalf + k_Sidewalk + 4f + size.y * 0.5f;
                            var centre = new Vector2(at.x, at.z) + normal * side * setback;
                            float yaw = Mathf.Atan2(normal.x * side, normal.y * side) * Mathf.Rad2Deg;
                            if (!TryLot(plan, centre, yaw, size, size.magnitude * 0.5f, Clear)) continue;
                            Accept(centre, yaw, kind, district, (int)(Hash01(street, n, 9u) * k_Variants), at.y + 0.15f); // level with the sidewalk
                            step = size.x + 3f;
                            break;
                        }
                        s += step;
                    }
                }
            }

            // Infill: the land between the street fronts, facing the nearest street.
            foreach (District d in System.Enum.GetValues(typeof(District)))
            {
                if (!k_Mix.ContainsKey(d) || !DistrictMap.TryCore(d, out Rect core)) continue;
                float angle = GridAngle(d);
                Quaternion rot = Quaternion.Euler(0f, angle, 0f);
                float reach = Mathf.Max(core.width, core.height) * 0.5f + 2f * DistrictMap.k_WarpAmplitude;
                uint n = 0;
                for (int pass = 0; pass < 3; pass++) // open spaces on a coarse grid, then the district's own mix, then what fits the gaps
                {
                    float step = pass == 0 ? 45f : 10f;
                    for (float v = -reach; v < reach; v += step)
                    for (float u = -reach; u < reach; u += step)
                    {
                        Vector3 w = rot * new Vector3(u, 0f, v);
                        float x = core.center.x + w.x, z = core.center.y + w.z;
                        if (x < 20f || z < 20f || x > WorldGrid.k_SizeX - 20f || z > WorldGrid.k_SizeZ - 20f) continue;
                        if (!HasStreets(plan, x, z) || plan.DistrictAt(x, z) != d || plan.RoadMask.Sample(x, z) > 0.05f) continue;
                        n++;
                        float roll = Hash01(1000u + (uint)d, n, 1u);
                        LotKind[] kinds;
                        if (pass == 0)
                        {
                            if (roll > 0.5f) continue;
                            kinds = new[] { roll < 0.15f ? LotKind.Park : roll < 0.3f ? LotKind.Playground : roll < 0.4f ? LotKind.Plaza : LotKind.Parking, LotKind.Playground };
                        }
                        else kinds = pass == 1 ? Wanted(d, roll)[..2] : k_Fill[d];
                        float yaw = FacingStreet(plan, new Vector2(x, z), angle, (int)(Hash01(1000u + (uint)d, n, 3u) * 4f));
                        foreach (LotKind kind in kinds)
                        {
                            Vector2 size = LotSize(kind);
                            var centre = new Vector2(x, z);
                            if (!TryLot(plan, centre, yaw, size, size.magnitude * 0.5f, Clear, 5f)) continue;
                            Accept(centre, yaw, kind, d, (int)(Hash01(1000u + (uint)d, n, 4u) * k_Variants), plan.Map.Sample(x, z));
                            break;
                        }
                    }
                }
            }
            OpenFronts(plan);
        }

        /// <summary>
        /// Every building must be reachable on foot (Owner). Levelling a lot can leave a bank in front of its
        /// neighbour or over a listed place: banks over listed places are cut back, a lot that faces a bank turns
        /// round to its open side, and one shut in on both sides is dropped.
        /// </summary>
        static void OpenFronts(WorldPlan plan)
        {
            foreach (PlacedEntry p in plan.Places)
            {
                if (p.Entry.Type == Archetype.Interior || p.Entry.Type == Archetype.Waterfront || p.Entry.Type == Archetype.Natural || p.Entry.Type == Archetype.Route) continue;
                plan.Map.FlattenBox(new Vector2(p.Position.x, p.Position.z), p.Yaw, Rect.MinMaxRect(-p.Footprint.x * 0.5f - 1f, -p.Footprint.y * 0.5f - 5f, p.Footprint.x * 0.5f + 1f, p.Footprint.y * 0.5f + 1f),
                    p.Position.y - 0.1f, 8f, onlyLower: true, keep: plan.RoadMask);
            }
            List<CityLot> lots = plan.City.Lots;
            for (int round = 0; round < 2; round++)
                for (int i = 0; i < lots.Count; i++)
                {
                    CityLot lot = lots[i];
                    if (IsOpen(lot.Kind) || FrontWalkable(plan, lot)) continue;
                    lot.Yaw += 180f;
                    if (!FrontWalkable(plan, lot, 4.5f)) continue;
                    var centre = new Vector2(lot.Position.x, lot.Position.z);
                    plan.Map.FlattenBox(centre, lot.Yaw, Rect.MinMaxRect(-lot.Size.x * 0.5f - 1f, -lot.Size.y * 0.5f - 4.3f, lot.Size.x * 0.5f + 1f, lot.Size.y * 0.5f + 1f), lot.Position.y, 5f, keep: plan.RoadMask);
                    lots[i] = lot;
                }
            int dropped = lots.RemoveAll(lot => !IsOpen(lot.Kind) && !FrontWalkable(plan, lot));
            Debug.Log($"[CityPlanner] {lots.Count} lots, {dropped} dropped because no side can be walked to");
        }

        /// <summary>
        /// Can a person walk off this lot's forecourt, straight out of the front? The ground may fall (steps
        /// are built) but not stand over the floor near the door or climb steeper than about 35 degrees after it.
        /// The few this misses are found on the built world by AccessAudit.
        /// </summary>
        public static bool FrontWalkable(WorldPlan plan, CityLot lot, float from = 0.5f)
        {
            Quaternion q = Quaternion.Euler(0f, lot.Yaw, 0f);
            foreach (float x in new[] { -1f, 1f }) // both edges of a path 2 m wide
                for (float t = from; t <= 12f; t += 0.5f)
                {
                    Vector3 p = lot.Position + q * new Vector3(x, 0f, -lot.Size.y * 0.5f - t);
                    if (plan.Map.Sample(p.x, p.z) - lot.Position.y > 0.3f + Mathf.Max(0f, t - 4f) * 0.65f) return false;
                }
            return true;
        }

        /// <summary>The grid direction (of four) whose front looks at the nearest street within 60 m; else a seeded one.</summary>
        static float FacingStreet(WorldPlan plan, Vector2 at, float angle, int fallback)
        {
            float best = float.MaxValue, yaw = angle + fallback * 90f;
            for (int k = 0; k < 4; k++)
            {
                Vector3 f = Quaternion.Euler(0f, angle + k * 90f, 0f) * Vector3.back;
                for (float t = 6f; t < Mathf.Min(best, 60f); t += 3f)
                    if (plan.RoadMask.Sample(at.x + f.x * t, at.y + f.z * t) > 0.5f) { best = t; yaw = angle + k * 90f; break; }
            }
            return yaw;
        }

        /// <summary>A lot fits: clear of other lots, on dry city land off roads, pads and places, and no steeper than slope (m) plus 10% of its radius.</summary>
        static bool TryLot(WorldPlan plan, Vector2 c, float yaw, Vector2 size, float radius, System.Func<Vector2, float, bool> clear, float slope = 3f)
        {
            if (!clear(c, radius)) return false;
            foreach (PlacedEntry p in plan.Places) // leave room for the steps down from a listed place's door
            {
                if (p.Entry.Type == Archetype.Interior || p.Entry.Type == Archetype.Natural || p.Entry.Type == Archetype.Route) continue;
                Vector3 front = p.Position + Quaternion.Euler(0f, p.Yaw, 0f) * new Vector3(0f, 0f, -p.Footprint.y * 0.5f - 5f);
                if ((new Vector2(front.x, front.z) - c).sqrMagnitude < (radius + 4.5f) * (radius + 4.5f)) return false;
            }
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            float hi = float.MinValue, lo = float.MaxValue;
            for (int cx = -1; cx <= 1; cx++)
            for (int cz = -1; cz <= 1; cz++)
            {
                Vector3 o = q * new Vector3(cx * size.x * 0.5f, 0f, cz * size.y * 0.5f);
                float x = c.x + o.x, z = c.y + o.z;
                float h = plan.Map.Sample(x, z);
                if (h < 1.5f || plan.WetMask.Sample(x, z) > 0.1f || plan.RoadMask.Sample(x, z) > 0.6f) return false;
                if (plan.TryGetPad(x, z, 3f, out _) || plan.InPlace(x, z, 3f) || !DistrictMap.InCityCore(x, z)) return false;
                hi = Mathf.Max(hi, h);
                lo = Mathf.Min(lo, h);
            }
            for (float z = -size.y * 0.5f - 1f; z < size.y * 0.5f + 1f; z += 2f) // nor may any of it, fences and forecourt too, reach a carriageway
            for (float x = -size.x * 0.5f - 1f; x <= size.x * 0.5f + 1f; x += 2f)
            {
                Vector3 o = q * new Vector3(x, 0f, z);
                if (plan.RoadMask.Sample(c.x + o.x, c.y + o.z) > 0.8f) return false;
            }
            return hi - lo <= slope + radius * 0.1f;
        }

        /// <summary>Point at distance s along a street sampled every 10 m.</summary>
        public static Vector3 At(List<Vector3> path, float s)
        {
            float f = Mathf.Clamp(s / 10f, 0f, path.Count - 1.001f);
            int i = (int)f;
            return Vector3.Lerp(path[i], path[i + 1], f - i);
        }

        /// <summary>One station under each district centre, joined into a network by a spanning tree plus a loop edge.</summary>
        public static void PlanMetro(WorldPlan plan)
        {
            var sums = new Dictionary<District, (Vector2 sum, int n)>();
            for (float z = 40f; z < WorldGrid.k_SizeZ; z += 40f)
            for (float x = 40f; x < WorldGrid.k_SizeX; x += 40f)
            {
                if (plan.Map.Sample(x, z) < 3f) continue;
                District d = plan.DistrictAt(x, z);
                if (DistrictMap.TryCore(d, out _) && !DistrictMap.InCityCore(x, z)) continue; // stations sit in the city, not the belt
                sums.TryGetValue(d, out var s);
                sums[d] = (s.sum + new Vector2(x, z), s.n + 1);
            }
            foreach (District d in System.Enum.GetValues(typeof(District)))
            {
                if (!sums.TryGetValue(d, out var s) || s.n == 0) continue;
                Vector2 centre = s.sum / s.n;
                // Nearest free, fairly level spot with room for the hall and the stairs.
                Vector2 best = centre;
                float bestScore = float.MaxValue;
                for (float dz = -400f; dz <= 400f; dz += 20f)
                for (float dx = -400f; dx <= 400f; dx += 20f)
                {
                    var p = centre + new Vector2(dx, dz);
                    float h = plan.Map.Sample(p.x, p.y);
                    if (h < 3f || plan.DistrictAt(p.x, p.y) != d || plan.WetMask.Sample(p.x, p.y) > 0.05f) continue;
                    if (plan.TryGetPad(p.x, p.y, 25f, out _) || plan.InPlace(p.x, p.y, 25f) || ScatterPlanner.Slope(plan.Map, p.x, p.y) > 10f) continue;
                    float score = (p - centre).sqrMagnitude;
                    if (score < bestScore) { bestScore = score; best = p; }
                }
                float ground = plan.Map.Sample(best.x, best.y);
                // Stairs: pick the heading whose top lands on the flattest open ground.
                float run = k_StationDepth / k_StairSlope, reach = k_HallRadius + run;
                float stairYaw = 0f, stairScore = float.MaxValue;
                for (int k = 0; k < 8; k++)
                {
                    float a = k * 45f * Mathf.Deg2Rad;
                    var top = best + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * reach;
                    float score = Mathf.Abs(plan.Map.Sample(top.x, top.y) - ground) + (plan.RoadMask.Sample(top.x, top.y) > 0.3f ? 50f : 0f)
                                  + (plan.InPlace(top.x, top.y, 9f) ? 100f : 0f);
                    if (score < stairScore) { stairScore = score; stairYaw = k * 45f + 180f; } // stairs head toward the hall
                }
                float ay = (stairYaw - 180f) * Mathf.Deg2Rad;
                var entrance = best + new Vector2(Mathf.Sin(ay), Mathf.Cos(ay)) * reach;
                plan.Map.FlattenBox(entrance, stairYaw, Rect.MinMaxRect(-k_ApronHalf - 1f, -k_ApronFront - 2f, k_ApronHalf + 1f, k_ApronBack + 1f), plan.Map.Sample(entrance.x, entrance.y), 5f, keep: plan.RoadMask);
                plan.City.Stations.Add(new MetroStation
                {
                    District = d, Surface = new Vector3(best.x, ground, best.y), Floor = Mathf.Max(ground - k_StationDepth, -50f),
                    Entrance = new Vector3(entrance.x, plan.Map.Sample(entrance.x, entrance.y), entrance.y), EntranceYaw = stairYaw,
                });
            }

            // Spanning tree by distance, then one extra edge to close a loop between the two farthest leaves.
            var stations = plan.City.Stations;
            var inTree = new List<int> { 0 };
            var edges = new List<(int a, int b)>();
            while (inTree.Count < stations.Count)
            {
                float best = float.MaxValue;
                int ba = -1, bb = -1;
                foreach (int a in inTree)
                for (int b = 0; b < stations.Count; b++)
                {
                    if (inTree.Contains(b)) continue;
                    float d = Vector3.Distance(Flat(stations[a].Surface), Flat(stations[b].Surface));
                    if (d < best) { best = d; ba = a; bb = b; }
                }
                edges.Add((ba, bb));
                inTree.Add(bb);
            }
            foreach ((int a, int b) in edges) plan.City.Tunnels.Add(new MetroTunnel { From = a, To = b, Path = TunnelPath(plan, stations[a], stations[b]) });
        }

        /// <summary>Tunnel floor from hall edge to hall edge: at least 12 m under ground, gentle grades, never below -50 m.</summary>
        static List<Vector3> TunnelPath(WorldPlan plan, MetroStation a, MetroStation b)
        {
            Vector3 fa = Flat(a.Surface), fb = Flat(b.Surface);
            Vector3 dir = (fb - fa).normalized;
            Vector3 start = fa + dir * (k_HallRadius - 1f), end = fb - dir * (k_HallRadius - 1f);
            float length = Vector3.Distance(start, end);
            int n = Mathf.Max(2, Mathf.CeilToInt(length / 8f));
            var ys = new float[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                Vector3 p = Vector3.Lerp(start, end, t);
                float linear = Mathf.Lerp(a.Floor, b.Floor, t);
                ys[i] = i == 0 ? a.Floor : i == n ? b.Floor : Mathf.Max(Mathf.Min(linear, plan.Map.Sample(p.x, p.z) - 12f - k_TunnelHeight + 6f), -50f);
            }
            float step = length / n, grade = 0.08f;
            for (int i = 1; i < n; i++) ys[i] = Mathf.Min(ys[i], ys[i - 1] + grade * step);
            for (int i = n - 1; i > 0; i--) ys[i] = Mathf.Min(ys[i], ys[i + 1] + grade * step);
            for (int i = 1; i < n; i++) ys[i] = Mathf.Max(ys[i], -50f);
            var path = new List<Vector3>();
            for (int i = 0; i <= n; i++)
            {
                Vector3 p = Vector3.Lerp(start, end, i / (float)n);
                path.Add(new Vector3(p.x, ys[i], p.z));
            }
            return path;
        }

        static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);
        static Rect Grow(Rect r, float m) => new Rect(r.x - m, r.y - m, r.width + 2f * m, r.height + 2f * m);

        static float Hash01(uint a, uint b, uint c)
        {
            uint h = a * 0x9E3779B1u ^ b * 0x85EBCA77u ^ c * 0xC2B2AE3Du ^ 0x27D4EB2Fu;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}
