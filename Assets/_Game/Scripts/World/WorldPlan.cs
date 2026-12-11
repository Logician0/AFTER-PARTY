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
            Add("Lighthouse South East", Generator.FindHeadland(new Rect(3200f, 380f, 750f, 520f)), new Vector2(16f, 16f), false);
            Add("Lighthouse North West", Generator.FindHeadland(new Rect(450f, 1850f, 650f, 700f)), new Vector2(16f, 16f), false);

            foreach (Location l in Locations)
                Map.Flatten(l.Pad, l.Position.y - 0.05f, Mathf.Clamp(Mathf.Max(l.Size.x, l.Size.y) * 0.4f, 10f, 45f));

            // Rivers keep away from every pad.
            var keepDry = new List<Rect>();
            foreach (Location l in Locations) keepDry.Add(Grow(l.Pad, 80f));
            Rivers = RiverPlanner.Plan(Map, k_RiverCount, q => keepDry.Exists(r => r.Contains(q)));
            foreach (River river in Rivers) RiverPlanner.Carve(Map, river, WetMask);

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

            // The island city's street grids (D-146), after the roads and before the pads are levelled again.
            CityPlanner.PlanStreets(this);

            // Keep every pad exactly level after roads blend near it.
            foreach (Location l in Locations) Map.Flatten(l.Pad, l.Position.y - 0.05f, 0.01f);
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
                    AddFootprint(p.Position, p.Yaw, p.Footprint);
        }

        /// <summary>Plans the city's lots and metro after the places, and indexes the lots.</summary>
        public void PlanCity()
        {
            CityPlanner.PlanLots(this);
            foreach (CityLot lot in City.Lots) AddFootprint(lot.Position, lot.Yaw, lot.Size + new Vector2(0f, 8f)); // terraces and pools
            CityPlanner.PlanMetro(this);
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
