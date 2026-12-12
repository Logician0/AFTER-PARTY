using System.Collections.Generic;
using Game.Combat;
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
            ("suv01_key_fob", "Key fob", "Security room key cabinet (access card)", new Vector3(10.5f, 1.45f, 14.5f),
                new[] { StoryFlags.AccessCardTaken }, "Key cabinet locked. Needs an access card"),
            ("suv02_battery", "Replacement battery", "Workshop, along the dark corridor", new Vector3(10f, 0.98f, 33.2f), null, ""),
            ("suv03_fuel_can", "Fuel can", "Generator shed in the yard", new Vector3(-8f, 0.25f, 31f), null, ""),
            ("suv04_spare_wheel", "Spare wheel", "Storage cage (find the cage key)", new Vector3(16f, 0.4f, 32.5f), null, ""),
            ("suv05_jack", "Jack", "Garage service bay, by the sports car", new Vector3(25.6f, 0.15f, 12.8f), null, ""),
            ("suv06_lug_toolkit", "Lug toolkit", "Mechanic locker in the garage", new Vector3(19f, 1.05f, 20.85f), null, ""),
            ("suv07_coolant", "Coolant container", "Utility room", new Vector3(22f, 0.2f, 33f), null, ""),
            ("suv08_fuse", "Replacement fuse", "Electrical panel in the service corridor", new Vector3(5f, 0.95f, 22.4f),
                new[] { k_FlagFusePanelSolved }, "Panel closed. Set the breakers to the label"),
            ("suv09_repair_kit", "Repair kit", "Staff supply room (stay quiet)", new Vector3(31.1f, 0.98f, 33.2f), null, ""),
            ("suv10_ignition_module", "Ignition module", "Vehicle office desk (needs the code)", new Vector3(3.5f, 0.95f, 32.6f),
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
            Interact(root, "Story_EmptyChair", new Vector3(-1.1f, 0.45f, 5.2f), new Vector3(0.6f, 0.9f, 0.6f), s_Accent,
                "Look for your jacket", null, new[] { StoryFlags.JacketMissingNoticed }, new[] { StoryFlags.BedroomReady });
            GameObject blood = Interact(root, "Story_BloodUnderDoor", new Vector3(-0.45f, 0.02f, 2.8f), new Vector3(0.7f, 0.04f, 1.3f),
                s_Accent, "Inspect the blood", null, new[] { StoryFlags.BloodInspected }, new[] { StoryFlags.JacketMissingNoticed });
            blood.GetComponent<Collider>().isTrigger = true;
            Interact(root, "Story_DoorLock", new Vector3(-0.2f, 1f, 3.35f), new Vector3(0.1f, 0.2f, 0.15f), s_Accent,
                "Unlock the door", null, new[] { StoryFlags.BedroomDoorUnlocked }, new[] { StoryFlags.BloodInspected });
            foreach (Door door in mansion.GetComponentsInChildren<Door>(true))
                if (door.name == "Door (Wall_West)") door.LockUntil(StoryFlags.BedroomDoorUnlocked);

            GameObject torch = Interact(root, "Story_Flashlight", new Vector3(1f, 0.56f, 8.4f), new Vector3(0.08f, 0.08f, 0.28f), s_Accent,
                "Take the flashlight", null, new[] { StoryFlags.FlashlightTaken }, new[] { StoryFlags.BedroomDoorUnlocked });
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

            Item(root, "Story_Radio", "radio", "Radio", new Vector3(15.2f, 0.86f, 20.8f), new[] { StoryFlags.GuardSpoken }, new[] { StoryFlags.RadioTaken });
            Item(root, "Story_AccessCard", "access_card", "Access card", new Vector3(12.6f, 0.05f, 13.6f), new[] { StoryFlags.GuardSpoken }, new[] { StoryFlags.AccessCardTaken });
            Item(root, "Story_CabinetKey", "cabinet_key", "Cabinet key", new Vector3(17.7f, 1.5f, 15.5f), new[] { StoryFlags.GuardSpoken }, new[] { StoryFlags.CabinetKeyTaken });

            Box(root, "Security_KeyCabinet", new Vector3(10.25f, 1.45f, 14.5f), new Vector3(0.2f, 0.7f, 0.6f), s_Prop);
            GameObject cabinet = Interact(root, "Story_WeaponsCabinet", new Vector3(17.45f, 1f, 19.1f), new Vector3(0.5f, 2f, 1.2f), s_Prop,
                "Unlock the weapons cabinet", "CS_012", new string[0], new[] { StoryFlags.CabinetKeyTaken });
            OnFlag(root, StoryFlags.WeaponUnlocked, false, cabinet); // door swings away; the pistol is behind it
            Box(root, "Security_CabinetBack", new Vector3(17.75f, 1f, 19.1f), new Vector3(0.1f, 2f, 1.2f), s_Prop);
        }

        // ── M04: the damaged helicopter (CS_013) ─────────────────────────────────

        static void BuildHelipad(Transform root)
        {
            var pad = new Vector3(-16f, 0f, -14f);
            Box(root, "Helipad", pad + new Vector3(0f, 0.04f, 0f), new Vector3(14f, 0.08f, 14f), s_Prop);
            Box(root, "Helicopter_Wreck_Body", pad + new Vector3(0f, 1.1f, 0f), new Vector3(2.2f, 2f, 5f), s_Accent);
            GameObject tail = Box(root, "Helicopter_Wreck_Tail", pad + new Vector3(1.5f, 0.6f, 4.5f), new Vector3(0.5f, 0.5f, 4f), s_Accent);
            tail.transform.rotation = Quaternion.Euler(0f, 35f, 12f);
            Interact(root, "Story_DamagedHelicopter", pad + new Vector3(-1.4f, 1.1f, 0f), new Vector3(0.6f, 2f, 3f), null,
                "Inspect the helicopter", "CS_013", new string[0], new[] { k_FlagPistolTaken }).GetComponent<Collider>().isTrigger = true;
        }

        // ── M05: service wing, yard, ten parts ───────────────────────────────────

        static void BuildServiceWing(Transform root)
        {
            Transform wing = new GameObject("Service Wing").transform;
            wing.SetParent(root, false);
            Box(wing, "Floor", new Vector3(16f, 0.05f, 28f), new Vector3(32f, 0.1f, 12f), s_Floor);
            Box(wing, "Ceiling", new Vector3(16f, k_WallHeight + 0.1f, 28f), new Vector3(32.3f, 0.2f, 12.3f), s_Wall);
            WallX(wing, "Wall_Wing_North", 34f, 0f, 32f);
            WallZ(wing, "Wall_Wing_West", 0f, 22f, 34f, new Gap(22.8f, 24.4f, hasDoor: true)); // yard door, dark corridor end
            WallZ(wing, "Wall_Wing_East", 32f, 22f, 34f);
            WallX(wing, "Wall_Wing_Corridor", 25.3f, 0f, 32f, new Gap(2f, 3.6f, hasDoor: true), new Gap(9f, 10.6f, hasDoor: true),
                new Gap(15f, 16.6f, hasDoor: true), new Gap(21f, 22.6f, hasDoor: true), new Gap(28f, 29.6f, hasDoor: true));
            foreach (float x in new[] { 7f, 13f, 19f, 25f }) WallZ(wing, "Wall_Wing_Room", x, 25.3f, 34f);
            foreach (Door door in wing.GetComponentsInChildren<Door>(true))
                if (Mathf.Abs(door.transform.position.x - 15f) < 0.1f) door.LockUntil(StoryFlags.Taken(k_CageKey)); // storage cage

            // The workshop and the corridor are dark (flashlight); the other rooms have a lamp.
            Room(wing, "Vehicle Office", new Vector3(3.5f, 0f, 29.6f));
            Room(wing, "Storage Cage", new Vector3(16f, 0f, 29.6f));
            Room(wing, "Utility Room", new Vector3(22f, 0f, 29.6f));
            Room(wing, "Staff Supply Room", new Vector3(28.5f, 0f, 29.6f));

            Box(wing, "Office_Desk", new Vector3(3.5f, 0.45f, 32.8f), new Vector3(2.2f, 0.9f, 1f), s_Prop);
            Box(wing, "Workshop_Bench", new Vector3(10f, 0.45f, 33.3f), new Vector3(4f, 0.9f, 0.8f), s_Prop);
            Interact(wing, "Story_DeskCodeNote", new Vector3(8.4f, 0.92f, 33.2f), new Vector3(0.25f, 0.02f, 0.18f), s_Accent,
                "Read the note: vehicle office desk code 4127", null, new[] { k_FlagOfficeCodeKnown }, new[] { StoryFlags.SuvInspected });
            Box(wing, "Utility_Boiler", new Vector3(24f, 1f, 33.2f), new Vector3(1.2f, 2f, 1.2f), s_Prop);
            Box(wing, "Supply_Shelf", new Vector3(30.6f, 0.45f, 33.3f), new Vector3(2.4f, 0.9f, 0.8f), s_Prop);

            // Electrical panel puzzle (SUV08) on the corridor side of the garage wall.
            GameObject panelGo = Box(wing, "ElectricalPanel", new Vector3(5f, 1.4f, 22.2f), new Vector3(1.6f, 1f, 0.1f), s_Prop);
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
            Box(wing, "Shed_Roof", shed + new Vector3(0f, 2.6f, 0f), new Vector3(4.4f, 0.15f, 4.4f), s_Prop);
            Box(wing, "Shed_Generator", shed + new Vector3(0.8f, 0.5f, 1f), new Vector3(1.2f, 1f, 0.9f), s_Prop);

            // Sports car with a crawler under it (SUV05) and the mechanic locker (SUV06) in the garage.
            Box(wing, "Garage_SportsCar", new Vector3(28.5f, 0.55f, 14.5f), new Vector3(4.2f, 1.1f, 1.9f), s_Accent);
            Box(wing, "Garage_MechanicLocker", new Vector3(19f, 1f, 21.4f), new Vector3(0.9f, 2f, 0.6f), s_Prop);

            foreach (var part in k_SuvParts)
            {
                var required = new List<string> { StoryFlags.SuvInspected };
                if (part.extra != null) required.AddRange(part.extra);
                GameObject go = Box(wing, "Part_" + part.id, part.pos, new Vector3(0.28f, 0.22f, 0.28f), s_Part);
                go.isStatic = false;
                go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                go.AddComponent<ItemPickup>().Configure(part.id, part.name, 1, required.ToArray(), null, part.locked);
            }
            Item(wing, "Item_CageKey", k_CageKey, "Cage key", new Vector3(28.2f, 0.95f, 21.4f), new[] { StoryFlags.SuvInspected }, null);
            Interact(wing, "Story_MarcusPhone", new Vector3(29.9f, 0.92f, 33.2f), new Vector3(0.1f, 0.02f, 0.18f), s_Screen,
                "Pick up the phone", "CS_015", new string[0], new[] { StoryFlags.SuvInspected });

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
            GameObject body = Box(suv.transform, "Body", new Vector3(0f, 0.85f, 0f), new Vector3(2f, 1.6f, 4.6f), s_Prop);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(body, 0);
            Box(suv.transform, "Windscreen", new Vector3(0f, 1.3f, 1.6f), new Vector3(1.8f, 0.5f, 0.05f), s_Screen);
            foreach (Transform t in suv.transform)
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                if (t.TryGetComponent(out Collider c)) Object.DestroyImmediate(c);
            }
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
            GameObject gate = Box(root, k_GateName, new Vector3(32f, 1.7f, 17.25f), new Vector3(0.25f, 3.4f, 4.5f), s_Accent);
            gate.isStatic = false;
            GameObjectUtility.SetStaticEditorFlags(gate, 0);
            gate.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            OnFlag(root, StoryFlags.EstateGateOpen, false, gate);
            Interact(root, "Story_GateControl", new Vector3(31.75f, 1.3f, 14.3f), new Vector3(0.15f, 0.4f, 0.3f), s_Screen,
                "Open the garage gate", null, new[] { StoryFlags.EstateGateOpen }, new[] { StoryFlags.EngineStarted });

            Box(root, "Estate_Drive", new Vector3(41f, 0.02f, 17.25f), new Vector3(18f, 0.04f, 6f), s_Prop);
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

        static void Item(Transform parent, string name, string id, string display, Vector3 pos, string[] required, string[] setFlags)
        {
            GameObject go = Box(parent, name, pos, new Vector3(0.18f, 0.08f, 0.24f), s_Accent);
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
