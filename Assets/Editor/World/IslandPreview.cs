using System.IO;
using Game.World;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>Writes a top down colour map of the generated island to docs/screenshots (Owner review, Bible 31.4).</summary>
    public static class IslandPreview
    {
        public const string k_Path = "docs/screenshots/island_preview.png";

        public static readonly Color[] k_BiomeColors =
        {
            new Color(0.10f, 0.25f, 0.45f), // Ocean
            new Color(0.86f, 0.80f, 0.58f), // Coast
            new Color(0.18f, 0.36f, 0.16f), // Forest
            new Color(0.48f, 0.60f, 0.28f), // Grassland
            new Color(0.46f, 0.43f, 0.40f), // Mountain
            new Color(0.93f, 0.94f, 0.97f), // Snow
            new Color(0.82f, 0.66f, 0.40f), // Desert
            new Color(0.30f, 0.36f, 0.22f), // Swamp
        };

        [MenuItem("Game/World/Write Island Preview")]
        public static void Write()
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var plan = new WorldPlan(WorldBuilder.k_Seed, WorldBuilder.k_HeightSamplesPerTile);
            const int scale = 5; // metres per pixel
            int w = (int)(WorldGrid.k_SizeX / scale), h = (int)(WorldGrid.k_SizeZ / scale);
            var texture = new Texture2D(w, h, TextureFormat.RGB24, false);
            var pixels = new Color[w * h];
            float maxHeight = 0f;
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = (i + 0.5f) * scale, z = (j + 0.5f) * scale;
                float height = plan.Map.Sample(x, z);
                maxHeight = Mathf.Max(maxHeight, height);
                Color c = k_BiomeColors[(int)plan.Generator.BiomeAt(x, z, height)];
                if (height >= 0f) c *= 0.8f + 0.2f * Mathf.Clamp01(height / 120f);
                else c *= 1f + Mathf.Clamp(height / 60f, -0.5f, 0f);
                c = Color.Lerp(c, new Color(0.15f, 0.35f, 0.65f), plan.WetMask.Sample(x, z));
                c = Color.Lerp(c, new Color(0.45f, 0.33f, 0.20f), plan.RoadMask.Sample(x, z));
                if (i % 100 == 0 || j % 100 == 0) c = Color.Lerp(c, Color.black, 0.35f); // 500 m tile lines
                pixels[j * w + i] = c;
            }
            void Dot(Vector3 p, Color color)
            {
                for (int dj = -4; dj <= 4; dj++)
                for (int di = -4; di <= 4; di++)
                {
                    int i = (int)(p.x / scale) + di, j = (int)(p.z / scale) + dj;
                    if (i >= 0 && j >= 0 && i < w && j < h && di * di + dj * dj <= 16) pixels[j * w + i] = color;
                }
            }
            Dot(plan.MansionSite, Color.red);
            foreach (Vector3 destination in plan.Destinations) Dot(destination, new Color(1f, 0.85f, 0.1f));
            texture.SetPixels(pixels);
            Directory.CreateDirectory(Path.GetDirectoryName(k_Path)!);
            File.WriteAllBytes(k_Path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            Debug.Log($"[IslandPreview] seed {WorldBuilder.k_Seed}: land {plan.Generator.LandArea(10f) / 1e6f:F2} km², max height {maxHeight:F0} m, " +
                      $"{plan.Rivers.Count} rivers ({RiverLengths(plan)}), {plan.Roads.Count} roads {plan.RoadLength() / 1000f:F1} km, {timer.Elapsed.TotalSeconds:F0} s -> {k_Path}");
        }

        static string RiverLengths(WorldPlan plan)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (River river in plan.Rivers) parts.Add($"{Geometry.Length(river.Path) / 1000f:F1} km");
            return string.Join(", ", parts);
        }
    }
}
