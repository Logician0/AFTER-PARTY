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
    /// Editor world generator (Bible 7.5, D-123): seeded tropical island heights, location pads joined by roads,
    /// rivers, one additive scene per land tile with a Unity Terrain (photo textured layers, trees, grass and
    /// plants), a low detail far proxy of every land tile, the turquoise sea, placeholder location blocks and the
    /// Island scene with streaming. Rerun any time: output is identical for a seed.
    /// Run: tools/unity.sh world (Unity closed).
    /// </summary>
    public static class WorldBuilder
    {
        public const int k_Seed = 20261210;
        public const int k_HeightSamplesPerTile = 256;   // 257 heightmap, about 1.95 m spacing
        const int k_AlphamapResolution = 256;     // about 2 m per splat texel
        const int k_DetailResolution = 256;       // about 2 m per grass and plant cell
        const int k_FarStep = 8;                  // far proxy: every 8th sample, about 15.6 m
        const float k_HeightRange = WorldGrid.k_MaxHeight - WorldGrid.k_MinHeight;

        const string k_TileSceneFolder = "Assets/_Game/Scenes/World/Tiles";
        const string k_TerrainFolder = "Assets/_Game/Data/World/Terrain";
        const string k_FarFolder = "Assets/_Game/Data/World/Far";
        const string k_LayerFolder = "Assets/_Game/Art/World/Terrain/Layers";
        const string k_TerrainArt = "Assets/_Game/Art/World/Terrain";
        const string k_LocationFolder = "Assets/_Game/Art/World/Locations";
        const string k_WaterFolder = "Assets/_Game/Data/World/Water";
        public const float k_RiverSkirt = 2f;        // metres beyond the water where the river mesh skirt ends
        public const float k_RiverSkirtDepth = 1.5f; // how far under the water surface the skirt ends
        const string k_IslandNavMesh = "Assets/_Game/Scenes/World/Island/NavMesh_Island.asset";

        /// <summary>
        /// Terrain layers: Poly Haven CC0 photo textures (2k colour and normal), tile size in metres, a colour tint
        /// (the shader's diffuse remap: greener grass, whiter sand) and the colour seen from far away.
        /// </summary>
        static readonly (string name, string texture, float tile, Color tint, Color far)[] k_Layers =
        {
            ("Sand", "coast_sand_01", 5f, new Color(1.5f, 1.45f, 1.55f), new Color(0.76f, 0.66f, 0.55f)),
            ("WetSand", "damp_beach_sand", 5f, new Color(1.1f, 1.08f, 1.02f), new Color(0.52f, 0.47f, 0.39f)),
            ("JungleFloor", "brown_mud_leaves_01", 4f, new Color(0.95f, 1.05f, 0.85f), new Color(0.37f, 0.35f, 0.17f)),
            ("Grass", "leafy_grass", 4f, new Color(0.62f, 0.98f, 0.46f), new Color(0.37f, 0.50f, 0.16f)),
            ("Rock", "mossy_rock", 6f, new Color(1f, 1f, 1f), new Color(0.42f, 0.42f, 0.34f)),
            ("Mud", "forest_leaves_04", 4f, new Color(0.6f, 0.55f, 0.5f), new Color(0.31f, 0.21f, 0.12f)),
            ("Laterite", "red_laterite_soil_stones", 5f, new Color(1f, 1f, 1f), new Color(0.40f, 0.24f, 0.18f)),
            ("Asphalt", "asphalt_02", 6f, new Color(0.9f, 0.9f, 0.9f), new Color(0.24f, 0.24f, 0.24f)),
        };
        const int k_Sand = 0, k_WetSand = 1, k_JungleFloor = 2, k_Grass = 3, k_Rock = 4, k_Mud = 5, k_Laterite = 6, k_Asphalt = 7;

        /// <summary>Main terrain layer per biome index.</summary>
        static readonly int[] k_LayerOfBiome = { k_WetSand, k_Sand, k_Grass, k_Grass, k_Grass, k_Rock, k_Grass, k_Mud };

        /// <summary>Colour of each biome seen from far away (tree canopy included), index = Biome.</summary>
        static readonly Color[] k_FarBiome =
        {
            new Color(0.52f, 0.47f, 0.39f), new Color(0.76f, 0.66f, 0.55f), new Color(0.13f, 0.27f, 0.08f), new Color(0.35f, 0.48f, 0.16f),
            new Color(0.14f, 0.29f, 0.10f), new Color(0.42f, 0.42f, 0.34f), new Color(0.40f, 0.48f, 0.17f), new Color(0.2f, 0.28f, 0.12f),
        };

        /// <summary>Locations whose pad is paved; the rest keep grass or farm soil.</summary>
        static bool Paved(string location) => location != WorldPlan.k_Mansion && location != "Rural Farm" && location != "Survivor Settlement"
                                              && location != "Radio Tower" && !location.StartsWith("Lighthouse");

        [MenuItem("Game/World/Generate Island World")]
        public static void Build()
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var plan = new WorldPlan(k_Seed, k_HeightSamplesPerTile);
            IslandMap map = plan.Map;
            Vector3 site = plan.MansionSite;

            TerrainLayer[] layers = CreateLayers();
            NatureSet nature = NatureAssets.Create();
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
                      $"{plan.Roads.Count} roads {plan.RoadLength() / 1000f:F1} km, {plan.Locations.Count} locations, {props} trees and rocks, {timer.Elapsed.TotalSeconds:F0} s");
        }

        // ── Terrain layers ───────────────────────────────────────────────────────

        static TerrainLayer[] CreateLayers()
        {
            Directory.CreateDirectory(k_LayerFolder);
            Texture2D mask = FlatMask();
            var result = new TerrainLayer[k_Layers.Length];
            for (int i = 0; i < k_Layers.Length; i++)
            {
                string id = k_Layers[i].texture;
                string layerPath = $"{k_LayerFolder}/TL_{k_Layers[i].name}.terrainlayer";
                var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
                if (layer == null)
                {
                    layer = new TerrainLayer();
                    AssetDatabase.CreateAsset(layer, layerPath);
                }
                layer.diffuseTexture = NatureAssets.Texture($"{k_TerrainArt}/{id}/{id}_diff_2k.jpg", normal: false, cutout: false, 2048);
                layer.normalMapTexture = NatureAssets.Texture($"{k_TerrainArt}/{id}/{id}_nor_gl_2k.jpg", normal: true, cutout: false, 2048);
                layer.normalScale = 1f;
                layer.maskMapTexture = mask;
                layer.tileSize = new Vector2(k_Layers[i].tile, k_Layers[i].tile);
                layer.smoothness = 0f;
                Color tint = k_Layers[i].tint;
                layer.diffuseRemapMin = Vector4.zero;
                layer.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
                EditorUtility.SetDirty(layer);
                result[i] = layer;
            }
            return result;
        }

        /// <summary>Terrain mask map (metallic 0, occlusion 1, height 0.5, smoothness 0.12) so JPG colour maps never read as glossy.</summary>
        static Texture2D FlatMask()
        {
            string path = $"{k_LayerFolder}/T_TerrainMask.asset";
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { name = "TerrainMask" };
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(0f, 1f, 0.5f, 0.12f);
            texture.SetPixels(pixels);
            texture.Apply();
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(texture, path);
                return texture;
            }
            EditorUtility.CopySerialized(texture, existing);
            return existing;
        }

        // ── Tiles ────────────────────────────────────────────────────────────────

        static string BuildTileScene(Vector2Int tile, WorldPlan plan, TerrainLayer[] layers, NatureSet nature, ref int props)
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
            PaintDetails(tile, plan, data, nature);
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
            terrain.treeDistance = 450f;
            terrain.treeBillboardDistance = 450f; // mesh trees: no billboards, culled at treeDistance
            terrain.detailObjectDistance = 90f;
            terrain.detailObjectDensity = 1f;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            Directory.CreateDirectory(k_TileSceneFolder);
            string scenePath = $"{k_TileSceneFolder}/{name}.unity";
            if (!EditorSceneManager.SaveScene(scene, scenePath))
                throw new System.Exception("[WorldBuilder] Could not save " + scenePath);
            return scenePath;
        }

        /// <summary>
        /// Splat weights (Bible 7.5): the biome's main layer with noise patches of a second layer, farm fields,
        /// rock on cliffs, sand and wet sand at the water, paved or grass pads, asphalt roads with soil shoulders, mud in rivers.
        /// </summary>
        static float[,,] Splat(Vector2Int tile, WorldPlan plan, int layerCount)
        {
            IslandMap map = plan.Map;
            var weights = new float[k_AlphamapResolution, k_AlphamapResolution, layerCount];
            var w = new float[layerCount];
            float texel = WorldGrid.k_TileSize / (k_AlphamapResolution - 1);
            Vector3 origin = WorldGrid.TileOrigin(tile);
            void Paint(int layer, float amount)
            {
                amount = Mathf.Clamp01(amount);
                for (int l = 0; l < layerCount; l++) w[l] *= 1f - amount;
                w[layer] += amount;
            }
            for (int j = 0; j < k_AlphamapResolution; j++)
            for (int i = 0; i < k_AlphamapResolution; i++)
            {
                float x = origin.x + i * texel, z = origin.z + j * texel;
                float h = map.Sample(x, z);
                Biome biome = plan.Generator.BiomeAt(x, z, h);
                float patch = Mathf.PerlinNoise(x * 0.011f + 31.7f, z * 0.011f + 11.3f), fine = Mathf.PerlinNoise(x * 0.045f + 7.1f, z * 0.045f + 3.9f);
                System.Array.Clear(w, 0, layerCount);
                w[k_LayerOfBiome[(int)biome]] = 1f;
                switch (biome)
                {
                    case Biome.Jungle: Paint(k_JungleFloor, Smooth(0.42f, 0.62f, patch)); Paint(k_Mud, Smooth(0.74f, 0.86f, fine) * 0.5f); break;
                    case Biome.Highland: Paint(k_JungleFloor, Smooth(0.45f, 0.65f, patch)); Paint(k_Rock, Smooth(0.7f, 0.85f, fine)); break;
                    case Biome.Grassland: Paint(k_JungleFloor, Smooth(0.62f, 0.8f, patch) * 0.8f); Paint(k_Laterite, Smooth(0.78f, 0.9f, fine) * 0.7f); break;
                    case Biome.Farmland: Paint(k_Laterite, FarmField(x, z)); break;
                    case Biome.Peak: Paint(k_Grass, Smooth(0.6f, 0.75f, patch) * 0.7f); break;
                    case Biome.Mangrove: Paint(k_WetSand, Smooth(0.55f, 0.7f, patch) * 0.7f); break;
                }
                Paint(k_Rock, Smooth(28f, 38f, ScatterPlanner.Slope(map, x, z)));
                if (biome != Biome.Mangrove) Paint(k_Sand, 1f - Smooth(2.4f, 4.2f, h + (fine - 0.5f) * 1.2f));
                Paint(k_WetSand, 1f - Smooth(0.2f, 1.1f, h));
                if (plan.TryGetPad(x, z, 2f, out Location pad)) Paint(Paved(pad.Name) ? k_Asphalt : pad.Name == "Rural Farm" ? k_Laterite : k_Grass, 1f);
                float road = plan.RoadMask.Sample(x, z);
                Paint(k_Laterite, Smooth(0.05f, 0.35f, road));
                Paint(k_Asphalt, Smooth(0.45f, 0.75f, road));
                Paint(k_Mud, plan.WetMask.Sample(x, z) * (1f - road));
                float sum = 0f;
                for (int l = 0; l < layerCount; l++) sum += w[l];
                for (int l = 0; l < layerCount; l++) weights[j, i, l] = w[l] / sum;
            }
            return weights;
        }

        static float Smooth(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        /// <summary>1 on ploughed field parcels (a rotated 60 by 40 m grid, about half the parcels), 0 on grass and field edges.</summary>
        static float FarmField(float x, float z)
        {
            const float angle = 0.35f, sizeU = 60f, sizeV = 40f;
            float u = x * Mathf.Cos(angle) + z * Mathf.Sin(angle), v = -x * Mathf.Sin(angle) + z * Mathf.Cos(angle);
            int pu = Mathf.FloorToInt(u / sizeU), pv = Mathf.FloorToInt(v / sizeV);
            if ((((pu * 73856093) ^ (pv * 19349663)) & 0xFF) % 5 >= 3) return 0f;
            float du = Mathf.Min(u - pu * sizeU, (pu + 1) * sizeU - u), dv = Mathf.Min(v - pv * sizeV, (pv + 1) * sizeV - v);
            return Smooth(2f, 4f, Mathf.Min(du, dv));
        }

        /// <summary>
        /// Ground cover as terrain detail (instance counts per 2 m cell): grass in open ground, ferns and broadleaf
        /// plants in the jungle, pebbles on the peak. Kept off pads, roads, rivers, beaches, fields and cliffs.
        /// </summary>
        static void PaintDetails(Vector2Int tile, WorldPlan plan, TerrainData data, NatureSet nature)
        {
            IslandMap map = plan.Map;
            data.detailPrototypes = nature.Details;
            data.SetDetailResolution(k_DetailResolution, 32);
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            data.wavingGrassTint = new Color(0.85f, 0.95f, 0.75f);
            data.wavingGrassStrength = 0.25f;
            data.wavingGrassAmount = 0.3f;
            data.wavingGrassSpeed = 0.4f;
            int kinds = nature.Details.Length;
            var layers = new int[kinds][,];
            for (int k = 0; k < kinds; k++) layers[k] = new int[k_DetailResolution, k_DetailResolution];
            float cell = WorldGrid.k_TileSize / k_DetailResolution;
            Vector3 origin = WorldGrid.TileOrigin(tile);
            for (int j = 0; j < k_DetailResolution; j++)
            for (int i = 0; i < k_DetailResolution; i++)
            {
                float x = origin.x + (i + 0.5f) * cell, z = origin.z + (j + 0.5f) * cell;
                float h = map.Sample(x, z);
                if (h < 2.6f || plan.RoadMask.Sample(x, z) > 0.03f || plan.WetMask.Sample(x, z) > 0.05f || plan.TryGetPad(x, z, 3f, out _)) continue;
                float slope = ScatterPlanner.Slope(map, x, z);
                if (slope > 36f) continue;
                Biome biome = plan.Generator.BiomeAt(x, z, h);
                float patch = Mathf.PerlinNoise(x * 0.03f + 5.3f, z * 0.03f + 9.1f);
                int gx = Mathf.FloorToInt(x / cell), gz = Mathf.FloorToInt(z / cell);
                float roll = Hash01(gx, gz, 1), pick = Hash01(gx, gz, 2);
                int grass = 0;
                switch (biome)
                {
                    case Biome.Beach: grass = patch > 0.6f ? 1 : 0; break;
                    case Biome.Grassland: grass = 2 + Mathf.RoundToInt(patch * 3f); break;
                    case Biome.Farmland: grass = FarmField(x, z) > 0.1f ? 0 : 2 + Mathf.RoundToInt(patch * 2f); break;
                    case Biome.Peak: grass = patch > 0.55f ? 1 : 0; break;
                    case Biome.Mangrove: grass = patch > 0.5f ? 1 : 0; break;
                    default: grass = patch > 0.62f ? 2 : 0; break; // jungle and highland clearings
                }
                layers[(int)DetailKind.Grass][j, i] = grass;
                bool forest = biome == Biome.Jungle || biome == Biome.Highland || biome == Biome.Mangrove;
                if (forest && roll < (biome == Biome.Mangrove ? 0.2f : 0.45f))
                {
                    DetailKind plant = pick < 0.6f ? DetailKind.Fern : pick < 0.82f ? DetailKind.Calathea : DetailKind.Anthurium;
                    layers[(int)plant][j, i] = 1;
                }
                else if ((biome == Biome.Peak && roll < 0.12f) || (biome == Biome.Grassland && roll < 0.01f) || (biome == Biome.Beach && roll < 0.01f))
                {
                    layers[(int)DetailKind.Pebble][j, i] = 1;
                }
                else if (biome == Biome.Grassland && roll < 0.04f)
                {
                    layers[(int)DetailKind.Fern][j, i] = 1;
                }
            }
            for (int k = 0; k < kinds; k++) data.SetDetailLayer(0, 0, k, layers[k]);
        }

        /// <summary>FNV-1a of a string (string.GetHashCode differs between runtimes and runs).</summary>
        static int StableHash(string text)
        {
            uint h = 2166136261u;
            foreach (char ch in text) h = (h ^ ch) * 16777619u;
            return (int)(h & 0x7FFFFFFF);
        }

        static float Hash01(int x, int z, uint channel)
        {
            uint h = unchecked((uint)k_Seed * 0x9E3779B1u) ^ (uint)x * 0x85EBCA77u ^ (uint)z * 0xC2B2AE3Du ^ channel * 0x27D4EB2Fu;
            h ^= h >> 15; h *= 0x2C1B3C6Du;
            h ^= h >> 12; h *= 0x297A2D39u;
            h ^= h >> 15;
            return (h & 0xFFFFFF) / 16777216f;
        }

        // ── Island scene ─────────────────────────────────────────────────────────

        static void BuildIslandScene(WorldPlan plan, List<Vector2Int> landTiles)
        {
            Vector3 site = plan.MansionSite;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MansionSliceBuilder.BuildLighting();
            // Tropical daylight for the island (D-123): high warm white sun, blue sky fill.
            Light sun = RenderSettings.sun;
            sun.name = "Sun (tropical day)";
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.6f;
            sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.68f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.52f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.14f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00032f;
            RenderSettings.fogColor = new Color(0.7f, 0.8f, 0.9f);
            Directory.CreateDirectory(k_WaterFolder);
            RenderSettings.skybox = Sky();

            Texture2D ripples = WaterNormal();
            BuildOcean(plan, ripples);
            BuildRivers(plan, ripples);
            BuildLocations(plan);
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
            CallPipeline("ApplyIslandLook"); // URP volume (tonemapping, bloom, colour) and camera post processing

            Directory.CreateDirectory(Path.GetDirectoryName(MansionSliceBuilder.k_IslandScenePath)!);
            if (!EditorSceneManager.SaveScene(scene, MansionSliceBuilder.k_IslandScenePath))
                throw new System.Exception("[WorldBuilder] Could not save the Island scene");
        }

        /// <summary>Scatter trees and rocks as terrain trees (instanced, colliders from the prefabs). Returns the count.</summary>
        static int PlaceProps(Vector2Int tile, WorldPlan plan, TerrainData data, NatureSet nature)
        {
            var prototypes = new TreePrototype[nature.Trees.Length];
            for (int i = 0; i < prototypes.Length; i++) prototypes[i] = new TreePrototype { prefab = nature.Trees[i] };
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
                    prototypeIndex = nature.Prototype(s.Kind, s.Variant),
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
        static void BuildRivers(WorldPlan plan, Texture2D ripples)
        {
            Material water = WaterMaterial($"{k_WaterFolder}/M_River.mat", null, new Color(0.2f, 0.42f, 0.36f, 0.8f), ripples, 60f);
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

        /// <summary>Procedural tropical sky whose lower half matches the hazy sea, so no band shows past the ocean's far clip.</summary>
        static Material Sky()
        {
            string path = $"{k_WaterFolder}/M_Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, path);
            }
            sky.SetColor("_SkyTint", new Color(0.42f, 0.58f, 0.85f));
            sky.SetColor("_GroundColor", new Color(0.36f, 0.55f, 0.62f));
            sky.SetFloat("_AtmosphereThickness", 0.75f);
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_Exposure", 1.25f);
            EditorUtility.SetDirty(sky);
            return sky;
        }

        /// <summary>Tileable ripple normal map (sums of whole-period waves on a torus), written as a PNG and imported as a normal map.</summary>
        static Texture2D WaterNormal()
        {
            const string path = "Assets/_Game/Art/World/Water/T_WaterRipples.png";
            const int size = 256;
            var heights = new float[size * size];
            var random = new System.Random(k_Seed);
            var waves = new (int fx, int fz, float amplitude, float phase)[24];
            for (int k = 0; k < waves.Length; k++)
                waves[k] = (random.Next(-7, 8), random.Next(-7, 8), 1f / (2f + k * 0.4f), (float)random.NextDouble() * Mathf.PI * 2f);
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                float u = i / (float)size * Mathf.PI * 2f, v = j / (float)size * Mathf.PI * 2f, sum = 0f;
                foreach ((int fx, int fz, float amplitude, float phase) in waves) sum += amplitude * Mathf.Sin(fx * u + fz * v + phase);
                heights[j * size + i] = sum;
            }
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            var pixels = new Color[size * size];
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                float dx = heights[j * size + (i + 1) % size] - heights[j * size + (i + size - 1) % size];
                float dz = heights[((j + 1) % size) * size + i] - heights[((j + size - 1) % size) * size + i];
                Vector3 n = new Vector3(-dx * 0.6f, -dz * 0.6f, 1f).normalized;
                pixels[j * size + i] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
            }
            texture.SetPixels(pixels);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return NatureAssets.Texture(path, normal: true, cutout: false, 256);
        }

        /// <summary>
        /// The sea: one large mesh with a world-wide colour map from the sea floor depth (turquoise and see-through over
        /// sand, deep blue and opaque offshore), very smooth for sun glints, with tiled ripple normals.
        /// </summary>
        static void BuildOcean(WorldPlan plan, Texture2D ripples)
        {
            const int scale = 5; // metres per colour texel
            int w = (int)(WorldGrid.k_SizeX / scale), h = (int)(WorldGrid.k_SizeZ / scale);
            var colours = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "SeaColour", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[w * h];
            var shallow = new Color(0.22f, 0.78f, 0.76f);
            var lagoon = new Color(0.05f, 0.5f, 0.62f);
            var deep = new Color(0.02f, 0.16f, 0.32f);
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float depth = -plan.Map.Sample((i + 0.5f) * scale, (j + 0.5f) * scale);
                Color c = depth < 8f ? Color.Lerp(shallow, lagoon, Smooth(0f, 8f, depth)) : Color.Lerp(lagoon, deep, Smooth(8f, 24f, depth));
                c.a = Mathf.Lerp(0.3f, 1f, Smooth(0.3f, 10f, depth));
                pixels[j * w + i] = c;
            }
            colours.SetPixels(pixels);
            colours.Apply(true);
            string texturePath = $"{k_WaterFolder}/T_SeaColour.asset";
            AssetDatabase.DeleteAsset(texturePath);
            AssetDatabase.CreateAsset(colours, texturePath);
            Material water = WaterMaterial($"{k_WaterFolder}/M_Ocean.mat", colours, Color.white, ripples, WorldGrid.k_SizeX / 9f);

            // A 16 by 16 grid reaching 15 km past the map; UVs map the playable area to the colour map (clamped beyond).
            const float margin = 15000f;
            const int n = 17;
            var vertices = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Lerp(-margin, WorldGrid.k_SizeX + margin, i / (n - 1f)), z = Mathf.Lerp(-margin, WorldGrid.k_SizeZ + margin, j / (n - 1f));
                vertices[j * n + i] = new Vector3(x, WorldGrid.k_SeaLevel, z);
                uvs[j * n + i] = new Vector2(x / WorldGrid.k_SizeX, z / WorldGrid.k_SizeZ);
            }
            var triangles = new int[(n - 1) * (n - 1) * 6];
            for (int j = 0, t = 0; j < n - 1; j++)
            for (int i = 0; i < n - 1; i++)
            {
                int v = j * n + i;
                triangles[t++] = v; triangles[t++] = v + n; triangles[t++] = v + 1;
                triangles[t++] = v + 1; triangles[t++] = v + n; triangles[t++] = v + n + 1;
            }
            var mesh = new Mesh { name = "Ocean", vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            string meshPath = $"{k_WaterFolder}/Ocean.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);
            var ocean = new GameObject("Ocean", typeof(MeshFilter), typeof(MeshRenderer));
            ocean.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = ocean.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = water;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Transparent, glossy URP Lit water with ripple normals as a detail map (its own tiling: repeats across the UV range).</summary>
        static Material WaterMaterial(string path, Texture2D colour, Color tint, Texture2D ripples, float rippleRepeats)
        {
            Material material = LoadOrCreateMaterial(path, tint, colour, 0.93f);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetTexture("_DetailNormalMap", ripples);
            material.SetFloat("_DetailNormalMapScale", 0.45f);
            material.SetTextureScale("_DetailAlbedoMap", new Vector2(rippleRepeats, rippleRepeats * (colour != null ? WorldGrid.k_SizeZ / WorldGrid.k_SizeX : 1f)));
            material.EnableKeyword("_DETAIL_MULX2");
            material.SetFloat("_EnvironmentReflections", 1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// Placeholder blocks on every location pad (grey boxes standing in for buildings until real art, BACKLOG B-020):
        /// a few blocks per town pad, a mast for the radio tower, towers for lighthouses, a half sunk bunker, a helipad slab.
        /// </summary>
        static void BuildLocations(WorldPlan plan)
        {
            Material block = LoadOrCreateMaterial($"{k_LocationFolder}/M_PlaceholderBlock.mat", new Color(0.74f, 0.72f, 0.68f), null, 0.1f);
            Material white = LoadOrCreateMaterial($"{k_LocationFolder}/M_PlaceholderWhite.mat", new Color(0.92f, 0.92f, 0.9f), null, 0.2f);
            Material dark = LoadOrCreateMaterial($"{k_LocationFolder}/M_PlaceholderDark.mat", new Color(0.2f, 0.21f, 0.22f), null, 0.15f);
            var root = new GameObject("Locations (placeholder blocks)").transform;
            void Box(Transform parent, string name, Vector3 centre, Vector3 size, Material material, PrimitiveType type = PrimitiveType.Cube)
            {
                GameObject go = GameObject.CreatePrimitive(type);
                go.name = name;
                go.transform.SetParent(parent, false);
                go.transform.position = centre;
                go.transform.localScale = type == PrimitiveType.Cylinder ? new Vector3(size.x, size.y * 0.5f, size.z) : size;
                go.GetComponent<Renderer>().sharedMaterial = material;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            }
            foreach (Location l in plan.Locations)
            {
                if (l.Name == WorldPlan.k_Mansion) continue;
                var parent = new GameObject(l.Name).transform;
                parent.SetParent(root, false);
                Vector3 p = l.Position;
                var random = new System.Random(StableHash(l.Name) ^ k_Seed);
                switch (l.Name)
                {
                    case "Helipad": Box(parent, "Pad", p + Vector3.up * 0.1f, new Vector3(22f, 0.2f, 22f), dark); break;
                    case "Radio Tower":
                        Box(parent, "Hut", p + Vector3.up * 1.5f, new Vector3(6f, 3f, 5f), block);
                        Box(parent, "Mast", p + new Vector3(6f, 22f, 0f), new Vector3(1.2f, 44f, 1.2f), white);
                        break;
                    case "Bunker": Box(parent, "Bunker", p + Vector3.up * 0.6f, new Vector3(12f, 2.4f, 9f), dark); break;
                    default:
                        if (l.Name.StartsWith("Lighthouse"))
                        {
                            Box(parent, "Tower", p + Vector3.up * 11f, new Vector3(4.5f, 22f, 4.5f), white, PrimitiveType.Cylinder);
                            Box(parent, "Keeper House", p + new Vector3(6f, 2f, 2f), new Vector3(6f, 4f, 5f), block);
                            break;
                        }
                        // Grid of building plots; some left open as yards and car parks.
                        int columns = Mathf.Max(1, Mathf.RoundToInt(l.Size.x / 45f)), rows = Mathf.Max(1, Mathf.RoundToInt(l.Size.y / 45f));
                        float cw = l.Size.x / columns, ch = l.Size.y / rows;
                        for (int r = 0; r < rows; r++)
                        for (int c = 0; c < columns; c++)
                        {
                            if (columns * rows > 2 && random.NextDouble() < 0.3) continue;
                            float bw = cw * (0.5f + 0.3f * (float)random.NextDouble()), bd = ch * (0.5f + 0.3f * (float)random.NextDouble());
                            float bh = l.Name == "Rural Farm" || l.Name == "Survivor Settlement" ? 4f + 3f * (float)random.NextDouble() : 6f + 14f * (float)random.NextDouble();
                            var centre = new Vector3(l.Pad.xMin + (c + 0.5f) * cw, p.y + bh * 0.5f, l.Pad.yMin + (r + 0.5f) * ch);
                            Box(parent, $"Block {r * columns + c + 1}", centre, new Vector3(bw, bh, bd), block);
                        }
                        break;
                }
            }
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
                Color c = k_FarBiome[(int)biome];
                if (biome == Biome.Farmland) c = Color.Lerp(c, k_Layers[k_Laterite].far, FarmField(x, z));
                c = Color.Lerp(c, k_Layers[k_Rock].far, Smooth(28f, 38f, ScatterPlanner.Slope(map, x, z)));
                if (biome != Biome.Mangrove) c = Color.Lerp(c, k_Layers[k_Sand].far, 1f - Smooth(2.4f, 4.2f, height));
                c = Color.Lerp(c, new Color(0.15f, 0.4f, 0.38f), plan.WetMask.Sample(x, z));
                c = Color.Lerp(c, k_Layers[k_Asphalt].far, plan.RoadMask.Sample(x, z));
                if (plan.TryGetPad(x, z, 0f, out Location pad) && Paved(pad.Name)) c = k_Layers[k_Asphalt].far;
                pixels[j * w + i] = c;
            }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        /// <summary>Calls a static method of Game.EditorTools.Pipeline.WorldLook in the URP editor assembly (DECISIONS D-005).</summary>
        public static void CallPipeline(string method, params object[] args)
        {
            System.Type type = System.Type.GetType("Game.EditorTools.Pipeline.WorldLook, Game.Editor.Pipeline");
            if (type == null) throw new System.Exception("[WorldBuilder] Game.Editor.Pipeline assembly missing. Is URP installed and compiling?");
            type.GetMethod(method).Invoke(null, args);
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
