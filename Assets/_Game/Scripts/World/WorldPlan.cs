using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Everything the world generator decides from one seed, in order: heights, the mansion pad, rivers, roads
    /// and their masks (Bible 7.5). Shared by the world builder, the preview map and tests so they always agree.
    /// </summary>
    public class WorldPlan
    {
        public readonly IslandGenerator Generator;
        public readonly IslandMap Map;
        public readonly Vector3 MansionSite;
        public readonly Rect Pad;
        public readonly List<River> Rivers;
        public readonly List<List<Vector3>> Roads = new List<List<Vector3>>();
        /// <summary>Road ends away from the mansion: future POI pads (B-018).</summary>
        public readonly List<Vector3> Destinations = new List<Vector3>();
        public readonly FeatureMask RoadMask;
        public readonly FeatureMask WetMask;

        public const int k_RiverCount = 3;

        /// <summary>Destination search boxes: island centre, east (desert edge), north coast.</summary>
        static readonly Rect[] k_DestinationAreas =
        {
            new Rect(1750f, 1050f, 500f, 450f),
            new Rect(3150f, 1250f, 450f, 550f),
            new Rect(1450f, 2050f, 600f, 450f),
        };

        public WorldPlan(int seed, int samplesPerTile)
        {
            Generator = new IslandGenerator(seed);

            // Mansion: flattest spot near the south west coast (Bible 7.3 start area).
            MansionSite = Generator.FindSite(new Rect(450f, 350f, 1100f, 850f), 8f, 30f);
            Map = new IslandMap(Generator, samplesPerTile);
            Pad = new Rect(MansionSite.x - 50f, MansionSite.z - 45f, 100f, 90f);
            Map.Flatten(Pad, MansionSite.y - 0.05f, 45f);

            RoadMask = new FeatureMask(Map);
            WetMask = new FeatureMask(Map);

            foreach (Rect area in k_DestinationAreas)
                Destinations.Add(Generator.FindSite(area, 6f, 70f));

            // Rivers keep away from the mansion and the road ends.
            var keepDry = new List<Rect> { new Rect(Pad.xMin - 80f, Pad.yMin - 80f, Pad.width + 160f, Pad.height + 160f) };
            foreach (Vector3 d in Destinations) keepDry.Add(new Rect(d.x - 90f, d.z - 90f, 180f, 180f));
            Rivers = RiverPlanner.Plan(Map, k_RiverCount, p => keepDry.Exists(r => r.Contains(p)));
            foreach (River river in Rivers) RiverPlanner.Carve(Map, river, WetMask);
            // Mansion to the centre, the centre on to the east and the north.
            Vector3 gate = new Vector3(Mathf.Clamp(Destinations[0].x, Pad.xMin, Pad.xMax), 0f, Pad.yMax);
            AddRoad(gate, Destinations[0]);
            AddRoad(Destinations[0], Destinations[1]);
            AddRoad(Destinations[0], Destinations[2]);

            // Keep the house floor exactly level after the road blends near it.
            Map.Flatten(Pad, MansionSite.y - 0.05f, 0.01f);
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
