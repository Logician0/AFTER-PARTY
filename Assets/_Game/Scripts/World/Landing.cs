using UnityEngine;

namespace Game.World
{
    /// <summary>Finds a place to stand near a point of the map: open sky above, solid flat ground below, dry and with room for a person.</summary>
    public static class Landing
    {
        const float k_Sky = 600f, k_Reach = 90f;
        const float k_Radius = 0.35f, k_Height = 1.8f;
        const float k_View = 3f, k_ViewReach = 48f; // first choice: nothing within 3 m, so that nobody arrives facing a wall

        /// <summary>The nearest good place to a point (world x, z). Returns false when there is none; then it is the top of whatever stands there.</summary>
        public static bool Find(Vector2 centre, out Vector3 place)
        {
            if (Search(centre, k_ViewReach, k_View, out place) || Search(centre, k_Reach, 0f, out place)) return true;
            place = Physics.Raycast(new Vector3(centre.x, k_Sky, centre.y), Vector3.down, out RaycastHit top, k_Sky * 2f, ~0, QueryTriggerInteraction.Ignore)
                ? top.point : new Vector3(centre.x, Mathf.Max(WorldGrid.k_SeaLevel, Ground(centre) ?? 0f), centre.y);
            return false;
        }

        // Rings round the point, the nearest first.
        static bool Search(Vector2 centre, float reach, float free, out Vector3 place)
        {
            for (float r = 0f; r <= reach; r += r < 24f ? 3f : 6f)
            {
                int around = Mathf.Max(1, Mathf.CeilToInt(r * Mathf.PI * 2f / 5f));
                for (int i = 0; i < around; i++)
                {
                    float a = i * Mathf.PI * 2f / around;
                    if (Fits(centre + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r, free, out place)) return true;
                }
            }
            place = default;
            return false;
        }

        static bool Fits(Vector2 at, float free, out Vector3 place)
        {
            place = default;
            if (!Physics.Raycast(new Vector3(at.x, k_Sky, at.y), Vector3.down, out RaycastHit hit, k_Sky * 2f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < 0.8f || hit.point.y < WorldGrid.k_SeaLevel + 0.4f) return false;
            if (Ground(at) is { } ground && hit.point.y - ground > 0.7f) return false; // a roof, a car, a tree
            Vector3 foot = hit.point + Vector3.up * 0.2f;
            if (Physics.CheckCapsule(foot + Vector3.up * k_Radius, foot + Vector3.up * (k_Height - k_Radius), k_Radius, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (free > 0f && Physics.CheckSphere(foot + Vector3.up * (free + 0.3f), free, ~0, QueryTriggerInteraction.Ignore)) return false;
            place = hit.point;
            return true;
        }

        /// <summary>Height of the land itself, or null where no land is loaded.</summary>
        public static float? Ground(Vector2 at)
        {
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                Vector3 o = terrain.transform.position, size = terrain.terrainData.size;
                if (at.x >= o.x && at.y >= o.z && at.x <= o.x + size.x && at.y <= o.z + size.z)
                    return terrain.SampleHeight(new Vector3(at.x, 0f, at.y)) + o.y;
            }
            return null;
        }
    }
}
