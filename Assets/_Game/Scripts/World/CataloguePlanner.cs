using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>Where one place from the Owner's list stands on the island.</summary>
    public struct PlacedEntry
    {
        public CatalogueEntry Entry;
        public Vector3 Position;   // ground point of the footprint centre; y is the floor height (highest corner)
        public float Drop;         // floor height minus the lowest corner (plinth depth)
        public float Yaw;
        public Vector2 Footprint;
        public int Parent;         // interiors: index of the building that holds them, else -1
        public bool InOwnDistrict;
    }

    /// <summary>
    /// Places every entry of the Owner's location list (docs/ISLAND_LOCATIONS.md) in its district (D-145):
    /// buildings, yards and structures on free, fairly level land off roads, rivers and existing pads; waterfront
    /// pieces at the shore facing the sea; terrain features and routes get a marker; interiors go into a building
    /// of their district. Deterministic for a plan and a list, so the builder, map and tests agree.
    /// </summary>
    public static class CataloguePlanner
    {
        const float k_Grid = 20f;

        public static Vector2 Footprint(Archetype type) => type switch
        {
            Archetype.Villa => new Vector2(16f, 26f),   // house 12 m deep plus pool terrace
            Archetype.Shop => new Vector2(14f, 10f),
            Archetype.Kiosk => new Vector2(4f, 3f),
            Archetype.Pavilion => new Vector2(8f, 8f),
            Archetype.Hut => new Vector2(6f, 5f),
            Archetype.Tower => new Vector2(14f, 14f),
            Archetype.Hall => new Vector2(36f, 40f),    // hall 24 m deep plus entrance and lamps
            Archetype.Industrial => new Vector2(30f, 20f),
            Archetype.Yard => new Vector2(30f, 20f),
            Archetype.Pool => new Vector2(16f, 9f),
            Archetype.Waterfront => new Vector2(4f, 28f),
            Archetype.Helipad => new Vector2(28f, 28f),
            _ => new Vector2(2f, 2f), // Natural and Route markers
        };

        /// <summary>District of a catalogue heading ("Coastal Roads &amp; Cliffs" and the like).</summary>
        public static bool TryDistrict(string heading, out District district)
        {
            string h = heading.Replace("&", "and").Trim();
            foreach (District d in System.Enum.GetValues(typeof(District)))
                if (string.Equals(DistrictMap.DisplayName(d), h, System.StringComparison.OrdinalIgnoreCase)) { district = d; return true; }
            district = default;
            return false;
        }

        static bool Holds(Archetype t) => t == Archetype.Hall || t == Archetype.Shop || t == Archetype.Villa || t == Archetype.Tower || t == Archetype.Industrial;

        public static List<PlacedEntry> Place(WorldPlan plan, IList<CatalogueEntry> entries)
        {
            // Free candidate points, grouped by district, in a stable shuffled order.
            var keepOut = new List<Rect>();
            foreach (Location l in plan.Locations)
            {
                float grow = l.Name == WorldPlan.k_Mansion ? 110f : 15f;
                Rect r = l.Pad;
                keepOut.Add(new Rect(r.x - grow, r.y - grow, r.width + 2f * grow, r.height + 2f * grow));
            }
            var candidates = new Dictionary<District, List<Vector2>>();
            foreach (District d in System.Enum.GetValues(typeof(District))) candidates[d] = new List<Vector2>();
            for (float z = k_Grid; z < WorldGrid.k_SizeZ - k_Grid; z += k_Grid)
            for (float x = k_Grid; x < WorldGrid.k_SizeX - k_Grid; x += k_Grid)
            {
                if (plan.Map.Sample(x, z) < 1.5f || plan.WetMask.Sample(x, z) > 0.1f) continue;
                var p = new Vector2(x, z);
                if (keepOut.Exists(r => r.Contains(p)) || GolfPlan.FromFairway(x, z) < 12f || SnowMountain.Reach(x, z) > 0.02f) continue; // the mountain stays wild (D-154)
                candidates[plan.DistrictAt(x, z)].Add(p);
            }
            foreach (List<Vector2> list in candidates.Values)
                list.Sort((a, b) => Hash(a).CompareTo(Hash(b)));

            var placed = new List<PlacedEntry>();
            var discs = new List<(Vector2 centre, float radius)>();
            var interiors = new List<int>();
            foreach (CatalogueEntry e in entries)
            {
                if (!TryDistrict(e.District, out District district)) continue;
                if (e.Type == Archetype.Interior)
                {
                    interiors.Add(placed.Count);
                    placed.Add(new PlacedEntry { Entry = e, Parent = -1, InOwnDistrict = true });
                    continue;
                }
                if (AtTheFalls(plan, e, out PlacedEntry pinned))
                {
                    pinned.InOwnDistrict = plan.DistrictAt(pinned.Position.x, pinned.Position.z) == district;
                    placed.Add(pinned);
                    continue;
                }
                Vector2 size = Footprint(e.Type);
                float radius = size.magnitude * 0.5f;
                PlacedEntry? spot = null;
                for (int pass = 0; pass < 3 && spot == null; pass++)
                {
                    IEnumerable<District> where = pass < 2 ? new[] { district } : (IEnumerable<District>)candidates.Keys;
                    foreach (District d in where)
                    {
                        spot = Find(plan, candidates[d], discs, e.Type, size, radius, strict: pass == 0);
                        if (spot != null) break;
                    }
                }
                if (spot == null) continue; // the test reports any entry that found no ground
                PlacedEntry s = spot.Value;
                s.Entry = e;
                s.Parent = -1;
                s.InOwnDistrict = plan.DistrictAt(s.Position.x, s.Position.z) == district;
                discs.Add((new Vector2(s.Position.x, s.Position.z), radius));
                placed.Add(s);
            }

            // Interiors: into a building of their district, spread round robin.
            foreach (int i in interiors)
            {
                PlacedEntry e = placed[i];
                TryDistrict(e.Entry.District, out District district);
                var hosts = new List<int>();
                for (int k = 0; k < placed.Count; k++)
                    if (Holds(placed[k].Entry.Type) && TryDistrict(placed[k].Entry.District, out District d) && d == district) hosts.Add(k);
                if (hosts.Count == 0) continue;
                int host = hosts[(int)(Hash(new Vector2(i, i * 7)) % (uint)hosts.Count)];
                e.Parent = host;
                e.Position = placed[host].Position;
                placed[i] = e;
            }
            return placed;
        }

        /// <summary>The listed waterfall sights belong to the island's real waterfall: signposts along its viewing terrace (D-152).</summary>
        static bool AtTheFalls(WorldPlan plan, CatalogueEntry e, out PlacedEntry placed)
        {
            placed = default;
            int view = plan.Locations.FindIndex(l => l.Name == WorldPlan.k_Falls);
            int post = System.Array.IndexOf(new[] { "ENV_064", "SITE_212", "SITE_213", "SITE_236" }, e.Id);
            if (view < 0 || post < 0) return false;
            Location terrace = plan.Locations[view];
            e.Type = Archetype.Natural;
            placed = new PlacedEntry { Entry = e, Parent = -1, Position = terrace.Position + new Vector3(-7.5f + post * 5f, 0f, terrace.Size.y * 0.5f - 1.2f), Yaw = 0f, Footprint = Footprint(Archetype.Natural) };
            return true;
        }

        static PlacedEntry? Find(WorldPlan plan, List<Vector2> points, List<(Vector2 centre, float radius)> discs, Archetype type,
            Vector2 size, float radius, bool strict)
        {
            bool marker = type == Archetype.Natural || type == Archetype.Route;
            foreach (Vector2 p in points)
            {
                if (type == Archetype.Waterfront && plan.SeaDistance(p.x, p.y) > (strict ? 40f : 80f)) continue;
                bool clear = true;
                foreach ((Vector2 c, float r) in discs)
                    if ((c - p).sqrMagnitude < (r + radius + 6f) * (r + radius + 6f)) { clear = false; break; }
                if (!clear) continue;

                float yaw = Yaw(plan, p, type);
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                float hi = float.MinValue, lo = float.MaxValue;
                bool onRoad = false;
                for (int cx = -1; cx <= 1; cx++)
                for (int cz = -1; cz <= 1; cz++)
                {
                    Vector3 o = q * new Vector3(cx * size.x * 0.5f, 0f, cz * size.y * 0.5f);
                    float h = plan.Map.Sample(p.x + o.x, p.y + o.z);
                    hi = Mathf.Max(hi, h);
                    lo = Mathf.Min(lo, h);
                    if (!marker && plan.RoadMask.Sample(p.x + o.x, p.y + o.z) > 0.2f) onRoad = true;
                }
                if (onRoad) continue;
                if (type != Archetype.Waterfront && lo < 1f) continue;
                float limit = marker ? 99f : (strict ? 1.5f : 4f) + radius * (strict ? 0.08f : 0.2f);
                if (type != Archetype.Waterfront && hi - lo > limit) continue;
                float floor = type == Archetype.Waterfront ? Mathf.Max(plan.Map.Sample(p.x, p.y), 0.8f) : hi;
                return new PlacedEntry { Position = new Vector3(p.x, floor, p.y), Drop = Mathf.Max(0f, floor - lo), Yaw = yaw, Footprint = size };
            }
            return null;
        }

        /// <summary>Waterfront faces the sea; buildings face the nearest road; others a stable quarter turn.</summary>
        static float Yaw(WorldPlan plan, Vector2 p, Archetype type)
        {
            float best = float.MinValue, yaw = (Hash(p) % 4u) * 90f;
            for (int k = 0; k < 8; k++)
            {
                float a = k * 45f;
                Vector2 dir = new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad));
                float score = type == Archetype.Waterfront
                    ? -plan.SeaDistance(p.x + dir.x * 40f, p.y + dir.y * 40f)
                    : plan.RoadMask.Sample(p.x + dir.x * 25f, p.y + dir.y * 25f) + plan.RoadMask.Sample(p.x + dir.x * 45f, p.y + dir.y * 45f);
                if (score > best + 1e-4f) { best = score; yaw = a; }
            }
            if (type != Archetype.Waterfront && best <= 1e-4f) yaw = (Hash(p) % 4u) * 90f;
            return yaw;
        }

        static uint Hash(Vector2 p)
        {
            uint h = (uint)(int)p.x * 73856093u ^ (uint)(int)p.y * 19349663u ^ 0x9E3779B9u;
            h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
            return h;
        }
    }
}
