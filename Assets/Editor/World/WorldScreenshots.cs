using System.Collections.Generic;
using System.IO;
using Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Renders review shots of the Island scene to docs/screenshots (Bible 31.4): the mansion from the player's
    /// eye, the mansion from above, and an aerial of the island. Needs graphics: tools/unity.sh shots.
    /// </summary>
    public static class WorldScreenshots
    {
        const string k_Folder = "docs/screenshots";

        [MenuItem("Game/World/Capture Screenshots")]
        public static void Capture()
        {
            EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            GameObject player = GameObject.FindWithTag("Player");
            Vector3 p = player.transform.position;

            LoadAround(p);
            Shot("island_player_view", p + new Vector3(0f, 1.68f, 0f), Quaternion.Euler(4f, -20f, 0f), 85f);
            Shot("island_mansion_aerial", p + new Vector3(-60f, 45f, -70f), Quaternion.LookRotation(new Vector3(60f, -40f, 70f)), 60f);
            Shot("island_overview", new Vector3(p.x - 300f, 650f, p.z - 900f), Quaternion.Euler(32f, 40f, 0f), 70f);

            // Ground views of the detail pass: along a road, at a river, in the north forest.
            var plan = new WorldPlan(WorldBuilder.k_Seed, WorldBuilder.k_HeightSamplesPerTile);
            List<Vector3> road = plan.Roads[0];
            Vector3 r0 = road[road.Count / 3], r1 = road[road.Count / 3 + 6];
            LoadAround(r0);
            Shot("island_road_view", Eye(plan, r0), Quaternion.LookRotation(Flat(r1 - r0) + Vector3.down * 0.05f), 75f);

            River river = plan.Rivers[0];
            Vector3 w0 = river.Path[river.Path.Count * 2 / 3], w1 = river.Path[river.Path.Count * 2 / 3 + 4];
            Vector3 side = Vector3.Cross(Vector3.up, Flat(w1 - w0)) * 28f;
            if (plan.Map.Sample(w0.x - side.x, w0.z - side.z) > plan.Map.Sample(w0.x + side.x, w0.z + side.z)) side = -side; // the higher bank
            LoadAround(w0);
            Vector3 eye = Eye(plan, w0 + side) + Vector3.up * 3f;
            Shot("island_river_view", eye, Quaternion.LookRotation(w0 + Flat(w1 - w0) * 25f - eye), 75f);

            Vector3 forest = plan.Destinations[2] + new Vector3(0f, 0f, 120f);
            LoadAround(forest);
            Shot("island_forest_view", Eye(plan, forest), Quaternion.Euler(2f, 30f, 0f), 75f);
            Debug.Log("[WorldScreenshots] Wrote shots to " + k_Folder);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;

        static Vector3 Eye(WorldPlan plan, Vector3 p) => new Vector3(p.x, plan.Map.Sample(p.x, p.z) + 1.7f, p.z);

        /// <summary>Loads the 3 by 3 tiles around a point and hides their far proxies, like the streamer does.</summary>
        static void LoadAround(Vector3 p)
        {
            foreach (Vector2Int tile in WorldGrid.Neighbourhood(WorldGrid.TileOf(p)))
            {
                string path = $"Assets/_Game/Scenes/World/Tiles/{WorldGrid.TileName(tile)}.unity";
                if (!File.Exists(path) || SceneManager.GetSceneByPath(path).isLoaded) continue;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                Transform proxy = GameObject.Find("Far Land (proxies)").transform.Find("Far_" + WorldGrid.TileName(tile));
                if (proxy != null) proxy.gameObject.SetActive(false);
            }
        }

        static void Shot(string name, Vector3 position, Quaternion rotation, float fov)
        {
            var go = new GameObject("ScreenshotCamera");
            var camera = go.AddComponent<Camera>();
            go.transform.SetPositionAndRotation(position, rotation);
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 4000f;
            camera.clearFlags = CameraClearFlags.Skybox;
            var target = new RenderTexture(1600, 900, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory(k_Folder);
            File.WriteAllBytes($"{k_Folder}/{name}.png", image.EncodeToPNG());
            Object.DestroyImmediate(image);
            camera.targetTexture = null;
            target.Release();
            Object.DestroyImmediate(go);
        }
    }
}
