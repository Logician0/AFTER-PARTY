using System.Collections.Generic;
using Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools.World
{
    public static partial class WorldScreenshots
    {
        /// <summary>The snow mountain, jungle fence, waterfall, Monument Park and golf resort (D-152, D-154).</summary>
        [MenuItem("Game/World/Capture Mountain and Park Screenshots")]
        public static void CaptureMountain()
        {
            EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            var plan = new WorldPlan(WorldBuilder.k_Seed, WorldBuilder.k_HeightSamplesPerTile);
            LocationBuilder.PlanCatalogue(plan);
            plan.PlanCity();
            Vector3 cabin = plan.Find(WorldPlan.k_Cabin).Position, top = plan.Find(WorldPlan.k_SummitView).Position;
            Vector3 Ground(float x, float z, float up) => new Vector3(x, Mathf.Max(0f, plan.Map.Sample(x, z)) + up, z);
            void Look(string name, Vector3 eye, Vector3 at, float fov, bool snowfall = false)
            {
                if (snowfall) Snowfall(eye);
                Shot(name, eye, Quaternion.LookRotation(at - eye), fov);
                if (snowfall) StopSnow();
            }

            // From far off first: only the tiles near the camera are loaded, as in the game.
            Vector3 city = Ground(3300f, 760f, 26f);
            LoadAround(city);
            Look("snow_from_the_city", city, top + Vector3.down * 110f, 55f);
            LoadAround(top);
            LoadAround(cabin);
            Look("snow_mountain_aerial", new Vector3(3250f, 330f, 60f), top + Vector3.down * 130f, 50f);
            Look("snow_mountain_from_the_sea", new Vector3(4560f, 25f, 420f), top + Vector3.down * 120f, 50f);
            Look("snow_summit_view", top + new Vector3(-7f, 4f, -8f), top + new Vector3(0f, 0.8f, 0f), 65f);
            Look("snow_cabin", cabin + new Vector3(17f, 5f, 15f), cabin + Vector3.up * 1.6f, 60f, true);

            int third = plan.Trail.Count / 3;
            for (int i = 1; i <= 2; i++)
            {
                Vector3 a = plan.Trail[third * i], b = plan.Trail[Mathf.Min(plan.Trail.Count - 1, third * i + 8)];
                Look("snow_trail_" + i, Ground(a.x, a.z, 1.7f), Ground(b.x, b.z, 1.9f), 70f, true);
            }
            // A thick stand of firs, a rock wall and the frosted edge of the snow.
            Vector3 stand = default, wall = default, edge = default;
            int most = 0;
            var all = new List<ScatterInstance>();
            foreach (Vector2Int tile in new[] { new Vector2Int(7, 1), new Vector2Int(7, 2), new Vector2Int(8, 1) }) all.AddRange(ScatterPlanner.ForTile(plan, tile));
            foreach (ScatterInstance s in all)
            {
                if (s.Kind == ScatterKind.SnowCliff && wall == default && s.Scale > 1f) wall = s.Position + Quaternion.Euler(0f, s.Yaw * Mathf.Rad2Deg, 0f) * Vector3.forward * 30f;
                if (s.Kind != ScatterKind.Fir) continue;
                int near = 0;
                foreach (ScatterInstance o in all) if (o.Kind == ScatterKind.Fir && (o.Position - s.Position).sqrMagnitude < 900f) near++;
                if (near > most) { most = near; stand = s.Position; }
            }
            Look("snow_firs", Ground(stand.x - 26f, stand.z - 6f, 1.8f), stand + Vector3.up * 5f, 65f, true);
            if (wall != default)
            {
                Vector3 to = top - wall;
                to.y = 0f;
                Look("snow_rock_wall", Ground(wall.x, wall.z, 5f), Ground(wall.x + to.normalized.x * 30f, wall.z + to.normalized.z * 30f, 3f), 65f, true);
            }
            float best = 1f;
            for (float z = 450f; z < 1000f; z += 5f)
            for (float x = 3500f; x < 3800f; x += 5f)
            {
                float cold = SnowMountain.Cold(x, plan.Map.Sample(x, z), z);
                if (Mathf.Abs(cold - 0.3f) < best) { best = Mathf.Abs(cold - 0.3f); edge = new Vector3(x, 0f, z); }
            }
            Look("snow_edge_white_grass", Ground(edge.x - 4f, edge.z, 1.5f), Ground(edge.x + 10f, edge.z + 5f, 0.8f), 65f);
            // Shore on the east.
            Vector3 shore = Shore(plan, new Vector3(4100f, 0f, 600f), Vector3.right);
            Look("snow_icy_shore", Ground(shore.x + 30f, shore.z - 45f, 6f), Ground(shore.x - 20f, shore.z + 15f, 4f), 65f);

            // Jungle fence with a road gate.
            foreach (FenceGate gate in plan.Fence.Gates)
            {
                if (!gate.Road) continue;
                LoadAround(gate.Position);
                Vector3 outward = Quaternion.Euler(0f, gate.Yaw, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, outward);
                Look("fence_jungle_gate", gate.Position - outward * 13f + side * 5f + Vector3.up * 2.4f, gate.Position + Vector3.up * 1.8f, 65f);
                break;
            }
            // Waterfall, park and golf.
            foreach (River river in plan.Rivers)
            {
                if (river.Lips.Count == 0) continue;
                int lip = river.Lips[0];
                Vector3 up = river.Path[lip], down = river.Path[lip + 1], flow = Flat(river.Path[Mathf.Min(river.Path.Count - 1, lip + 4)] - up);
                LoadAround(up);
                Vector3 across = Vector3.Cross(Vector3.up, flow);
                Vector3 e = down + flow * 26f + across * 7f;
                foreach (ParticleSystem mist in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                    if (mist.name == "Mist" || mist.name == "Spray") mist.Simulate(6f, true, true);
                Look("waterfall", new Vector3(e.x, Mathf.Max(plan.Map.Sample(e.x, e.z), down.y) + 2.6f, e.z), Vector3.Lerp(down, up, 0.45f), 65f);
                Vector3 s = down + flow * 13f + across * 8f;
                Look("waterfall_side", new Vector3(s.x, Mathf.Max(plan.Map.Sample(s.x, s.z), down.y) + 2.2f, s.z), Vector3.Lerp(down, up, 0.5f), 65f);
                break;
            }
            Vector3 park = plan.Find(WorldPlan.k_Park).Position;
            LoadAround(park);
            Look("park_aerial", park + new Vector3(-170f, 85f, -150f), park, 55f);
            Look("park_lake_walk", park + ParkPlan.Around(3.9f, 4f) + Vector3.up * 1.7f, park + Vector3.up * 5f, 70f);
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.EndsWith("SecurityEntrance"))
                {
                    Look("park_security_entrance", t.position + t.forward * -14f + t.right * 5f + Vector3.up * 2.2f, t.position + Vector3.up * 1.6f, 65f);
                    break;
                }
            Vector3 golf = plan.Find(WorldPlan.k_Golf).Position;
            LoadAround(golf);
            (Vector2 tee, Vector2 green) = GolfPlan.k_Holes[0];
            Vector2 play = (green - tee).normalized;
            LoadAround(new Vector3(green.x, 0f, green.y));
            Look("golf_aerial", Ground(tee.x - play.x * 60f, tee.y - play.y * 60f, 60f), Ground(green.x, green.y, 0f), 60f);
            Look("golf_hole", Ground(tee.x - play.x * 8f - play.y * 3f, tee.y - play.y * 8f + play.x * 3f, 2.6f), Ground(green.x, green.y, 1f), 60f);
            Look("golf_green", Ground(green.x - play.x * 24f, green.y - play.y * 24f, 4f), Ground(green.x, green.y, 0.5f), 60f);
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.EndsWith("DrivingRange")) { Look("golf_driving_range", t.position + new Vector3(12f, 4f, -13f), t.position + Vector3.up, 60f); break; }
            Debug.Log("[WorldScreenshots] Wrote mountain, fence, waterfall and park shots to " + k_Folder);
        }

        static ParticleSystem Flakes()
        {
            foreach (ParticleSystem p in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (p.name == "Snowfall") return p;
            return null;
        }

        /// <summary>Lets it snow round a camera as ColdClimate does on a cloudy day.</summary>
        static void Snowfall(Vector3 eye)
        {
            ParticleSystem snow = Flakes();
            if (snow == null) return;
            snow.transform.position = eye + Vector3.up * 9f;
            ParticleSystem.EmissionModule emission = snow.emission;
            emission.rateOverTime = 620f;
            snow.Simulate(9f, true, true);
        }

        static void StopSnow()
        {
            ParticleSystem snow = Flakes();
            if (snow != null) snow.Clear();
        }
    }
}
