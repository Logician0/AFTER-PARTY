using System.IO;
using Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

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

            // Load the tiles a player would see, like the streamer does.
            foreach (Vector2Int tile in WorldGrid.Neighbourhood(WorldGrid.TileOf(p)))
            {
                string path = $"Assets/_Game/Scenes/World/Tiles/{WorldGrid.TileName(tile)}.unity";
                if (!File.Exists(path)) continue;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                Transform proxy = GameObject.Find("Far Land (proxies)").transform.Find("Far_" + WorldGrid.TileName(tile));
                if (proxy != null) proxy.gameObject.SetActive(false);
            }

            Shot("island_player_view", p + new Vector3(0f, 1.68f, 0f), Quaternion.Euler(4f, -20f, 0f), 85f);
            Shot("island_mansion_aerial", p + new Vector3(-60f, 45f, -70f), Quaternion.LookRotation(new Vector3(60f, -40f, 70f)), 60f);
            Shot("island_overview", new Vector3(p.x - 300f, 650f, p.z - 900f), Quaternion.Euler(32f, 40f, 0f), 70f);
            Debug.Log("[WorldScreenshots] Wrote shots to " + k_Folder);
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
