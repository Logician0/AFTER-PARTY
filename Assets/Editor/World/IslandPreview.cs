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
            new Color(0.10f, 0.45f, 0.60f), // Ocean
            new Color(0.93f, 0.87f, 0.68f), // Beach
            new Color(0.13f, 0.36f, 0.12f), // Jungle
            new Color(0.50f, 0.66f, 0.28f), // Grassland
            new Color(0.20f, 0.42f, 0.24f), // Highland
            new Color(0.52f, 0.50f, 0.47f), // Peak
            new Color(0.70f, 0.52f, 0.30f), // Farmland
            new Color(0.30f, 0.38f, 0.22f), // Mangrove
            new Color(0.66f, 0.72f, 0.68f), // Frost
            new Color(0.93f, 0.96f, 1.00f), // Snow
        };

        [MenuItem("Game/World/Write Island Preview")]
        public static void Write()
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var plan = new WorldPlan(WorldBuilder.k_Seed, WorldBuilder.k_HeightSamplesPerTile);
            Texture2D texture = Render(plan, 5, false, out float maxHeight);
            Directory.CreateDirectory(Path.GetDirectoryName(k_Path)!);
            File.WriteAllBytes(k_Path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            WriteRelief(plan, SnowMountain.k_Area);
            foreach (Location l in plan.Locations)
                Debug.Log($"[IslandPreview] {l.Name}: ({l.Position.x:F0}, {l.Position.z:F0}) height {l.Position.y:F1} m, biome {plan.Generator.BiomeAt(l.Position.x, l.Position.z, l.Position.y + 0.05f)}, district {DistrictMap.DisplayName(plan.DistrictAt(l.Position.x, l.Position.z))}");
            foreach (var pair in DistrictMap.Areas((x, z) => plan.Map.Sample(x, z) >= 0f, plan.SeaDistance, WorldGrid.k_SizeX, WorldGrid.k_SizeZ))
                Debug.Log($"[IslandPreview] district {DistrictMap.DisplayName(pair.Key)}: {pair.Value / 1e6f:F2} km² (spec {DistrictMap.k_TargetKm2[pair.Key]:F2})");
            Debug.Log($"[IslandPreview] seed {WorldBuilder.k_Seed}: land {plan.Generator.LandArea(10f) / 1e6f:F2} km², max height {maxHeight:F0} m, " +
                      $"{plan.Rivers.Count} rivers ({RiverLengths(plan)}), {plan.Roads.Count} roads {plan.RoadLength() / 1000f:F1} km, {timer.Elapsed.TotalSeconds:F0} s -> {k_Path}");
        }

        /// <summary>Heights of a box as raw floats (Logs/relief.raw: width, depth, spacing, then rows from the south) for tools/art/relief.py.</summary>
        static void WriteRelief(WorldPlan plan, Rect box)
        {
            float step = plan.Map.Spacing;
            int w = Mathf.FloorToInt(box.width / step), h = Mathf.FloorToInt(box.height / step);
            using var writer = new BinaryWriter(File.Create("Logs/relief.raw"));
            writer.Write(w); writer.Write(h); writer.Write(step);
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++) writer.Write(plan.Map.Sample(box.xMin + i * step, box.yMin + j * step));
        }

        /// <summary>District tint colours for the in game map.</summary>
        static readonly Color[] k_DistrictColors =
        {
            new Color(0.9f, 0.25f, 0.25f), new Color(0.95f, 0.7f, 0.85f), new Color(0.75f, 0.35f, 0.95f), new Color(0.45f, 0.9f, 0.35f),
            new Color(0.3f, 0.75f, 1f), new Color(0.85f, 0.65f, 0.3f), new Color(0.1f, 0.5f, 0.2f), new Color(1f, 0.9f, 0.5f),
            new Color(0.6f, 0.6f, 0.65f), new Color(0.95f, 0.95f, 0.95f),
        };

        /// <summary>Top down colour map of the island; districts tints the land by district (in game map).</summary>
        public static Texture2D Render(WorldPlan plan, int scale, bool districts, out float maxHeight)
        {
            int w = (int)(WorldGrid.k_SizeX / scale), h = (int)(WorldGrid.k_SizeZ / scale);
            var texture = new Texture2D(w, h, TextureFormat.RGB24, false);
            var pixels = new Color[w * h];
            maxHeight = 0f;
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = (i + 0.5f) * scale, z = (j + 0.5f) * scale;
                float height = plan.Map.Sample(x, z);
                maxHeight = Mathf.Max(maxHeight, height);
                Color c = k_BiomeColors[(int)plan.Generator.BiomeAt(x, z, height)];
                if (height >= 0f) c *= 0.8f + 0.2f * Mathf.Clamp01(height / 120f);
                else c = Color.Lerp(new Color(0.35f, 0.85f, 0.82f), new Color(0.04f, 0.2f, 0.38f), Mathf.InverseLerp(0f, 22f, -height));
                c = Color.Lerp(c, new Color(0.15f, 0.35f, 0.65f), plan.WetMask.Sample(x, z));
                c = Color.Lerp(c, new Color(0.45f, 0.33f, 0.20f), plan.RoadMask.Sample(x, z));
                c = Color.Lerp(c, new Color(0.75f, 0.2f, 0.15f), plan.TrailMask.Sample(x, z) * 0.7f);
                if (districts && height >= 0f) c = Color.Lerp(c, k_DistrictColors[(int)plan.DistrictAt(x, z)], 0.28f);
                else if (!districts && (i % 100 == 0 || j % 100 == 0)) c = Color.Lerp(c, Color.black, 0.35f); // 500 m tile lines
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
            if (!districts)
                foreach (Location l in plan.Locations) Dot(l.Position, l.Name == WorldPlan.k_Mansion ? Color.red : new Color(1f, 0.85f, 0.1f));
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        static string RiverLengths(WorldPlan plan)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (River river in plan.Rivers) parts.Add($"{Geometry.Length(river.Path) / 1000f:F1} km");
            return string.Join(", ", parts);
        }
    }
}
