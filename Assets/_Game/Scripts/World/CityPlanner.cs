using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>Building types of the city lots (D-146).</summary>
    public enum LotKind { Tower, Office, Hotel, MidRise, Apartment, Shophouse, Restaurant, Villa, Warehouse }

    /// <summary>One building lot facing a city street.</summary>
    public struct CityLot
    {
        public Vector3 Position;  // footprint centre; y is the floor (highest corner)
        public float Drop;        // floor minus lowest corner (plinth depth)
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

        /// <summary>City ground (no jungle): inside a district's core, away from the jungle belts (D-146).</summary>
        public static bool IsUrban(WorldPlan plan, float x, float z) => DistrictMap.InCityCore(x, z);

        /// <summary>Streets run in city cores except the airfield and the golf course.</summary>
        public static bool HasStreets(WorldPlan plan, float x, float z)
        {
            if (!DistrictMap.InCityCore(x, z)) return false;
            District d = plan.DistrictAt(x, z);
            return d != District.NorthernAirfield && d != District.GolfResort;
        }

        static readonly Dictionary<District, (LotKind kind, float weight)[]> k_Mix = new Dictionary<District, (LotKind, float)[]>
        {
            { District.EntertainmentDistrict, new[] { (LotKind.Tower, 0.22f), (LotKind.Office, 0.18f), (LotKind.Hotel, 0.12f), (LotKind.Restaurant, 0.24f), (LotKind.Shophouse, 0.24f) } },
            { District.YachtMarina, new[] { (LotKind.Restaurant, 0.3f), (LotKind.Shophouse, 0.25f), (LotKind.Hotel, 0.15f), (LotKind.Apartment, 0.2f), (LotKind.Tower, 0.1f) } },
            { District.BeachResort, new[] { (LotKind.Hotel, 0.3f), (LotKind.Restaurant, 0.3f), (LotKind.Shophouse, 0.2f), (LotKind.Apartment, 0.2f) } },
            { District.ServiceDistrict, new[] { (LotKind.Warehouse, 0.4f), (LotKind.MidRise, 0.2f), (LotKind.Office, 0.15f), (LotKind.Shophouse, 0.13f), (LotKind.Restaurant, 0.12f) } },
            { District.MillionaireVillas, new[] { (LotKind.Villa, 0.6f), (LotKind.Apartment, 0.15f), (LotKind.Restaurant, 0.13f), (LotKind.Shophouse, 0.12f) } },
            { District.GrandMansion, new[] { (LotKind.Villa, 0.55f), (LotKind.Apartment, 0.2f), (LotKind.Restaurant, 0.13f), (LotKind.Shophouse, 0.12f) } },
            { District.CoastalRoadsAndCliffs, new[] { (LotKind.Apartment, 0.3f), (LotKind.Shophouse, 0.25f), (LotKind.Restaurant, 0.25f), (LotKind.Villa, 0.2f) } },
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
            LotKind.Villa => new Vector2(18f, 16f),
            _ => new Vector2(32f, 22f),
        };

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
                float angle = (10f + Hash01((uint)d + 1u, 7u, 3u) * 30f) * (Hash01((uint)d + 1u, 8u, 3u) < 0.5f ? -1f : 1f);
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
            foreach (List<Vector3> street in plan.City.Streets)
                RoadPlanner.Flatten(plan.Map, street, plan.RoadMask, k_StreetHalf + k_Sidewalk, 5f);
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

        /// <summary>Fills both sides of every street with building lots (after the listed places are placed).</summary>
        public static void PlanLots(WorldPlan plan)
        {
            var taken = new List<(Vector2 c, float r)>();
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
                        if (!k_Mix.TryGetValue(district, out var mix)) { s += 10f; continue; }
                        float roll = Hash01(street, n, (uint)(side + 2));
                        LotKind kind = mix[mix.Length - 1].kind;
                        float acc = 0f;
                        foreach ((LotKind k, float w) in mix) { acc += w; if (roll < acc) { kind = k; break; } }
                        Vector2 size = LotSize(kind);
                        float along = s + size.x * 0.5f;
                        if (along + size.x * 0.5f > total - 6f) break;
                        Vector3 at = At(path, along);
                        Vector3 dir3 = At(path, along + 5f) - At(path, along - 5f);
                        var normal = new Vector2(-dir3.z, dir3.x).normalized;
                        float setback = k_StreetHalf + k_Sidewalk + 4f + size.y * 0.5f;
                        var centre = new Vector2(at.x, at.z) + normal * side * setback;
                        float radius = size.magnitude * 0.5f;
                        float yaw = Mathf.Atan2(normal.x * side, normal.y * side) * Mathf.Rad2Deg;
                        if (TryLot(plan, centre, yaw, size, radius, Clear, out float floor, out float drop))
                        {
                            plan.City.Lots.Add(new CityLot
                            {
                                Position = new Vector3(centre.x, floor, centre.y), Drop = drop, Yaw = yaw, Size = size, Kind = kind,
                                Variant = (int)(Hash01(street, n, 9u) * 4f), District = district,
                            });
                            taken.Add((centre, radius));
                            int key = Key(centre.x, centre.y);
                            if (!buckets.TryGetValue(key, out List<int> list)) buckets[key] = list = new List<int>();
                            list.Add(taken.Count - 1);
                            s += size.x + 3f;
                        }
                        else s += 6f;
                    }
                }
            }
        }

        static bool TryLot(WorldPlan plan, Vector2 c, float yaw, Vector2 size, float radius, System.Func<Vector2, float, bool> clear,
            out float floor, out float drop)
        {
            floor = drop = 0f;
            if (!clear(c, radius)) return false;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            float hi = float.MinValue, lo = float.MaxValue;
            for (int cx = -1; cx <= 1; cx++)
            for (int cz = -1; cz <= 1; cz++)
            {
                Vector3 o = q * new Vector3(cx * size.x * 0.5f, 0f, cz * size.y * 0.5f);
                float x = c.x + o.x, z = c.y + o.z;
                float h = plan.Map.Sample(x, z);
                if (h < 1.5f || plan.WetMask.Sample(x, z) > 0.1f || plan.RoadMask.Sample(x, z) > 0.6f) return false;
                if (plan.TryGetPad(x, z, 3f, out _) || plan.InPlace(x, z, 3f)) return false;
                hi = Mathf.Max(hi, h);
                lo = Mathf.Min(lo, h);
            }
            if (hi - lo > 3f + radius * 0.1f) return false;
            floor = hi;
            drop = hi - lo;
            return true;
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
                                  + (plan.InPlace(top.x, top.y, 4f) ? 100f : 0f);
                    if (score < stairScore) { stairScore = score; stairYaw = k * 45f + 180f; } // stairs head toward the hall
                }
                float ay = (stairYaw - 180f) * Mathf.Deg2Rad;
                var entrance = best + new Vector2(Mathf.Sin(ay), Mathf.Cos(ay)) * reach;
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
