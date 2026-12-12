using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>A named place on the island with a flattened building pad (Owner environment sheets, D-123).</summary>
    public struct Location
    {
        public string Name;
        public Vector3 Position;   // pad centre; y is the pad height
        public Vector2 Size;       // pad size in metres
        public bool OnRoads;       // joined to the road network

        public Rect Pad => new Rect(Position.x - Size.x * 0.5f, Position.z - Size.y * 0.5f, Size.x, Size.y);
    }

    /// <summary>
    /// Everything the world generator decides from one seed, in order: heights, location pads, rivers, the road
    /// network and their masks (Bible 7.5). Shared by the world builder, the preview map and tests.
    /// </summary>
    public class WorldPlan
    {
        public const string k_Mansion = "Crown Mansion";
        public const string k_Airfield = "Northern Airfield";
        public const string k_Golf = "Golf Resort";
        public const string k_Villas = "Millionaire Villas";
        public const string k_Park = "Monument Park";
        public const string k_Falls = "Waterfall";
        public const string k_Cabin = "Mountain Cabin";
        public const string k_SummitView = "Mountain Summit";
        /// <summary>Runway centre line (world x from, x to, z) inside the airfield pad.</summary>
        public const float k_RunwayX0 = 1060f, k_RunwayX1 = 1940f, k_RunwayZ = 2400f;
        public const int k_RiverCount = 3;

        public readonly IslandGenerator Generator;
        public readonly IslandMap Map;
        public readonly List<Location> Locations = new List<Location>();
        public readonly List<River> Rivers;
        public readonly List<List<Vector3>> Roads = new List<List<Vector3>>();
        public readonly FeatureMask RoadMask;
        public readonly FeatureMask WetMask;
        /// <summary>The footpath from the cabin to the top of the snow mountain, bottom first (D-154).</summary>
        public readonly List<Vector3> Trail = new List<Vector3>();
        public readonly FeatureMask TrailMask;
        /// <summary>The drops of the island's big waterfall, top first (D-152).</summary>
        public readonly List<Waterfall> Falls = new List<Waterfall>();

        public Vector3 MansionSite => Find(k_Mansion).Position;
        public Rect Pad => Find(k_Mansion).Pad;

        /// <summary>Where each sheet puts its location: search box, height range, pad size (metres).</summary>
        static readonly (string name, Rect area, float minH, float maxH, Vector2 size)[] k_Sites =
        {
            (k_Mansion, new Rect(430f, 1150f, 520f, 650f), 12f, 45f, new Vector2(100f, 90f)),   // central west coast, cliff top
            ("Main Resort", new Rect(1450f, 380f, 750f, 380f), 3f, 22f, new Vector2(140f, 90f)), // south coast
            ("Yacht Marina", new Rect(2150f, 380f, 650f, 380f), 1.5f, 9f, new Vector2(90f, 60f)),
            ("Reef Bay", new Rect(600f, 380f, 650f, 500f), 2f, 16f, new Vector2(70f, 50f)),     // south west
            ("Coastal Town", new Rect(3750f, 1550f, 450f, 450f), 3f, 40f, new Vector2(170f, 130f)),  // east coast
            ("Island Medical Center", new Rect(2550f, 780f, 550f, 480f), 8f, 65f, new Vector2(110f, 90f)),
            ("Shopping District", new Rect(1750f, 1050f, 550f, 500f), 8f, 75f, new Vector2(160f, 120f)),
            ("Industrial Complex", new Rect(3050f, 2050f, 750f, 500f), 3f, 40f, new Vector2(180f, 140f)),
            ("Power Plant", new Rect(2150f, 2250f, 700f, 350f), 3f, 45f, new Vector2(110f, 90f)),
            ("Rural Farm", new Rect(3250f, 1250f, 500f, 450f), 8f, 140f, new Vector2(160f, 140f)), // in the farmland
            ("Survivor Settlement", new Rect(2250f, 1350f, 550f, 450f), 45f, 110f, new Vector2(90f, 90f)),
            ("Research Lab", new Rect(750f, 1950f, 650f, 500f), 5f, 65f, new Vector2(90f, 70f)),
            ("Bunker", new Rect(1250f, 1550f, 550f, 550f), 25f, 130f, new Vector2(24f, 20f)),
        };

        public WorldPlan(int seed, int samplesPerTile)
        {
            Generator = new IslandGenerator(seed);
            Map = new IslandMap(Generator, samplesPerTile);
            RoadMask = new FeatureMask(Map);
            WetMask = new FeatureMask(Map);
            TrailMask = new FeatureMask(Map);

            foreach ((string name, Rect area, float minH, float maxH, Vector2 size) in k_Sites)
            {
                Vector3 p = Generator.FindSite(area, minH, maxH, Mathf.Max(size.x, size.y) * 0.45f, q => TooClose(q, 220f));
                Add(name, p, size, true);
            }
            // Master spec districts (D-144): the airfield on the north coast plain, far from the mansion; golf and villas.
            float runwayHeight = Mathf.Max(8f, Map.Sample((k_RunwayX0 + k_RunwayX1) * 0.5f, k_RunwayZ));
            Add(k_Airfield, new Vector3((k_RunwayX0 + k_RunwayX1) * 0.5f, runwayHeight, k_RunwayZ + 30f), new Vector2(940f, 180f), true);
            Add(k_Golf, Generator.FindSite(new Rect(1250f, 800f, 650f, 600f), 25f, 90f, 90f, q => TooClose(q, 260f)), new Vector2(240f, 170f), true);
            Add(k_Villas, Generator.FindSite(new Rect(450f, 900f, 650f, 500f), 8f, 80f, 80f, q => TooClose(q, 240f)), new Vector2(240f, 150f), true);
            Vector3 mansion = MansionSite;
            Add("Helipad", Generator.FindSite(new Rect(mansion.x + 60f, mansion.z - 220f, 260f, 440f), 10f, 60f, 30f, q => TooClose(q, 110f)), new Vector2(50f, 50f), true);
            Add("Radio Tower", Generator.FindPeak(new Rect(2250f, 1450f, 1000f, 900f)), new Vector2(30f, 30f), false);
            Add("Lighthouse South East", Generator.FindHeadland(new Rect(3900f, 1180f, 350f, 260f)), new Vector2(16f, 16f), false);
            Add("Lighthouse North West", Generator.FindHeadland(new Rect(450f, 1850f, 650f, 700f)), new Vector2(16f, 16f), false);

            // The northern half of the golf land is a tourist park round a lake (Owner, D-152).
            Add(k_Park, new Vector3(1510f, Average(new Vector2(1510f, 1660f), ParkPlan.k_Size * 0.4f), 1660f), ParkPlan.k_Size, true);

            AddMountainPlaces();

            foreach (Location l in Locations)
                Map.Flatten(l.Pad, l.Position.y - 0.05f, Mathf.Clamp(Mathf.Max(l.Size.x, l.Size.y) * 0.4f, 10f, 45f));

            // Rivers keep away from every pad.
            var keepDry = new List<Rect>();
            foreach (Location l in Locations) keepDry.Add(Grow(l.Pad, 80f));
            Rivers = RiverPlanner.Plan(Map, k_RiverCount, q => SnowMountain.Reach(q.x, q.y) > 0.02f || keepDry.Exists(r => r.Contains(q)));
            int fallRiver = RiverPlanner.CutFalls(Rivers, p => !DistrictMap.InCityCore(p.x, p.z) && !TryGetPad(p.x, p.z, 45f, out _), Falls, out int foot);
            foreach (River river in Rivers) RiverPlanner.Carve(Map, river, WetMask);
            if (fallRiver >= 0) AddFallsView(Rivers[fallRiver], foot);

            // Road network: a minimum spanning tree over the road locations, nearest pairs first.
            var connected = new List<Location> { Find(k_Mansion) };
            var waiting = Locations.FindAll(l => l.OnRoads && l.Name != k_Mansion);
            while (waiting.Count > 0)
            {
                float best = float.MaxValue;
                int bi = 0, bj = 0;
                for (int i = 0; i < connected.Count; i++)
                for (int j = 0; j < waiting.Count; j++)
                {
                    float d = Vector2.Distance(Flat(connected[i].Position), Flat(waiting[j].Position));
                    if (d < best) { best = d; bi = i; bj = j; }
                }
                AddRoad(Gate(connected[bi], waiting[bj].Position), Gate(waiting[bj], connected[bi].Position));
                connected.Add(waiting[bj]);
                waiting.RemoveAt(bj);
            }

            AddTrail();

            // The island city's street grids (D-146), after the roads and before the pads are levelled again.
            CityPlanner.PlanStreets(this);
            GolfPlan.Level(Map);

            // Keep every pad exactly level after roads blend near it.
            foreach (Location l in Locations) Map.Flatten(l.Pad, l.Position.y - 0.05f, 0.01f);
            ParkPlan.Dig(this);
        }

        /// <summary>
        /// A cabin on a shelf on the mountain's side that cars can reach, and a lookout on the summit (D-154).
        /// The shelf is the levellest spot of its height, near the cities' side.
        /// </summary>
        void AddMountainPlaces()
        {
            var size = new Vector2(30f, 26f);
            float best = float.MaxValue;
            Vector3 spot = default;
            Rect area = SnowMountain.k_Area;
            for (float z = area.yMin + 40f; z < area.yMax - 40f; z += 8f)
            for (float x = area.xMin + 40f; x < area.xMax - 40f; x += 8f)
            {
                float h = Map.Sample(x, z);
                if (h < 48f || h > 100f || SnowMountain.Cold(x, h, z) < 0.8f) continue;
                float lo = float.MaxValue, hi = float.MinValue, sum = 0f;
                for (int k = 0; k < 25; k++)
                {
                    float s = Map.Sample(x + (k % 5 - 2) * size.x * 0.27f, z + (k / 5 - 2) * size.y * 0.27f);
                    lo = Mathf.Min(lo, s); hi = Mathf.Max(hi, s); sum += s;
                }
                float score = hi - lo + Mathf.Max(0f, 900f - z) * 0.01f + Mathf.Abs(h - 72f) * 0.06f;
                if (score < best) { best = score; spot = new Vector3(x, sum / 25f, z); }
            }
            if (best == float.MaxValue) return;
            Add(k_Cabin, spot, size, true);
            Vector3 top = Generator.FindPeak(new Rect(SnowMountain.k_Peak.x - 120f, SnowMountain.k_Peak.y - 120f, 240f, 240f));
            Add(k_SummitView, top + Vector3.down * 1.2f, new Vector2(9f, 9f), false);
        }

        /// <summary>The footpath: short switchbacks on a 6 m grid, cut 1.3 m wide into the slope.</summary>
        void AddTrail()
        {
            int cabin = Locations.FindIndex(l => l.Name == k_Cabin), summit = Locations.FindIndex(l => l.Name == k_SummitView);
            if (cabin < 0 || summit < 0) return;
            List<Vector3> path = RoadPlanner.Plan(Map, WetMask, Gate(Locations[cabin], Locations[summit].Position), Gate(Locations[summit], Locations[cabin].Position), 3, 26f, 900f, 0.85f);
            if (path == null) return;
            RoadPlanner.Flatten(Map, path, TrailMask, 1.3f, 3.2f);
            Trail.AddRange(path);
        }

        /// <summary>Mean height of the land in a box about a point.</summary>
        float Average(Vector2 centre, Vector2 half)
        {
            float sum = 0f;
            int n = 0;
            for (float z = -1f; z <= 1.01f; z += 0.25f)
            for (float x = -1f; x <= 1.01f; x += 0.25f) { sum += Map.Sample(centre.x + x * half.x, centre.y + z * half.y); n++; }
            return sum / n;
        }

        /// <summary>
        /// A small viewing terrace on the levellest bank downstream of the plunge pool, joined to the roads (D-152).
        /// </summary>
        void AddFallsView(River river, int foot)
        {
            var size = new Vector2(22f, 22f);
            float best = float.MaxValue;
            Vector3 spot = default;
            for (int i = foot; i < Mathf.Min(foot + 30, river.Path.Count - 1); i++)
            {
                Vector3 p = river.Path[i], across = Vector3.Cross(Vector3.up, river.Path[i + 1] - river.Path[i - 1]).normalized;
                for (float side = -1f; side <= 1f; side += 2f)
                for (float reach = 0f; reach <= 16f; reach += 4f)
                {
                    Vector3 c = p + across * side * (river.Widths[i] * 0.5f + size.x * 0.72f + 7f + reach);
                    float lo = float.MaxValue, hi = float.MinValue, wet = 0f;
                    for (int k = 0; k < 9; k++)
                    {
                        float x = c.x + (k % 3 - 1) * size.x * 0.5f, z = c.z + (k / 3 - 1) * size.y * 0.5f, h = Map.Sample(x, z);
                        lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); wet = Mathf.Max(wet, WetMask.Sample(x, z));
                    }
                    float height = (lo + hi) * 0.5f;
                    if (wet > 0.05f || height < p.y + 0.8f) continue;
                    float score = (hi - lo) * 2f + (height - p.y) + (i - foot) * 0.8f;
                    if (score < best) { best = score; spot = new Vector3(c.x, height, c.z); }
                }
            }
            if (best == float.MaxValue) return;
            Add(k_Falls, spot, size, true);
            Map.Flatten(Locations[Locations.Count - 1].Pad, spot.y - 0.05f, 7f);
        }

        float[] m_SeaDistance;
        const float k_SeaStep = 20f;

        /// <summary>Distance to open sea in metres (chamfer distance on a 20 m grid, built on first use).</summary>
        public float SeaDistance(float x, float z)
        {
            int w = Mathf.CeilToInt(WorldGrid.k_SizeX / k_SeaStep), h = Mathf.CeilToInt(WorldGrid.k_SizeZ / k_SeaStep);
            if (m_SeaDistance == null)
            {
                var d = new float[w * h];
                for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                    d[j * w + i] = Map.Sample((i + 0.5f) * k_SeaStep, (j + 0.5f) * k_SeaStep) < 0f ? 0f : float.MaxValue;
                const float diag = 1.41421f;
                for (int pass = 0; pass < 2; pass++)
                for (int jj = 0; jj < h; jj++)
                for (int ii = 0; ii < w; ii++)
                {
                    int i = pass == 0 ? ii : w - 1 - ii, j = pass == 0 ? jj : h - 1 - jj, s = pass == 0 ? -1 : 1;
                    float best = d[j * w + i];
                    if (best == 0f) continue;
                    void Try(int a, int b, float cost)
                    {
                        if (a >= 0 && b >= 0 && a < w && b < h && d[b * w + a] + cost < best) best = d[b * w + a] + cost;
                    }
                    Try(i + s, j, 1f); Try(i, j + s, 1f); Try(i + s, j + s, diag); Try(i - s, j + s, diag);
                    d[j * w + i] = best;
                }
                m_SeaDistance = d;
            }
            int ci = Mathf.Clamp((int)(x / k_SeaStep), 0, w - 1), cj = Mathf.Clamp((int)(z / k_SeaStep), 0, h - 1);
            return m_SeaDistance[cj * w + ci] * k_SeaStep;
        }

        /// <summary>District of a world point (land only is meaningful).</summary>
        public District DistrictAt(float x, float z) => DistrictMap.Classify(x, z, SeaDistance(x, z));

        /// <summary>The location whose pad (grown by margin metres) contains the point, if any.</summary>
        public bool TryGetPad(float x, float z, float margin, out Location location)
        {
            foreach (Location l in Locations)
            {
                Rect pad = Grow(l.Pad, margin);
                if (pad.Contains(new Vector2(x, z))) { location = l; return true; }
            }
            location = default;
            return false;
        }

        /// <summary>Streets, building lots and metro of the island city (D-146).</summary>
        public readonly CityPlan City = new CityPlan();

        /// <summary>Places of the Owner's list (D-145), set by the world builder before tiles are scattered.</summary>
        public List<PlacedEntry> Places { get; private set; } = new List<PlacedEntry>();
        Dictionary<int, List<int>> m_PlaceCells;
        const float k_PlaceCell = 50f;

        readonly List<(Vector3 position, float yaw, Vector2 size)> m_Footprints = new List<(Vector3, float, Vector2)>();

        /// <summary>Stores the places and indexes their footprints so trees and grass keep off them.</summary>
        public void SetPlaces(List<PlacedEntry> places)
        {
            Places = places;
            foreach (PlacedEntry p in places)
                if (p.Entry.Type != Archetype.Interior && p.Entry.Type != Archetype.Natural && p.Entry.Type != Archetype.Route)
                {
                    AddFootprint(p.Position, p.Yaw, p.Footprint);
                    if (p.Entry.Type != Archetype.Waterfront) AddFront(p.Position, p.Yaw, p.Footprint);
                }
        }

        /// <summary>Plans the city's lots and metro after the places, and indexes the lots.</summary>
        public void PlanCity()
        {
            CityPlanner.PlanLots(this);
            foreach (CityLot lot in City.Lots)
            {
                AddFootprint(lot.Position + Quaternion.Euler(0f, lot.Yaw, 0f) * Vector3.back * 2f, lot.Yaw, lot.Size + new Vector2(0.4f, 4.6f)); // with the forecourt; grass grows up to the back wall
                AddFront(lot.Position, lot.Yaw, lot.Size);
                if (lot.Kind == LotKind.Playground) AddSoil(lot);
            }
            m_StreetPlants = null;
            CityPlanner.PlanMetro(this);
            Fence = FencePlanner.Plan(this);
        }

        List<ScatterPlanner.StreetPlant> m_StreetPlants;

        /// <summary>Every tree pit and bush planter along the streets (after PlanCity, so doors stay clear; D-152).</summary>
        public List<ScatterPlanner.StreetPlant> StreetPlants
        {
            get
            {
                if (m_StreetPlants != null) return m_StreetPlants;
                m_StreetPlants = new List<ScatterPlanner.StreetPlant>();
                for (int i = 0; i < City.Streets.Count; i++) m_StreetPlants.AddRange(ScatterPlanner.Along(this, i));
                return m_StreetPlants;
            }
        }

        /// <summary>The fence between the cities and the jungle, set by PlanCity (D-152).</summary>
        public FencePlan Fence { get; private set; } = new FencePlan();

        readonly Dictionary<int, List<(Vector3 position, float yaw, Vector2 size)>> m_Soil = new Dictionary<int, List<(Vector3, float, Vector2)>>();
        readonly Dictionary<int, List<(Vector3 position, float yaw, float front)>> m_Fronts = new Dictionary<int, List<(Vector3, float, float)>>();
        const float k_FrontReach = 18f; // from the wall across the forecourt and the sidewalk

        void AddSoil(CityLot lot)
        {
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int key = (Mathf.FloorToInt(lot.Position.z / k_PlaceCell) + dz) * 1000 + Mathf.FloorToInt(lot.Position.x / k_PlaceCell) + dx;
                if (!m_Soil.TryGetValue(key, out var list)) m_Soil[key] = list = new List<(Vector3, float, Vector2)>();
                list.Add((lot.Position, lot.Yaw, lot.Size));
            }
        }

        /// <summary>Remembers the way out of a front door, so nothing is planted or put up in it.</summary>
        void AddFront(Vector3 position, float yaw, Vector2 size)
        {
            Vector3 mid = position + Quaternion.Euler(0f, yaw, 0f) * new Vector3(1f, 0f, -size.y * 0.5f - k_FrontReach * 0.5f);
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int key = (Mathf.FloorToInt(mid.z / k_PlaceCell) + dz) * 1000 + Mathf.FloorToInt(mid.x / k_PlaceCell) + dx;
                if (!m_Fronts.TryGetValue(key, out var list)) m_Fronts[key] = list = new List<(Vector3, float, float)>();
                list.Add((position, yaw, size.y * 0.5f));
            }
        }

        /// <summary>True in the way out of a building's front door or an open lot's entrance (D-152).</summary>
        public bool InFront(float x, float z)
        {
            if (!m_Fronts.TryGetValue(Mathf.FloorToInt(z / k_PlaceCell) * 1000 + Mathf.FloorToInt(x / k_PlaceCell), out var list)) return false;
            foreach ((Vector3 position, float yaw, float front) in list)
            {
                Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * new Vector3(x - position.x, 0f, z - position.z);
                if (local.x > -3f && local.x < 4.8f && -local.z > front - 1f && -local.z < front + k_FrontReach) return true; // doors stand at 0 to 1.8 m
            }
            return false;
        }

        /// <summary>1 on the open ground between the buildings of the cities, which is grassland (Owner, D-155); 0 in the jungle, on beaches and on playground soil.</summary>
        public float CityLand(float x, float z, float height)
        {
            float city = Mathf.InverseLerp(-DistrictMap.k_FenceOut - 1.5f, -DistrictMap.k_FenceOut + 1.5f, DistrictMap.CityDepth(x, z));
            if (city <= 0f || !CityPlanner.IsStreetDistrict(DistrictAt(x, z))) return 0f;
            city *= Mathf.InverseLerp(2.6f, 3.6f, height);
            return city <= 0f || OnSoil(x, z) ? 0f : city;
        }

        /// <summary>
        /// 0..1 how far the turf is worn to bare earth (D-155): a few broad tracks, small scuffs, and the ways people walk
        /// out of doors. Ground colour and grass both read it, so grass thins where the soil shows.
        /// </summary>
        public float Worn(float x, float z)
        {
            float broad = Mathf.PerlinNoise(x * 0.021f + 31.7f, z * 0.021f + 11.3f), small = Mathf.PerlinNoise(x * 0.16f + 7.1f, z * 0.16f + 3.9f);
            float ragged = (Mathf.PerlinNoise(x * 0.6f + 2.7f, z * 0.6f + 8.1f) - 0.5f) * 0.12f;
            float track = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.008f, 0.035f, Mathf.Abs(broad - 0.5f) + ragged * 0.15f)); // thin winding lines
            float scuff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.74f, 0.88f, small + ragged));
            float way = InFront(x, z) ? 0.55f + small * 0.4f : 0f;
            return Mathf.Clamp01(Mathf.Max(way, Mathf.Max(track * Mathf.InverseLerp(0.35f, 0.6f, small) * 0.75f, scuff * 0.85f)));
        }

        /// <summary>True on a playground, the only bare ground in the cities.</summary>
        public bool OnSoil(float x, float z)
        {
            if (!m_Soil.TryGetValue(Mathf.FloorToInt(z / k_PlaceCell) * 1000 + Mathf.FloorToInt(x / k_PlaceCell), out var list)) return false;
            foreach ((Vector3 position, float yaw, Vector2 size) in list)
            {
                Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * new Vector3(x - position.x, 0f, z - position.z);
                if (Mathf.Abs(local.x) < size.x * 0.5f && Mathf.Abs(local.z) < size.y * 0.5f) return true;
            }
            return false;
        }

        void AddFootprint(Vector3 position, float yaw, Vector2 size)
        {
            m_PlaceCells ??= new Dictionary<int, List<int>>();
            m_Footprints.Add((position, yaw, size));
            int index = m_Footprints.Count - 1;
            float r = size.magnitude * 0.5f + 8f;
            int x0 = Mathf.FloorToInt((position.x - r) / k_PlaceCell), x1 = Mathf.FloorToInt((position.x + r) / k_PlaceCell);
            int z0 = Mathf.FloorToInt((position.z - r) / k_PlaceCell), z1 = Mathf.FloorToInt((position.z + r) / k_PlaceCell);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int key = z * 1000 + x;
                if (!m_PlaceCells.TryGetValue(key, out List<int> list)) m_PlaceCells[key] = list = new List<int>();
                list.Add(index);
            }
        }

        /// <summary>True when the point is on a place's or lot's footprint grown by margin metres (margin at most 8).</summary>
        public bool InPlace(float x, float z, float margin)
        {
            if (m_PlaceCells == null) return false;
            if (!m_PlaceCells.TryGetValue(Mathf.FloorToInt(z / k_PlaceCell) * 1000 + Mathf.FloorToInt(x / k_PlaceCell), out List<int> list)) return false;
            foreach (int i in list)
            {
                (Vector3 position, float yaw, Vector2 size) = m_Footprints[i];
                Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * new Vector3(x - position.x, 0f, z - position.z);
                if (Mathf.Abs(local.x) <= size.x * 0.5f + margin && Mathf.Abs(local.z) <= size.y * 0.5f + margin) return true;
            }
            return false;
        }

        /// <summary>The location with this name (throws if it does not exist).</summary>
        public Location Find(string name) => Locations.Find(l => l.Name == name);

        void Add(string name, Vector3 position, Vector2 size, bool onRoads)
        {
            position.y = Mathf.Max(position.y, 1.5f);
            Locations.Add(new Location { Name = name, Position = position, Size = size, OnRoads = onRoads });
        }

        bool TooClose(Vector2 p, float distance) => Locations.Exists(l => Vector2.Distance(Flat(l.Position), p) < distance);

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        static Rect Grow(Rect r, float by) => new Rect(r.xMin - by, r.yMin - by, r.width + 2f * by, r.height + 2f * by);

        /// <summary>The point on the pad edge facing a target: roads start at the pad, never cross the buildings.</summary>
        static Vector3 Gate(Location l, Vector3 toward)
        {
            Rect pad = l.Pad;
            Vector2 c = pad.center, d = (Flat(toward) - c).normalized;
            float tx = Mathf.Abs(d.x) > 1e-4f ? pad.width * 0.5f / Mathf.Abs(d.x) : float.MaxValue;
            float tz = Mathf.Abs(d.y) > 1e-4f ? pad.height * 0.5f / Mathf.Abs(d.y) : float.MaxValue;
            Vector2 edge = c + d * (Mathf.Min(tx, tz) + 4f);
            return new Vector3(edge.x, 0f, edge.y);
        }

        void AddRoad(Vector3 from, Vector3 to)
        {
            List<Vector3> road = RoadPlanner.Plan(Map, WetMask, from, to);
            if (road == null) return;
            RoadPlanner.Flatten(Map, road, RoadMask);
            Roads.Add(road);
        }

        /// <summary>Total road length in metres.</summary>
        public float RoadLength()
        {
            float length = 0f;
            foreach (List<Vector3> road in Roads) length += Geometry.Length(road);
            return length;
        }
    }
}
