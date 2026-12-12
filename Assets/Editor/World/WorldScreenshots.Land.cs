using System.Collections.Generic;
using System.Linq;
using Game.World;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools.World
{
    public static partial class WorldScreenshots
    {
        /// <summary>Rebuilds the terrain of the tiles the land pictures look at, then takes them (about five minutes instead of a world build).</summary>
        public static void PreviewLand()
        {
            WorldPlan plan = LandPlan();
            var tiles = new HashSet<Vector2Int>();
            foreach (Vector3 spot in LandSpots(plan))
                for (int dz = -1; dz <= 1; dz += 2)
                for (int dx = -1; dx <= 1; dx += 2)
                {
                    var near = new Vector2Int(Mathf.FloorToInt((spot.x + dx * 70f) / WorldGrid.k_TileSize), Mathf.FloorToInt((spot.z + dz * 70f) / WorldGrid.k_TileSize));
                    if (plan.Map.TileHasLand(near)) tiles.Add(near);
                }
            WorldBuilder.RebuildTiles(plan, tiles);
            CaptureLand(plan);
        }

        /// <summary>The ground and grass up close: open land in a city, between houses, along a street and in the meadows (D-155).</summary>
        public static void CaptureLand() => CaptureLand(LandPlan());

        static WorldPlan LandPlan()
        {
            var plan = new WorldPlan(WorldBuilder.k_Seed, WorldBuilder.k_HeightSamplesPerTile);
            LocationBuilder.PlanCatalogue(plan);
            plan.PlanCity();
            return plan;
        }

        /// <summary>Open city land (widest first), then a meadow outside.</summary>
        static List<Vector3> LandSpots(WorldPlan plan)
        {
            var found = new List<Vector3>();
            bool Open(float x, float z, float margin) => !plan.InPlace(x, z, margin) && plan.RoadMask.Sample(x, z) < 0.01f && plan.WetMask.Sample(x, z) < 0.01f && !plan.OnSoil(x, z) && !plan.TryGetPad(x, z, 12f, out _);
            for (int pass = 0; pass < 2; pass++)
            for (float z = 500f; z < WorldGrid.k_SizeZ - 300f; z += 20f)
            for (float x = 500f; x < WorldGrid.k_SizeX - 300f; x += 20f)
            {
                float h = plan.Map.Sample(x, z);
                bool city = plan.CityLand(x, z, h) >= 1f;
                if (found.Count == (pass == 0 ? 3 : 4) || h < 7f || city != (pass == 0) || ScatterPlanner.Slope(plan.Map, x, z) > 9f || !Open(x, z, pass == 0 ? 9f : 40f)) continue;
                if (pass == 1 && plan.Generator.BiomeAt(x, z, h) != Biome.Grassland) continue;
                var p = new Vector3(x, h, z);
                if (pass == 0 && !plan.InPlace(x, z, 22f)) continue; // houses in the picture
                if (found.All(f => (f - p).sqrMagnitude > 600f * 600f)) found.Add(p);
            }
            return found;
        }

        static void CaptureLand(WorldPlan plan)
        {
            List<Vector3> spots = LandSpots(plan);
            EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            s_Frame = (camera, target) =>
            {
                // Full frames with a read back each, so the graphics card has to finish them.
                var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
                void Frame() { camera.Render(); RenderTexture.active = target; pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); }
                Frame();
                double Time()
                {
                    Frame();
                    var timer = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < 10; i++) Frame();
                    return timer.Elapsed.TotalMilliseconds / 10.0;
                }
                double all = Time();
                Terrain[] terrains = Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude);
                foreach (Terrain t in terrains) t.drawTreesAndFoliage = false;
                foreach (Terrain t in terrains) { t.detailObjectDistance = 0f; if (t.TryGetComponent(out GrassField grass)) grass.enabled = false; }
                double trees = Time();
                foreach (Terrain t in terrains) t.drawTreesAndFoliage = false;
                double bare = Time();
                foreach (Terrain t in terrains) t.drawTreesAndFoliage = true;
                foreach (Terrain t in terrains) { t.detailObjectDistance = 95f; if (t.TryGetComponent(out GrassField grass)) grass.enabled = true; }
                Debug.Log($"[WorldScreenshots] {all:F1} ms per frame at {target.width} x {target.height}; without grass {trees:F1}, without grass and trees {bare:F1}");
                Object.DestroyImmediate(pixel);
            };
            for (int i = 0; i < spots.Count; i++)
            {
                Vector3 p = spots[i];
                string name = i < 3 ? "land_city_" + (i + 1) : "land_meadow";
                LoadAround(p);
                // Look at the nearest house in the city, over the widest view outside.
                Vector3 look = Vector3.forward;
                if (i < 3)
                {
                    CityLot near = plan.City.Lots.OrderBy(l => (l.Position - p).sqrMagnitude).First();
                    look = Flat(near.Position - p).normalized;
                }
                Vector3 eye = new Vector3(p.x, plan.Map.Sample(p.x, p.z) + 1.68f, p.z);
                Shot(name, eye, Quaternion.LookRotation(look + Vector3.down * 0.12f), 70f);
                Vector3 low = eye - look * 2f + Vector3.up * 0f;
                low.y = plan.Map.Sample(low.x, low.z) + 0.55f;
                Shot(name + "_close", low, Quaternion.LookRotation(look + Vector3.down * 0.22f), 50f);
                Shot(name + "_ground", eye, Quaternion.LookRotation(look * 0.45f + Vector3.down), 55f);
                Shot(name + "_aerial", p - look * 60f + Vector3.up * 38f, Quaternion.LookRotation(look * 60f + Vector3.down * 34f), 60f);
            }
            s_Frame = null;
        }
    }
}
