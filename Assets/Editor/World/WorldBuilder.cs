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
        public const int k_HeightSamplesPerTile = 256;   // 257 heightmap, about 1.95 m spacing
        const int k_AlphamapResolution = 128;     // about 3.9 m per splat texel
        const int k_FarStep = 8;                  // far proxy: every 8th sample, about 15.6 m
        const float k_HeightRange = WorldGrid.k_MaxHeight - WorldGrid.k_MinHeight;

        const string k_TileSceneFolder = "Assets/_Game/Scenes/World/Tiles";
        const string k_TerrainFolder = "Assets/_Game/Data/World/Terrain";
        const string k_FarFolder = "Assets/_Game/Data/World/Far";
        const string k_LayerFolder = "Assets/_Game/Art/Terrain/Generated";
        const string k_WaterFolder = "Assets/_Game/Data/World/Water";
        public const float k_RiverSkirt = 2f;        // metres beyond the water where the river mesh skirt ends
        public const float k_RiverSkirtDepth = 1.5f; // how far under the water surface the skirt ends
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
            ("Dirt", new Color(0.45f, 0.36f, 0.25f), new Color(0.38f, 0.30f, 0.21f)),
        };
        const int k_MudLayer = 6, k_DirtLayer = 7;

        [MenuItem("Game/World/Generate Island World")]
        public static void Build()
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var plan = new WorldPlan(k_Seed, k_HeightSamplesPerTile);
            IslandMap map = plan.Map;
            Vector3 site = plan.MansionSite;

            TerrainLayer[] layers = CreateLayers();
            GameObject[] nature = NatureAssets.CreatePrefabs();
            int props = 0;
            var landTiles = new List<Vector2Int>();
            for (int z = 0; z < WorldGrid.k_TilesZ; z++)
            for (int x = 0; x < WorldGrid.k_TilesX; x++)
            {
                var tile = new Vector2Int(x, z);
                if (map.TileHasLand(tile)) landTiles.Add(tile);
            }

            var tileScenePaths = new List<string>();
            foreach (Vector2Int tile in landTiles)
                tileScenePaths.Add(BuildTileScene(tile, plan, layers, nature, ref props));

            BuildIslandScene(plan, landTiles);
            MansionSliceBuilder.BuildBootScene("Island");

            var paths = new List<string> { MansionSliceBuilder.k_IslandScenePath };
            paths.AddRange(tileScenePaths);
            MansionSliceBuilder.RegisterInBuildList(paths.ToArray());
            AssetDatabase.SaveAssets();
            Debug.Log($"[WorldBuilder] seed {k_Seed}: land {plan.Generator.LandArea(10f) / 1e6f:F2} km², {landTiles.Count} land tiles of " +
                      $"{WorldGrid.k_TilesX * WorldGrid.k_TilesZ}, mansion at ({site.x:F0}, {site.y:F1}, {site.z:F0}), {plan.Rivers.Count} rivers, " +
                      $"{plan.Roads.Count} roads {plan.RoadLength() / 1000f:F1} km, {props} props, {timer.Elapsed.TotalSeconds:F0} s");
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

        static string BuildTileScene(Vector2Int tile, WorldPlan plan, TerrainLayer[] layers, GameObject[] nature, ref int props)
        {
            IslandMap map = plan.Map;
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
            data.SetAlphamaps(0, 0, Splat(tile, plan, layers.Length));
            props += PlaceProps(tile, plan, data, nature);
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
            terrain.treeDistance = 400f;
            terrain.treeBillboardDistance = 400f; // mesh trees: no billboards, culled at treeDistance
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            Directory.CreateDirectory(k_TileSceneFolder);
            string scenePath = $"{k_TileSceneFolder}/{name}.unity";
            if (!EditorSceneManager.SaveScene(scene, scenePath))
                throw new System.Exception("[WorldBuilder] Could not save " + scenePath);
            return scenePath;
        }

        /// <summary>Splat weights by biome, slope and height (Bible 7.5): rock on steep slopes, sand at the water.</summary>
        static float[,,] Splat(Vector2Int tile, WorldPlan plan, int layerCount)
        {
            IslandMap map = plan.Map;
            var weights = new float[k_AlphamapResolution, k_AlphamapResolution, layerCount];
            float texel = WorldGrid.k_TileSize / (k_AlphamapResolution - 1);
            Vector3 origin = WorldGrid.TileOrigin(tile);
            for (int j = 0; j < k_AlphamapResolution; j++)
            for (int i = 0; i < k_AlphamapResolution; i++)
            {
                float x = origin.x + i * texel, z = origin.z + j * texel;
                float h = map.Sample(x, z);
                Biome biome = plan.Pad.Contains(new Vector2(x, z)) ? Biome.Grassland : plan.Generator.BiomeAt(x, z, h);
                int main = k_LayerOfBiome[(int)biome];
                float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 42f, ScatterPlanner.Slope(map, x, z)));
                if (biome == Biome.Snow) rock *= 0.5f;
                float sand = biome == Biome.Swamp ? 0f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 6f, h));
                float rest = Mathf.Max(0f, 1f - rock - sand);
                weights[j, i, main] += rest;
                weights[j, i, 3] += rock;
                weights[j, i, 0] += sand;
                // Roads and river beds paint over the base: weights stay normalised.
                float road = plan.RoadMask.Sample(x, z), wet = plan.WetMask.Sample(x, z) * (1f - road);
                for (int l = 0; l < layerCount; l++) weights[j, i, l] *= 1f - road - wet;
                weights[j, i, k_DirtLayer] += road;
                weights[j, i, k_MudLayer] += wet;
            }
            return weights;
        }

        // ── Island scene ─────────────────────────────────────────────────────────

        static void BuildIslandScene(WorldPlan plan, List<Vector2Int> landTiles)
        {
            Vector3 site = plan.MansionSite;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MansionSliceBuilder.BuildLighting();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00045f;
            RenderSettings.fogColor = new Color(0.62f, 0.66f, 0.72f);
            Directory.CreateDirectory(k_WaterFolder);
            RenderSettings.skybox = Sky();

            BuildOcean();
            BuildRivers(plan);
            List<GameObject> proxies = BuildFarProxies(plan, landTiles);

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

        /// <summary>Scatter props as terrain trees (instanced, colliders from the prefabs). Returns the count.</summary>
        static int PlaceProps(Vector2Int tile, WorldPlan plan, TerrainData data, GameObject[] nature)
        {
            var prototypes = new TreePrototype[nature.Length];
            for (int i = 0; i < nature.Length; i++) prototypes[i] = new TreePrototype { prefab = nature[i] };
            data.treePrototypes = prototypes;
            data.RefreshPrototypes();

            Vector3 origin = WorldGrid.TileOrigin(tile);
            List<ScatterInstance> scatter = ScatterPlanner.ForTile(plan, tile);
            var instances = new TreeInstance[scatter.Count];
            for (int i = 0; i < scatter.Count; i++)
            {
                ScatterInstance s = scatter[i];
                instances[i] = new TreeInstance
                {
                    prototypeIndex = (int)s.Kind,
                    position = new Vector3((s.Position.x - origin.x) / WorldGrid.k_TileSize, 0f, (s.Position.z - origin.z) / WorldGrid.k_TileSize),
                    rotation = s.Yaw,
                    widthScale = s.Scale,
                    heightScale = s.Scale,
                    color = Color.white,
                    lightmapColor = Color.white,
                };
            }
            data.SetTreeInstances(instances, snapToHeightmap: true);
            return instances.Length;
        }

        /// <summary>One water strip mesh per river at its surface height (always loaded; a few hundred metres of mesh each).</summary>
        static void BuildRivers(WorldPlan plan)
        {
            Material water = LoadOrCreateMaterial($"{k_WaterFolder}/M_River.mat", new Color(0.09f, 0.23f, 0.27f), null, 0.9f);
            var root = new GameObject("Rivers").transform;
            for (int r = 0; r < plan.Rivers.Count; r++)
            {
                River river = plan.Rivers[r];
                // Four vertices across: a skirt that dips into each bank, then the flat water surface,
                // so a slightly low bank in steep rapids never shows a gap under the water's edge.
                int n = river.Path.Count;
                var vertices = new Vector3[n * 4];
                var uvs = new Vector2[n * 4];
                float along = 0f;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = river.Path[i];
                    Vector3 forward = river.Path[Mathf.Min(i + 1, n - 1)] - river.Path[Mathf.Max(i - 1, 0)];
                    forward.y = 0f;
                    Vector3 across = Vector3.Cross(Vector3.up, forward.normalized);
                    float half = river.Widths[i] * 0.5f;
                    if (i > 0) along += Vector3.Distance(p, river.Path[i - 1]);
                    vertices[i * 4] = p - across * (half + k_RiverSkirt) + Vector3.down * k_RiverSkirtDepth;
                    vertices[i * 4 + 1] = p - across * (half + 0.6f);
                    vertices[i * 4 + 2] = p + across * (half + 0.6f);
                    vertices[i * 4 + 3] = p + across * (half + k_RiverSkirt) + Vector3.down * k_RiverSkirtDepth;
                    for (int c = 0; c < 4; c++) uvs[i * 4 + c] = new Vector2(c / 3f, along / 10f);
                }
                var triangles = new int[(n - 1) * 3 * 6];
                for (int i = 0, t = 0; i < n - 1; i++)
                for (int c = 0; c < 3; c++)
                {
                    int v = i * 4 + c;
                    triangles[t++] = v; triangles[t++] = v + 4; triangles[t++] = v + 1;
                    triangles[t++] = v + 1; triangles[t++] = v + 4; triangles[t++] = v + 5;
                }
                var mesh = new Mesh { name = "River_" + r, vertices = vertices, uv = uvs, triangles = triangles };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                string meshPath = $"{k_WaterFolder}/River_{r}.asset";
                AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(mesh, meshPath);

                var go = new GameObject("River_" + r, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = water;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Procedural sky whose lower half matches the hazy sea, so no grey band shows past the ocean's far clip.</summary>
        static Material Sky()
        {
            string path = $"{k_WaterFolder}/M_Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, path);
            }
            sky.SetColor("_GroundColor", new Color(0.5f, 0.55f, 0.62f));
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetFloat("_Exposure", 1.2f);
            EditorUtility.SetDirty(sky);
            return sky;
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
        static List<GameObject> BuildFarProxies(WorldPlan plan, List<Vector2Int> landTiles)
        {
            IslandMap map = plan.Map;
            Directory.CreateDirectory(k_FarFolder);
            Texture2D colours = IslandColourMap(plan);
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

        static Texture2D IslandColourMap(WorldPlan plan)
        {
            IslandMap map = plan.Map;
            const int scale = 6; // metres per pixel; only seen from far away
            int w = (int)(WorldGrid.k_SizeX / scale), h = (int)(WorldGrid.k_SizeZ / scale);
            var texture = new Texture2D(w, h, TextureFormat.RGB24, true) { name = "IslandColour", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[w * h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = (i + 0.5f) * scale, z = (j + 0.5f) * scale;
                float height = map.Sample(x, z);
                Biome biome = plan.Generator.BiomeAt(x, z, height);
                var layer = k_Layers[k_LayerOfBiome[(int)biome]];
                Color c = Color.Lerp(layer.a, layer.b, 0.5f);
                float rock = Mathf.InverseLerp(30f, 42f, ScatterPlanner.Slope(map, x, z));
                c = Color.Lerp(c, Color.Lerp(k_Layers[3].a, k_Layers[3].b, 0.5f), biome == Biome.Snow ? rock * 0.5f : rock);
                if (biome != Biome.Swamp) c = Color.Lerp(c, k_Layers[0].a, 1f - Mathf.InverseLerp(2.5f, 6f, height));
                if (biome == Biome.Forest) c *= 0.8f; // tree canopy reads darker from afar
                c = Color.Lerp(c, new Color(0.1f, 0.24f, 0.3f), plan.WetMask.Sample(x, z));
                c = Color.Lerp(c, k_Layers[k_DirtLayer].a, plan.RoadMask.Sample(x, z));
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
