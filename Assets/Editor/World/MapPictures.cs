using System.IO;
using Game.UI;
using Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Pictures of the minimap and the big map without playing (D-159): the player is set on the island, the maps are drawn on
    /// a transparent picture and tools/art/map_shots.py lays them over the view from the same place.
    /// </summary>
    static class MapPictures
    {
        static readonly (string name, Vector3 at, float yaw, Vector2 marker)[] k_Views =
        {
            ("city", new Vector3(2400f, 0f, 1000f), 60f, new Vector2(2900f, 1300f)),
            ("city_turned", new Vector3(2400f, 0f, 1000f), 200f, new Vector2(2900f, 1300f)),
            ("home", new Vector3(700f, 0f, 1700f), 120f, new Vector2(1800f, 1250f)),
        };

        /// <summary>Takes the pictures in the open Island scene; nothing is saved to it.</summary>
        public static void Take(MapNavigator navigator, WorldPlan plan)
        {
            Transform player = navigator.Player.transform;
            foreach ((string name, Vector3 at, float yaw, Vector2 marker) in k_Views)
            {
                Vector3 street = OnStreet(plan, at);
                player.SetPositionAndRotation(street, Quaternion.Euler(0f, yaw, 0f));
                navigator.SetMarker(marker);
                navigator.FindWayNow();
                WorldScreenshots.EyeShot("map_view_" + name, street, yaw);
                var small = navigator.GetComponent<MiniMap>();
                Capture("map_mini_" + name, small.Build(), () => small.Show(navigator.Position, navigator.Heading));
            }
            var big = navigator.GetComponent<IslandMapScreen>();
            foreach ((string name, float scale) in new[] { ("all", 0.36f), ("near", 0.8f), ("close", 1.6f), ("closer", 3f), ("closest", 6f) })
                Capture("map_big_" + name, big.Build(), () => big.LookAt(name == "all" ? new Vector2(2250f, 1500f) : navigator.Position, scale, new Vector2(1920f, 1080f)));
        }

        static Vector3 OnStreet(WorldPlan plan, Vector3 near)
        {
            Vector3 best = near;
            float nearest = float.MaxValue;
            foreach (var street in plan.City.Streets)
            foreach (Vector3 p in street)
            {
                float d = new Vector2(p.x - near.x, p.z - near.z).sqrMagnitude;
                if (d < nearest) (nearest, best) = (d, p);
            }
            return best;
        }

        static void Capture(string name, GameObject root, System.Action draw)
        {
            const int w = 1920, h = 1080;
            var go = new GameObject("MapCamera");
            go.transform.position = Vector3.down * 5000f;
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.orthographic = true;
            camera.cullingMask = 1 << root.layer;
            camera.farClipPlane = 20f;
            var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            var canvas = root.GetComponent<Canvas>();
            Object.DestroyImmediate(root.GetComponent<CanvasScaler>());
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 10f;
            canvas.scaleFactor = 1f;
            Canvas.ForceUpdateCanvases();
            draw();
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(w, h, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes($"docs/screenshots/{name}.png", image.EncodeToPNG());
            Object.DestroyImmediate(image);
            camera.targetTexture = null;
            target.Release();
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(root);
            Debug.Log($"[MapBuilder] picture docs/screenshots/{name}.png");
        }
    }
}
