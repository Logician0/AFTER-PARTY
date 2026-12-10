using System.Collections.Generic;
using System.IO;
using Game.Player;
using Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Editor world generator (Bible 7.5, first pass): seeded island heights, a flattened pad with the mansion
    /// site on it, one additive scene per land tile with a Unity Terrain, a low detail far proxy of every land
    /// tile, the ocean, and the Island scene with streaming. Rerun any time: output is identical for a seed.
    /// Run: tools/unity.sh world (Unity closed).
    /// </summary>
    public static class WorldBuilder
    {
        public const int k_Seed = 20261210;
        const int k_HeightSamplesPerTile = 256;   // 257 heightmap, about 1.95 m spacing
        const int k_AlphamapResolution = 128;     // about 3.9 m per splat texel
        const int k_FarStep = 8;                  // far proxy: every 8th sample, about 15.6 m
        const float k_HeightRange = WorldGrid.k_MaxHeight - WorldGrid.k_MinHeight;

        const string k_TileSceneFolder = "Assets/_Game/Scenes/World/Tiles";
        const string k_TerrainFolder = "Assets/_Game/Data/World/Terrain";
        const string k_FarFolder = "Assets/_Game/Data/World/Far";
        const string k_LayerFolder = "Assets/_Game/Art/Terrain/Generated";
        const string k_IslandNavMesh = "Assets/_Game/Scenes/World/Island/NavMesh_Island.asset";

        /// <summary>Terrain layer per biome index (Ocean and Coast use sand).</summary>
        static readonly int[] k_LayerOfBiome = { 0, 0, 1, 2, 3, 4, 5, 6 };

        static readonly (string name, Color a, Color b)[] k_Layers =
        {
            ("Sand", new Color(0.78f, 0.72f, 0.54f), new Color(0.70f, 0.63f, 0.46f)),
            ("ForestFloor", new Color(0.20f, 0.30f, 0.13f), new Color(0.27f, 0.24f, 0.14f)),
            ("Meadow", new Color(0.42f, 0.55f, 0.24f), new Color(0.52f, 0.58f, 0.28f)),
            ("Rock", new Color(0.42f, 0.40f, 0.38f), new Color(0.30f, 0.29f, 0.28f)),
            ("Snow", new Color(0.92f, 0.93f, 0.96f), new Color(0.82f, 0.85f, 0.90f)),
            ("DesertSand", new Color(0.82f, 0.64f, 0.38f), new Color(0.74f, 0.54f, 0.30f)),
            ("Mud", new Color(0.26f, 0.27f, 0.18f), new Color(0.18f, 0.19f, 0.13f)),
        };

        [MenuItem("Game/World/Generate Island World")]
        public static void Build()
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var generator = new IslandGenerator(k_Seed);

            // Mansion site: flattest spot near the south west coast (Bible 7.3 start area).
            Vector3 site = generator.FindSite(new Rect(450f, 350f, 1100f, 850f), 8f, 30f);
            var map = new IslandMap(generator, k_HeightSamplesPerTile);
            var pad = new Rect(site.x - 50f, site.z - 45f, 100f, 90f);
            map.Flatten(pad, site.y - 0.05f, 45f);

            TerrainLayer[] layers = CreateLayers();
            var landTiles = new List<Vector2Int>();
            for (int z = 0; z < WorldGrid.k_TilesZ; z++)
            for (int x = 0; x < WorldGrid.k_TilesX; x++)
            {
                var tile = new Vector2Int(x, z);
                if (map.TileHasLand(tile)) landTiles.Add(tile);
            }

            var tileScenePaths = new List<string>();
            foreach (Vector2Int tile in landTiles)
                tileScenePaths.Add(BuildTileScene(tile, map, generator, layers, pad));

            BuildIslandScene(map, generator, landTiles, site);
            MansionSliceBuilder.BuildBootScene("Island");

            var paths = new List<string> { MansionSliceBuilder.k_IslandScenePath };
            paths.AddRange(tileScenePaths);
            MansionSliceBuilder.RegisterInBuildList(paths.ToArray());
            AssetDatabase.SaveAssets();
            Debug.Log($"[WorldBuilder] seed {k_Seed}: land {generator.LandArea(10f) / 1e6f:F2} km², {landTiles.Count} land tiles of " +
                      $"{WorldGrid.k_TilesX * WorldGrid.k_TilesZ}, mansion at ({site.x:F0}, {site.y:F1}, {site.z:F0}), {timer.Elapsed.TotalSeconds:F0} s");
        }

        // ── Terrain layers ───────────────────────────────────────────────────────

        static TerrainLayer[] CreateLayers()
        {
            Directory.CreateDirectory(k_LayerFolder);
            var result = new TerrainLayer[k_Layers.Length];
            for (int i = 0; i < k_Layers.Length; i++)
            {
                string texturePath = $"{k_LayerFolder}/T_Terrain_{k_Layers[i].name}.asset";
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                if (texture == null)
                {
                    texture = NoiseTexture(k_Layers[i].a, k_Layers[i].b, 64, i);
                    AssetDatabase.CreateAsset(texture, texturePath);
                }
                else
                {
                    EditorUtility.CopySerialized(NoiseTexture(k_Layers[i].a, k_Layers[i].b, 64, i), texture);
                }
                string layerPath = $"{k_LayerFolder}/TL_{k_Layers[i].name}.terrainlayer";
                var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
                if (layer == null)
                {
                    layer = new TerrainLayer();
                    AssetDatabase.CreateAsset(layer, layerPath);
                }
                layer.diffuseTexture = texture;
                layer.tileSize = new Vector2(6f, 6f);
                layer.smoothness = i == 4 ? 0.4f : 0.05f;
                EditorUtility.SetDirty(layer);
                result[i] = layer;
            }
            return result;
        }

        /// <summary>Placeholder tiling texture: two colours mixed by value noise. Replaced by real art later.</summary>
        static Texture2D NoiseTexture(Color a, Color b, int size, int seed)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Noise", wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Tileable: sample noise on a torus.
                float u = x / (float)size * Mathf.PI * 2f, v = y / (float)size * Mathf.PI * 2f;
                float n = Mathf.PerlinNoise(Mathf.Cos(u) * 1.5f + seed * 7.1f, Mathf.Sin(u) * 1.5f + Mathf.Cos(v) * 1.5f)
                          * 0.7f + Mathf.PerlinNoise(Mathf.Sin(v) * 4f + seed, Mathf.Cos(u) * 4f) * 0.3f;
                Color c = Color.Lerp(a, b, n);
                c.a = 0.08f; // alpha is read as smoothness by the terrain shader: keep it matte
                pixels[y * size + x] = c;
            }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        // ── Tiles ────────────────────────────────────────────────────────────────

        static string BuildTileScene(Vector2Int tile, IslandMap map, IslandGenerator generator, TerrainLayer[] layers, Rect pad)
        {
            string name = WorldGrid.TileName(tile);
            int res = k_HeightSamplesPerTile + 1;
            // Create the asset first: splat textures are sub-assets and are lost if set before CreateAsset.
            Directory.CreateDirectory(k_TerrainFolder);
            string dataPath = $"{k_TerrainFolder}/TD_{name}.asset";
            AssetDatabase.DeleteAsset(dataPath);
            var data = new TerrainData { name = "TD_" + name };
            AssetDatabase.CreateAsset(data, dataPath);
            data.heightmapResolution = res;
            data.size = new Vector3(WorldGrid.k_TileSize, k_HeightRange, WorldGrid.k_TileSize);

            var heights = new float[res, res];
            int i0 = tile.x * k_HeightSamplesPerTile, j0 = tile.y * k_HeightSamplesPerTile;
            for (int j = 0; j < res; j++)
            for (int i = 0; i < res; i++)
                heights[j, i] = (map[i0 + i, j0 + j] - WorldGrid.k_MinHeight) / k_HeightRange;
            data.SetHeights(0, 0, heights);

            data.terrainLayers = layers;
            data.alphamapResolution = k_AlphamapResolution;
            data.baseMapResolution = 256;
            data.SetAlphamaps(0, 0, Splat(tile, map, generator, layers.Length, pad));
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain_" + name;
            go.transform.position = WorldGrid.TileOrigin(tile) + Vector3.up * WorldGrid.k_MinHeight;
            var terrain = go.GetComponent<Terrain>();
            terrain.groupingID = 1;
            terrain.allowAutoConnect = true;
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 6f;
            terrain.basemapDistance = 250f;
            terrain.shadowCastingMode = ShadowCastingMode.TwoSided;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            Directory.CreateDirectory(k_TileSceneFolder);
            string scenePath = $"{k_TileSceneFolder}/{name}.unity";
            if (!EditorSceneManager.SaveScene(scene, scenePath))
                throw new System.Exception("[WorldBuilder] Could not save " + scenePath);
            return scenePath;
        }

        static float SlopeDegrees(IslandMap map, float x, float z)
        {
            float d = map.Spacing;
            float dx = map.Sample(x + d, z) - map.Sample(x - d, z);
            float dz = map.Sample(x, z + d) - map.Sample(x, z - d);
            return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz) / (2f * d)) * Mathf.Rad2Deg;
        }

        /// <summary>Splat weights by biome, slope and height (Bible 7.5): rock on steep slopes, sand at the water.</summary>
        static float[,,] Splat(Vector2Int tile, IslandMap map, IslandGenerator generator, int layerCount, Rect pad)
        {
            var weights = new float[k_AlphamapResolution, k_AlphamapResolution, layerCount];
            float texel = WorldGrid.k_TileSize / (k_AlphamapResolution - 1);
            Vector3 origin = WorldGrid.TileOrigin(tile);
            for (int j = 0; j < k_AlphamapResolution; j++)
            for (int i = 0; i < k_AlphamapResolution; i++)
            {
                float x = origin.x + i * texel, z = origin.z + j * texel;
                float h = map.Sample(x, z);
                Biome biome = pad.Contains(new Vector2(x, z)) ? Biome.Grassland : generator.BiomeAt(x, z, h);
                int main = k_LayerOfBiome[(int)biome];
                float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 42f, SlopeDegrees(map, x, z)));
                if (biome == Biome.Snow) rock *= 0.5f;
                float sand = biome == Biome.Swamp ? 0f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 6f, h));
                float rest = Mathf.Max(0f, 1f - rock - sand);
                weights[j, i, main] += rest;
                weights[j, i, 3] += rock;
                weights[j, i, 0] += sand;
            }
            return weights;
        }

        // ── Island scene ─────────────────────────────────────────────────────────

        static void BuildIslandScene(IslandMap map, IslandGenerator generator, List<Vector2Int> landTiles, Vector3 site)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MansionSliceBuilder.BuildLighting();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00045f;
            RenderSettings.fogColor = new Color(0.62f, 0.66f, 0.72f);

            BuildOcean();
            List<GameObject> proxies = BuildFarProxies(map, generator, landTiles);

            // Mansion site on the pad; the house centre (16, 11) sits on the site point.
            MansionSliceBuilder.Site mansion = MansionSliceBuilder.BuildSite(groundSize: 90f);
            var siteRoot = new GameObject("Mansion Site").transform;
            foreach (GameObject root in mansion.Roots)
            {
                root.transform.SetParent(siteRoot, true);
                // The terrain pad is the visible ground; the flat plane only keeps its collider for the NavMesh.
                if (root.name.StartsWith("Ground")) root.GetComponent<Renderer>().enabled = false;
            }
            siteRoot.position = new Vector3(site.x - 16f, site.y, site.z - 11f);
            MansionSliceBuilder.BakeNavMesh(k_IslandNavMesh);
            MansionSliceBuilder.BuildSystems(mansion);

            Camera camera = mansion.Player.GetComponentInChildren<Camera>();
            camera.farClipPlane = 3000f;

            var streamer = new GameObject("World Streamer").AddComponent<WorldStreamer>();
            streamer.Configure(mansion.Player.transform, landTiles, proxies);

            Directory.CreateDirectory(Path.GetDirectoryName(MansionSliceBuilder.k_IslandScenePath)!);
            if (!EditorSceneManager.SaveScene(scene, MansionSliceBuilder.k_IslandScenePath))
                throw new System.Exception("[WorldBuilder] Could not save the Island scene");
        }

        static void BuildOcean()
        {
            GameObject ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ocean.name = "Ocean (placeholder water)";
            Object.DestroyImmediate(ocean.GetComponent<Collider>());
            ocean.transform.position = new Vector3(WorldGrid.k_SizeX * 0.5f, WorldGrid.k_SeaLevel, WorldGrid.k_SizeZ * 0.5f);
            ocean.transform.localScale = new Vector3((WorldGrid.k_SizeX + 30000f) / 10f, 1f, (WorldGrid.k_SizeZ + 30000f) / 10f);
            Material water = LoadOrCreateMaterial($"{k_FarFolder}/M_Ocean.mat", new Color(0.06f, 0.2f, 0.3f), null, 0.85f);
            var renderer = ocean.GetComponent<Renderer>();
            renderer.sharedMaterial = water;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>One low detail mesh per land tile, coloured by a whole-island colour map (one shared material).</summary>
        static List<GameObject> BuildFarProxies(IslandMap map, IslandGenerator generator, List<Vector2Int> landTiles)
        {
            Directory.CreateDirectory(k_FarFolder);
            Texture2D colours = IslandColourMap(map, generator);
            string texturePath = $"{k_FarFolder}/T_IslandColour.asset";
            AssetDatabase.DeleteAsset(texturePath);
            AssetDatabase.CreateAsset(colours, texturePath);
            Material material = LoadOrCreateMaterial($"{k_FarFolder}/M_FarLand.mat", Color.white, colours, 0.05f);

            var root = new GameObject("Far Land (proxies)").transform;
            var proxies = new List<GameObject>();
            int n = k_HeightSamplesPerTile / k_FarStep + 1;
            foreach (Vector2Int tile in landTiles)
            {
                string name = WorldGrid.TileName(tile);
                var vertices = new Vector3[n * n];
                var uvs = new Vector2[n * n];
                Vector3 origin = WorldGrid.TileOrigin(tile);
                for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int si = tile.x * k_HeightSamplesPerTile + i * k_FarStep, sj = tile.y * k_HeightSamplesPerTile + j * k_FarStep;
                    float x = si * map.Spacing, z = sj * map.Spacing;
                    vertices[j * n + i] = new Vector3(x - origin.x, map[si, sj] - 0.6f, z - origin.z);
                    uvs[j * n + i] = new Vector2(x / WorldGrid.k_SizeX, z / WorldGrid.k_SizeZ);
                }
                var triangles = new int[(n - 1) * (n - 1) * 6];
                int t = 0;
                for (int j = 0; j < n - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    int v = j * n + i;
                    triangles[t++] = v; triangles[t++] = v + n; triangles[t++] = v + 1;
                    triangles[t++] = v + 1; triangles[t++] = v + n; triangles[t++] = v + n + 1;
                }
                var mesh = new Mesh { name = "Far_" + name, vertices = vertices, uv = uvs, triangles = triangles };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                string meshPath = $"{k_FarFolder}/Far_{name}.asset";
                AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(mesh, meshPath);

                var go = new GameObject("Far_" + name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.transform.position = origin;
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                proxies.Add(go);
            }
            return proxies;
        }

        static Texture2D IslandColourMap(IslandMap map, IslandGenerator generator)
        {
            const int scale = 6; // metres per pixel; only seen from far away
            int w = (int)(WorldGrid.k_SizeX / scale), h = (int)(WorldGrid.k_SizeZ / scale);
            var texture = new Texture2D(w, h, TextureFormat.RGB24, true) { name = "IslandColour", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[w * h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = (i + 0.5f) * scale, z = (j + 0.5f) * scale;
                float height = map.Sample(x, z);
                Biome biome = generator.BiomeAt(x, z, height);
                var layer = k_Layers[k_LayerOfBiome[(int)biome]];
                Color c = Color.Lerp(layer.a, layer.b, 0.5f);
                float rock = Mathf.InverseLerp(30f, 42f, SlopeDegrees(map, x, z));
                c = Color.Lerp(c, Color.Lerp(k_Layers[3].a, k_Layers[3].b, 0.5f), biome == Biome.Snow ? rock * 0.5f : rock);
                if (biome != Biome.Swamp) c = Color.Lerp(c, k_Layers[0].a, 1f - Mathf.InverseLerp(2.5f, 6f, height));
                pixels[j * w + i] = c;
            }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        static Material LoadOrCreateMaterial(string path, Color color, Texture texture, float smoothness)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", texture != null ? texture : EditorTextures.White());
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
