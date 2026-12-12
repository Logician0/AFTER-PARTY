using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.AI;
using Game.Cctv;
using Game.Characters;
using Game.Combat;
using Game.Core;
using Game.Cutscenes;
using Game.Inventory;
using Game.Vehicles;
using Game.Interaction;
using Game.Player;
using Game.Story;
using Game.UI;
using Game.EditorTools.World;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Generates the grey-box mansion slice: data assets, the MansionSlice scene, and a Boot scene that loads it.
    /// Rerunnable; it overwrites the scene. Story order follows the master spec missions M01 to M05 (D-143);
    /// mission content is in MansionMissions.cs. Batch: tools/unity.sh mansion
    /// </summary>
    public static partial class MansionSliceBuilder
    {
        public const string k_ScenePath = "Assets/_Game/Scenes/Test/MansionSlice.unity";
        public const string k_IslandScenePath = "Assets/_Game/Scenes/World/Island.unity";
        public const string k_BootScenePath = "Assets/_Game/Scenes/Boot/Boot.unity";
        public const string k_CatalogPath = "Assets/_Game/Data/Story/SO_CutsceneCatalog.asset";
        public const string k_CctvArchivePath = "Assets/_Game/Data/Story/SO_CctvArchive_Mansion.asset";
        const string k_CharacterFolder = "Assets/_Game/Data/Characters";
        const string k_MaterialFolder = "Assets/_Game/Art/Materials/Greybox";

        public const string k_FlagOpeningDone = StoryFlags.OpeningDone;
        public const string k_FlagCctvReviewed = StoryFlags.CctvSeen;
        public const string k_FlagVehicleRepaired = StoryFlags.SuvRepaired;
        public const string k_FlagVehicleStarted = StoryFlags.EngineStarted;
        public const string k_RepairJobPath = "Assets/_Game/Data/Vehicles/SO_RepairJob_MansionCar.asset";
        public const string k_FlagPistolTaken = "mansion_pistol_taken";
        public const string k_Ammo9mm = "ammo_9mm";
        const string k_WeaponFolder = "Assets/_Game/Data/Weapons";
        const string k_NavMeshPath = "Assets/_Game/Scenes/Test/MansionSlice/NavMesh_MansionSlice.asset";

        const float k_WallHeight = 4f;
        const float k_WallThickness = 0.3f;
        const float k_DoorHeight = 2.4f;

        static Material s_Wall, s_Floor, s_Ground, s_Prop, s_Accent, s_Screen, s_Part;

        struct Gap
        {
            public float From, To, Height;
            public bool HasDoor;
            public Gap(float from, float to, bool hasDoor = false, float height = k_DoorHeight)
            {
                From = from; To = to; HasDoor = hasDoor; Height = height;
            }
        }

        [MenuItem("Game/Build Mansion Slice")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildLighting();
            Site site = BuildSite(groundSize: 200f);
            BakeNavMesh(k_NavMeshPath);
            BuildSystems(site);

            Directory.CreateDirectory(Path.GetDirectoryName(k_ScenePath)!);
            if (!EditorSceneManager.SaveScene(scene, k_ScenePath))
                throw new System.Exception($"[MansionSliceBuilder] Could not save {k_ScenePath}");

            if (!File.Exists(k_IslandScenePath)) BuildBootScene("MansionSlice");
            RegisterInBuildList(k_ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[MansionSliceBuilder] Mansion slice built: " + k_ScenePath);
        }

        /// <summary>What a built mansion site hands to the systems and to the island builder.</summary>
        public sealed class Site
        {
            public CutsceneCatalog Catalog;
            public FirstPersonController Player;
            public GameObject Zombies;
            public Dictionary<string, WeaponDefinition> Weapons;
            /// <summary>Root objects created for the site (everything except systems and lighting).</summary>
            public List<GameObject> Roots = new List<GameObject>();
        }

        /// <summary>
        /// Creates the data assets and builds the mansion, its grounds (a square ground plane of groundSize
        /// metres centred on the house), player, people, zombies, pickups and parts in the open scene, with the
        /// mansion's south west corner at the origin. The island builder moves the roots onto its pad.
        /// </summary>
        public static Site BuildSite(float groundSize)
        {
            CreateMaterials();
            var site = new Site { Catalog = CreateCatalog() };
            Dictionary<string, CharacterDefinition> characters = CreateCharacters();
            Dictionary<string, WeaponDefinition> weapons = CreateWeapons();
            DressWeapons(weapons);
            site.Weapons = weapons;
            CctvArchive archive = CreateCctvArchive();
            AssetDatabase.SaveAssets();

            var before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            BuildGround(groundSize);
            Transform mansion = new GameObject("Mansion").transform;
            BuildShell(mansion);
            BuildRoomsAndProps(mansion, archive);
            site.Player = BuildPlayer(characters["player_scientist"], weapons["fists"]);
            BuildWeaponPickups(weapons);
            site.Zombies = BuildZombies();
            BuildMissions(mansion);
            site.Roots = SceneManager.GetActiveScene().GetRootGameObjects().Where(go => !before.Contains(go)).ToList();
            return site;
        }

        // ── Data assets ────────────────────────────────────────────────────────────

        /// <summary>The catalog only holds extra slots outside the master spec manifest (none today).</summary>
        static CutsceneCatalog CreateCatalog()
        {
            var catalog = LoadOrCreate<CutsceneCatalog>(k_CatalogPath);
            catalog.SetEntries(new CutsceneEntry[0]);
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        /// <summary>
        /// Footage from the master spec's CCTV beats (CS_009); three clips hold evidence (D-116, D-143). Owner videos named
        /// {Id}.mp4 in StreamingAssets/Cctv replace the captions.
        /// </summary>
        static CctvArchive CreateCctvArchive()
        {
            var archive = LoadOrCreate<CctvArchive>(k_CctvArchivePath);
            CctvRecording Clip(string id, string camera, string time, string caption, string clue = "", string clueText = "") =>
                new CctvRecording { Id = id, CameraId = camera, Timestamp = time, Caption = "[PLACEHOLDER]\n" + caption, ClueId = clue, ClueText = clueText };
            archive.SetRecordings(new[]
            {
                Clip("CCTV_01_cam2_0140", "CAM 2", "01:40", "Pool deck. Marcus asleep by the table. Adrian's jacket hangs on the empty chair."),
                Clip("CCTV_01_cam2_0152", "CAM 2", "01:52", "Elena takes the abandoned jacket and puts it on.",
                    "elena_jacket", "Elena put on the jacket at 01:52"),
                Clip("CCTV_01_cam5_0158", "CAM 5", "01:58", "A friend pushes Elena into the pool and jumps in after her. Something breaks in the pocket.",
                    "vial_breaks", "the vial broke in the pool at 01:58"),
                Clip("CCTV_01_cam3_0215", "CAM 3", "02:15", "Kitchen staff clean up. Nothing unusual."),
                Clip("CCTV_01_cam1_0231", "CAM 1", "02:31", "Guests from the pool collapse, then attack the people helping them.",
                    "guests_turn", "the swimmers turned on the guests at 02:31"),
                Clip("CCTV_01_cam4_0240", "CAM 4", "02:40", "Garage. Chaos spreads; cars are abandoned with doors open."),
            });
            EditorUtility.SetDirty(archive);
            return archive;
        }

        /// <summary>Placeholder weapon tuning (DECISIONS D-114). Existing assets are re-tuned, models are kept.</summary>
        static Dictionary<string, WeaponDefinition> CreateWeapons()
        {
            var result = new Dictionary<string, WeaponDefinition>();
            WeaponDefinition Make(string id, System.Action<WeaponDefinition> setup)
            {
                var asset = LoadOrCreate<WeaponDefinition>($"{k_WeaponFolder}/WPN_{ToPascal(id)}.asset");
                setup(asset);
                EditorUtility.SetDirty(asset);
                return result[id] = asset;
            }

            Make("fists", w =>
            {
                w.Configure("fists", "Fists", WeaponKind.Melee, 12f, 1.7f, 0.55f, staminaCost: 6f);
                w.ConfigureLook(Vector3.zero, Color.clear);
            });
            Make("kitchen_knife", w =>
            {
                w.Configure("kitchen_knife", "Kitchen knife", WeaponKind.Melee, 25f, 1.8f, 0.45f, staminaCost: 7f, radius: 0.3f, headshotMultiplier: 1.5f);
                w.ConfigureLook(new Vector3(0.03f, 0.02f, 0.3f), new Color(0.75f, 0.75f, 0.8f));
            });
            Make("baseball_bat", w =>
            {
                w.Configure("baseball_bat", "Baseball bat", WeaponKind.Melee, 35f, 2.2f, 0.9f, staminaCost: 14f, radius: 0.45f, headshotMultiplier: 1.5f);
                w.ConfigureLook(new Vector3(0.06f, 0.06f, 0.8f), new Color(0.55f, 0.38f, 0.2f));
            });
            Make("pistol", w =>
            {
                w.Configure("pistol", "Pistol", WeaponKind.Firearm, 30f, 60f, 0.25f, magazineSize: 12, reloadSeconds: 1.6f,
                    ammoId: k_Ammo9mm, spreadDegrees: 1.5f, noiseRadius: 35f, headshotMultiplier: 2.5f);
                w.ConfigureLook(new Vector3(0.05f, 0.12f, 0.22f), new Color(0.15f, 0.15f, 0.17f));
            });
            return result;
        }

        /// <summary>Held models for the three weapons of the house (D-153).</summary>
        static void DressWeapons(Dictionary<string, WeaponDefinition> weapons)
        {
            weapons["kitchen_knife"].ConfigureModel(ViewModel("kitchen_knife", "fish_knife", Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, -0.04f)));
            weapons["baseball_bat"].ConfigureModel(ViewModel("baseball_bat", "baseball_bat", Quaternion.Euler(70f, 0f, 0f), new Vector3(0f, 0.1f, -0.08f)));
            weapons["pistol"].ConfigureModel(ViewModel("pistol", "service_pistol", Quaternion.Euler(0f, -90f, 0f), new Vector3(0f, 0f, -0.02f)));
            foreach (WeaponDefinition weapon in weapons.Values) EditorUtility.SetDirty(weapon);
        }

        static Dictionary<string, CharacterDefinition> CreateCharacters()
        {
            var specs = new (string id, string name, CharacterRole role, Color color)[]
            {
                ("player_scientist", "The Scientist (player)", CharacterRole.Player, new Color(0.25f, 0.45f, 0.85f)),
                ("best_friend", "Best Friend", CharacterRole.Companion, new Color(0.3f, 0.7f, 0.35f)),
                ("party_guest", "Party Guest", CharacterRole.PartyGuest, new Color(0.85f, 0.6f, 0.3f)),
                ("zombie_placeholder", "Zombie", CharacterRole.Zombie, new Color(0.45f, 0.55f, 0.3f)),
            };
            var result = new Dictionary<string, CharacterDefinition>();
            foreach (var spec in specs)
            {
                var asset = LoadOrCreate<CharacterDefinition>($"{k_CharacterFolder}/CHR_{ToPascal(spec.id)}.asset");
                if (asset.IsPlaceholder) // never overwrite an Owner model assignment
                    asset.Configure(spec.id, spec.name, spec.role, spec.color,
                        notes: "PLACEHOLDER: replace Model Prefab with the model built from the Owner's character sheet.");
                EditorUtility.SetDirty(asset);
                result[spec.id] = asset;
            }
            return result;
        }

        static void CreateMaterials()
        {
            CreateFinishes();
            s_Ground = LoadOrCreateMaterial("M_Greybox_Ground", new Color(0.32f, 0.42f, 0.25f));
            s_Accent = LoadOrCreateMaterial("M_Greybox_Accent", new Color(0.6f, 0.1f, 0.12f));
            s_Screen = LoadOrCreateMaterial("M_Greybox_Screen", new Color(0.1f, 0.35f, 0.5f), emissive: true);
            s_Part = LoadOrCreateMaterial("M_Greybox_Part", new Color(0.95f, 0.7f, 0.1f), emissive: true);
        }

        static Material LoadOrCreateMaterial(string name, Color color, bool emissive = false)
        {
            string path = $"{k_MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(k_MaterialFolder);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", EditorTextures.White());
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 2f);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        // ── World ──────────────────────────────────────────────────────────────────

        public static void BuildLighting()
        {
            var sun = new GameObject("Sun (evening)").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.82f, 0.62f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(28f, -40f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.5f, 0.6f);
            RenderSettings.ambientEquatorColor = new Color(0.3f, 0.28f, 0.26f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.11f, 0.1f);
        }

        static void BuildGround(float size)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground (mansion grounds)";
            ground.transform.position = new Vector3(16f, 0f, 11f);
            ground.transform.localScale = new Vector3(size / 10f, 1f, size / 10f);
            ground.GetComponent<Renderer>().sharedMaterial = s_Ground;
            MarkStatic(ground);
        }

        /// <summary>Outer walls, interior partitions, floor and ceiling. Footprint 32 m (x) by 22 m (z).</summary>
        static void BuildShell(Transform mansion)
        {
            Box(mansion, "Floor", new Vector3(16f, 0.05f, 11f), new Vector3(32f, 0.1f, 22f), s_Floor);
            Box(mansion, "Ceiling", new Vector3(16f, k_WallHeight + 0.1f, 11f), new Vector3(32.3f, 0.2f, 22.3f), s_Wall);

            // Outer walls. Front door faces south into the foyer; garage door on the east wall.
            WallX(mansion, "Wall_South", 0f, 0f, 32f, new Gap(4f, 6f, hasDoor: true));
            WallX(mansion, "Wall_North", 22f, 0f, 32f, new Gap(24f, 25.6f, hasDoor: true)); // garage to the service wing
            WallZ(mansion, "Wall_West", 0f, 0f, 22f, new Gap(MansionBedroom.k_DoorFrom, MansionBedroom.k_DoorTo, hasDoor: true)); // to the master bedroom
            WallZ(mansion, "Wall_East", 32f, 0f, 22f, new Gap(15f, 19.5f, height: 3.4f));

            // Interior: z = 12 splits south rooms (foyer, party hall) from north rooms (kitchen, security, garage).
            WallX(mansion, "Wall_Mid", 12f, 0f, 32f, new Gap(4f, 6f), new Gap(13f, 14.5f, hasDoor: true), new Gap(24f, 26f));
            WallZ(mansion, "Wall_Foyer_Hall", 10f, 0f, 12f, new Gap(5f, 7f, hasDoor: true));
            WallZ(mansion, "Wall_Kitchen_Security", 10f, 12f, 22f, new Gap(16f, 17.5f));
            WallZ(mansion, "Wall_Security_Garage", 18f, 12f, 22f);
        }

        static void BuildRoomsAndProps(Transform mansion, CctvArchive archive)
        {
            Transform rooms = new GameObject("Rooms").transform;
            rooms.SetParent(mansion, false);

            Room(rooms, "Foyer", new Vector3(5f, 0f, 6f));
            Room(rooms, "Party Hall", new Vector3(21f, 0f, 6f));
            Room(rooms, "Kitchen", new Vector3(5f, 0f, 17f));
            Room(rooms, "Security Room (CCTV)", new Vector3(14f, 0f, 17f));
            Room(rooms, "Garage", new Vector3(25f, 0f, 17f));
            MansionBedroom.Build(mansion); // west wing: where the player wakes up (D-131)

            // Foyer: hallway bench (the flashlight lies here, MansionMissions), a console with a mirror, plants.
            Box(rooms, "Foyer_Bench", new Vector3(1f, 0.43f, 9f), new Vector3(0.8f, 0.14f, 2.4f), s_Leather);
            Box(rooms, "Foyer_Bench_Frame", new Vector3(1f, 0.32f, 9f), new Vector3(0.74f, 0.08f, 2.34f), s_Prop);
            foreach (float x in new[] { 0.7f, 1.3f })
                foreach (float z in new[] { 7.95f, 10.05f }) Box(rooms, "Foyer_Bench_Leg", new Vector3(x, 0.19f, z), new Vector3(0.06f, 0.18f, 0.06f), s_Steel);
            Prop(rooms, "modern_wooden_cabinet", new Vector3(8f, k_FloorTop, 11.5f));
            Prop(rooms, "ceramic_vase_01", new Vector3(7.4f, k_FloorTop + InteriorProps.Size("modern_wooden_cabinet").y, 11.5f));
            Prop(rooms, "potted_plant_02", new Vector3(0.6f, k_FloorTop, 0.7f));
            Prop(rooms, "potted_plant_02", new Vector3(9.4f, k_FloorTop, 0.7f), 70f);

            // Party hall: marble topped bar with stools, laid tables and lounge seats.
            Counter(rooms, "Hall_Bar", new Vector3(30.5f, 0.55f, 6f), new Vector3(1f, 1.1f, 6f), s_Prop, s_Marble);
            for (int i = 0; i < 5; i++) Prop(rooms, "bar_chair_round_01", new Vector3(29.5f, k_FloorTop, 3.8f + i * 1.1f), 90f);
            DiningTable(rooms, new Vector3(16f, k_FloorTop, 4f), 0f);
            DiningTable(rooms, new Vector3(24f, k_FloorTop, 9f), 90f);
            Prop(rooms, "sofa_02", new Vector3(18.5f, k_FloorTop, 11.1f));
            Prop(rooms, "modern_arm_chair_01", new Vector3(11.4f, k_FloorTop, 10.4f), -60f);

            // Kitchen: counters with a stone top, an island, a stove and shelves.
            Counter(rooms, "Kitchen_Counter", new Vector3(1f, 0.45f, 17f), new Vector3(1f, 0.9f, 8f), s_White, s_Marble);
            Counter(rooms, "Kitchen_Island", new Vector3(5.5f, 0.45f, 17f), new Vector3(2f, 0.9f, 1.2f), s_White, s_Marble);
            Prop(rooms, "electric_stove", new Vector3(3f, k_FloorTop, 21.45f));
            Prop(rooms, "electric_stove", new Vector3(3.55f, k_FloorTop, 21.45f));
            Prop(rooms, "vintage_microwave", new Vector3(0.95f, 0.9f, 20f), -90f);
            Prop(rooms, "tea_set_01", new Vector3(5.5f, 0.9f, 17f));
            Prop(rooms, "steel_frame_shelves_02", new Vector3(9.4f, k_FloorTop, 20.5f), 90f);

            // Security room: desk and the CCTV monitor (story prop, needs the jacket first).
            Counter(rooms, "Security_Desk", new Vector3(14f, 0.4f, 21f), new Vector3(3f, 0.8f, 1f), s_Prop, s_Steel);
            NoCollider(Box(rooms, "Security_Monitor_Case", new Vector3(14f, 1.15f, 21.28f), new Vector3(1.46f, 0.76f, 0.07f), s_Steel));
            Box(rooms, "Security_Monitor_Stand", new Vector3(14f, 0.82f, 21.3f), new Vector3(0.4f, 0.04f, 0.2f), s_Steel);
            Prop(rooms, "television_02", new Vector3(12.85f, 0.8f, 21.1f), 14f);
            Prop(rooms, "binder_notebook", new Vector3(13.4f, 0.8f, 20.75f), 20f);
            Prop(rooms, "dining_chair_02", new Vector3(13.6f, k_FloorTop, 19.9f), 190f);
            GameObject monitor = Box(rooms, "Story_CctvMonitor", new Vector3(14f, 1.15f, 21.2f), new Vector3(1.4f, 0.7f, 0.1f), s_Screen);
            monitor.isStatic = false;
            monitor.AddComponent<CctvConsole>().Configure(archive, BuildSecurityCameras(mansion),
                new[] { StoryFlags.SecurityRoomReached }, "CS_009", new[] { StoryFlags.CctvSeen });

            Counter(rooms, "Garage_Workbench", new Vector3(28f, 0.45f, 21.4f), new Vector3(3f, 0.9f, 0.8f), s_Steel, s_Prop);
            Prop(rooms, "bench_vice_01", new Vector3(29.2f, 0.9f, 21.3f));
            Prop(rooms, "small_oil_can_01", new Vector3(27f, 0.9f, 21.5f), 30f);
            Prop(rooms, "tool_cart", new Vector3(22.2f, k_FloorTop, 21.3f));
            Prop(rooms, "hand_truck", new Vector3(18.8f, k_FloorTop, 13.2f), 110f);
            Prop(rooms, "tire_pump", new Vector3(20.2f, k_FloorTop, 21.5f), 20f);
            Prop(rooms, "old_tyre", new Vector3(19.1f, k_FloorTop, 14.6f));
        }

        /// <summary>A table with its cloth, four leather chairs and a tea set.</summary>
        static void DiningTable(Transform parent, Vector3 at, float yaw)
        {
            Prop(parent, "dining_table", at, yaw);
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            foreach (float x in new[] { -0.5f, 0.5f })
                foreach (float z in new[] { -1f, 1f })
                    Prop(parent, "dining_chair_02", at + turn * new Vector3(x, 0f, z * 0.95f), yaw + (z < 0f ? 180f : 0f) + x * 14f);
            Prop(parent, "tea_set_01", at + Vector3.up * InteriorProps.Size("dining_table").y, yaw);
        }

        /// <summary>Five ceiling cameras, ids match the archive's CameraId.</summary>
        static SecurityCamera[] BuildSecurityCameras(Transform mansion)
        {
            Transform root = new GameObject("Security Cameras").transform;
            root.SetParent(mansion, false);
            var specs = new (string id, string label, Vector3 pos, Vector3 lookAt)[]
            {
                ("CAM 1", "Foyer", new Vector3(9.5f, 3.6f, 0.6f), new Vector3(3f, 0.8f, 8f)),
                ("CAM 2", "Party hall", new Vector3(31.4f, 3.6f, 11.4f), new Vector3(20f, 0.8f, 4f)),
                ("CAM 3", "Kitchen", new Vector3(9.4f, 3.6f, 21.4f), new Vector3(3f, 0.8f, 15f)),
                ("CAM 4", "Garage", new Vector3(18.6f, 3.6f, 12.6f), new Vector3(27f, 0.8f, 19f)),
                ("CAM 5", "Front entrance", new Vector3(8f, 3.4f, -0.5f), new Vector3(5f, 0.8f, -7f)),
            };
            var cameras = new SecurityCamera[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                GameObject body = Box(root, "SecurityCamera " + specs[i].id, specs[i].pos, new Vector3(0.15f, 0.15f, 0.3f), s_Prop);
                body.isStatic = false;
                Object.DestroyImmediate(body.GetComponent<Collider>());
                Look(body, "security_camera_01", Quaternion.Euler(0f, 180f, 0f), 0.34f);
                body.transform.rotation = Quaternion.LookRotation(specs[i].lookAt - specs[i].pos);
                var lens = new GameObject("Lens").AddComponent<Camera>();
                lens.transform.SetParent(body.transform, false);
                lens.transform.localPosition = new Vector3(0f, 0f, 0.2f);
                lens.fieldOfView = 75f;
                lens.nearClipPlane = 0.1f;
                lens.farClipPlane = 60f;
                lens.enabled = false;
                cameras[i] = body.AddComponent<SecurityCamera>();
                cameras[i].Configure(specs[i].id, specs[i].label, lens);
            }
            return cameras;
        }

        static void Room(Transform parent, string name, Vector3 center)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var lamp = new GameObject("Ceiling Lamp").AddComponent<Light>();
            lamp.transform.SetParent(go.transform, false);
            lamp.transform.localPosition = new Vector3(0f, k_WallHeight - 0.4f, 0f);
            lamp.type = LightType.Point;
            lamp.range = 14f;
            lamp.intensity = 8f;
            lamp.color = new Color(1f, 0.86f, 0.68f);
            lamp.shadows = LightShadows.None;
        }

        // ── Characters ─────────────────────────────────────────────────────────────

        /// <summary>Knife in the kitchen, bat and ammo in the garage; the pistol waits in the security weapons cabinet (CS_012).</summary>
        static void BuildWeaponPickups(Dictionary<string, WeaponDefinition> weapons)
        {
            Transform root = new GameObject("Pickups").transform;
            Quaternion lying = Quaternion.Euler(90f, 0f, 0f);
            Pickup(root, "Pickup_KitchenKnife", new Vector3(1f, 0.915f, 15f), new Vector3(0.05f, 0.03f, 0.3f), weapons["kitchen_knife"], 0, "fish_knife", lying);
            // On the cabinet's shelves.
            Pickup(root, "Pickup_Pistol (weapons cabinet)", new Vector3(17.58f, 1.2f, 18.85f), new Vector3(0.22f, 0.04f, 0.14f), weapons["pistol"], 12, "service_pistol", lying,
                required: new[] { StoryFlags.WeaponUnlocked }, setFlags: new[] { k_FlagPistolTaken });
            Pickup(root, "Pickup_Ammo9mm_Security", new Vector3(17.58f, 1.23f, 19.35f), new Vector3(0.16f, 0.1f, 0.16f), null, 12, "cardboard_box_01", Quaternion.identity,
                required: new[] { StoryFlags.WeaponUnlocked });

            Prop(root, "steel_frame_shelves_01", new Vector3(31.3f, k_FloorTop, 13f), 90f);
            Counter(root, "Garage_Shelf", new Vector3(30.4f, 0.5f, 12.75f), new Vector3(1.2f, 1f, 0.6f), s_Steel, s_Prop);
            Pickup(root, "Pickup_Ammo9mm_Garage", new Vector3(30f, 1.05f, 12.75f), new Vector3(0.16f, 0.1f, 0.16f), null, 24, "cardboard_box_01", Quaternion.identity);
            Pickup(root, "Pickup_BaseballBat", new Vector3(30.5f, 1.04f, 12.8f), new Vector3(0.9f, 0.07f, 0.07f), weapons["baseball_bat"], 0, "baseball_bat", Quaternion.Euler(0f, 0f, 90f));
        }

        static void Pickup(Transform parent, string name, Vector3 position, Vector3 size, WeaponDefinition weapon, int ammo,
            string model, Quaternion turn, string[] required = null, string[] setFlags = null)
        {
            GameObject go = Box(parent, name, position, size, s_Prop);
            Look(go, model, turn, weapon == null ? 0.16f : 0f);
            go.isStatic = false;
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            go.AddComponent<WeaponPickup>().Configure(weapon, weapon == null ? k_Ammo9mm : null, ammo, required, setFlags);
        }

        static FirstPersonController BuildPlayer(CharacterDefinition definition, WeaponDefinition fists)
        {
            var go = new GameObject("Player") { tag = "Player" };
            go.transform.SetPositionAndRotation(MansionBedroom.k_WakePosition, Quaternion.Euler(0f, MansionBedroom.k_WakeYaw, 0f)); // wakes in the master bedroom
            go.SetActive(false); // configure before Awake

            var cc = go.AddComponent<CharacterController>();
            cc.radius = 0.35f;
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;

            var pivot = new GameObject("CameraPivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0f, 1.68f, 0f);
            var camera = pivot.gameObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 85f;
            pivot.gameObject.AddComponent<AudioListener>();

            var controller = go.AddComponent<FirstPersonController>();
            controller.Configure(pivot, readDeviceInput: true);
            go.AddComponent<PlayerInteractor>();
            go.AddComponent<Health>().Configure(100f);
            go.AddComponent<PlayerDeathHandler>();
            go.AddComponent<PlayerWeapons>().Configure(fists);
            go.AddComponent<PlayerItems>();
            go.AddComponent<FallRecovery>();
            go.AddComponent<WeaponViewModel>();
            var torch = new GameObject("Flashlight").AddComponent<Light>();
            torch.transform.SetParent(pivot, false);
            torch.transform.localPosition = new Vector3(0.15f, -0.1f, 0.1f);
            torch.type = LightType.Spot;
            torch.spotAngle = 55f;
            torch.innerSpotAngle = 25f;
            torch.range = 22f;
            torch.intensity = 6f;
            torch.color = new Color(1f, 0.95f, 0.85f);
            torch.shadows = LightShadows.Soft;
            torch.enabled = false;
            go.AddComponent<PlayerFlashlight>().Configure(torch, StoryFlags.FlashlightTaken);
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

            AddVisual(go.transform, definition, firstPersonBody: true);
            go.SetActive(true);
            return controller;
        }

        static GameObject Npc(Transform parent, string name, CharacterDefinition definition, Vector3 position, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = 0.3f;
            capsule.height = definition.Height;
            capsule.center = new Vector3(0f, definition.Height * 0.5f, 0f);
            AddVisual(go.transform, definition, firstPersonBody: false);
            return go;
        }

        static void AddVisual(Transform owner, CharacterDefinition definition, bool firstPersonBody)
        {
            var visual = new GameObject("Visual");
            visual.transform.SetParent(owner, false);
            visual.AddComponent<CharacterVisual>().Configure(definition, firstPersonBody);
        }

        // ── Systems and boot ───────────────────────────────────────────────────────

        /// <summary>Party guests and staff turned (D-130), inactive until the CCTV outbreak flag (StoryFlagActivator).
        /// The party guests dance until they notice the player.</summary>
        static GameObject BuildZombies()
        {
            var root = new GameObject("Zombies (appear after CCTV outbreak)");
            var spots = new (Vector3 pos, float yaw, string outfit, bool dances)[]
            {
                (new Vector3(21f, 0f, 15f), 200f, "guard", false),              // garage
                (new Vector3(29.5f, 0f, 20.5f), 220f, "worker", false),     // garage, far corner
                (new Vector3(3f, 0f, 20f), 120f, "dress_dark", true),      // kitchen
                (new Vector3(5f, 0f, -6f), 0f, "party_m", true),            // outside the front door
            };
            for (int i = 0; i < spots.Length; i++)
                Characters.ZombiePopulation.Spawn(root.transform, Characters.ZombieAssets.Get(spots[i].outfit), spots[i].pos, spots[i].yaw,
                    $"Zombie {i + 1}", spots[i].dances, useNavMesh: true);
            root.SetActive(false);
            return root;
        }

        /// <summary>Bakes the NavMesh from colliders (doors, player and zombies excluded) and saves it as an asset.</summary>
        /// <summary>Bakes the open scene's physics colliders into a NavMesh asset at the given path.</summary>
        public static void BakeNavMesh(string assetPath)
        {
            var surface = new GameObject("NavMesh").AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            if (surface.navMeshData == null)
                throw new System.Exception("[MansionSliceBuilder] NavMesh bake produced no data.");

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath)!);
            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(surface.navMeshData, assetPath);
        }

        /// <summary>Story, cutscene, HUD and objective systems for a built site.</summary>
        public static void BuildSystems(Site site)
        {
            EditorTextures.RuntimePlaceholderMaterial();
            CutsceneCatalog catalog = site.Catalog;
            FirstPersonController player = site.Player;
            GameObject zombies = site.Zombies;
            var go = new GameObject("Systems");
            go.SetActive(false);
            go.AddComponent<StoryDirector>().Configure(new[] { "CS_001" }, k_FlagOpeningDone); // chains CS_001 to CS_007
            go.AddComponent<CutscenePlayer>().Configure(catalog);
            go.AddComponent<GameHud>().Configure(player);
            go.AddComponent<RepairChecklistHud>().Configure(Object.FindAnyObjectByType<VehicleRepair>(), player.GetComponent<PlayerItems>());
            go.AddComponent<StoryFlagActivator>().Configure(k_FlagCctvReviewed, zombies);
            go.AddComponent<ObjectiveTracker>().Configure(MissionObjectives());
            go.AddComponent<ObjectiveMarkerHud>();
            go.AddComponent<Game.Save.SaveManager>().Configure(player, site.Weapons.Values, k_CheckpointFlags);
            go.SetActive(true);
        }

        /// <summary>Boot scene that loads the given first scene (Island once it exists, else MansionSlice).</summary>
        public static void BuildBootScene(string firstScene)
        {
            var boot = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>().Configure(firstScene);
            if (!EditorSceneManager.SaveScene(boot, k_BootScenePath))
                throw new System.Exception($"[MansionSliceBuilder] Could not save {k_BootScenePath}");
        }

        public static void RegisterInBuildList(params string[] paths)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            foreach (string path in paths)
                if (scenes.All(s => s.path != path))
                    scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ── Geometry helpers ───────────────────────────────────────────────────────

        /// <summary>Wall running along X at the given z, from x0 to x1, with openings.</summary>
        static void WallX(Transform parent, string name, float z, float x0, float x1, params Gap[] gaps) =>
            Wall(parent, name, x0, x1, gaps, (a, b, y0, y1) =>
                Box(parent, name, new Vector3((a + b) * 0.5f, (y0 + y1) * 0.5f, z), new Vector3(b - a, y1 - y0, k_WallThickness), s_Wall),
                gap => Door(parent, name, new Vector3(gap.From, 0f, z), 0f, gap.To - gap.From, gap.Height));

        /// <summary>Wall running along Z at the given x, from z0 to z1, with openings.</summary>
        static void WallZ(Transform parent, string name, float x, float z0, float z1, params Gap[] gaps) =>
            Wall(parent, name, z0, z1, gaps, (a, b, y0, y1) =>
                Box(parent, name, new Vector3(x, (y0 + y1) * 0.5f, (a + b) * 0.5f), new Vector3(k_WallThickness, y1 - y0, b - a), s_Wall),
                gap => Door(parent, name, new Vector3(x, 0f, gap.From), -90f, gap.To - gap.From, gap.Height));

        static void Wall(Transform parent, string name, float start, float end, Gap[] gaps,
            System.Action<float, float, float, float> segment, System.Action<Gap> door)
        {
            float cursor = start;
            foreach (Gap gap in gaps.OrderBy(g => g.From))
            {
                if (gap.From > cursor) segment(cursor, gap.From, 0f, k_WallHeight);
                segment(gap.From, gap.To, gap.Height, k_WallHeight); // lintel
                if (gap.HasDoor) door(gap);
                cursor = gap.To;
            }
            if (end > cursor) segment(cursor, end, 0f, k_WallHeight);
        }

        /// <summary>Double door from the opening's start edge; local +X runs across the opening.</summary>
        static void Door(Transform parent, string wallName, Vector3 hinge, float yaw, float width, float height)
        {
            bool service = parent.name == k_ServiceWing || wallName == "Wall_North";
            HardwareKit.DoubleDoor(parent, $"Door ({wallName})", hinge, Quaternion.Euler(0f, yaw, 0f), width, service ? HardwareKit.DoorStyle.Service : HardwareKit.DoorStyle.Walnut);
        }

        static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = center;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            if (material.GetTexture("_BumpMap") != null) box.GetComponent<MeshFilter>().sharedMesh = MansionBedroom.UnitMetricBox(center, size); // textures keep their real size
            MarkStatic(box);
            return box;
        }

        /// <summary>Static batching only; occlusion comes from GPU occlusion culling (Bible 3.2), not baked occluders.</summary>
        static void MarkStatic(GameObject go) =>
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static string ToPascal(string id) =>
            string.Concat(id.Split('_').Select(part => char.ToUpperInvariant(part[0]) + part.Substring(1)));
    }
}
