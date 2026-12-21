using System.Collections.Generic;
using Game.Combat;
using Game.EditorTools.World;
using Game.Interaction;
using Game.Inventory;
using Game.Puzzles;
using Game.Story;
using Game.Vehicles;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Game.EditorTools
{
    /// <summary>
    /// Missions M02 to M05 of the master spec (D-143) on the grey-box mansion: bedroom beats, the first infected,
    /// the guard and weapons cabinet, the damaged helicopter, the service wing with the ten SUV parts, the
    /// garage horde, the gate and the estate exit. Positions are mansion local (south west corner at the origin).
    /// </summary>
    public static partial class MansionSliceBuilder
    {
        public const string k_SuvRepairJobPath = "Assets/_Game/Data/Vehicles/SO_RepairJob_SUV.asset";
        public const string k_FlagFusePanelSolved = "fusePanelSolved";
        public const string k_FlagOfficeCodeKnown = "officeCodeKnown";
        public const string k_CageKey = "cage_key";
        const string k_ServiceWing = "Service Wing";
        public const string k_SuvName = "SUV_BlackLuxury (repair mission)";
        public const string k_GateName = "Estate_GarageGate";
        static readonly bool[] k_CircuitPattern = { true, false, true, true };

        /// <summary>Autosave checkpoints (master spec section 9: load in bedroom, security, after title, armed, SUV, exit).</summary>
        internal static readonly string[] k_CheckpointFlags =
        {
            StoryFlags.BedroomReady, StoryFlags.SecurityRoomReached, StoryFlags.TitleShown, StoryFlags.WeaponUnlocked,
            StoryFlags.SuvInspected, StoryFlags.SuvRepaired, StoryFlags.EstateExitCrossed,
            StoryFlags.CasinoMarked, StoryFlags.CasinoCleared, StoryFlags.MarcusJoined, StoryFlags.SurvivorsMet, StoryFlags.HotelSafehouseReady,
        };

        /// <summary>The ten mission items (master spec section 6). Position is where the pickup lies.</summary>
        static readonly (string id, string name, string hint, Vector3 pos, string[] extra, string locked)[] k_SuvParts =
        {
            ("suv01_key_fob", "Key fob", "Security room key cabinet (access card)", new Vector3(10.46f, 1.45f, 14.5f),
                new[] { StoryFlags.AccessCardTaken }, "Key cabinet locked. Needs an access card"),
            ("suv02_battery", "Replacement battery", "Workshop, along the dark corridor", new Vector3(10f, 1.01f, 33.2f), null, ""),
            ("suv03_fuel_can", "Fuel can", "Generator shed in the yard", new Vector3(-8.4f, 0.11f, 31f), null, ""),
            ("suv04_spare_wheel", "Spare wheel", "Storage cage (find the cage key)", new Vector3(16f, 0.21f, 32.5f), null, ""),
            ("suv05_jack", "Jack", "Garage service bay, by the sports car", new Vector3(25.6f, 0.21f, 12.8f), null, ""),
            ("suv06_lug_toolkit", "Lug toolkit", "Mechanic locker in the garage", new Vector3(19.4f, 1.29f, 21.5f), null, ""),
            ("suv07_coolant", "Coolant container", "Utility room", new Vector3(22f, 0.21f, 33f), null, ""),
            ("suv08_fuse", "Replacement fuse", "Electrical panel in the service corridor", new Vector3(5f, 1.1f, 22.4f),
                new[] { k_FlagFusePanelSolved }, "Panel closed. Set the breakers to the label"),
            ("suv09_repair_kit", "Repair kit", "Staff supply room (stay quiet)", new Vector3(31.1f, 1.01f, 33.2f), null, ""),
            ("suv10_ignition_module", "Ignition module", "Vehicle office desk (needs the code)", new Vector3(3.5f, 1.01f, 32.6f),
                new[] { k_FlagOfficeCodeKnown }, "Desk locked. Needs a code"),
        };

        static RepairJob CreateSuvRepairJob()
        {
            var job = LoadOrCreate<RepairJob>(k_SuvRepairJobPath);
            var parts = new List<RepairPart>();
            foreach (var p in k_SuvParts) parts.Add(new RepairPart { Id = p.id, DisplayName = p.name, LocationHint = p.hint });
            job.Configure("SUV", parts);
            EditorUtility.SetDirty(job);
            return job;
        }

        static void BuildMissions(Transform mansion)
        {
            Transform root = new GameObject("Missions (master spec M02 to M05)").transform;
            BuildBedroomBeats(mansion, root);
            BuildFirstEncounter(root);
            BuildSecurityBeats(root);
            BuildHelipad(root);
            BuildServiceWing(root);
            BuildSuv(root);
            BuildGateAndExit(root);
        }

        // ── M02: bedroom, blood, door, flashlight ────────────────────────────────

        static void BuildBedroomBeats(Transform mansion, Transform root)
        {
            GameObject chair = Interact(root, "Story_EmptyChair", new Vector3(-1.2f, 0.55f, 5.2f), new Vector3(0.8f, 0.9f, 0.8f), s_Prop,
                "Look for your jacket", null, new[] { StoryFlags.JacketMissingNoticed }, new[] { StoryFlags.BedroomReady });
            Look(chair, "modern_arm_chair_01", Quaternion.Euler(0f, 60f, 0f));
            // The pool lies on the floor slab; its zone stands 12 cm over it so it can be looked at and used.
            GameObject blood = Interact(root, "Story_BloodUnderDoor", new Vector3(-0.75f, k_FloorTop + 0.06f, 2.8f), new Vector3(1.1f, 0.12f, 1.4f),
                null, "Inspect the blood", null, new[] { StoryFlags.BloodInspected }, new[] { StoryFlags.JacketMissingNoticed });
            blood.GetComponent<Collider>().isTrigger = true;
            BloodPool(blood, new Vector3(-0.68f, k_FloorTop + 0.004f, 2.8f), new Vector2(1.4f, 1.1f));
            // The lock is on the bedroom side: using the door is always enough to leave the room (Owner, D-153).
            foreach (Door door in mansion.GetComponentsInChildren<Door>(true))
            {
                if (door.name != "Door (Wall_West)") continue;
                door.LockUntil(StoryFlags.BedroomDoorUnlocked);
                door.UnlockByUse(StoryFlags.JacketMissingNoticed, StoryFlags.BloodInspected, StoryFlags.BedroomDoorUnlocked);
            }

            GameObject torch = Interact(root, "Story_Flashlight", new Vector3(1f, 0.56f, 8.4f), new Vector3(0.08f, 0.08f, 0.28f), s_Accent,
                "Take the flashlight", null, new[] { StoryFlags.FlashlightTaken }, new[] { StoryFlags.BedroomDoorUnlocked });
            Look(torch, "vintage_flashlight", Quaternion.Euler(0f, 25f, 0f));
            OnFlag(root, StoryFlags.FlashlightTaken, false, torch);
        }

        // ── M02: the first infected (CS_008) ─────────────────────────────────────

        static void BuildFirstEncounter(Transform root)
        {
            var pos = new Vector3(6.5f, 0f, 9f);
            GameObject crying = Npc(root, "Story_CryingWoman", Characters.ZombieAssets.Living("bikini"), pos, 90f);
            OnFlag(root, StoryFlags.FirstEncounterStarted, false, crying);

            var holder = new GameObject("First Infected (CS_008)");
            holder.transform.SetParent(root, false);
            GameObject infected = Characters.ZombiePopulation.Spawn(holder.transform, Characters.ZombieAssets.Get("bikini"), pos, 270f,
                "Zombie_FirstInfected", false, useNavMesh: true);
            infected.AddComponent<FlagOnDeath>().Configure(StoryFlags.FirstEncounterResolved);
            holder.SetActive(false);
            OnFlag(root, StoryFlags.FirstEncounterStarted, true, holder);

            Trigger(root, "Trigger_FirstEncounter", new Vector3(2.5f, 1.2f, 6f), new Vector3(4f, 2.4f, 11.5f),
                "CS_008", new string[0], new[] { StoryFlags.FlashlightTaken });
            Trigger(root, "Trigger_SecurityRoom", new Vector3(14f, 1.2f, 15f), new Vector3(6.5f, 2.4f, 5f),
                null, new[] { StoryFlags.SecurityRoomReached, StoryFlags.FirstEncounterResolved }, new[] { StoryFlags.FirstEncounterStarted });
        }

        // ── M04: guard, items, cabinet ───────────────────────────────────────────

        static void BuildSecurityBeats(Transform root)
        {
            GameObject guard = Npc(root, "Story_InjuredGuard", Characters.ZombieAssets.Living("guard"), new Vector3(11.4f, 0.35f, 14.2f), 0f);
            guard.transform.rotation = Quaternion.Euler(0f, 0f, 90f); // lying behind the desk
            Interact(root, "Story_GuardTalk", new Vector3(11.8f, 0.5f, 14.2f), new Vector3(1.4f, 1f, 0.8f), null,
                "Help the guard", "CS_011", new string[0], new[] { StoryFlags.TitleShown }).GetComponent<Collider>().isTrigger = true;

            Item(root, "Story_Radio", "radio", "Radio", new Vector3(15.2f, 0.84f, 20.8f), InteriorPropModel("vintage_radio_transceiver"), Quaternion.Euler(0f, -12f, 0f), new[] { StoryFlags.GuardSpoken }, new[] { StoryFlags.RadioTaken });
            Item(root, "Story_AccessCard", "access_card", "Access card", new Vector3(12.6f, k_FloorTop + 0.04f, 13.6f), HardwareKit.Item("access_card"), Quaternion.Euler(0f, 35f, 0f), new[] { StoryFlags.GuardSpoken }, new[] { StoryFlags.AccessCardTaken });
            Item(root, "Story_CabinetKey", "cabinet_key", "Cabinet key", new Vector3(17.82f, 1.5f, 15.5f), HardwareKit.Item("key"), Quaternion.LookRotation(Vector3.back, Vector3.left), new[] { StoryFlags.GuardSpoken }, new[] { StoryFlags.CabinetKeyTaken });

            Box(root, "Security_KeyCabinet", new Vector3(10.27f, 1.45f, 14.5f), new Vector3(0.24f, 0.7f, 0.6f), s_Steel);
            NoCollider(Box(root, "Security_KeyCabinet_Board", new Vector3(10.395f, 1.45f, 14.5f), new Vector3(0.012f, 0.6f, 0.5f), s_White));
            // Steel weapons cabinet on the east wall, its front to the room; the doors go when it is unlocked.
            Quaternion west = Quaternion.Euler(0f, 90f, 0f);
            var at = new Vector3(17.63f, k_FloorTop, 19.1f);
            GameObject body = HardwareKit.Item("locker_body"), doors = HardwareKit.Item("locker_door");
            body.transform.SetPositionAndRotation(at, west);
            body.transform.SetParent(root, true);
            doors.transform.SetPositionAndRotation(at, west);
            GameObject cabinet = Interact(root, "Story_WeaponsCabinet", new Vector3(17.36f, 1.1f, 19.1f), new Vector3(0.12f, 2f, 1.2f), null,
                "Unlock the weapons cabinet", "CS_012", new string[0], new[] { StoryFlags.CabinetKeyTaken });
            doors.transform.SetParent(cabinet.transform, true);
            OnFlag(root, StoryFlags.WeaponUnlocked, false, cabinet);
            Box(root, "Security_CabinetBack", new Vector3(17.84f, 1.1f, 19.1f), new Vector3(0.02f, 2f, 1.2f), s_Steel);
        }

        // ── M04: the damaged helicopter (CS_013) ─────────────────────────────────

        static void BuildHelipad(Transform root)
        {
            var pad = new Vector3(-16f, 0f, -14f);
            Box(root, "Helipad", pad + new Vector3(0f, 0.04f, 0f), new Vector3(14f, 0.08f, 14f), s_Asphalt);
            foreach ((Vector3 c, Vector3 size) in new[] { (new Vector3(-1.4f, 0.084f, 0f), new Vector3(0.5f, 0.01f, 5f)), (new Vector3(1.4f, 0.084f, 0f), new Vector3(0.5f, 0.01f, 5f)),
                (new Vector3(0f, 0.084f, 0f), new Vector3(2.3f, 0.01f, 0.5f)), (new Vector3(0f, 0.084f, 6.6f), new Vector3(13.4f, 0.01f, 0.25f)), (new Vector3(0f, 0.084f, -6.6f), new Vector3(13.4f, 0.01f, 0.25f)),
                (new Vector3(6.6f, 0.084f, 0f), new Vector3(0.25f, 0.01f, 12.95f)), (new Vector3(-6.6f, 0.084f, 0f), new Vector3(0.25f, 0.01f, 12.95f)) })
                NoCollider(Box(root, "Helipad_Marking", pad + c, size, s_White));
            GameObject wreck = Vehicle(root, "heli_crashed", pad + new Vector3(0f, 0.08f, 0f), 35f);
            wreck.name = "Helicopter_Wreck";
            Bounds bounds = WorldBounds(wreck);
            Interact(root, "Story_DamagedHelicopter", bounds.center, bounds.size + new Vector3(0.6f, 0f, 0.6f), null,
                "Inspect the helicopter", "CS_013", new string[0], new[] { k_FlagPistolTaken }).GetComponent<Collider>().isTrigger = true;
        }

        /// <summary>One of the imported vehicle models (D-138).</summary>
        static GameObject Vehicle(Transform parent, string id, Vector3 position, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Art/Vehicles/Prefabs/VEH_{id}.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        // ── M05: service wing, yard, ten parts ───────────────────────────────────

        static void BuildServiceWing(Transform root)
        {
            Transform wing = new GameObject(k_ServiceWing).transform;
            wing.SetParent(root, false);
            Box(wing, "Floor", new Vector3(16f, 0.05f, 28f), new Vector3(32f, 0.1f, 12f), s_Concrete);
            Box(wing, "Ceiling", new Vector3(16f, k_WallHeight + 0.1f, 28f), new Vector3(32.3f, 0.2f, 12.3f), s_Wall);
            WallX(wing, "Wall_Wing_North", 34f, 0f, 32f);
            WallZ(wing, "Wall_Wing_West", 0f, 22f, 34f, new Gap(22.8f, 24.4f, hasDoor: true)); // yard door, dark corridor end
            WallZ(wing, "Wall_Wing_East", 32f, 22f, 34f);
            WallX(wing, "Wall_Wing_Corridor", 25.3f, 0f, 32f, new Gap(2f, 3.6f, hasDoor: true), new Gap(9f, 10.6f, hasDoor: true),
                new Gap(15f, 16.6f, hasDoor: true), new Gap(21f, 22.6f, hasDoor: true), new Gap(28f, 29.6f, hasDoor: true));
            foreach (float x in new[] { 7f, 13f, 19f, 25f }) WallZ(wing, "Wall_Wing_Room", x, 25.3f, 34f);
            foreach (Door door in wing.GetComponentsInChildren<Door>(true))
                if (Mathf.Abs(door.transform.position.x - 15f) < 0.1f) door.LockUntil(StoryFlags.Taken(k_CageKey), "Locked. Find the cage key"); // storage cage

            // The workshop and the corridor are dark (flashlight); the other rooms have a lamp.
            Room(wing, "Vehicle Office", new Vector3(3.5f, 0f, 29.6f));
            Room(wing, "Storage Cage", new Vector3(16f, 0f, 29.6f));
            Room(wing, "Utility Room", new Vector3(22f, 0f, 29.6f));
            Room(wing, "Staff Supply Room", new Vector3(28.5f, 0f, 29.6f));

            Counter(wing, "Office_Desk", new Vector3(3.5f, 0.45f, 32.8f), new Vector3(2.2f, 0.9f, 1f), s_Prop, s_Prop);
            Prop(wing, "dining_chair_02", new Vector3(3.2f, k_FloorTop, 31.6f), 170f);
            Prop(wing, "classic_laptop", new Vector3(2.8f, 0.9f, 32.8f), 10f);
            Prop(wing, "binder_notebook", new Vector3(4.2f, 0.9f, 32.8f), -15f);
            Counter(wing, "Workshop_Bench", new Vector3(10f, 0.45f, 33.3f), new Vector3(4f, 0.9f, 0.8f), s_Steel, s_Prop);
            Prop(wing, "bench_vice_01", new Vector3(11.6f, 0.9f, 33.2f));
            Prop(wing, "retro_multimeter", new Vector3(10.7f, 0.9f, 33.35f), 15f);
            Prop(wing, "steel_frame_shelves_01", new Vector3(7.5f, k_FloorTop, 29.5f), -90f);
            Prop(wing, "propane_tank", new Vector3(12.5f, k_FloorTop, 30.5f));
            Prop(wing, "steel_frame_shelves_01", new Vector3(13.6f, k_FloorTop, 30.5f), -90f);
            Prop(wing, "wooden_crate_01", new Vector3(17.9f, k_FloorTop, 33f), 12f);
            Prop(wing, "hand_truck", new Vector3(18.4f, k_FloorTop, 30f), 80f);
            Interact(wing, "Story_DeskCodeNote", new Vector3(8.6f, 0.92f, 33.2f), new Vector3(0.25f, 0.04f, 0.34f), s_Prop,
                "Read the note: vehicle office desk code 4127", null, new[] { k_FlagOfficeCodeKnown }, new[] { StoryFlags.SuvInspected });
            Look(wing.Find("Story_DeskCodeNote").gameObject, "clipboard", Quaternion.Euler(0f, 12f, 0f));
            Prop(wing, "utility_box_01", new Vector3(24.2f, k_FloorTop, 33.5f));
            Prop(wing, "utility_box_01", new Vector3(23.6f, k_FloorTop, 33.5f));
            Prop(wing, "propane_tank", new Vector3(20f, k_FloorTop, 33.4f));
            Prop(wing, "propane_tank", new Vector3(20.5f, k_FloorTop, 33.4f), 50f);
            Counter(wing, "Supply_Shelf", new Vector3(30.6f, 0.45f, 33.3f), new Vector3(2.4f, 0.9f, 0.8f), s_White, s_Prop);
            Prop(wing, "steel_frame_shelves_02", new Vector3(25.5f, k_FloorTop, 31f), -90f);
            Prop(wing, "steel_frame_shelves_02", new Vector3(25.5f, k_FloorTop, 31.7f), -90f);

            // Electrical panel puzzle (SUV08) on the corridor side of the garage wall.
            GameObject panelGo = Box(wing, "ElectricalPanel", new Vector3(5f, 1.4f, 22.2f), new Vector3(1.6f, 1f, 0.1f), s_Steel);
            NoCollider(Box(wing, "ElectricalPanel_Plate", new Vector3(5f, 1.42f, 22.255f), new Vector3(1.46f, 0.6f, 0.012f), s_White));
            Prop(wing, "utility_box_01", new Vector3(6.3f, k_FloorTop, 22.42f), 180f);
            var panel = panelGo.AddComponent<CircuitPanel>();
            var lamps = new Renderer[k_CircuitPattern.Length];
            for (int i = 0; i < lamps.Length; i++)
            {
                GameObject breaker = Box(panelGo.transform.parent, $"Breaker_{i + 1}", new Vector3(4.4f + i * 0.4f, 1.4f, 22.3f), new Vector3(0.12f, 0.3f, 0.08f), s_Accent);
                breaker.isStatic = false;
                breaker.AddComponent<CircuitBreaker>().Configure(panel, i);
                lamps[i] = breaker.GetComponent<Renderer>();
            }
            panel.Configure(k_CircuitPattern, k_FlagFusePanelSolved, lamps);

            // Generator shed in the yard with infected around it (SUV03).
            var shed = new Vector3(-8f, 0f, 31f);
            Box(wing, "Shed_Back", shed + new Vector3(0f, 1.25f, 2f), new Vector3(4f, 2.5f, 0.2f), s_Wall);
            Box(wing, "Shed_West", shed + new Vector3(-2f, 1.25f, 0f), new Vector3(0.2f, 2.5f, 4f), s_Wall);
            Box(wing, "Shed_East", shed + new Vector3(2f, 1.25f, 0f), new Vector3(0.2f, 2.5f, 4f), s_Wall);
            Box(wing, "Shed_Roof", shed + new Vector3(0f, 2.6f, 0f), new Vector3(4.4f, 0.15f, 4.4f), s_Shutter);
            Prop(wing, "portable_generator", shed + new Vector3(0.9f, 0f, 1.1f), 10f);
            Prop(wing, "Barrel_01", shed + new Vector3(-1.4f, 0f, 1.4f));

            // Sports car with a crawler under it (SUV05) and the mechanic locker (SUV06) in the garage.
            Prop(wing, "covered_car", new Vector3(28.2f, k_FloorTop, 14.6f), 90f).name = "Garage_SportsCar";
            GameObject locker = HardwareKit.Item("locker_body");
            locker.name = "Garage_MechanicLocker";
            locker.transform.SetParent(wing, false);
            locker.transform.localPosition = new Vector3(19.2f, k_FloorTop, 21.6f);
            MeshFilter lockerBody = locker.GetComponentInChildren<MeshFilter>();
            lockerBody.gameObject.AddComponent<BoxCollider>(); // takes the size of the mesh beside it

            foreach (var part in k_SuvParts)
            {
                var required = new List<string> { StoryFlags.SuvInspected };
                if (part.extra != null) required.AddRange(part.extra);
                GameObject go = Box(wing, "Part_" + part.id, part.pos, new Vector3(0.28f, 0.22f, 0.28f), s_Part);
                go.isStatic = false;
                go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                go.AddComponent<ItemPickup>().Configure(part.id, part.name, 1, required.ToArray(), null, part.locked);
                (GameObject model, Quaternion turn) = PartModel(part.id);
                Dress(go, model, turn);
                Glint(go);
            }
            Item(wing, "Item_CageKey", k_CageKey, "Cage key", new Vector3(28.2f, 0.94f, 21.2f), HardwareKit.Item("key"), Quaternion.Euler(0f, 40f, 0f), new[] { StoryFlags.SuvInspected }, null);
            Interact(wing, "Story_MarcusPhone", new Vector3(29.9f, 0.92f, 33.15f), new Vector3(0.1f, 0.04f, 0.18f), s_Prop,
                "Pick up the phone", "CS_015", new string[0], new[] { StoryFlags.SuvInspected });
            Dress(wing.Find("Story_MarcusPhone").gameObject, HardwareKit.Item("phone"), Quaternion.Euler(0f, 18f, 0f));

            // Infected placed for the M05 challenges; they wake when the SUV is inspected.
            var challenge = new GameObject("M05 Infected (after SUV inspection)");
            challenge.transform.SetParent(root, false);
            var spots = new (Vector3 pos, float yaw, string look, bool dances, string name)[]
            {
                (new Vector3(-6f, 0f, 26f), 30f, "worker", false, "Zombie_Yard_1"),
                (new Vector3(-11f, 0f, 27.5f), 140f, "casual_m", false, "Zombie_Yard_2"),
                (new Vector3(27.2f, 0f, 12.8f), 270f, "worker", false, "Zombie_Crawler_SportsCar"),
                (new Vector3(27f, 0f, 29f), 200f, "party_f", true, "Zombie_Supply_1"),
                (new Vector3(30f, 0f, 27.4f), 250f, "party_m", true, "Zombie_Supply_2"),
            };
            foreach (var z in spots)
                Characters.ZombiePopulation.Spawn(challenge.transform, Characters.ZombieAssets.Get(z.look), z.pos, z.yaw, z.name, z.dances, useNavMesh: true);
            challenge.SetActive(false);
            OnFlag(root, StoryFlags.SuvInspected, true, challenge);
        }

        // ── M05: the SUV, engine, horde ──────────────────────────────────────────

        static void BuildSuv(Transform root)
        {
            // Unscaled root (the driver is parented to it) with the body as a child.
            var suv = new GameObject(k_SuvName);
            suv.transform.SetParent(root, false);
            suv.transform.SetLocalPositionAndRotation(new Vector3(24f, 0.05f, 17.25f), Quaternion.Euler(0f, 90f, 0f)); // nose to the gate
            var collider = suv.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.85f, 0f);
            collider.size = new Vector3(2f, 1.6f, 4.6f);
            GameObject body = Vehicle(suv.transform, "jeep_offroad", Vector3.zero, 0f);
            PrefabUtility.UnpackPrefabInstance(body, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            body.name = "Body";
            foreach (Transform t in body.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); // it drives
            Object.DestroyImmediate(body.GetComponent<Collider>());
            suv.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var obstacle = suv.AddComponent<NavMeshObstacle>();
            obstacle.carving = true;
            obstacle.center = collider.center;
            obstacle.size = collider.size;
            suv.AddComponent<Rigidbody>();
            suv.AddComponent<DrivableVehicle>().Configure(new[] { StoryFlags.EngineStarted }, new Vector3(-0.45f, -0.25f, 0.2f));
            suv.AddComponent<VehicleRepair>().Configure(CreateSuvRepairJob(), new[] { StoryFlags.SuvInspected },
                new[] { StoryFlags.SuvRepaired }, new[] { StoryFlags.EngineStarted }, "CS_016");

            // Inspection zone around the SUV (CS_014); switched off once inspected so the SUV itself answers.
            GameObject inspect = Interact(root, "Story_InspectSuv", new Vector3(24f, 0.9f, 17.25f), new Vector3(5.2f, 1.8f, 2.6f), null,
                "Inspect the SUV", "CS_014", new string[0], new[] { StoryFlags.AirfieldKnown });
            inspect.GetComponent<Collider>().isTrigger = true;
            OnFlag(root, StoryFlags.SuvInspected, false, inspect);

            var horde = new GameObject("Garage Horde (after engine start)");
            horde.transform.SetParent(root, false);
            var spots = new (Vector3 pos, string look)[]
            {
                (new Vector3(12f, 0f, 23.6f), "party_m_red"), (new Vector3(18f, 0f, 23.8f), "dress_red"),
                (new Vector3(29f, 0f, 23.6f), "casual_f"), (new Vector3(40f, 0f, 6f), "beach_tee"),
                (new Vector3(41f, 0f, 29f), "party_f_pink"), (new Vector3(44f, 0f, 22f), "business_m"),
            };
            for (int i = 0; i < spots.Length; i++)
                Characters.ZombiePopulation.Spawn(horde.transform, Characters.ZombieAssets.Get(spots[i].look), spots[i].pos, 0f,
                    $"Zombie_Horde_{i + 1}", false, useNavMesh: true);
            horde.SetActive(false);
            OnFlag(root, StoryFlags.EngineStarted, true, horde);
        }

        // ── M05: gate and estate exit (CS_017) ───────────────────────────────────

        static void BuildGateAndExit(Transform root)
        {
            GameObject gate = Box(root, k_GateName, new Vector3(32f, 1.7f, 17.25f), new Vector3(0.12f, 3.4f, 4.5f), s_Shutter);
            gate.isStatic = false;
            GameObjectUtility.SetStaticEditorFlags(gate, 0);
            gate.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            OnFlag(root, StoryFlags.EstateGateOpen, false, gate);
            Interact(root, "Story_GateControl", new Vector3(31.75f, 1.3f, 14.3f), new Vector3(0.1f, 0.3f, 0.2f), s_Steel,
                "Open the garage gate", null, new[] { StoryFlags.EstateGateOpen }, null); // open on foot at any time (D-156)

            Box(root, "Estate_Drive", new Vector3(41f, 0.02f, 17.25f), new Vector3(18f, 0.04f, 6f), s_Asphalt);
            var exit = new GameObject("Estate_ExitLine");
            exit.transform.SetParent(root, false);
            exit.transform.localPosition = new Vector3(48f, 1.5f, 17.25f);
            var box = exit.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(1f, 3f, 30f);
            exit.AddComponent<EstateExitTrigger>().Configure(new[] { StoryFlags.EstateGateOpen }, "CS_017", new[] { StoryFlags.EstateExitCrossed });
        }

        /// <summary>Objective chain for M01 to M05 (shown by ObjectiveTracker; first unfinished available step).</summary>
        internal static ObjectiveStep[] MissionObjectives()
        {
            ObjectiveStep S(string text, string required, string done) => new ObjectiveStep { Text = text, RequiredFlag = required, DoneFlag = done };
            return new[]
            {
                S("Find your jacket", k_FlagOpeningDone, StoryFlags.JacketMissingNoticed),
                S("Look at the blood under the door", StoryFlags.JacketMissingNoticed, StoryFlags.BloodInspected),
                S("Unlock the bedroom door", StoryFlags.BloodInspected, StoryFlags.BedroomDoorUnlocked),
                S("Take the flashlight from the hallway bench", StoryFlags.BedroomDoorUnlocked, StoryFlags.FlashlightTaken),
                S("Find out what happened", StoryFlags.FlashlightTaken, StoryFlags.FirstEncounterStarted),
                S("Fight her off or run to the security room", StoryFlags.FirstEncounterStarted, StoryFlags.SecurityRoomReached),
                S("Search the CCTV recordings for what happened", StoryFlags.SecurityRoomReached, StoryFlags.CctvSeen),
                S("Help the injured guard", StoryFlags.TitleShown, StoryFlags.GuardSpoken),
                S("Take the guard's radio, access card and cabinet key", StoryFlags.GuardSpoken, StoryFlags.CabinetKeyTaken),
                S("Open the weapons cabinet", StoryFlags.CabinetKeyTaken, StoryFlags.WeaponUnlocked),
                S("Take the handgun", StoryFlags.WeaponUnlocked, k_FlagPistolTaken),
                S("Check the helicopter on the helipad", k_FlagPistolTaken, StoryFlags.AirfieldKnown),
                S("Find a working vehicle in the garage", StoryFlags.AirfieldKnown, StoryFlags.SuvInspected),
                S("Find the 10 SUV parts, then repair it", StoryFlags.SuvInspected, StoryFlags.SuvRepaired),
                S("Start the engine", StoryFlags.SuvRepaired, StoryFlags.EngineStarted),
                S("Open the garage gate", StoryFlags.EngineStarted, StoryFlags.EstateGateOpen),
                S("Drive out of the estate", StoryFlags.EstateGateOpen, StoryFlags.EstateExitCrossed),
            };
        }

        // ── Helpers ──────────────────────────────────────────────────────────────

        static GameObject Interact(Transform parent, string name, Vector3 pos, Vector3 size, Material material, string prompt,
            string cutsceneId, string[] setFlags, string[] requiredFlags)
        {
            GameObject go = Box(parent, name, pos, size, material ?? s_Prop);
            go.isStatic = false;
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            if (material == null) go.GetComponent<Renderer>().enabled = false; // interaction zone only
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            go.AddComponent<InteractableEvent>().Configure(prompt, cutsceneId, setFlags, requiredFlags);
            return go;
        }

        static GameObject InteriorPropModel(string id)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(InteriorProps.Prefab(id));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            return model;
        }

        /// <summary>What each SUV part looks like and how it lies.</summary>
        static (GameObject model, Quaternion turn) PartModel(string id) => id switch
        {
            "suv01_key_fob" => (HardwareKit.Item("key_fob"), Quaternion.LookRotation(Vector3.down, Vector3.right)), // hangs on the board
            "suv02_battery" => (HardwareKit.Item("battery"), Quaternion.Euler(0f, 15f, 0f)),
            "suv03_fuel_can" => (InteriorPropModel("metal_jerrycan"), Quaternion.Euler(0f, 25f, 0f)),
            "suv04_spare_wheel" => (InteriorPropModel("old_tyre"), Quaternion.identity),
            "suv05_jack" => (HardwareKit.Item("jack"), Quaternion.Euler(0f, 70f, 0f)),
            "suv06_lug_toolkit" => (InteriorPropModel("ratchet_wrench"), Quaternion.Euler(90f, 70f, 0f)),
            "suv07_coolant" => (InteriorPropModel("plastic_jerrycan"), Quaternion.Euler(0f, 60f, 0f)),
            "suv08_fuse" => (HardwareKit.Item("fuse"), Quaternion.identity),
            "suv09_repair_kit" => (InteriorPropModel("metal_toolbox"), Quaternion.Euler(0f, -8f, 0f)),
            _ => (InteriorPropModel("circuit_board"), Quaternion.Euler(0f, 20f, 0f)),
        };

        static void Item(Transform parent, string name, string id, string display, Vector3 pos, GameObject model, Quaternion turn, string[] required, string[] setFlags)
        {
            GameObject go = Box(parent, name, pos, new Vector3(0.18f, 0.08f, 0.24f), s_Prop);
            Dress(go, model, turn);
            go.isStatic = false;
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            go.AddComponent<ItemPickup>().Configure(id, display, 1, required, setFlags);
        }

        static void Trigger(Transform parent, string name, Vector3 pos, Vector3 size, string cutsceneId, string[] setFlags, string[] required)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            go.AddComponent<StoryTrigger>().Configure(cutsceneId, setFlags, required, setFlags.Length > 0 ? setFlags : null);
        }

        static void OnFlag(Transform parent, string flag, bool activate, params GameObject[] targets)
        {
            var go = new GameObject($"OnFlag {flag} {(activate ? "show" : "hide")} {targets[0].name}");
            go.transform.SetParent(parent, false);
            var activator = go.AddComponent<StoryFlagActivator>();
            if (activate) activator.Configure(flag, targets);
            else activator.ConfigureDeactivate(flag, targets);
        }
    }
}
