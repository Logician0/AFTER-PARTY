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
        const float k_BladePatchShare = 0.29f;    // blade grass patches per painted density unit (D-141, finer and fuller patches D-155)
        const int k_DetailResolution = 1024;      // 0.49 m per grass cell: 4x the cells of D-129 (Unity draws at most 16 per cell)
        const float k_GrassBoost = 1.25f;         // with the 4x cells: 5x the grass per m² of D-129 (Owner)
        const int k_FarStep = 8;                  // far proxy: every 8th sample, about 15.6 m
        const float k_HeightRange = WorldGrid.k_MaxHeight - WorldGrid.k_MinHeight;

        const string k_TileSceneFolder = "Assets/_Game/Scenes/World/Tiles";
        const string k_TerrainFolder = "Assets/_Game/Data/World/Terrain";
        const string k_FarFolder = "Assets/_Game/Data/World/Far";
        const string k_LayerFolder = "Assets/_Game/Art/World/Terrain/Layers";
        const string k_TerrainArt = "Assets/_Game/Art/World/Terrain";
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
            // The first four meet most often, so they share a terrain pass and interlock by height (Game/Terrain).
            ("Grass", "forrest_ground_01", 3.2f, new Color(0.44f, 0.66f, 0.27f), new Color(0.31f, 0.4f, 0.15f)),
            ("Earth", "grass_path_3", 3.6f, new Color(0.95f, 0.88f, 0.78f), new Color(0.42f, 0.36f, 0.26f)), // D-155
            ("JungleFloor", "brown_mud_leaves_01", 4f, new Color(0.95f, 1.05f, 0.85f), new Color(0.37f, 0.35f, 0.17f)),
            ("Rock", "mossy_rock", 6f, new Color(1f, 1f, 1f), new Color(0.42f, 0.42f, 0.34f)),
            ("Sand", "coast_sand_01", 5f, new Color(1.5f, 1.45f, 1.55f), new Color(0.76f, 0.66f, 0.55f)),
            ("WetSand", "damp_beach_sand", 5f, new Color(1.1f, 1.08f, 1.02f), new Color(0.52f, 0.47f, 0.39f)),
            ("Mud", "forest_leaves_04", 4f, new Color(0.6f, 0.55f, 0.5f), new Color(0.31f, 0.21f, 0.12f)),
            ("Asphalt", "asphalt_02", 6f, new Color(0.9f, 0.9f, 0.9f), new Color(0.24f, 0.24f, 0.24f)),
            ("Laterite", "red_laterite_soil_stones", 5f, new Color(1f, 1f, 1f), new Color(0.40f, 0.24f, 0.18f)),
            ("Snow", "snow_02", 7f, new Color(1.28f, 1.3f, 1.34f), new Color(0.86f, 0.9f, 0.96f)),             // D-154
            ("Frost", "snow_03", 3.5f, new Color(1.1f, 1.12f, 1.16f), new Color(0.6f, 0.64f, 0.62f)),
            ("AlpineRock", "alpine_rock", 11f, new Color(1f, 1f, 1f), new Color(0.33f, 0.34f, 0.36f)),       // tools/art/paint_snow.py
            ("Fairway", "leafy_grass", 3f, new Color(0.62f, 1.02f, 0.4f), new Color(0.38f, 0.56f, 0.19f)),    // mown golf grass
        };
        const int k_Grass = 0, k_Earth = 1, k_JungleFloor = 2, k_Rock = 3, k_Sand = 4, k_WetSand = 5, k_Mud = 6, k_Asphalt = 7, k_Laterite = 8, k_Snow = 9, k_Frost = 10, k_AlpineRock = 11, k_Fairway = 12;

        /// <summary>Main terrain layer per biome index.</summary>
        static readonly int[] k_LayerOfBiome = { k_WetSand, k_Sand, k_Grass, k_Grass, k_Grass, k_Rock, k_Grass, k_Mud, k_Frost, k_Snow };

        /// <summary>Colour of each biome seen from far away (tree canopy included), index = Biome.</summary>
        static readonly Color[] k_FarBiome =
        {
            new Color(0.52f, 0.47f, 0.39f), new Color(0.76f, 0.66f, 0.55f), new Color(0.13f, 0.27f, 0.08f), new Color(0.35f, 0.48f, 0.16f),
            new Color(0.14f, 0.29f, 0.10f), new Color(0.42f, 0.42f, 0.34f), new Color(0.40f, 0.48f, 0.17f), new Color(0.2f, 0.28f, 0.12f),
            new Color(0.55f, 0.6f, 0.58f), new Color(0.86f, 0.9f, 0.96f),
        };

        /// <summary>Locations whose pad is paved; the rest keep grass or farm soil.</summary>
        static bool Paved(string location) => location != WorldPlan.k_Mansion && location != "Rural Farm" && location != "Survivor Settlement"
                                              && location != "Radio Tower" && !location.StartsWith("Lighthouse")
                                              && location != WorldPlan.k_Golf && location != WorldPlan.k_Villas
                                              && location != WorldPlan.k_Park && location != WorldPlan.k_Falls;

        [MenuItem("Game/World/Generate Island World")]
        public static void Build()
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var plan = new WorldPlan(k_Seed, k_HeightSamplesPerTile);
            LocationBuilder.PlanCatalogue(plan); // place footprints first, so trees and grass keep off them (D-145)
            plan.PlanCity();                     // city lots and metro (D-146)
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

        /// <summary>The island's ground material (Game/Terrain, D-155).</summary>
        static Material GroundMaterial()
        {
            string path = $"{k_LayerFolder}/M_Ground.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Game/Terrain"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find("Game/Terrain");
            material.EnableKeyword("_TERRAIN_INSTANCED_PERPIXEL_NORMAL");
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_MASKMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Rebuilds only the terrain of some tiles, to judge the ground and grass without a full world build.</summary>
        internal static void RebuildTiles(WorldPlan plan, IEnumerable<Vector2Int> tiles)
        {
            TerrainLayer[] layers = CreateLayers();
            NatureSet nature = NatureAssets.Create();
            int props = 0;
            foreach (Vector2Int tile in tiles) BuildTileScene(tile, plan, layers, nature, ref props);
            AssetDatabase.SaveAssets();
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
            MetroHoles(tile, plan, data);

            bool cold = IsCold(tile);
            int alphamap = cold ? k_AlphamapResolution * 2 : k_AlphamapResolution; // rock and snow mix finely on the mountain
            float[,,] splat = OnlyUsed(Splat(tile, plan, layers.Length, alphamap), layers, out TerrainLayer[] used);
            data.terrainLayers = used;
            data.alphamapResolution = alphamap;
            data.baseMapResolution = cold ? 1024 : 512;
            data.SetAlphamaps(0, 0, splat);
            props += PlaceProps(tile, plan, data, nature);
            byte[] blades = PaintDetails(tile, plan, data, nature);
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
            terrain.materialTemplate = GroundMaterial();
            terrain.heightmapPixelError = cold ? 2.5f : 6f; // the mountain keeps its edges
            terrain.basemapDistance = cold ? 600f : 300f;
            terrain.shadowCastingMode = ShadowCastingMode.TwoSided;
            terrain.treeDistance = 450f;
            terrain.treeBillboardDistance = 450f; // mesh trees: no billboards, culled at treeDistance
            terrain.detailObjectDistance = 60f; // flowers and ferns; the grass has its own distance (GrassField)
            terrain.detailObjectDensity = 1f;
            string grassPath = $"{k_TerrainFolder}/Grass_{name}.bytes";
            File.WriteAllBytes(grassPath, GrassField.Pack(blades));
            AssetDatabase.ImportAsset(grassPath, ImportAssetOptions.ForceUpdate);
            go.AddComponent<GrassField>().Set(AssetDatabase.LoadAssetAtPath<TextAsset>(grassPath), nature.Blades, k_DetailResolution);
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
        static float[,,] Splat(Vector2Int tile, WorldPlan plan, int layerCount, int resolution)
        {
            IslandMap map = plan.Map;
            var weights = new float[resolution, resolution, layerCount];
            var w = new float[layerCount];
            float texel = WorldGrid.k_TileSize / (resolution - 1);
            Vector3 origin = WorldGrid.TileOrigin(tile);
            void Paint(int layer, float amount)
            {
                amount = Mathf.Clamp01(amount);
                for (int l = 0; l < layerCount; l++) w[l] *= 1f - amount;
                w[layer] += amount;
            }
            for (int j = 0; j < resolution; j++)
            for (int i = 0; i < resolution; i++)
            {
                float x = origin.x + i * texel, z = origin.z + j * texel;
                float h = map.Sample(x, z);
                Biome biome = plan.Generator.BiomeAt(x, z, h);
                if (CityPlanner.IsUrban(plan, x, z) && (biome == Biome.Jungle || biome == Biome.Highland)) biome = Biome.Grassland; // city lawns, not jungle floor
                if (biome == Biome.Frost || biome == Biome.Snow) biome = Biome.Grassland; // what lies under the snow; PaintCold covers it
                float patch = Mathf.PerlinNoise(x * 0.011f + 31.7f, z * 0.011f + 11.3f), fine = Mathf.PerlinNoise(x * 0.045f + 7.1f, z * 0.045f + 3.9f);
                System.Array.Clear(w, 0, layerCount);
                w[k_LayerOfBiome[(int)biome]] = 1f;
                switch (biome)
                {
                    case Biome.Jungle: Paint(k_JungleFloor, Smooth(0.42f, 0.62f, patch)); Paint(k_Mud, Smooth(0.74f, 0.86f, fine) * 0.5f); break;
                    case Biome.Highland: Paint(k_JungleFloor, Smooth(0.45f, 0.65f, patch)); Paint(k_Rock, Smooth(0.7f, 0.85f, fine)); break;
                    case Biome.Grassland: Paint(k_JungleFloor, Smooth(0.62f, 0.8f, patch) * 0.6f); Paint(k_Earth, plan.Worn(x, z)); break;
                    case Biome.Farmland: Paint(k_Laterite, FarmField(x, z)); break;
                    case Biome.Peak: Paint(k_Grass, Smooth(0.6f, 0.75f, patch) * 0.7f); break;
                    case Biome.Mangrove: Paint(k_WetSand, Smooth(0.55f, 0.7f, patch) * 0.7f); break;
                }
                float cold = SnowMountain.Cold(x, h, z);
                if (cold <= 0.02f) Paint(k_Rock, Smooth(28f, 38f, ScatterPlanner.Slope(map, x, z)));
                else PaintCold(Paint, map, x, z, h, cold);
                if (biome != Biome.Mangrove && cold < 0.5f) Paint(k_Sand, 1f - Smooth(2.4f, 4.2f, h + (fine - 0.5f) * 1.2f));
                Paint(cold < 0.5f ? k_WetSand : k_AlpineRock, 1f - Smooth(0.2f, 1.1f, h)); // the sea keeps the icy shore bare
                if (plan.OnSoil(x, z)) { Paint(k_Earth, 1f); Paint(k_Mud, Smooth(0.45f, 0.7f, fine) * 0.35f); }  // playgrounds are bare earth
                else if (plan.InPlace(x, z, 0.8f)) Paint(k_Earth, 0.7f); // trodden round the houses
                float fairway = GolfPlan.FromFairway(x, z);
                if (fairway < 6f)
                {
                    Paint(k_Grass, 1f - Smooth(0f, 6f, fairway + (fine - 0.5f) * 6f));
                    Paint(k_Fairway, (1f - Smooth(-1.5f, 0.5f, fairway)) * (GolfPlan.Stripe(x, z) ? 1f : 0.45f)); // mown in bands
                    Paint(k_Sand, 1f - Smooth(-0.4f, 0.6f, GolfPlan.FromBunker(x, z)));
                }
                if (fairway < 30f) Paint(k_Asphalt, 1f - Smooth(-0.3f, 0.5f, GolfPlan.FromPath(x, z))); // cart paths
                if (plan.TryGetPad(x, z, 2f, out Location pad)) Paint(IsMountain(pad.Name) ? k_Snow : Paved(pad.Name) ? k_Asphalt : pad.Name == "Rural Farm" ? k_Laterite : k_Grass, 1f);
                if (pad.Name == WorldPlan.k_Park) Paint(k_WetSand, 1f - Smooth(-1f, 1f, ParkPlan.FromWater(x - pad.Position.x, z - pad.Position.z))); // lake bed
                float road = plan.RoadMask.Sample(x, z);
                if (cold > 0.4f)
                {
                    Paint(k_Frost, Smooth(0.05f, 0.35f, road));                            // a snowed up track
                    Paint(k_AlpineRock, Smooth(0.5f, 0.9f, road) * Smooth(0.35f, 0.6f, fine) * 0.6f);
                    Paint(k_Snow, Smooth(0.95f, 1f, road) * 0.35f);
                }
                else
                {
                    Paint(k_Earth, Smooth(0.1f, 0.5f, road + (fine - 0.5f) * 0.3f) * 0.9f);
                    Paint(k_Asphalt, Smooth(0.45f, 0.75f, road));
                }
                float trail = plan.TrailMask.Sample(x, z);
                Paint(k_Frost, Smooth(0.1f, 0.6f, trail));
                Paint(k_AlpineRock, Smooth(0.5f, 0.95f, trail) * Smooth(0.4f, 0.7f, fine) * 0.45f);
                Paint(k_Mud, plan.WetMask.Sample(x, z) * (1f - road) * (1f - Smooth(26f, 36f, ScatterPlanner.Slope(map, x, z)))); // the gorge walls stay rock
                float sum = 0f;
                for (int l = 0; l < layerCount; l++) sum += w[l];
                for (int l = 0; l < layerCount; l++) weights[j, i, l] = w[l] / sum;
            }
            return weights;
        }

        static bool IsMountain(string location) => location == WorldPlan.k_Cabin || location == WorldPlan.k_SummitView;

        /// <summary>True for tiles the snow mountain reaches.</summary>
        internal static bool IsCold(Vector2Int tile)
        {
            Vector3 o = WorldGrid.TileOrigin(tile);
            return SnowMountain.k_Area.Overlaps(new Rect(o.x, o.z, WorldGrid.k_TileSize, WorldGrid.k_TileSize));
        }

        /// <summary>
        /// Ground of the snow mountain (D-154): the island's own ground gives way to frosted earth in patches, then to snow;
        /// rock stands out where the slope is too steep for snow, streaked along the ledges, and is dusted white higher up.
        /// </summary>
        static void PaintCold(System.Action<int, float> paint, IslandMap map, float x, float z, float h, float cold)
        {
            float slope = ScatterPlanner.Slope(map, x, z);
            float broad = SnowMountain.Noise(x * 0.035f, z * 0.035f) - 0.5f, fine = SnowMountain.Noise(x * 0.17f + 8f, z * 0.17f) - 0.5f;
            float ledge = SnowMountain.Noise(x * 0.02f + z * 0.02f, h * 0.22f) - 0.5f; // snow stays on the beds of the rock
            paint(k_Rock, Smooth(28f, 38f, slope) * (1f - Smooth(0.1f, 0.4f, cold)));
            paint(k_Frost, Smooth(SnowMountain.k_FrostFrom - 0.14f, SnowMountain.k_FrostFrom + 0.16f, cold + broad * 0.3f + fine * 0.2f));
            paint(k_Snow, Smooth(SnowMountain.k_SnowFrom - 0.2f, SnowMountain.k_SnowFrom + 0.14f, cold + broad * 0.35f + fine * 0.3f));
            float bare = Smooth(39f, 50f, slope + broad * 14f + fine * 12f + ledge * 16f);
            paint(k_AlpineRock, bare * Smooth(0.15f, 0.45f, cold));
            paint(k_Snow, bare * Smooth(0.5f, 0.9f, cold) * Smooth(0.05f, 0.3f, ledge + fine * 0.6f) * 0.55f);
        }

        /// <summary>Drops the layers a tile does not show: every four layers cost the terrain another pass.</summary>
        static float[,,] OnlyUsed(float[,,] weights, TerrainLayer[] layers, out TerrainLayer[] used)
        {
            int h = weights.GetLength(0), w = weights.GetLength(1);
            var keep = new List<int>();
            for (int l = 0; l < layers.Length; l++)
            {
                float most = 0f;
                for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) most = Mathf.Max(most, weights[j, i, l]);
                if (most > 0.04f) keep.Add(l);
            }
            used = new TerrainLayer[keep.Count];
            var result = new float[h, w, keep.Count];
            for (int k = 0; k < keep.Count; k++) used[k] = layers[keep[k]];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float sum = 0f;
                for (int k = 0; k < keep.Count; k++) sum += weights[j, i, keep[k]];
                for (int k = 0; k < keep.Count; k++) result[j, i, k] = weights[j, i, keep[k]] / sum;
            }
            return result;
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
        /// Ground cover as terrain detail (instance counts per 1 m cell): grass in open ground, ferns and broadleaf
        /// plants in the jungle, pebbles on the peak. Kept off pads, roads, rivers, beaches, fields and cliffs.
        /// </summary>
        static byte[] PaintDetails(Vector2Int tile, WorldPlan plan, TerrainData data, NatureSet nature)
        {
            IslandMap map = plan.Map;
            data.detailPrototypes = nature.Details;
            data.SetDetailResolution(k_DetailResolution, 32);
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            data.wavingGrassTint = new Color(0.82f, 0.86f, 0.7f);
            data.wavingGrassStrength = 0.3f;
            data.wavingGrassAmount = 0.35f;
            data.wavingGrassSpeed = 0.35f;
            int kinds = nature.Details.Length + nature.Blades.Length;
            var layers = new int[kinds][,];
            for (int k = 0; k < kinds; k++) layers[k] = new int[k_DetailResolution, k_DetailResolution];
            float cell = WorldGrid.k_TileSize / k_DetailResolution;
            Vector3 origin = WorldGrid.TileOrigin(tile);
            for (int j = 0; j < k_DetailResolution; j++)
            for (int i = 0; i < k_DetailResolution; i++)
            {
                float x = origin.x + (i + 0.5f) * cell, z = origin.z + (j + 0.5f) * cell;
                float h = map.Sample(x, z);
                if (h < 1.8f || plan.InPlace(x, z, 0.5f)) continue;
                bool parkLawn = false;
                if (plan.TryGetPad(x, z, 0.5f, out Location on))
                {
                    parkLawn = on.Name == WorldPlan.k_Park && LocationBuilder.ParkLawn(plan, new Vector2(x - on.Position.x, z - on.Position.z));
                    if (!parkLawn) continue;
                }
                if (plan.OnSoil(x, z) || GolfPlan.FromPath(x, z) < 0.2f) continue;
                float slope = ScatterPlanner.Slope(map, x, z);
                Biome biome = plan.Generator.BiomeAt(x, z, h);
                float city = plan.CityLand(x, z, h);
                if (city > 0f && (biome == Biome.Jungle || biome == Biome.Highland)) biome = Biome.Grassland; // as in Splat
                int gx = Mathf.FloorToInt(x / cell), gz = Mathf.FloorToInt(z / cell);
                float roll = Hash01(gx, gz, 1), pick = Hash01(gx, gz, 2);
                // Edges fade over metres with a ragged, noisy line instead of stopping dead (Owner, D-139): road
                // shoulders, pads, river banks, steep ground and the beach each give a 0..1 factor.
                float jitter = (Mathf.PerlinNoise(x * 0.35f + 11.3f, z * 0.35f + 2.9f) - 0.5f) * 0.5f;
                float edge = (1f - Smooth(0.02f, 0.5f, plan.RoadMask.Sample(x, z) + jitter * 0.4f))
                             * (1f - Smooth(0.02f, 0.45f, plan.WetMask.Sample(x, z) + jitter * 0.3f))
                             * (1f - Smooth(30f, 42f, slope + jitter * 10f))
                             * Smooth(2.2f, 4.2f, h + jitter * 1.2f)
                             * (plan.TryGetPad(x, z, 2.5f, out _) ? 0.15f : plan.TryGetPad(x, z, 6f, out _) ? 0.55f : 1f);
                float worn = biome == Biome.Grassland ? plan.Worn(x, z) : 0f;
                edge *= 1f - 0.92f * worn;
                if (parkLawn) edge = 1f;
                if (edge <= 0.01f) continue;
                if (parkLawn || GolfPlan.FromFairway(x, z) < 1.5f) // mown: short blades only, none on greens and in bunkers
                {
                    if (parkLawn || (GolfPlan.FromBunker(x, z) > 0.3f && !OnGreen(x, z))) layers[(int)DetailKind.GrassShort][j, i] = roll < 0.6f ? 2 : 3;
                    continue;
                }
                float cold = SnowMountain.Cold(x, h, z);
                if (cold > 0.04f && FrostGrass(layers, j, i, plan, x, z, h, slope, cold, edge, roll, pick)) continue;
                // Biomes blend: the density is averaged over the cell and four points 7 m away.
                float density = 0f;
                for (int s = 0; s < 5; s++)
                {
                    float sx = x + (s == 1 ? 7f : s == 2 ? -7f : 0f), sz = z + (s == 3 ? 7f : s == 4 ? -7f : 0f);
                    float sh = s == 0 ? h : map.Sample(sx, sz);
                    density += GrassDensity(s == 0 || city > 0f ? biome : plan.Generator.BiomeAt(sx, sz, sh), sx, sz);
                }
                float clump = Mathf.PerlinNoise(x * 0.11f + 1.7f, z * 0.11f + 3.9f);
                density *= 0.2f * k_GrassBoost * (0.75f + 0.5f * clump) * edge;
                // Full grass inside, thinning into a short dry fringe toward the edge.
                float fringe = Mathf.Max(1f - Smooth(0.35f, 0.8f, edge), plan.InPlace(x, z, 1.5f) ? 0.9f : plan.InPlace(x, z, 4f) ? 0.45f : 0f); // kept shorter along walls
                // The main grass splits between two clump shapes in patches; wild tall tufts stand in drifts.
                float inner = density * (1f - fringe);
                float blades = k_BladePatchShare; // blade patches carry 70 to 100 blades each
                float mix = Mathf.PerlinNoise(x * 0.07f + 3.1f, z * 0.07f + 7.7f);
                float tall = Smooth(0.62f, 0.85f, Mathf.PerlinNoise(x * 0.045f + 8.2f, z * 0.045f + 1.4f)) * 0.25f;
                layers[(int)DetailKind.Grass][j, i] = Mathf.Clamp(Mathf.RoundToInt(inner * blades * mix * (1f - tall)), 0, 16);
                layers[(int)DetailKind.GrassB][j, i] = Mathf.Clamp(Mathf.RoundToInt(inner * blades * (1f - mix) * (1f - tall)), 0, 16);
                layers[(int)DetailKind.GrassTall][j, i] = Mathf.Clamp(Mathf.RoundToInt(inner * tall + (roll > 0.992f ? 1f : 0f)), 0, 16);
                layers[(int)DetailKind.GrassShort][j, i] = Mathf.Clamp(Mathf.RoundToInt(density * blades * fringe * 0.8f + (roll < 0.25f * edge ? 1f : 0f)), 0, 16);
                if (biome == Biome.Grassland && slope < 34f && Wildflowers(layers, j, i, x, z, city, worn, edge, pick, Hash01(gx, gz, 3))) continue;
                if (edge < 0.4f) continue; // no plants or pebbles in the fringe
                bool forest = biome == Biome.Jungle || biome == Biome.Highland || biome == Biome.Mangrove;
                if (forest && roll < (biome == Biome.Mangrove ? 0.0125f : 0.0275f))
                {
                    DetailKind plant = pick < 0.6f ? DetailKind.Fern : pick < 0.82f ? DetailKind.Calathea : DetailKind.Anthurium;
                    layers[(int)plant][j, i] = 1;
                }
                else if ((biome == Biome.Peak && roll < 0.0075f) || (biome == Biome.Grassland && roll < 0.000625f) || (biome == Biome.Beach && roll < 0.000625f))
                {
                    layers[(int)DetailKind.Pebble][j, i] = 1;
                }
                else if (biome == Biome.Grassland && roll < 0.0025f) // plant chances are per 0.49 m cell (a quarter of D-129's)
                {
                    layers[(int)DetailKind.Fern][j, i] = 1;
                }
            }
            TreeBases(plan, tile, layers, cell, origin);
            for (int k = 0; k < nature.Details.Length; k++) data.SetDetailLayer(0, 0, k, layers[k]);
            var cells = new byte[nature.Blades.Length * k_DetailResolution * k_DetailResolution];
            int at = 0;
            for (int k = nature.Details.Length; k < kinds; k++)
                foreach (int count in layers[k]) cells[at++] = (byte)count; // row by row
            return cells;
        }

        /// <summary>
        /// White grass of the mountain (Owner, D-154): green blades give way to frosted ones through the frost belt; in the
        /// snow stiff white tufts stand in drifts between bare fields. Returns true where no green grass may grow.
        /// </summary>
        static bool FrostGrass(int[][,] layers, int j, int i, WorldPlan plan, float x, float z, float h, float slope, float cold, float edge, float roll, float pick)
        {
            float white = Smooth(0.04f, 0.3f, cold + (Mathf.PerlinNoise(x * 0.12f, z * 0.12f) - 0.5f) * 0.2f);
            if (pick > white) return false;
            edge *= (1f - Smooth(0.02f, 0.4f, plan.TrailMask.Sample(x, z))) * (1f - Smooth(31f, 40f, slope)) * (1f - 0.8f * Smooth(170f, 235f, h));
            float drift = Mathf.PerlinNoise(x * 0.04f + 2.2f, z * 0.04f + 6.1f), clump = Mathf.PerlinNoise(x * 0.3f + 9f, z * 0.3f + 4f);
            float snow = Smooth(0.35f, 0.75f, cold);
            float lawn = Mathf.Lerp(0.85f, Smooth(0.5f, 0.72f, drift) * 0.6f, snow) * edge * (0.5f + clump);
            layers[(int)DetailKind.FrostGrass][j, i] = Mathf.Clamp(Mathf.FloorToInt(lawn * 3.4f + roll), 0, 8);
            float tufts = Mathf.Lerp(0.05f, 0.09f * Smooth(0.35f, 0.6f, drift) + 0.006f, snow) * edge;
            if (roll < tufts) layers[(int)DetailKind.FrostGrassTall][j, i] = 1 + (int)(pick * 2.4f);
            return true;
        }

        /// <summary>
        /// Flowers and weeds of the open land (Owner, D-155), each kind in drifts of its own: sorrel along thin edges,
        /// broad weeds where the ground is worn, dandelions anywhere, gazanias and periwinkles in the cities, nettles in the tall grass.
        /// </summary>
        static bool Wildflowers(int[][,] layers, int j, int i, float x, float z, float city, float worn, float edge, float pick, float roll)
        {
            float Drift(float scale, float offset, float from) => Smooth(from, from + 0.16f, Mathf.PerlinNoise(x * scale + offset, z * scale + offset * 1.7f));
            float town = city > 0f ? 1f : 0.25f, at = 0f;
            bool Take(DetailKind kind, float chance, int count = 1)
            {
                at += chance;
                if (roll >= at) return false;
                layers[(int)kind][j, i] = count;
                return true;
            }
            return Take(DetailKind.Weed, 0.07f * Smooth(0.1f, 0.3f, worn) * (1f - Smooth(0.6f, 0.9f, worn)))
                   || (edge > 0.12f && (Take(DetailKind.Sorrel, (edge < 0.6f ? 0.2f : 0f) * Drift(0.07f, 13.1f, 0.5f), 1 + (int)(pick * 2.9f))
                   || Take(DetailKind.Dandelion, 0.005f + 0.07f * Drift(0.05f, 41.7f, 0.52f))
                   || Take(DetailKind.Gazania, 0.08f * town * Drift(0.09f, 77.3f, 0.6f))
                   || Take(DetailKind.Periwinkle, 0.07f * town * Drift(0.08f, 101.9f, 0.6f))
                   || Take(DetailKind.Nettle, 0.06f * Drift(0.045f, 8.2f, 0.58f))));
        }

        static bool OnGreen(float x, float z)
        {
            foreach ((Vector2 tee, Vector2 green) in GolfPlan.k_Holes)
                if ((tee - new Vector2(x, z)).sqrMagnitude < 16f || (green - new Vector2(x, z)).sqrMagnitude < GolfPlan.k_GreenRadius * GolfPlan.k_GreenRadius) return true;
            return false;
        }

        /// <summary>
        /// Hides where trunks meet the ground (Owner, D-140): a ring of dense grass round every tree and plant, thickest
        /// at the trunk and thinning outward over a ragged edge, with ferns at the foot of the big jungle trees.
        /// </summary>
        static void TreeBases(WorldPlan plan, Vector2Int tile, int[][,] layers, float cell, Vector3 origin)
        {
            int res = layers[0].GetLength(0);
            foreach (ScatterInstance s in ScatterPlanner.ForTile(plan, tile))
            {
                float radius = s.Kind switch
                {
                    ScatterKind.CanopyTree => 3.5f, ScatterKind.Palm => 2.2f, ScatterKind.SmallTree => 2f,
                    ScatterKind.Understory => 1.4f, _ => 0f, // rocks bed in on their own; mangroves stand in mud
                } * s.Scale;
                if (radius <= 0f || s.Street || SnowMountain.Cold(s.Position.x, s.Position.y, s.Position.z) > 0.1f) continue; // street trees stand in pits and planters
                int ci = Mathf.FloorToInt((s.Position.x - origin.x) / cell), cj = Mathf.FloorToInt((s.Position.z - origin.z) / cell);
                int reach = Mathf.CeilToInt(radius / cell);
                for (int j = Mathf.Max(0, cj - reach); j <= Mathf.Min(res - 1, cj + reach); j++)
                for (int i = Mathf.Max(0, ci - reach); i <= Mathf.Min(res - 1, ci + reach); i++)
                {
                    float x = origin.x + (i + 0.5f) * cell, z = origin.z + (j + 0.5f) * cell;
                    float d = Vector2.Distance(new Vector2(x, z), new Vector2(s.Position.x, s.Position.z));
                    float ragged = radius * (0.75f + 0.5f * Hash01(Mathf.FloorToInt(x / cell), Mathf.FloorToInt(z / cell), 5));
                    if (d > ragged || plan.RoadMask.Sample(x, z) > 0.3f || plan.InPlace(x, z, 0.5f) || plan.OnSoil(x, z)) continue;
                    int want = Mathf.Min(16, Mathf.RoundToInt(Mathf.Lerp(12f, 5f, d / ragged) * k_BladePatchShare * k_GrassBoost));
                    if (want > layers[(int)DetailKind.Grass][j, i]) layers[(int)DetailKind.Grass][j, i] = want;
                    if (d < 1.2f) layers[(int)DetailKind.GrassTall][j, i] = Mathf.Max(layers[(int)DetailKind.GrassTall][j, i], 1); // a few tall tufts hug the trunk
                    layers[(int)DetailKind.GrassShort][j, i] = Mathf.Max(layers[(int)DetailKind.GrassShort][j, i], d < 1.2f ? 3 : 1);
                    if (s.Kind == ScatterKind.CanopyTree && d > 1.2f && Hash01(i + tile.x * res, j + tile.y * res, 6) < 0.05f)
                        layers[(int)DetailKind.Fern][j, i] = 1;
                }
            }
        }

        /// <summary>Grass tufts per 1 m cell for a biome before edges (D-129: at most 16 per cell).</summary>
        static float GrassDensity(Biome biome, float x, float z)
        {
            float patch = Mathf.PerlinNoise(x * 0.03f + 5.3f, z * 0.03f + 9.1f);
            switch (biome)
            {
                case Biome.Beach: return Smooth(0.5f, 0.75f, patch) * 5f;
                case Biome.Grassland: return 12f + 4f * patch;
                case Biome.Farmland: return FarmField(x, z) > 0.1f ? 1.5f : 10f + 4f * patch;
                case Biome.Peak: return Smooth(0.4f, 0.65f, patch) * 8f;
                case Biome.Mangrove: return Smooth(0.4f, 0.6f, patch) * 5f;
                default: return 4f + Smooth(0.4f, 0.7f, patch) * 9f; // jungle and highland clearings
            }
        }

        /// <summary>Cuts the terrain over the top of each metro entrance so the stairs open to the sky (D-146).</summary>
        static void MetroHoles(Vector2Int tile, WorldPlan plan, TerrainData data)
        {
            int res = data.holesResolution;
            bool[,] solid = null;
            Vector3 origin = WorldGrid.TileOrigin(tile);
            float cell = WorldGrid.k_TileSize / res;
            foreach (MetroStation st in plan.City.Stations)
            {
                float yaw = st.EntranceYaw * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
                var side = new Vector2(dir.y, -dir.x);
                var top = new Vector2(st.Entrance.x, st.Entrance.z);
                if (top.x < origin.x - 20f || top.y < origin.z - 20f || top.x > origin.x + WorldGrid.k_TileSize + 20f || top.y > origin.z + WorldGrid.k_TileSize + 20f) continue;
                for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    var p = new Vector2(origin.x + (i + 0.5f) * cell, origin.z + (j + 0.5f) * cell) - top;
                    float along = Vector2.Dot(p, dir), across = Vector2.Dot(p, side);
                    if (along < -0.5f || along > 8f || Mathf.Abs(across) > 2.9f) continue;
                    if (solid == null)
                    {
                        solid = new bool[res, res];
                        for (int a = 0; a < res; a++) for (int b = 0; b < res; b++) solid[a, b] = true;
                    }
                    solid[j, i] = false;
                }
            }
            if (solid != null) data.SetHoles(0, 0, solid);
        }

        /// <summary>FNV-1a of a string (string.GetHashCode differs between runtimes and runs).</summary>
        internal static int StableHash(string text)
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
            // Tropical daylight (D-123, D-129): the sun stands where the HDRI sky's sun is (48 degrees up), the sky
            // gives reflections and haze matched to its horizon gives aerial perspective.
            Light sun = RenderSettings.sun;
            sun.name = "Sun (tropical day)";
            sun.color = new Color(1f, 0.94f, 0.84f);
            sun.intensity = 1.7f;
            sun.transform.rotation = Quaternion.Euler(k_SkySunElevation, -35f, 0f);
            Directory.CreateDirectory(k_WaterFolder);
            RenderSettings.skybox = Sky(sun.transform.forward);
            // Fill from the sky's measured zenith, horizon and ground colours: ambient from the skybox itself would
            // fold the HDRI's sun disk into the fill and flood every shadow.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.6f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.53f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.19f, 0.15f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0009f;
            RenderSettings.fogColor = new Color(0.66f, 0.72f, 0.8f);
            DynamicGI.UpdateEnvironment();

            Texture2D ripples = WaterNormal();
            BuildOcean(plan, ripples);
            BuildRivers(plan, ripples);
            int buildings = LocationBuilder.Build(plan);
            Debug.Log($"[WorldBuilder] {buildings} location buildings");
            buildings += LocationBuilder.BuildCatalogue(plan); // every place of the Owner's list (D-145)
            buildings += LocationBuilder.BuildCity(plan);      // city blocks, streets and metro (D-146)
            LocationBuilder.BuildFences(plan);                 // between the cities and the jungle (D-152)
            WaterfallBuilder.Build(plan);
            VehicleAssets.Place(plan);
            LooseThings.Settle(plan);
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
            GameObject crowds = Characters.ZombiePopulation.Build(plan);
            new GameObject("Island Outbreak").AddComponent<Game.Story.StoryFlagActivator>().Configure(MansionSliceBuilder.k_FlagCctvReviewed, crowds);

            Camera camera = mansion.Player.GetComponentInChildren<Camera>();
            camera.farClipPlane = 3000f;

            var streamer = new GameObject("World Streamer").AddComponent<WorldStreamer>();
            streamer.Configure(mansion.Player.transform, landTiles, proxies);
            IslandSystems.Build(plan, mansion.Player, siteRoot.position);
            IslandStory.Build(plan); // chapters 6 to 8 (D-149)
            CallPipeline("ApplyIslandLook"); // URP volume (tonemapping, bloom, colour) and camera post processing

            Directory.CreateDirectory(Path.GetDirectoryName(MansionSliceBuilder.k_IslandScenePath)!);
            if (!EditorSceneManager.SaveScene(scene, MansionSliceBuilder.k_IslandScenePath))
                throw new System.Exception("[WorldBuilder] Could not save the Island scene");
        }

        /// <summary>Scatter trees and rocks as terrain trees (instanced, colliders from the prefabs). Returns the count.</summary>
        static int PlaceProps(Vector2Int tile, WorldPlan plan, TerrainData data, NatureSet nature)
        {
            // Only the mountain's tiles load its firs and rocks.
            var prototypes = new TreePrototype[IsCold(tile) ? nature.Trees.Length : nature.First[(int)ScatterKind.Fir]];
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
                var vertices = new List<Vector3>();
                var uvs = new List<Vector2>();
                var triangles = new List<int>();
                float along = 0f;
                bool broken = true;
                void Row(Vector3 p, Vector3 across, float half)
                {
                    vertices.Add(p - across * (half + k_RiverSkirt) + Vector3.down * k_RiverSkirtDepth);
                    vertices.Add(p - across * (half + 0.6f));
                    vertices.Add(p + across * (half + 0.6f));
                    vertices.Add(p + across * (half + k_RiverSkirt) + Vector3.down * k_RiverSkirtDepth);
                    for (int c = 0; c < 4; c++) uvs.Add(new Vector2(c / 3f, along / 10f));
                    if (!broken)
                        for (int c = 0; c < 3; c++)
                        {
                            int v = vertices.Count - 8 + c;
                            triangles.AddRange(new[] { v, v + 4, v + 1, v + 1, v + 4, v + 5 });
                        }
                    broken = false;
                }
                int n = river.Path.Count;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = river.Path[i];
                    Vector3 forward = river.Path[Mathf.Min(i + 1, n - 1)] - river.Path[Mathf.Max(i - 1, 0)];
                    forward.y = 0f;
                    Vector3 across = Vector3.Cross(Vector3.up, forward.normalized);
                    if (i > 0) along += Vector3.Distance(p, river.Path[i - 1]);
                    Row(p, across, river.Widths[i] * 0.5f);
                    if (!river.Lips.Contains(i)) continue;
                    // A waterfall: the water runs on over the lip and starts again in the pool below (WaterfallBuilder hangs the sheet).
                    Vector3 down = river.Path[i + 1] - p;
                    float poolY = river.Path[i + 1].y;
                    down.y = 0f;
                    down.Normalize();
                    across = Vector3.Cross(Vector3.up, down);
                    Vector3 lip = p + down * RiverPlanner.k_LipReach;
                    Row(lip, across, river.Widths[i] * 0.5f);
                    broken = true;
                    Row(new Vector3(lip.x, poolY, lip.z) - down * 0.3f, across, river.Widths[i + 1] * 0.5f + 1f);
                }
                var mesh = new Mesh { name = "River_" + r, vertices = vertices.ToArray(), uv = uvs.ToArray(), triangles = triangles.ToArray() };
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

        const string k_SkyTexture = "Assets/_Game/Art/World/Sky/kloofendal_48d_partly_cloudy_puresky_4k.hdr";
        const float k_SkySunU = 0.5951f;        // where the sun is across the HDRI (measured from the image)
        const float k_SkySunElevation = 48f;    // and how high, in degrees

        /// <summary>
        /// Poly Haven CC0 HDRI sky (partly cloudy, D-129) as a panoramic skybox, turned so its sun sits behind the
        /// scene's sun light. The panoramic shader looks up longitude atan2(z, x) plus its rotation.
        /// </summary>
        static Material Sky(Vector3 sunForward)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(k_SkyTexture);
            if (importer == null) throw new FileNotFoundException("[WorldBuilder] Missing " + k_SkyTexture + " (run tools/art/paint_textures.py)");
            if (importer.mipmapEnabled || importer.maxTextureSize != 4096 || importer.wrapModeV != TextureWrapMode.Clamp)
            {
                importer.textureShape = TextureImporterShape.Texture2D;
                importer.mipmapEnabled = false; // mips make a seam where longitude wraps
                importer.maxTextureSize = 4096;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            string path = $"{k_WaterFolder}/M_Sky.mat";
            AssetDatabase.DeleteAsset(path);
            var sky = new Material(Shader.Find("Skybox/Panoramic"));
            AssetDatabase.CreateAsset(sky, path);
            sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(k_SkyTexture));
            Vector3 toSun = -sunForward;
            float lightLongitude = Mathf.Atan2(toSun.z, toSun.x) * Mathf.Rad2Deg;
            sky.SetFloat("_Rotation", Mathf.Repeat(k_SkySunU * 360f - lightLongitude, 360f));
            sky.SetFloat("_Exposure", 1f);
            sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f)); // the shader doubles the tint
            EditorUtility.SetDirty(sky);
            return sky;
        }

        /// <summary>Tileable ripple normal map (sums of whole-period waves on a torus), written as a PNG and imported as a normal map.</summary>
        internal static Texture2D WaterNormal()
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
                // Well inland there is no sea (the shader leaves it out): it would show inside metro stations near the coast (D-158).
                bool Dry(float dx, float dz) => plan.Map.Sample((i + 0.5f) * scale + dx, (j + 0.5f) * scale + dz) > 3f;
                if (Dry(0f, 0f) && Dry(12f, 0f) && Dry(-12f, 0f) && Dry(0f, 12f) && Dry(0f, -12f)) c.a = 0f;
                pixels[j * w + i] = c;
            }
            colours.SetPixels(pixels);
            colours.Apply(true);
            string texturePath = $"{k_WaterFolder}/T_SeaColour.asset";
            AssetDatabase.DeleteAsset(texturePath);
            AssetDatabase.CreateAsset(colours, texturePath);
            Material water = WaterMaterial($"{k_WaterFolder}/M_Ocean.mat", colours, Color.white, ripples, WorldGrid.k_SizeX / 9f);

            // Near the island: one 400 m patch mesh on an 8 m grid (enough vertices for the swell) repeated over the map
            // and a 600 m margin; beyond it a coarse frame reaching 15 km out. The shader takes the colour map position
            // from world space, so every patch shares one mesh.
            const float patch = 400f, step = 8f, margin = 600f;
            Mesh patchMesh = Grid("OceanPatch", Lines(0f, patch, step), Lines(0f, patch, step), null);
            float x0 = -margin, z0 = -margin, x1 = WorldGrid.k_SizeX + margin, z1 = WorldGrid.k_SizeZ + margin;
            int px = Mathf.CeilToInt((x1 - x0) / patch), pz = Mathf.CeilToInt((z1 - z0) / patch);
            x1 = x0 + px * patch; z1 = z0 + pz * patch;
            var far = new List<float> { -15000f, -7000f, -3000f, -1500f };
            List<float> xs = new List<float>(far) { x0, x1, x1 + 1500f, x1 + 3000f, x1 + 7000f, x1 + 15000f };
            List<float> zs = new List<float>(far) { z0, z1, z1 + 1500f, z1 + 3000f, z1 + 7000f, z1 + 15000f };
            Mesh frame = Grid("OceanFar", xs, zs, new Rect(x0, z0, x1 - x0, z1 - z0));

            var ocean = new GameObject("Ocean").transform;
            void Part(string name, Mesh mesh, Vector3 position)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(ocean, false);
                go.transform.position = position;
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = water;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            Part("Far", frame, Vector3.zero);
            for (int j = 0; j < pz; j++)
            for (int i = 0; i < px; i++)
                Part($"Patch_{i}_{j}", patchMesh, new Vector3(x0 + i * patch, 0f, z0 + j * patch));
        }

        static List<float> Lines(float from, float to, float step)
        {
            var lines = new List<float>();
            for (float v = from; v < to + step * 0.5f; v += step) lines.Add(v);
            return lines;
        }

        /// <summary>Flat grid mesh at sea level on the given lines, leaving out cells inside hole; saved as an asset.</summary>
        static Mesh Grid(string name, List<float> xs, List<float> zs, Rect? hole)
        {
            int nx = xs.Count, nz = zs.Count;
            var vertices = new Vector3[nx * nz];
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
                vertices[j * nx + i] = new Vector3(xs[i], WorldGrid.k_SeaLevel, zs[j]);
            var triangles = new List<int>();
            for (int j = 0; j < nz - 1; j++)
            for (int i = 0; i < nx - 1; i++)
            {
                if (hole.HasValue && hole.Value.Contains(new Vector2((xs[i] + xs[i + 1]) * 0.5f, (zs[j] + zs[j + 1]) * 0.5f))) continue;
                int v = j * nx + i;
                triangles.AddRange(new[] { v, v + nx, v + 1, v + 1, v + nx, v + nx + 1 });
            }
            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(new Vector3(0f, 4f, 0f)); // the swell moves vertices up and down
            mesh.bounds = bounds;
            string meshPath = $"{k_WaterFolder}/{name}.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);
            return mesh;
        }

        /// <summary>
        /// Water on the Game/Water shader (D-140): swell, two ripple layers drifting in different directions, Fresnel
        /// reflection, sun glint, shore foam, a visible underside. Rivers get no swell (the colour map is the sea's).
        /// </summary>
        internal static Material WaterMaterial(string path, Texture2D colour, Color tint, Texture2D ripples, float rippleRepeats)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Game/Water");
            if (material == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            bool sea = colour != null;
            material.SetTexture("_BaseMap", sea ? colour : EditorTextures.White());
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_Ripples", ripples);
            material.SetFloat("_RippleTiling", rippleRepeats);
            material.SetFloat("_RippleStrength", sea ? 0.55f : 0.4f);
            material.SetFloat("_SwellHeight", sea ? 0.32f : 0f);
            material.SetFloat("_Foam", sea ? 1f : 0f);
            material.SetVector("_MapSize", sea ? new Vector4(WorldGrid.k_SizeX, WorldGrid.k_SizeZ, 0f, 0f) : Vector4.zero);
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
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
            foreach (Vector2Int tile in landTiles)
            {
                int farStep = IsCold(tile) ? 2 : k_FarStep, n = k_HeightSamplesPerTile / farStep + 1; // the mountain is seen from everywhere
                string name = WorldGrid.TileName(tile);
                var vertices = new Vector3[n * n];
                var uvs = new Vector2[n * n];
                Vector3 origin = WorldGrid.TileOrigin(tile);
                for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int si = tile.x * k_HeightSamplesPerTile + i * farStep, sj = tile.y * k_HeightSamplesPerTile + j * farStep;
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
                var mesh = new Mesh { name = "Far_" + name, indexFormat = IndexFormat.UInt32, vertices = vertices, uv = uvs, triangles = triangles };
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
            const int scale = 3; // metres per pixel; only seen from far away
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
                float cold = SnowMountain.Cold(x, height, z);
                if (cold <= 0.02f) c = Color.Lerp(c, k_Layers[k_Rock].far, Smooth(28f, 38f, ScatterPlanner.Slope(map, x, z)));
                else
                {
                    if (biome == Biome.Frost || biome == Biome.Snow) c = k_FarBiome[(int)Biome.Jungle];
                    PaintCold((layer, amount) => c = Color.Lerp(c, k_Layers[layer].far, Mathf.Clamp01(amount)), map, x, z, height, cold);
                }
                if (biome != Biome.Mangrove && cold < 0.5f) c = Color.Lerp(c, k_Layers[k_Sand].far, 1f - Smooth(2.4f, 4.2f, height));
                c = Color.Lerp(c, k_FarBiome[(int)Biome.Grassland], plan.CityLand(x, z, height) * (1f - Smooth(26f, 36f, ScatterPlanner.Slope(map, x, z))));
                if (plan.OnSoil(x, z)) c = k_Layers[k_Earth].far;
                c = Color.Lerp(c, k_Layers[k_Fairway].far, 1f - Smooth(-1.5f, 1.5f, GolfPlan.FromFairway(x, z)));
                c = Color.Lerp(c, k_Layers[k_Sand].far, 1f - Smooth(-0.5f, 1f, GolfPlan.FromBunker(x, z)));
                c = Color.Lerp(c, new Color(0.15f, 0.4f, 0.38f), plan.WetMask.Sample(x, z));
                c = Color.Lerp(c, k_Layers[cold > 0.4f ? k_Frost : k_Asphalt].far, plan.RoadMask.Sample(x, z));
                if (plan.TryGetPad(x, z, 0f, out Location pad) && !IsMountain(pad.Name) && Paved(pad.Name)) c = k_Layers[k_Asphalt].far;
                else if (pad.Name == WorldPlan.k_Park) c = ParkPlan.FromWater(x - pad.Position.x, z - pad.Position.z) < 0f ? new Color(0.15f, 0.4f, 0.38f) : k_FarBiome[(int)Biome.Grassland];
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
