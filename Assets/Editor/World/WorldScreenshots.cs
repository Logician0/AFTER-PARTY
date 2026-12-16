using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Renders review shots of the Island scene to docs/screenshots (Bible 31.4): the mansion from the player's
    /// eye and from above, an aerial of the island, and ground views of a road, a river, the jungle, a beach,
    /// the lagoon and the west cliffs. Needs graphics: tools/unity.sh shots.
    /// </summary>
    public static partial class WorldScreenshots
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

            // A roadside wreck (D-138), seen from the road 10 m back.
            GameObject wrecks = GameObject.Find("Road Wrecks");
            if (wrecks != null && wrecks.transform.childCount > 0)
            {
                Transform wreck = wrecks.transform.GetChild(wrecks.transform.childCount / 3);
                Vector3 at = wreck.position;
                Vector3 back = at - wreck.forward * 8f + wreck.right * 5f;
                LoadAround(at);
                Shot("island_wreck_view", Eye(plan, back), Quaternion.LookRotation(Flat(at - back) + Vector3.down * 0.12f), 70f);
            }

            River river = plan.Rivers[0];
            Vector3 w0 = river.Path[river.Path.Count * 2 / 3], w1 = river.Path[river.Path.Count * 2 / 3 + 4];
            Vector3 side = Vector3.Cross(Vector3.up, Flat(w1 - w0)) * 28f;
            if (plan.Map.Sample(w0.x - side.x, w0.z - side.z) > plan.Map.Sample(w0.x + side.x, w0.z + side.z)) side = -side; // the higher bank
            LoadAround(w0);
            Vector3 eye = Eye(plan, w0 + side) + Vector3.up * 3f;
            Shot("island_river_view", eye, Quaternion.LookRotation(w0 + Flat(w1 - w0) * 25f - eye), 75f);

            Vector3 forest = plan.Find("Research Lab").Position + new Vector3(0f, 0f, 120f);
            LoadAround(forest);
            Shot("island_jungle_view", Eye(plan, forest), Quaternion.Euler(2f, 30f, 0f), 75f);

            // South coast below the resort: along the beach, then the lagoon from the air.
            Vector3 beach = Shore(plan, plan.Find("Main Resort").Position, Vector3.back);
            LoadAround(beach);
            Shot("island_beach_view", Eye(plan, beach), Quaternion.Euler(4f, 110f, 0f), 75f);
            Shot("island_lagoon_aerial", beach + new Vector3(-40f, 70f, -150f), Quaternion.Euler(26f, 15f, 0f), 70f);

            // The sea from the shore, and from under it looking back at the beach (D-140; the fog is what
            // UnderwaterView switches on in play).
            Shot("island_sea_view", Eye(plan, beach), Quaternion.Euler(3f, 180f, 0f), 70f);
            Vector3 under = new Vector3(beach.x, -1.6f, beach.z - 30f);
            bool fog = RenderSettings.fog;
            FogMode mode = RenderSettings.fogMode;
            Color colour = RenderSettings.fogColor;
            float density = RenderSettings.fogDensity;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = UnderwaterView.FogColour;
            RenderSettings.fogDensity = UnderwaterView.FogDensity;
            Shot("island_underwater_view", under, Quaternion.Euler(-12f, 0f, 0f), 75f);
            RenderSettings.fog = fog;
            RenderSettings.fogMode = mode;
            RenderSettings.fogColor = colour;
            RenderSettings.fogDensity = density;

            // A meadow at eye height: the first open grassland cell found west to east, away from roads.
            Vector3 meadow = Vector3.zero;
            for (float z = 600f; z < WorldGrid.k_SizeZ - 600f && meadow == Vector3.zero; z += 40f)
            for (float x = 600f; x < WorldGrid.k_SizeX - 600f; x += 40f)
            {
                float h = plan.Map.Sample(x, z);
                if (h > 8f && plan.Generator.BiomeAt(x, z, h) == Biome.Grassland && plan.RoadMask.Sample(x, z) == 0f
                    && ScatterPlanner.Slope(plan.Map, x, z) < 8f && !plan.TryGetPad(x, z, 30f, out _))
                {
                    meadow = new Vector3(x, h, z);
                    break;
                }
            }
            LoadAround(meadow);
            Shot("island_meadow_view", Eye(plan, meadow), Quaternion.Euler(6f, 60f, 0f), 70f);

            // The mansion's cliffs from the sea to the west.
            Vector3 mansion = plan.MansionSite;
            LoadAround(mansion);
            Shot("island_cliffs_from_sea", new Vector3(mansion.x - 260f, 18f, mansion.z - 60f), Quaternion.Euler(2f, 75f, 0f), 70f);
            Debug.Log("[WorldScreenshots] Wrote shots to " + k_Folder);
        }

        /// <summary>One aerial three quarter view of every location's buildings (docs/screenshots/location_*.png).</summary>
        [MenuItem("Game/World/Capture Location Screenshots")]
        public static void CaptureLocations()
        {
            EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            var plan = new WorldPlan(WorldBuilder.k_Seed, WorldBuilder.k_HeightSamplesPerTile);
            foreach (Location l in plan.Locations)
            {
                if (l.Name == WorldPlan.k_Mansion) continue;
                LoadAround(l.Position);
                float reach = Mathf.Max(l.Size.x, l.Size.y, 40f);
                Vector3 eye = l.Position + new Vector3(reach * 0.55f, reach * 0.42f + 6f, -reach * 0.75f);
                Shot("location_" + l.Name.Replace(" ", "_").ToLowerInvariant(), eye, Quaternion.LookRotation(l.Position + Vector3.up * 4f - eye), 60f);
                // Street level view from the pad's south edge.
                Vector3 street = l.Position + new Vector3(-l.Size.x * 0.2f, 1.7f, -l.Size.y * 0.5f - 6f);
                street.y = Mathf.Max(street.y, plan.Map.Sample(street.x, street.z) + 1.7f);
                Shot("location_" + l.Name.Replace(" ", "_").ToLowerInvariant() + "_street", street, Quaternion.LookRotation(l.Position + new Vector3(0f, 5f, 0f) - street), 70f);
            }
            // The marina's piers and yachts from the water.
            Vector3 marina = plan.Find("Yacht Marina").Position;
            Vector3 boat = new Vector3(marina.x + 70f, 30f, marina.z - 190f);
            Shot("location_yacht_marina_from_sea", boat, Quaternion.LookRotation(marina + new Vector3(0f, 0f, -70f) - boat), 60f);
            Debug.Log("[WorldScreenshots] Wrote location shots to " + k_Folder);
        }

        /// <summary>One view per kind of listed place in each district (docs/screenshots/place_*.png, D-145).</summary>
        [MenuItem("Game/World/Capture Place Screenshots")]
        public static void CapturePlaces()
        {
            EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            var seen = new System.Collections.Generic.HashSet<string>();
            int shots = 0;
            foreach (PlaceMarker m in Object.FindObjectsByType<PlaceMarker>(FindObjectsSortMode.None))
            {
                if (m.Type == Archetype.Interior || m.Type == Archetype.Natural || m.Type == Archetype.Route) continue;
                if (!seen.Add(m.District + "/" + m.Type) || shots >= 24) continue;
                Transform t = m.transform;
                Vector2 size = CataloguePlanner.Footprint(m.Type);
                float reach = Mathf.Max(size.x, size.y, 12f);
                LoadAround(t.position);
                Vector3 eye = t.TransformPoint(new Vector3(reach * 0.6f, reach * 0.5f + 5f, -reach * 1.1f));
                if (m.Type == Archetype.Waterfront) eye = t.TransformPoint(new Vector3(reach * 0.9f, 8f, reach * 0.3f)); // from the water beside the pier
                Vector3 target = t.position + Vector3.up * Mathf.Min(reach * 0.2f, 6f);
                Shot($"place_{m.Id.ToLowerInvariant()}_{m.Type.ToString().ToLowerInvariant()}", eye, Quaternion.LookRotation(target - eye), 60f);
                Debug.Log($"[WorldScreenshots] place {m.Id} {m.PlaceName} ({m.District}, {m.Type})");
                shots++;
            }
            Debug.Log($"[WorldScreenshots] Wrote {shots} place shots to {k_Folder}");
        }

        /// <summary>Views inside a few enterable buildings (docs/screenshots/interior_*.png), from inside the back wall.</summary>
        [MenuItem("Game/World/Capture Interior Screenshots")]
        public static void CaptureInteriors()
        {
            EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            Transform locations = GameObject.Find("Locations").transform;
            (string building, float storey, float storeyHeight)[] views =
            {
                ("GrandHotel", 0f, 3.4f), ("GrandHotel", 2f, 3.4f), ("House", 0f, 3.1f), ("House", 1f, 3.1f), ("Church", 0f, 0f),
                ("MainTower", 0f, 3.6f), ("MainTower", 2f, 3.6f), ("IslandPlaza", 0f, 6f), ("Warehouse", 0f, 0f), ("Farmhouse", 1f, 3f),
                ("Barracks", 0f, 0f), ("ResearchLab", 1f, 3.8f), ("BeachBar", 0f, 0f), ("ShopRow", 0f, 4f),
            };
            foreach ((string name, float storey, float storeyHeight) in views)
            {
                MeshFilter building = null;
                foreach (MeshFilter m in locations.GetComponentsInChildren<MeshFilter>())
                    if (m.name.EndsWith("_" + name)) { building = m; break; }
                if (building == null) { Debug.LogWarning("[WorldScreenshots] no building " + name); continue; }
                LoadAround(building.transform.position);
                Bounds b = building.sharedMesh.bounds;
                float y = storey * storeyHeight + 1.65f;
                // Frame the furnished area of the storey (its props), from its front edge looking toward the back.
                Transform t = building.transform;
                Bounds room = b;
                bool any = false;
                Transform props = t.Find($"Inside {storey}/Props");
                if (props != null)
                    foreach (Transform prop in props)
                    {
                        Vector3 local = t.InverseTransformPoint(prop.position);
                        if (local.y < storey * storeyHeight - 0.1f || local.y > storey * storeyHeight + Mathf.Max(storeyHeight, 3f) - 0.3f) continue;
                        if (!any) room = new Bounds(local, Vector3.zero);
                        room.Encapsulate(local);
                        any = true;
                    }
                Vector3 eye = t.TransformPoint(new Vector3(room.center.x - room.extents.x * 0.3f, y, room.min.z + 0.4f));
                Vector3 target = t.TransformPoint(new Vector3(room.center.x + room.extents.x * 0.1f, y - 0.6f, room.max.z));
                Shot($"interior_{name.ToLowerInvariant()}_{storey:0}", eye, Quaternion.LookRotation(target - eye), 80f);
            }
            Debug.Log("[WorldScreenshots] Wrote interior shots to " + k_Folder);
        }

        /// <summary>The Crown Mansion master bedroom where the player wakes (docs/screenshots/mansion_bedroom_*.png).</summary>
        [MenuItem("Game/World/Capture Mansion Bedroom Screenshots")]
        public static void CaptureMansion()
        {
            EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            Transform room = GameObject.Find("Master Bedroom (wake up)").transform;
            LoadAround(room.position);
            (string name, Vector3 eye, Vector3 target)[] views =
            {
                ("wake", MansionBedroom.k_WakePosition + Vector3.up * 1.6f, MansionBedroom.k_WakePosition + new Vector3(2.4f, 1.25f, 2.6f)),
                ("bed", new Vector3(-0.55f, 1.6f, 1.0f), new Vector3(-5.6f, 1.15f, 3.7f)),
                ("credenza", new Vector3(-3.2f, 1.6f, 1.0f), new Vector3(-2.6f, 1.3f, 6f)),
                ("window", new Vector3(-2.4f, 1.6f, 5.4f), new Vector3(-2.6f, 1.2f, 0f)),
            };
            foreach ((string name, Vector3 eye, Vector3 target) in views)
            {
                Vector3 e = room.TransformPoint(eye), t = room.TransformPoint(target);
                Shot("mansion_bedroom_" + name, e, Quaternion.LookRotation(t - e), 75f);
            }
            // The way out, shut and open, from where the player stands and from the foyer.
            Transform door = GameObject.Find("Door (Wall_West)").transform;
            Vector3 DoorPoint(float across, float height, float away) => door.TransformPoint(new Vector3(across, height, away));
            void Doors(string state)
            {
                foreach ((string name, Vector3 eye, Vector3 target, float fov) in new[]
                {
                    ("room", DoorPoint(0.8f, 1.7f, 2.6f), DoorPoint(0.8f, 1.2f, 0f), 70f),
                    ("handle", DoorPoint(0.35f, 1.5f, 0.8f), DoorPoint(0.8f, 1.08f, 0f), 50f),
                    ("foyer", DoorPoint(0.8f, 1.7f, -2.6f), DoorPoint(0.8f, 1.2f, 0f), 70f),
                })
                    Shot($"mansion_door_{state}_{name}", eye, Quaternion.LookRotation(target - eye), fov);
            }
            Doors("shut");
            door.Find("Leaf 1").Rotate(0f, 100f, 0f, Space.Self);
            door.Find("Leaf 2").Rotate(0f, -100f, 0f, Space.Self);
            Doors("open");
            Debug.Log("[WorldScreenshots] Wrote mansion bedroom shots to " + k_Folder);
        }

        /// <summary>Lineup of the zombie roster mid-stride (docs/screenshots/zombie_roster.png), in a bare test scene.</summary>
        [MenuItem("Game/World/Capture Zombie Roster")]
        public static void CaptureZombies()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(40f, 30f, 0f); // from behind the camera
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.15f);
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 5f;
            ground.GetComponent<Renderer>().sharedMaterial = BuildingMaterials.Textured("M_B_Deck", "brown_planks_05", new Color(0.85f, 0.72f, 0.58f), 2.5f);
            var ids = Game.EditorTools.Characters.ZombieAssets.k_Variants;
            AnimationClip walk = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/Characters/Animations/ZMB_Animations.fbx")
                .OfType<AnimationClip>().First(c => c.name == "Zombie_Walk_Fwd_Loop");
            AnimationMode.StartAnimationMode();
            for (int i = 0; i < ids.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Art/Characters/Humans/Prefabs/ZMB_{ids[i].id}.prefab");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                int row = i / 9, col = i % 9;
                go.transform.SetPositionAndRotation(new Vector3((col - 4f) * 1.2f + row * 0.6f, 0f, row * 2.2f), Quaternion.Euler(0f, 180f + (col - 4f) * 4f, 0f));
                // Editor sampling with humanoid retargeting (the Animator does not tick in a batch editor).
                AnimationMode.SampleAnimationClip(go, walk, walk.length * ((i * 0.13f) % 1f));
            }
            Shot("zombie_roster", new Vector3(0.9f, 2.6f, -10.5f), Quaternion.Euler(9f, 0f, 0f), 50f); // warm up: textures stream in
            Shot("zombie_roster", new Vector3(0.9f, 2.6f, -10.5f), Quaternion.Euler(9f, 0f, 0f), 50f);
            Shot("zombie_roster_close", new Vector3(-3.2f, 1.55f, -2.6f), Quaternion.Euler(4f, 0f, 0f), 40f);
            AnimationMode.StopAnimationMode();
            Debug.Log("[WorldScreenshots] Wrote zombie roster shots to " + k_Folder);
        }

        /// <summary>Animal zombies mid walk and the vehicle set, side by side (D-138), for review.</summary>
        public static void CaptureAnimalsAndVehicles()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(40f, 30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.15f);
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 12f;
            ground.GetComponent<Renderer>().sharedMaterial = BuildingMaterials.Textured("M_B_Deck", "brown_planks_05", new Color(0.85f, 0.72f, 0.58f), 2.5f);

            Game.EditorTools.Characters.AnimalAssets.Build();
            var kinds = Game.EditorTools.Characters.AnimalAssets.k_Kinds;
            AnimationMode.StartAnimationMode();
            for (int i = 0; i < kinds.Length; i++)
            {
                string folder = $"Assets/_Game/Art/Animals/{kinds[i].Id}";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/Prefabs/ZMB_animal_{kinds[i].Id}.prefab");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.SetPositionAndRotation(new Vector3((i - 2f) * 2.6f, 0f, 0f), Quaternion.Euler(0f, 270f, 0f));
                AnimationClip walk = AssetDatabase.LoadAllAssetsAtPath($"{folder}/{kinds[i].Id}.fbx").OfType<AnimationClip>().First(c => c.name == "Walk");
                AnimationMode.SampleAnimationClip(go.GetComponentInChildren<Animator>().gameObject, walk, walk.length * 0.3f);
            }
            Shot("animal_zombies", new Vector3(0f, 1.9f, -8.5f), Quaternion.Euler(9f, 0f, 0f), 55f);
            Shot("animal_zombies", new Vector3(0f, 1.9f, -8.5f), Quaternion.Euler(9f, 0f, 0f), 55f);
            AnimationMode.StopAnimationMode();

            Dictionary<string, GameObject> vehicles = VehicleAssets.BuildPrefabs();
            int n = 0;
            foreach (GameObject prefab in vehicles.Values.Distinct())
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                int row = n / 5, col = n % 5;
                go.transform.SetPositionAndRotation(new Vector3((col - 2f) * 7f, 0f, 14f + row * 13f), Quaternion.Euler(0f, 130f, 0f));
                n++;
            }
            Shot("vehicles", new Vector3(0f, 14f, -12f), Quaternion.Euler(28f, 0f, 0f), 55f);
            Debug.Log("[WorldScreenshots] Wrote animal and vehicle shots to " + k_Folder);
        }

        /// <summary>Walks from a point in a direction until the ground drops to beach height (about 1.5 m above the sea).</summary>
        /// <summary>
        /// The island city (D-146, D-147): district skylines, a street, an open restaurant terrace, each kind of open
        /// lot, shop interiors of every trade, a living room, a light switch, and the metro (entrance, hall, tunnel).
        /// Room lights are switched on for the interior shots.
        /// </summary>
        [MenuItem("Game/World/Capture City Screenshots")]
        public static void CaptureCity()
        {
            EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            var plan = new WorldPlan(WorldBuilder.k_Seed, WorldBuilder.k_HeightSamplesPerTile);
            LocationBuilder.PlanCatalogue(plan);
            plan.PlanCity();
            foreach (District d in new[] { District.EntertainmentDistrict, District.YachtMarina, District.ServiceDistrict, District.MillionaireVillas })
            {
                Vector3 sum = Vector3.zero;
                int n = 0;
                foreach (CityLot l in plan.City.Lots) if (l.District == d) { sum += l.Position; n++; }
                if (n == 0) continue;
                Vector3 centre = sum / n;
                LoadAround(centre);
                Vector3 eye = centre + new Vector3(-140f, 95f, -170f);
                Shot("city_" + d.ToString().ToLowerInvariant() + "_aerial", eye, Quaternion.LookRotation(centre - eye), 55f);
            }
            // Street level along the longest street.
            List<Vector3> longest = plan.City.Streets[0];
            foreach (List<Vector3> s in plan.City.Streets) if (s.Count > longest.Count) longest = s;
            Vector3 a = CityPlanner.At(longest, 60f), b = CityPlanner.At(longest, 140f);
            Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized);
            LoadAround(a);
            Vector3 street = a + side * 7.5f + Vector3.up * 1.8f;
            Shot("city_street_level", street, Quaternion.LookRotation(b + side * 2f + Vector3.up * 4f - street), 70f);

            bool Lot(LotKind kind, int variant, out CityLot found)
            {
                foreach (CityLot l in plan.City.Lots)
                    if (l.Kind == kind && (variant < 0 || l.Variant == variant)) { found = l; return true; }
                found = default;
                return false;
            }
            Vector3 P(CityLot l, Vector3 local) => l.Position + Quaternion.Euler(0f, l.Yaw, 0f) * local;
            void Look(string name, CityLot l, Vector3 eye, Vector3 at, float fov, bool lights)
            {
                LoadAround(l.Position);
                if (lights) LightsOn(l.Position, Mathf.Max(l.Size.x, l.Size.y));
                Vector3 e = P(l, eye);
                Shot(name, e, Quaternion.LookRotation(P(l, at) - e), fov);
            }
            if (Lot(LotKind.Restaurant, -1, out CityLot r))
                Look("city_restaurant_terrace", r, new Vector3(8f, 2.6f, -r.Size.y * 0.5f - 9f), new Vector3(0f, 1.2f, -r.Size.y * 0.5f - 2f), 65f, false);
            foreach (LotKind open in new[] { LotKind.Park, LotKind.Playground, LotKind.Plaza, LotKind.Parking })
                if (Lot(open, -1, out CityLot o))
                    Look("city_" + open.ToString().ToLowerInvariant(), o, new Vector3(-o.Size.x * 0.55f, 7f, -o.Size.y * 0.75f), new Vector3(0f, 0.5f, 0f), 60f, false);
            for (int v = 0; v < 4; v++)
                if (Lot(LotKind.Shophouse, v, out CityLot shop))
                    Look("city_shop_" + ((SignArt.Style)v).ToString().ToLowerInvariant(), shop, new Vector3(-shop.Size.x * 0.32f, 1.65f, -shop.Size.y * 0.5f + 0.9f),
                        new Vector3(shop.Size.x * 0.2f, 0.9f, shop.Size.y * 0.3f), 75f, true);
            if (Lot(LotKind.Restaurant, -1, out CityLot bar))
                Look("city_restaurant_inside", bar, new Vector3(-bar.Size.x * 0.32f, 1.65f, -bar.Size.y * 0.5f + 0.9f), new Vector3(bar.Size.x * 0.2f, 1f, bar.Size.y * 0.35f), 75f, true);
            if (Lot(LotKind.Restaurant, -1, out CityLot cafe)) // things left on a terrace table
                Look("city_table_items", cafe, new Vector3(-cafe.Size.x * 0.5f + 2.75f, 1.45f, -cafe.Size.y * 0.5f - 2.75f), new Vector3(-cafe.Size.x * 0.5f + 2f, 0.82f, -cafe.Size.y * 0.5f - 1.9f), 42f, false);
            if (Lot(LotKind.Shophouse, 1, out CityLot pasted)) // posters on a side wall, the roof hoarding
            {
                Look("city_wall_posters", pasted, new Vector3(pasted.Size.x * 0.5f + 3.4f, 1.6f, -pasted.Size.y * 0.5f - 1.2f), new Vector3(pasted.Size.x * 0.5f, 1.5f, 1.2f), 70f, false);
                Look("city_roof_hoarding", pasted, new Vector3(-5f, 2f, -pasted.Size.y * 0.5f - 17f), new Vector3(0f, 8f, -pasted.Size.y * 0.5f), 65f, false);
            }
            StainedPoster();
            foreach (List<Vector3> way in plan.City.Streets) // a street banner with lamp banners behind it
            {
                if (way.Count < 24) continue;
                LoadAround(way[9]);
                Vector3 from = way[6] + Vector3.up * 1.8f;
                Shot("city_street_banner", from, Quaternion.LookRotation(way[10] + Vector3.up * 5f - from), 70f);
                break;
            }
            if (Lot(LotKind.Apartment, -1, out CityLot home))
            {
                Look("city_home_living", home, new Vector3(-home.Size.x * 0.35f, 1.6f, -home.Size.y * 0.5f + 0.9f), new Vector3(home.Size.x * 0.15f, 0.8f, home.Size.y * 0.1f), 75f, true);
                foreach (Game.Interaction.LightSwitch sw in Object.FindObjectsByType<Game.Interaction.LightSwitch>(FindObjectsSortMode.None))
                {
                    if ((sw.transform.position - home.Position).sqrMagnitude > 20f * 20f) continue;
                    Vector3 face = -sw.transform.forward; // the plate faces -z
                    Vector3 e = sw.transform.position + face * 0.9f + Vector3.up * 0.15f;
                    Shot("city_light_switch", e, Quaternion.LookRotation(sw.transform.position - e), 60f);
                    break;
                }
            }
            // Metro: entrance from the street, the hall from two sides, a tunnel.
            MetroStation st = plan.City.Stations[0];
            foreach (MetroStation m in plan.City.Stations) if (m.District == District.EntertainmentDistrict) st = m;
            LoadAround(st.Entrance);
            float yaw = st.EntranceYaw * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            Vector3 top = st.Entrance - dir * 16f + Vector3.up * 7f - Vector3.Cross(Vector3.up, dir) * 10f;
            Shot("metro_entrance", top, Quaternion.LookRotation(st.Entrance + dir * 3f - top), 65f);
            Vector3 hallCentre = new Vector3(st.Surface.x, st.Floor, st.Surface.z);
            Vector3 hall = hallCentre - dir * 14f + Vector3.up * 1.7f;
            Shot("metro_station_hall", hall, Quaternion.LookRotation(dir + Vector3.down * 0.05f), 80f);
            Vector3 hall2 = hallCentre + dir * 8f + Vector3.up * 1.7f;
            Shot("metro_station_gates", hall2, Quaternion.LookRotation(-dir + Vector3.down * 0.05f), 80f);
            MetroTunnel tunnel = plan.City.Tunnels[0];
            Vector3 t0 = tunnel.Path[3] + Vector3.up * 1.8f, t1 = tunnel.Path[12] + Vector3.up * 1.6f;
            Shot("metro_tunnel", t0, Quaternion.LookRotation(t1 - t0), 75f);
            Debug.Log("[WorldScreenshots] Wrote city shots to " + k_Folder);
        }

        /// <summary>A blood stained poster on an outside wall of the loaded tiles, seen at an angle.</summary>
        static void StainedPoster()
        {
            Physics.SyncTransforms();
            Material paper = SignArt.PaperMaterial;
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                int sub = System.Array.IndexOf(r.sharedMaterials, paper);
                if (sub < 0 || !r.name.StartsWith("CityLibrary")) continue;
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                if (sub >= mesh.subMeshCount) continue;
                Vector3[] points = mesh.vertices, normals = mesh.normals;
                Vector2[] uv = mesh.uv;
                int[] t = mesh.GetTriangles(sub);
                for (int i = 0; i < t.Length; i += 3)
                {
                    if ((uv[t[i]].y + uv[t[i + 1]].y + uv[t[i + 2]].y) / 3f < 0.5f) continue; // the clean half of the sheet
                    Vector3 at = r.transform.TransformPoint((points[t[i]] + points[t[i + 1]] + points[t[i + 2]]) / 3f);
                    Vector3 n = r.transform.TransformDirection(normals[t[i]]);
                    if (Mathf.Abs(n.y) > 0.1f) continue;
                    Vector3 eye = at + n * 2.4f + Vector3.Cross(Vector3.up, n) * 1f;
                    if (Physics.Raycast(eye, Vector3.up, 60f) || Physics.Linecast(eye, at + n * 0.15f)) continue; // indoors or hidden
                    Shot("city_blood_poster", eye, Quaternion.LookRotation(at - eye), 60f);
                    return;
                }
            }
            Debug.LogWarning("[WorldScreenshots] no blood stained poster near the last shot");
        }

        /// <summary>Turns on the room lights of buildings around a point (for interior shots).</summary>
        static void LightsOn(Vector3 near, float radius)
        {
            foreach (Game.Interaction.LightSwitch sw in Object.FindObjectsByType<Game.Interaction.LightSwitch>(FindObjectsSortMode.None))
                if (!sw.IsOn && (sw.transform.position - near).sqrMagnitude < radius * radius) sw.Interact(null);
        }

        static Vector3 Shore(WorldPlan plan, Vector3 from, Vector3 direction)
        {
            Vector3 p = from;
            for (int i = 0; i < 400 && plan.Map.Sample(p.x, p.z) > 1.5f; i++) p += direction * 2f;
            return p - direction * 6f;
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

        static System.Action<Camera, RenderTexture> s_Frame; // extra measuring per shot

        static void Shot(string name, Vector3 position, Quaternion rotation, float fov)
        {
            var go = new GameObject("ScreenshotCamera");
            var camera = go.AddComponent<Camera>();
            go.transform.SetPositionAndRotation(position, rotation);
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 4000f;
            camera.clearFlags = CameraClearFlags.Skybox;
            WorldBuilder.CallPipeline("EnablePost", camera);
            var target = new RenderTexture(1600, 900, 24);
            camera.targetTexture = target;
            s_Frame?.Invoke(camera, target);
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
