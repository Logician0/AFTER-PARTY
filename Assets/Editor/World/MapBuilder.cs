using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.Player;
using Game.UI;
using Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Draws the map of the minimap and the big map from the world plan (D-159): one pixel per metre, with streets,
    /// buildings and relief; lists the places with symbols; writes the grid the route finder uses. All from the plan, so it
    /// needs no world build: <c>tools/unity.sh map</c> puts it into the Island scene and takes pictures.
    /// </summary>
    public static partial class MapBuilder
    {
        public const string k_DataPath = "Assets/_Game/Data/World/Map/MapData.asset";
        const string k_Folder = "Assets/_Game/Data/World/Map";
        const string k_PicturePath = k_Folder + "/IslandMap.png", k_CostPath = k_Folder + "/MapCosts.bytes", k_DetailPath = k_Folder + "/MapDetail.bytes";
        const string k_IconPath = "Assets/_Game/Art/UI/Map/MapIcons.png";
        const string k_RootName = "Map";
        const int k_W = (int)WorldGrid.k_SizeX, k_H = (int)WorldGrid.k_SizeZ; // one pixel per metre
        const int k_Cell = 5;

        static readonly Color k_Deep = new Color(0.13f, 0.21f, 0.28f), k_Shallow = new Color(0.24f, 0.39f, 0.46f), k_River = new Color(0.22f, 0.37f, 0.46f);
        static readonly Color k_City = new Color(0.35f, 0.38f, 0.33f), k_Casing = new Color(0.16f, 0.17f, 0.17f);
        static readonly Color k_Street = new Color(0.80f, 0.80f, 0.77f), k_Highway = new Color(0.90f, 0.78f, 0.48f), k_Path = new Color(0.72f, 0.64f, 0.50f);
        static readonly Color k_House = new Color(0.50f, 0.51f, 0.50f), k_Paved = new Color(0.44f, 0.45f, 0.43f), k_Green = new Color(0.30f, 0.47f, 0.27f), k_Pool = new Color(0.30f, 0.56f, 0.66f);

        /// <summary>Map symbol by place name; the first match counts. Places without a match get no symbol.</summary>
        static readonly (string pattern, MapIcon icon, MapTier tier)[] k_Symbols =
        {
            ("large casino", MapIcon.Casino, MapTier.Main), ("^hotel$", MapIcon.Hotel, MapTier.Main), ("boutique hotel", MapIcon.Hotel, MapTier.Place),
            ("shopping centre", MapIcon.Supermarket, MapTier.Main), ("^nightclub|strip club", MapIcon.Nightclub, MapTier.Place), ("movie theatre|concert stage", MapIcon.Theatre, MapTier.Place),
            ("supermarket|mini-market|convenience|seafood market|wholesale", MapIcon.Supermarket, MapTier.Shop), ("pharmacy", MapIcon.Pharmacy, MapTier.Shop), ("clinic|medical", MapIcon.Hospital, MapTier.Main),
            ("bank branch", MapIcon.Bank, MapTier.Shop), ("fast-food|pizza|street-food", MapIcon.FastFood, MapTier.Shop), ("coffee|caf[ée]|bakery|tea house|ice cream", MapIcon.Cafe, MapTier.Shop),
            ("restaurant|canteen", MapIcon.Restaurant, MapTier.Shop), ("lounge|sports bar|cocktail", MapIcon.Bar, MapTier.Shop), ("clothing|tailor", MapIcon.Clothes, MapTier.Shop), ("electronics", MapIcon.Electronics, MapTier.Shop),
            ("police", MapIcon.Police, MapTier.Main), ("fire station", MapIcon.Fire, MapTier.Main), ("administration building", MapIcon.TownHall, MapTier.Main),
            ("fuel station|fuel dock", MapIcon.Fuel, MapTier.Place), ("vehicle workshop|boat repair|maintenance shop", MapIcon.Workshop, MapTier.Place),
            ("^power station|generator station|water treatment", MapIcon.Power, MapTier.Place), ("^warehouses|depot", MapIcon.Warehouse, MapTier.Place), ("communication tower", MapIcon.RadioTower, MapTier.Main),
            ("emergency shelters", MapIcon.Shelter, MapTier.Place), ("wedding venue", MapIcon.Viewpoint, MapTier.Place), ("yacht club|ferry terminal|boat launch", MapIcon.Marina, MapTier.Place),
            ("golf clubhouse", MapIcon.Golf, MapTier.Place), ("playground|adventure park", MapIcon.Playground, MapTier.Shop), ("pocket park|picnic", MapIcon.Park, MapTier.Shop),
            ("jewellery|shop$|store$", MapIcon.Shop, MapTier.Shop),
        };

        /// <summary>Where the story of the Owner's location list leads (casino, hotel, power, administration, radio).</summary>
        static readonly string[] k_StoryPlaces = { "ENV_033", "ENV_046", "ENV_077", "ENV_122", "ENV_085" };

        static readonly (string name, string shown, MapIcon icon)[] k_Locations =
        {
            (WorldPlan.k_Mansion, "Your base: Crown Mansion", MapIcon.Home), (WorldPlan.k_Airfield, null, MapIcon.Airfield), (WorldPlan.k_Golf, null, MapIcon.Golf), (WorldPlan.k_Villas, null, MapIcon.Town),
            (WorldPlan.k_Park, null, MapIcon.Monument), (WorldPlan.k_Falls, null, MapIcon.Waterfall), (WorldPlan.k_Cabin, null, MapIcon.Shelter), (WorldPlan.k_SummitView, null, MapIcon.Mountain),
            ("Helipad", null, MapIcon.Helipad), ("Radio Tower", null, MapIcon.RadioTower), ("Lighthouse South East", "South East Lighthouse", MapIcon.Lighthouse), ("Lighthouse North West", "North West Lighthouse", MapIcon.Lighthouse),
            ("Main Resort", null, MapIcon.Hotel), ("Yacht Marina", null, MapIcon.Marina), ("Reef Bay", null, MapIcon.Beach), ("Coastal Town", null, MapIcon.Town), ("Island Medical Center", null, MapIcon.Hospital),
            ("Shopping District", null, MapIcon.Shop), ("Industrial Complex", null, MapIcon.Warehouse), ("Power Plant", null, MapIcon.Power), ("Rural Farm", null, MapIcon.Farm),
            ("Survivor Settlement", null, MapIcon.Shelter), ("Research Lab", null, MapIcon.Danger),
        };

        /// <summary>Builds the map, puts it into the Island scene and writes pictures of both maps.</summary>
        public static void Run()
        {
            var plan = new WorldPlan(WorldBuilder.k_Seed, WorldBuilder.k_HeightSamplesPerTile);
            LocationBuilder.PlanCatalogue(plan);
            plan.PlanCity();
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            MapData data = Build(plan); // after the scene: opening one unloads the map again
            GameObject systems = GameObject.Find("Island Systems");
            foreach (IslandMapScreen old in systems.GetComponents<IslandMapScreen>()) Object.DestroyImmediate(old);
            MapNavigator navigator = Attach(systems, data, Object.FindAnyObjectByType<FirstPersonController>());
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new System.Exception("[MapBuilder] Could not save the Island scene");
            MapPictures.Take(navigator, plan);
        }

        /// <summary>Adds the map to the island's systems (again).</summary>
        public static MapNavigator Attach(GameObject systems, MapData data, FirstPersonController player)
        {
            Transform old = systems.transform.Find(k_RootName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(k_RootName);
            go.transform.SetParent(systems.transform, false);
            var navigator = go.AddComponent<MapNavigator>();
            navigator.Configure(data, player);
            go.AddComponent<MiniMap>().Configure(navigator);
            go.AddComponent<IslandMapScreen>().Configure(navigator);
            return navigator;
        }

        public static MapData Build(WorldPlan plan)
        {
            Directory.CreateDirectory(k_Folder);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            File.WriteAllBytes(k_CostPath, Costs(plan));
            File.WriteAllBytes(k_DetailPath, Detail(plan));
            var pixels = Draw(plan);
            var texture = new Texture2D(k_W, k_H, TextureFormat.RGB24, false);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(k_PicturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.Refresh();

            var data = AssetDatabase.LoadAssetAtPath<MapData>(k_DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<MapData>();
                AssetDatabase.CreateAsset(data, k_DataPath);
            }
            data.Map = Import(k_PicturePath, 8192, false);
            data.Icons = Import(k_IconPath, 1024, true);
            data.Costs = AssetDatabase.LoadAssetAtPath<TextAsset>(k_CostPath);
            data.CostWidth = k_W / k_Cell;
            data.Detail = AssetDatabase.LoadAssetAtPath<TextAsset>(k_DetailPath);
            data.WorldSize = new Vector2(k_W, k_H);
            data.Places = Places(plan);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            string kinds = string.Join(", ", data.Places.GroupBy(p => p.Icon).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"));
            Debug.Log($"[MapBuilder] {data.Places.Count} places ({kinds}), {timer.Elapsed.TotalSeconds:F0} s -> {k_DataPath}");
            return data;
        }

        static Texture2D Import(string path, int size, bool alpha)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = size;
            importer.alphaIsTransparency = alpha;
            importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ── Places ───────────────────────────────────────────────────────────────

        static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

        static List<MapPlace> Places(WorldPlan plan)
        {
            var places = new List<MapPlace>();
            void Add(string name, MapIcon icon, MapTier tier, Vector3 at, bool story = false)
            {
                // Two symbols of one kind side by side say nothing more than one; the first, more important one stays.
                float gap = tier == MapTier.Main ? 60f : tier == MapTier.Place ? 80f : 170f;
                int twin = places.FindIndex(p => p.Icon == icon && p.Tier != MapTier.Close && Vector2.Distance(p.World, Flat(at)) < gap);
                if (twin >= 0 && !story && tier == MapTier.Shop) (tier, twin) = (MapTier.Close, -1); // the others show close up
                if (twin < 0) places.Add(new MapPlace { Name = name, Icon = icon, World = Flat(at), Tier = tier, Story = story });
                else if (story) { MapPlace p = places[twin]; p.Story = true; places[twin] = p; }
            }
            foreach ((string name, string shown, MapIcon icon) in k_Locations)
            {
                int i = plan.Locations.FindIndex(l => l.Name == name);
                if (i < 0) Debug.LogWarning($"[MapBuilder] No location {name}");
                else Add(shown ?? name, icon, MapTier.Main, plan.Locations[i].Position, name == WorldPlan.k_Airfield);
            }
            foreach (PlacedEntry place in plan.Places.OrderBy(p => p.Entry.Size == PlaceSize.Small).ThenBy(p => p.Entry.Id, System.StringComparer.Ordinal))
            {
                if (place.Parent >= 0 || place.Entry.Type == Archetype.Interior || place.Entry.Type == Archetype.Natural || place.Entry.Type == Archetype.Route) continue;
                if (place.Entry.District == "Grand Mansion") continue; // all part of the base
                foreach ((string pattern, MapIcon icon, MapTier tier) in k_Symbols)
                {
                    if (!Regex.IsMatch(place.Entry.Name, pattern, RegexOptions.IgnoreCase)) continue;
                    Add(place.Entry.Name, icon, tier, place.Position, k_StoryPlaces.Contains(place.Entry.Id));
                    break;
                }
            }
            foreach (MetroStation station in plan.City.Stations) Add(DistrictMap.DisplayName(station.District) + " metro", MapIcon.Metro, MapTier.Place, station.Entrance);
            foreach (CityLot lot in plan.City.Lots)
            {
                (string name, MapIcon icon)? shown = lot.Kind switch
                {
                    LotKind.Shophouse => (lot.Variant % 4) switch // the four trades of the shop signs
                    {
                        0 => ("Grocery shop", MapIcon.Supermarket), 1 => ("Clothes shop", MapIcon.Clothes), 2 => ("Electronics shop", MapIcon.Electronics), _ => ("Pharmacy", MapIcon.Pharmacy),
                    },
                    LotKind.Restaurant => ("Restaurant", MapIcon.Restaurant), LotKind.Hotel => ("Hotel", MapIcon.Hotel), LotKind.Inn => ("Inn", MapIcon.Hotel),
                    LotKind.Park => ("Park", MapIcon.Park), LotKind.Playground => ("Playground", MapIcon.Playground), LotKind.Workshop => ("Workshop", MapIcon.Workshop),
                    _ => ((string, MapIcon)?)null,
                };
                if (shown is { } s) Add(Title(LocationBuilder.Trade(lot.Kind, lot.Variant)) ?? s.name, s.icon, MapTier.Shop, lot.Position);
            }
            return places;
        }

        /// <summary>FRESH MARKET to Fresh Market.</summary>
        static string Title(string sign) => sign == null ? null : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(sign.ToLowerInvariant());

        // ── Picture ──────────────────────────────────────────────────────────────

        static Color32[] Draw(WorldPlan plan)
        {
            var canvas = new Color[k_W * k_H];
            float At(float x, float z) => plan.Map.Sample(Mathf.Clamp(x, 0f, k_W), Mathf.Clamp(z, 0f, k_H));
            Parallel.For(0, k_H, j =>
            {
                for (int i = 0; i < k_W; i++)
                {
                    float x = i + 0.5f, z = j + 0.5f, height = At(x, z);
                    Color c;
                    if (height < 0f) c = Color.Lerp(k_Shallow, k_Deep, Mathf.Sqrt(Mathf.Clamp01(-height / 14f)));
                    else
                    {
                        c = Land(plan.Generator.BiomeAt(x, z, height));
                        c = Color.Lerp(c, k_City, 0.8f * Mathf.Clamp01(DistrictMap.CityDepth(x, z) / 25f));
                        // Light from the north west gives the hills their shape.
                        float slope = (At(x + 6f, z) - At(x - 6f, z) - At(x, z + 6f) + At(x, z - 6f)) / 17f;
                        c *= Mathf.Clamp(1f - slope * 0.55f, 0.62f, 1.3f);
                        c = Color.Lerp(c, new Color(0.45f, 0.62f, 0.34f), Mathf.Clamp01(1f - GolfPlan.FromFairway(x, z) / 2f));
                        c = Color.Lerp(c, k_River, plan.WetMask.Sample(x, z));
                        if (height < 1.2f) c = Color.Lerp(k_Shallow, c, Mathf.Clamp01(height / 1.2f + 0.3f));
                    }
                    c.a = 1f;
                    canvas[j * k_W + i] = c;
                }
            });

            foreach (Location l in plan.Locations) if (l.Name != WorldPlan.k_Golf && l.Name != WorldPlan.k_Falls && l.Name != WorldPlan.k_SummitView) Box(canvas, l.Position, 0f, l.Size, l.Name == WorldPlan.k_Park ? k_Green : k_Paved, 0.75f);
            Vector3 park = plan.Find(WorldPlan.k_Park).Position;
            for (int j = (int)park.z - 70; j < (int)park.z + 70; j++)
            for (int i = (int)park.x - 95; i < (int)park.x + 95; i++)
            {
                float shore = ParkPlan.FromWater(i + 0.5f - park.x, j + 0.5f - park.z), middle = new Vector2(i + 0.5f - park.x, j + 0.5f - park.z).magnitude;
                if (shore < ParkPlan.k_Promenade) Blend(canvas, j * k_W + i, shore < 0f && middle > ParkPlan.k_IslandRadius ? k_River : shore < 0f ? k_Green : k_Path, 1f);
            }
            Vector3 West(float z) => new Vector3(WorldPlan.k_RunwayX0, 0f, z);
            Vector3 East(float z) => new Vector3(WorldPlan.k_RunwayX1, 0f, z);
            Line(canvas, new List<Vector3> { West(WorldPlan.k_RunwayZ), East(WorldPlan.k_RunwayZ) }, 22f, k_Casing);
            for (float x = WorldPlan.k_RunwayX0 + 20f; x < WorldPlan.k_RunwayX1 - 30f; x += 40f)
                Line(canvas, new List<Vector3> { new Vector3(x, 0f, WorldPlan.k_RunwayZ), new Vector3(x + 20f, 0f, WorldPlan.k_RunwayZ) }, 1f, k_Street);
            Line(canvas, plan.Trail, 1.6f, k_Path);
            foreach (List<Vector3> way in plan.Roads) Line(canvas, way, 5.2f, k_Casing);
            foreach (List<Vector3> way in plan.City.Streets) Line(canvas, way, CityPlanner.k_StreetHalf + 2f, k_Casing);
            foreach (List<Vector3> way in plan.City.Streets) Line(canvas, way, CityPlanner.k_StreetHalf, k_Street);
            foreach (List<Vector3> way in plan.Roads) Line(canvas, way, 3.8f, k_Highway);
            foreach (CityLot lot in plan.City.Lots)
            {
                bool green = lot.Kind == LotKind.Park || lot.Kind == LotKind.Playground, open = lot.Kind == LotKind.Plaza || lot.Kind == LotKind.Parking;
                Building(canvas, lot.Position, lot.Yaw, lot.Size, green ? k_Green : open ? k_Paved : k_House, !green && !open);
            }
            foreach (PlacedEntry place in plan.Places)
            {
                Archetype type = place.Entry.Type;
                if (place.Parent >= 0 || type == Archetype.Interior || type == Archetype.Natural || type == Archetype.Route) continue;
                Building(canvas, place.Position, place.Yaw, place.Footprint, type == Archetype.Pool ? k_Pool : type == Archetype.Yard || type == Archetype.Helipad ? k_Paved : k_House, type != Archetype.Pool && type != Archetype.Yard);
            }

            var pixels = new Color32[canvas.Length];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = canvas[i];
            return pixels;
        }

        static Color Land(Biome biome) => biome switch
        {
            Biome.Beach => new Color(0.72f, 0.66f, 0.50f), Biome.Grassland => new Color(0.36f, 0.45f, 0.28f), Biome.Highland => new Color(0.27f, 0.36f, 0.27f),
            Biome.Peak => new Color(0.46f, 0.45f, 0.43f), Biome.Farmland => new Color(0.47f, 0.45f, 0.29f), Biome.Mangrove => new Color(0.25f, 0.33f, 0.24f),
            Biome.Frost => new Color(0.62f, 0.67f, 0.66f), Biome.Snow => new Color(0.70f, 0.74f, 0.77f), _ => new Color(0.22f, 0.33f, 0.21f),
        };

        static void Blend(Color[] canvas, int k, Color colour, float weight) => canvas[k] = Color.Lerp(canvas[k], colour, weight);

        static void Line(Color[] canvas, List<Vector3> path, float half, Color colour)
        {
            // The widest cover of any segment counts, so joints do not show.
            var cover = new Dictionary<int, float>();
            Along(path, half + 1f, k_W, k_H, 1f, (k, distance) =>
            {
                float w = Mathf.Clamp01(half - distance + 0.5f);
                if (w > 0f && (!cover.TryGetValue(k, out float old) || w > old)) cover[k] = w;
            });
            foreach (KeyValuePair<int, float> pixel in cover) Blend(canvas, pixel.Key, colour, pixel.Value);
        }

        /// <summary>Visits every cell within reach of a line with its distance.</summary>
        static void Along(List<Vector3> path, float reach, int width, int height, float cell, System.Action<int, float> visit)
        {
            for (int s = 0; s < path.Count - 1; s++)
            {
                Vector2 a = Flat(path[s]), b = Flat(path[s + 1]);
                int i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach) / cell)), i1 = Mathf.Min(width - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach) / cell));
                int j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - reach) / cell)), j1 = Mathf.Min(height - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + reach) / cell));
                for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float d = Geometry.DistanceToSegment(new Vector2((i + 0.5f) * cell, (j + 0.5f) * cell), a, b, out float t);
                    if ((s == 0 && t <= 0f) || (s == path.Count - 2 && t >= 1f)) continue; // ways end square, like the streets
                    if (d <= reach) visit(j * width + i, d);
                }
            }
        }

        static void Building(Color[] canvas, Vector3 position, float yaw, Vector2 size, Color colour, bool walls)
        {
            if (walls) Box(canvas, position, yaw, size + Vector2.one * 2f, k_Casing, 0.7f);
            Box(canvas, position, yaw, size, colour, 1f);
        }

        static void Box(Color[] canvas, Vector3 position, float yaw, Vector2 size, Color colour, float weight) =>
            Inside(position, yaw, size + Vector2.one, k_W, k_H, 1f, (k, depth) => Blend(canvas, k, colour, weight * Mathf.Clamp01(depth)));

        /// <summary>Visits every cell inside a turned box with how deep it lies inside.</summary>
        static void Inside(Vector3 position, float yaw, Vector2 size, int width, int height, float cell, System.Action<int, float> visit)
        {
            Vector2 middle = Flat(position), half = size * 0.5f;
            float s = Mathf.Sin(yaw * Mathf.Deg2Rad), c = Mathf.Cos(yaw * Mathf.Deg2Rad), reach = half.magnitude;
            for (int j = Mathf.Max(0, (int)((middle.y - reach) / cell)); j <= Mathf.Min(height - 1, (int)((middle.y + reach) / cell)); j++)
            for (int i = Mathf.Max(0, (int)((middle.x - reach) / cell)); i <= Mathf.Min(width - 1, (int)((middle.x + reach) / cell)); i++)
            {
                Vector2 d = new Vector2((i + 0.5f) * cell, (j + 0.5f) * cell) - middle;
                float depth = Mathf.Min(half.x - Mathf.Abs(d.x * c - d.y * s), half.y - Mathf.Abs(d.x * s + d.y * c));
                if (depth > 0f) visit(j * width + i, depth);
            }
        }

        // ── Route grid ───────────────────────────────────────────────────────────

        /// <summary>What it costs to cross each 5 m cell (MapRoute).</summary>
        static byte[] Costs(WorldPlan plan)
        {
            int w = k_W / k_Cell, h = k_H / k_Cell;
            var costs = new byte[w * h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = (i + 0.5f) * k_Cell, z = (j + 0.5f) * k_Cell, height = plan.Map.Sample(x, z);
                float steep = Mathf.Max(Mathf.Abs(plan.Map.Sample(x + 3f, z) - plan.Map.Sample(x - 3f, z)), Mathf.Abs(plan.Map.Sample(x, z + 3f) - plan.Map.Sample(x, z - 3f))) / 6f;
                costs[j * w + i] = height < -0.5f ? MapRoute.k_Sea : plan.WetMask.Sample(x, z) > 0.5f ? MapRoute.k_River : steep > 0.7f ? MapRoute.k_Steep : DistrictMap.InCityCore(x, z) ? MapRoute.k_City : MapRoute.k_Wild;
            }
            void Block(Vector3 position, float yaw, Vector2 size) => Inside(position, yaw, size + Vector2.one * 4f, w, h, k_Cell, (k, _) => costs[k] = MapRoute.k_Building);
            foreach (CityLot lot in plan.City.Lots) if (lot.Kind != LotKind.Park && lot.Kind != LotKind.Playground && lot.Kind != LotKind.Plaza && lot.Kind != LotKind.Parking) Block(lot.Position, lot.Yaw, lot.Size);
            foreach (PlacedEntry place in plan.Places)
                if (place.Parent < 0 && place.Entry.Type != Archetype.Interior && place.Entry.Type != Archetype.Natural && place.Entry.Type != Archetype.Route && place.Entry.Type != Archetype.Yard && place.Entry.Type != Archetype.Waterfront)
                    Block(place.Position, place.Yaw, place.Footprint);
            // The jungle fences: the way leads through their gates (wide enough that no line slips between two cells).
            foreach (List<Vector3> run in plan.Fence.Runs) Along(run, k_Cell * 0.75f, w, h, k_Cell, (k, _) => costs[k] = MapRoute.k_Building);
            foreach (FenceGate gate in plan.Fence.Gates)
            {
                Vector3 through = Quaternion.Euler(0f, gate.Yaw, 0f) * Vector3.forward * 8f;
                Along(new List<Vector3> { gate.Position - through, gate.Position + through }, k_Cell * 0.75f, w, h, k_Cell, (k, _) => costs[k] = MapRoute.k_City);
            }
            Along(plan.Trail, 3f, w, h, k_Cell, (k, _) => costs[k] = MapRoute.k_Trail);
            foreach (List<Vector3> way in plan.Roads) Along(way, 4f, w, h, k_Cell, (k, _) => costs[k] = MapRoute.k_Road);
            foreach (List<Vector3> way in plan.City.Streets) Along(way, CityPlanner.k_StreetHalf, w, h, k_Cell, (k, _) => costs[k] = MapRoute.k_Trail);
            foreach (List<Vector3> way in plan.City.Streets) Along(way, k_Cell * 0.55f, w, h, k_Cell, (k, _) => costs[k] = MapRoute.k_Road); // the line keeps to the middle
            return costs;
        }
    }
}
