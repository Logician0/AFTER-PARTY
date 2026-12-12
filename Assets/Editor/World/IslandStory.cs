using System.Collections.Generic;
using System.Linq;
using Game.Characters;
using Game.Interaction;
using Game.Inventory;
using Game.Puzzles;
using Game.Story;
using Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Story chapters 6 to 8 of the master spec on the island (D-149): the northern checkpoint and Marcus's radio
    /// call, the casino rescue, and the hotel that becomes a safe house. Everything is placed on ground a person can
    /// walk to from the building's front door. Part of the world build; tools/unity.sh story rebuilds it alone.
    /// </summary>
    public static class IslandStory
    {
        public const string k_CasinoId = "ENV_033", k_HotelId = "ENV_046";
        public const string k_RootName = "Story Chapters 6 to 8";
        const string k_Meshes = "Assets/_Game/Data/World/Story";

        /// <summary>Casino floor left clear for the VIP lounge (building frame); the lounge walls stand 1 m inside its open sides.</summary>
        public static readonly Rect k_VipLounge = Rect.MinMaxRect(-17.8f, 2.6f, -8.4f, 11.8f);

        /// <summary>The breaker label of the VIP supply.</summary>
        public static readonly bool[] k_VipCircuit = { false, true, true, false };

        static Transform s_Root;
        static readonly List<Vector3> s_Used = new List<Vector3>();

        /// <summary>Rebuilds the chapters in the saved Island scene.</summary>
        public static void Run()
        {
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            var plan = new WorldPlan(WorldBuilder.k_Seed, WorldBuilder.k_HeightSamplesPerTile);
            LocationBuilder.PlanCatalogue(plan);
            plan.PlanCity();
            Build(plan);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new System.Exception("[IslandStory] Could not save the Island scene");
        }

        /// <summary>Builds the chapters into the open scene and points the objective list at them.</summary>
        public static void Build(WorldPlan plan)
        {
            GameObject old = GameObject.Find(k_RootName);
            if (old != null) Object.DestroyImmediate(old);
            AssetDatabase.DeleteAsset(k_Meshes);
            s_Root = new GameObject(k_RootName).transform;
            s_Used.Clear();
            Physics.SyncTransforms();

            BuildingEntrance casino = PlaceDoor(k_CasinoId), hotel = PlaceDoor(k_HotelId);
            var steps = new List<ObjectiveStep>(MansionSliceBuilder.MissionObjectives());
            Checkpoint(casino, steps);
            Casino(casino, steps);
            Hotel(plan, hotel, steps);

            ObjectiveTracker tracker = Object.FindAnyObjectByType<ObjectiveTracker>();
            tracker.Configure(steps);
            EditorUtility.SetDirty(tracker);
            Debug.Log($"[IslandStory] {steps.Count} objectives; casino {casino.DoorWorld:F0}, hotel {hotel.DoorWorld:F0}");
        }

        static void Step(List<ObjectiveStep> steps, string text, string required, string done, Vector3 target) =>
            steps.Add(new ObjectiveStep { Text = text, RequiredFlag = required, DoneFlag = done, HasTarget = true, Target = target });

        // ── Chapter 6: the closed checkpoint and the radio call ──────────────────

        static void Checkpoint(BuildingEntrance casino, List<ObjectiveStep> steps)
        {
            Vector3 home = GameObject.FindWithTag("Player").transform.position;
            Transform[] gates = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Northern Checkpoint ")).ToArray();
            if (gates.Length == 0) throw new System.Exception("[IslandStory] No northern checkpoint in the scene");
            foreach (Transform gate in gates)
                Volume("Story_" + gate.name, gate.TransformPoint(new Vector3(0f, 2f, 28f)), gate.rotation, new Vector3(50f, 16f, 50f),
                    "CS_019", new[] { StoryFlags.CasinoMarked }, new[] { StoryFlags.EstateExitCrossed }, new[] { StoryFlags.CasinoMarked });
            // Going straight to the casino works too: the call comes through on the way in.
            Volume("Story_CasinoCall", casino.DoorWorld + casino.OutWorld * 25f, casino.transform.rotation, new Vector3(90f, 30f, 60f),
                "CS_019", new[] { StoryFlags.CasinoMarked }, new[] { StoryFlags.EstateExitCrossed }, new[] { StoryFlags.CasinoMarked });
            Transform nearest = gates.OrderBy(g => (g.position - home).sqrMagnitude).First();
            Step(steps, "Check the northern checkpoint. It may be the way out", StoryFlags.EstateExitCrossed, StoryFlags.CasinoMarked, nearest.TransformPoint(new Vector3(0f, 0f, 12f)));
        }

        // ── Chapter 7: the casino ────────────────────────────────────────────────

        static void Casino(BuildingEntrance e, List<ObjectiveStep> steps)
        {
            VipLounge(e, out Vector3 door, out Vector3 panel);
            Physics.SyncTransforms();
            List<Vector3> walk = Walkable(e);
            Debug.Log($"[IslandStory] casino: {walk.Count} walkable cells, floors {Storeys(e, walk)}");

            Volume("Story_CasinoEntered", e.DoorWorld - e.OutWorld * 3f + Vector3.up * 1.5f, e.transform.rotation, new Vector3(8f, 3f, 5f), "",
                new[] { StoryFlags.CasinoReached }, new[] { StoryFlags.CasinoMarked });

            var infected = new GameObject("Casino Infected");
            infected.transform.SetParent(s_Root, false);
            string[] looks = { "party_m", "dress_red", "business_m", "party_f", "guard", "business_f", "party_m_red" };
            Vector2[] around = { new Vector2(-8f, -6f), new Vector2(8f, -6f), new Vector2(0f, 2f), new Vector2(10f, 3f), new Vector2(-5f, 0f), new Vector2(4f, 8f), new Vector2(-14f, -8f) };
            for (int i = 0; i < looks.Length; i++)
                ZombieAt(infected.transform, looks[i], Spot(e, walk, 0, around[i], 1.5f), i * 73f, $"Zombie_Casino_{i + 1}");
            infected.SetActive(false);
            var group = new GameObject("Casino Encounter").AddComponent<EncounterGroup>();
            group.transform.SetParent(s_Root, false);
            group.transform.position = e.transform.TransformPoint(new Vector3(0f, 1f, 0f));
            group.Configure(StoryFlags.CasinoMarked, StoryFlags.CasinoCleared, infected);

            Vector3 desk = Spot(e, walk, Mathf.Min(1, e.Floors - 1), new Vector2(-10f, 6f), 1f);
            Solid("Story_CountingDesk", desk + Vector3.up * 0.4f, e.transform.rotation, new Vector3(0.7f, 0.8f, 0.5f), M.Wood);
            Pickup("Story_VipCard", "vip_key_card", "VIP key card", desk + Vector3.up * 0.83f, e.transform.rotation, new Vector3(0.22f, 0.03f, 0.14f),
                new[] { StoryFlags.VipPowerOn }, new[] { StoryFlags.VipCardTaken }, "Restore the VIP power first");

            Step(steps, "Marcus is in the casino. Go and get him", StoryFlags.CasinoMarked, StoryFlags.CasinoReached, e.DoorWorld);
            Step(steps, "Clear the casino floor", StoryFlags.CasinoReached, StoryFlags.CasinoCleared, e.transform.TransformPoint(Vector3.zero));
            Step(steps, "Restore power to the VIP lounge. Set the breakers to the label", StoryFlags.CasinoCleared, StoryFlags.VipPowerOn, panel);
            Step(steps, "Find the VIP key card in the office upstairs", StoryFlags.VipPowerOn, StoryFlags.VipCardTaken, desk);
            Step(steps, "Open the VIP lounge", StoryFlags.VipCardTaken, StoryFlags.MarcusJoined, door);
        }

        /// <summary>Walls, door, breaker panel and furniture of the VIP lounge, with Marcus inside.</summary>
        static void VipLounge(BuildingEntrance e, out Vector3 door, out Vector3 panel)
        {
            const float h = 3f, t = 0.15f, doorWidth = 1.2f;
            float x0 = k_VipLounge.xMin, x1 = k_VipLounge.xMax - 1.2f, z0 = k_VipLounge.yMin + 1.6f, z1 = k_VipLounge.yMax;
            float cx = (x0 + x1) * 0.5f;
            Material wall = M.Plain("M_B_VipWall", new Color(0.16f, 0.07f, 0.1f), 0.35f), gold = M.Plain("M_B_VipGold", new Color(0.83f, 0.66f, 0.3f), 0.75f, 0.8f);
            Material velvet = M.Plain("M_B_VipVelvet", new Color(0.42f, 0.04f, 0.12f), 0.1f);
            var kit = new BuildingKit { SolidMesh = true };
            kit.Box(wall, new Vector3((x0 + cx - doorWidth * 0.5f) * 0.5f, 0f, z0), new Vector3(cx - doorWidth * 0.5f - x0, h, t));
            kit.Box(wall, new Vector3((x1 + cx + doorWidth * 0.5f) * 0.5f, 0f, z0), new Vector3(x1 - cx - doorWidth * 0.5f, h, t));
            kit.Box(wall, new Vector3(cx, 2.2f, z0), new Vector3(doorWidth, h - 2.2f, t), bottom: true);
            kit.Box(wall, new Vector3(x1, 0f, (z0 + z1) * 0.5f), new Vector3(t, h, z1 - z0));
            kit.Box(wall, new Vector3(cx, h, (z0 + z1) * 0.5f), new Vector3(x1 - x0 + t, 0.12f, z1 - z0 + t), bottom: true);
            kit.Box(gold, new Vector3(cx, h - 0.12f, z0 - 0.09f), new Vector3(x1 - x0, 0.08f, 0.03f));
            kit.Board(SignArt.SignMaterial, new Vector3(cx, 2.55f, z0 - 0.1f), 2.4f, 0.3f, SignArt.Board("VIP LOUNGE"));
            kit.Box(velvet, new Vector3(cx, 0.021f, (z0 + z1) * 0.5f + 0.2f), new Vector3(x1 - x0 - 0.8f, 0.012f, z1 - z0 - 1f)); // carpet
            // Velvet sofas along the back and side, a low table with bottles.
            foreach ((Vector3 at, Vector3 size, Vector3 back, Vector3 backSize) in new[]
            {
                (new Vector3(cx, 0f, z1 - 0.7f), new Vector3(4f, 0.42f, 0.8f), new Vector3(cx, 0.42f, z1 - 0.38f), new Vector3(4f, 0.45f, 0.2f)),
                (new Vector3(x0 + 0.7f, 0f, z1 - 3f), new Vector3(0.8f, 0.42f, 2.6f), new Vector3(x0 + 0.38f, 0.42f, z1 - 3f), new Vector3(0.2f, 0.45f, 2.6f)),
            })
            {
                kit.Box(velvet, at, size);
                kit.Box(velvet, back, backSize);
            }
            kit.Box(gold, new Vector3(cx, 0f, z1 - 2.3f), new Vector3(1.4f, 0.38f, 0.7f));
            kit.Box(M.DarkTrim, new Vector3(cx, 0.38f, z1 - 2.3f), new Vector3(1.6f, 0.05f, 0.9f), bottom: true);
            for (int i = 0; i < 3; i++) kit.ProductCylinder(SignArt.Product(1, 4 + i * 5), new Vector3(cx - 0.4f + i * 0.35f, 0.43f, z1 - 2.2f), 0.04f, 0.26f);
            kit.Save("VipLounge", k_Meshes, s_Root, e.transform.position, e.transform.eulerAngles.y);

            door = e.transform.TransformPoint(new Vector3(cx, 0f, z0));
            GameObject slab = Solid("Story_VipDoor", e.transform.TransformPoint(new Vector3(cx, 1.1f, z0)), e.transform.rotation, new Vector3(doorWidth, 2.2f, 0.08f), gold);
            Object.DestroyImmediate(slab.GetComponent<MeshRenderer>());
            slab.transform.localScale = Vector3.one;
            slab.GetComponent<BoxCollider>().size = new Vector3(doorWidth, 2.2f, 0.08f);
            var leaves = new GameObject("Leaves").transform;
            leaves.SetParent(slab.transform, false);
            leaves.localPosition = new Vector3(-doorWidth * 0.5f, -1.1f, 0f);
            HardwareKit.ClosedLeaves(leaves, doorWidth, 2.2f, HardwareKit.DoorStyle.Walnut);
            slab.AddComponent<InteractableEvent>().Configure("Open the VIP lounge", "CS_020", new[] { StoryFlags.MarcusJoined }, new[] { StoryFlags.VipPowerOn, StoryFlags.VipCardTaken });
            OnFlag(StoryFlags.MarcusJoined, false, slab);

            var lamp = new GameObject("VIP Light").AddComponent<Light>();
            lamp.transform.SetParent(s_Root, false);
            lamp.transform.position = e.transform.TransformPoint(new Vector3(cx, h - 0.4f, (z0 + z1) * 0.5f));
            lamp.type = LightType.Point;
            lamp.range = 9f;
            lamp.intensity = 3f;
            lamp.color = new Color(1f, 0.8f, 0.6f);
            lamp.lightmapBakeType = LightmapBakeType.Realtime;
            lamp.gameObject.SetActive(false);
            OnFlag(StoryFlags.VipPowerOn, true, lamp.gameObject);

            // Breaker panel on the outside of the lounge, east of the door.
            float px = (x1 + cx + doorWidth * 0.5f) * 0.5f;
            panel = e.transform.TransformPoint(new Vector3(px, 1.3f, z0 - 0.2f));
            GameObject box = Solid("Story_VipBreakers", e.transform.TransformPoint(new Vector3(px, 1.4f, z0 - 0.13f)), e.transform.rotation, new Vector3(1.8f, 0.7f, 0.1f), M.Steel);
            var circuit = box.AddComponent<CircuitPanel>();
            var lamps = new Renderer[k_VipCircuit.Length];
            for (int i = 0; i < lamps.Length; i++)
            {
                GameObject breaker = Solid($"Story_VipBreaker_{i + 1}", e.transform.TransformPoint(new Vector3(px - 0.6f + i * 0.4f, 1.4f, z0 - 0.22f)), e.transform.rotation, new Vector3(0.14f, 0.34f, 0.09f), M.RedPaint);
                breaker.AddComponent<CircuitBreaker>().Configure(circuit, i);
                lamps[i] = breaker.GetComponent<Renderer>();
            }
            circuit.Configure(k_VipCircuit, StoryFlags.VipPowerOn, lamps);

            GameObject marcus = Person("Marcus", "casual_jacket", e.transform.TransformPoint(new Vector3(cx, 0.03f, z0 + 2.2f)), e.transform.eulerAngles.y + 180f);
            marcus.AddComponent<Companion>().Configure(StoryFlags.MarcusJoined);
        }

        // ── Chapter 8: the hotel safe house ──────────────────────────────────────

        static void Hotel(WorldPlan plan, BuildingEntrance e, List<ObjectiveStep> steps)
        {
            List<Vector3> walk = Walkable(e);
            List<int> storeys = Storeys(e, walk);
            int upper = storeys.Where(f => f <= 2).DefaultIfEmpty(0).Max();
            Debug.Log($"[IslandStory] hotel: {walk.Count} walkable cells, floors {string.Join(",", storeys)}, survivors on {upper}");
            if (upper == 0) throw new System.Exception("[IslandStory] The hotel's upper floors cannot be reached on foot");
            float y = upper * e.FloorHeight;
            Rect room = e.Room;

            // Survivors (PLACEHOLDER bodies; Isabelle, a doctor, a mechanic and staff per the spec's roster).
            (string name, string look, Vector2 at)[] people =
            {
                ("Isabelle", "business_f", new Vector2(-1.5f, -2f)), ("Doctor", "business_m", new Vector2(-4f, -3f)),
                ("Mechanic", "worker", new Vector2(1.5f, -4f)), ("Resort Staff", "casual_f", new Vector2(-4.5f, 0.5f)),
            };
            foreach ((string name, string look, Vector2 at) in people)
            {
                Vector3 p = Spot(e, walk, upper, at, 1.4f);
                Person("Survivor " + name, look, p, Random(p) * 360f);
            }
            Volume("Story_HotelSurvivors", e.transform.TransformPoint(new Vector3(room.center.x, y + 1.3f, room.center.y)), e.transform.rotation,
                new Vector3(room.width, 2.4f, room.height), "CS_021", new[] { StoryFlags.SurvivorsMet }, new[] { StoryFlags.MarcusJoined });

            // Secure access: three stacks of boards on the ground floor, each boards up the window beside it.
            var boarded = new string[3];
            Vector3 firstStack = Vector3.zero;
            (Vector2 near, Vector3 window, float yaw)[] windows =
            {
                (new Vector2(room.xMin + 0.8f, -3f), new Vector3(room.xMin + 0.06f, 1.5f, -3f), 90f),
                (new Vector2(room.xMin + 0.8f, 3f), new Vector3(room.xMin + 0.06f, 1.5f, 3f), 90f),
                (new Vector2(-2f, room.yMax - 0.8f), new Vector3(-2f, 1.5f, room.yMax - 0.06f), 0f),
            };
            for (int i = 0; i < 3; i++)
            {
                boarded[i] = $"hotelBoarded{i + 1}";
                Vector3 p = Spot(e, walk, 0, windows[i].near, 1f);
                if (i == 0) firstStack = p;
                GameObject stack = Solid($"Story_Boards_{i + 1}", p + Vector3.up * 0.15f, e.transform.rotation * Quaternion.Euler(0f, 20f * i, 0f), new Vector3(0.35f, 0.3f, 1.1f), M.Wood);
                stack.AddComponent<InteractableEvent>().Configure("Board up the window", "", new[] { boarded[i] }, new[] { StoryFlags.SurvivorsMet }, null, 1.5f);
                OnFlag(boarded[i], false, stack);
                var planks = new GameObject($"Boarded Window {i + 1}");
                planks.transform.SetParent(s_Root, false);
                planks.transform.SetPositionAndRotation(e.transform.TransformPoint(windows[i].window), e.transform.rotation * Quaternion.Euler(0f, windows[i].yaw, 0f));
                for (int k = 0; k < 4; k++)
                {
                    GameObject plank = Solid("Plank", planks.transform.TransformPoint(new Vector3(0f, -0.75f + k * 0.5f, 0f)), planks.transform.rotation * Quaternion.Euler(0f, 0f, k % 2 == 0 ? 4f : -5f), new Vector3(2.8f, 0.22f, 0.05f), M.Wood);
                    plank.transform.SetParent(planks.transform, true);
                }
                planks.SetActive(false);
                OnFlag(boarded[i], true, planks);
            }
            Combine(StoryFlags.HotelSecured, boarded);

            // Supplies from the shops of the district around the hotel.
            Vector3 food = Supply(plan, e, LotKind.Shophouse, (int)SignArt.Style.Grocery, "Story_Food", "hotel_food", "Box of food", StoryFlags.FoodFound);
            Vector3 water = Supply(plan, e, LotKind.Restaurant, -1, "Story_Water", "hotel_water", "Water bottles", StoryFlags.WaterFound);
            Vector3 medicine = Supply(plan, e, LotKind.Shophouse, (int)SignArt.Style.Pharmacy, "Story_Medicine", "hotel_medicine", "First aid supplies", StoryFlags.MedicineFound);

            Vector3 table = Spot(e, walk, upper, new Vector2(0f, -1f), 1.1f);
            Solid("Story_SupplyTable", table + Vector3.up * 0.4f, e.transform.rotation, new Vector3(1f, 0.8f, 0.6f), M.Wood)
                .AddComponent<InteractableEvent>().Configure("Hand over the supplies", "", new[] { StoryFlags.HotelSupplied },
                    new[] { StoryFlags.SurvivorsMet, StoryFlags.FoodFound, StoryFlags.WaterFound, StoryFlags.MedicineFound });

            Vector3 generator = Spot(e, walk, 0, new Vector2(-4f, 5f), 1.1f);
            Solid("Story_HotelGenerator", generator + Vector3.up * 0.45f, e.transform.rotation, new Vector3(1f, 0.9f, 0.6f), M.YellowPaint)
                .AddComponent<InteractableEvent>().Configure("Start the generator", "CS_022", new[] { StoryFlags.HotelSafehouseReady },
                    new[] { StoryFlags.HotelSecured, StoryFlags.HotelSupplied }, null, 2f);

            Vector3 bed = Spot(e, walk, upper, new Vector2(-4f, -5f), 1.1f);
            Solid("Story_SafehouseBed", bed + Vector3.up * 0.2f, e.transform.rotation, new Vector3(0.9f, 0.4f, 1.9f), M.WhiteCanvas)
                .AddComponent<SafehouseBed>().Configure(StoryFlags.HotelSafehouseReady);
            for (int f = 0; f <= upper; f++)
            {
                var lamp = new GameObject($"Hotel Light {f}").AddComponent<Light>();
                lamp.transform.SetParent(s_Root, false);
                lamp.transform.position = e.transform.TransformPoint(new Vector3(room.center.x, (f + 1) * e.FloorHeight - 0.7f, room.center.y));
                lamp.type = LightType.Point;
                lamp.range = 12f;
                lamp.intensity = 2.5f;
                lamp.color = new Color(1f, 0.87f, 0.7f);
                lamp.lightmapBakeType = LightmapBakeType.Realtime;
                lamp.gameObject.SetActive(false);
                OnFlag(StoryFlags.HotelSafehouseReady, true, lamp.gameObject);
            }

            Step(steps, "Answer the distress signal from the hotel. Try the upper floors", StoryFlags.MarcusJoined, StoryFlags.SurvivorsMet, e.transform.TransformPoint(new Vector3(room.center.x, y, room.center.y)));
            Step(steps, "Board up the three ground floor windows", StoryFlags.SurvivorsMet, StoryFlags.HotelSecured, firstStack);
            Step(steps, "Find food for the survivors", StoryFlags.HotelSecured, StoryFlags.FoodFound, food);
            Step(steps, "Find clean water", StoryFlags.HotelSecured, StoryFlags.WaterFound, water);
            Step(steps, "Find first aid supplies in the pharmacy", StoryFlags.HotelSecured, StoryFlags.MedicineFound, medicine);
            Step(steps, "Bring the supplies to the survivors", StoryFlags.HotelSecured, StoryFlags.HotelSupplied, table);
            Step(steps, "Start the hotel generator", StoryFlags.HotelSupplied, StoryFlags.HotelSafehouseReady, generator);
            steps.Add(new ObjectiveStep { Text = "The hotel is safe. Rest, or explore the island", RequiredFlag = StoryFlags.HotelSafehouseReady });
        }

        /// <summary>A crate of supplies inside the nearest city building of a kind.</summary>
        static Vector3 Supply(WorldPlan plan, BuildingEntrance hotel, LotKind kind, int variant, string name, string id, string display, string flag)
        {
            BuildingEntrance[] doors = Object.FindObjectsByType<BuildingEntrance>(FindObjectsSortMode.None);
            foreach (CityLot lot in plan.City.Lots.Where(l => l.Kind == kind && (variant < 0 || l.Variant == variant)).OrderBy(l => (l.Position - hotel.transform.position).sqrMagnitude).Take(8))
            {
                BuildingEntrance e = doors.OrderBy(d => (d.transform.position - lot.Position).sqrMagnitude).First();
                if ((e.transform.position - lot.Position).sqrMagnitude > 9f) continue;
                List<Vector3> walk = Walkable(e);
                if (walk.Count < 40) continue;
                Vector3 p = Spot(e, walk, 0, new Vector2(0f, e.Room.yMax - 2f), 0.6f);
                Pickup(name, id, display, p + Vector3.up * 0.2f, e.transform.rotation, new Vector3(0.5f, 0.4f, 0.4f), new[] { StoryFlags.SurvivorsMet }, new[] { flag }, "");
                Debug.Log($"[IslandStory] {display} in {e.name}, {(lot.Position - hotel.transform.position).magnitude:F0} m from the hotel");
                return p;
            }
            throw new System.Exception($"[IslandStory] No {kind} near the hotel for {display}");
        }

        // ── Placement ────────────────────────────────────────────────────────────

        static BuildingEntrance PlaceDoor(string id)
        {
            foreach (PlaceMarker m in Object.FindObjectsByType<PlaceMarker>(FindObjectsSortMode.None))
                if (m.Id == id && m.GetComponentInChildren<BuildingEntrance>() is { } door && door != null) return door;
            throw new System.Exception($"[IslandStory] {id} has no enterable building (run tools/unity.sh world first)");
        }

        /// <summary>Everywhere inside a building a person can walk to from its front door, all storeys.</summary>
        static List<Vector3> Walkable(BuildingEntrance e)
        {
            Vector3 start = e.DoorWorld - e.OutWorld * 1.2f;
            if (Physics.Raycast(start + Vector3.up, Vector3.down, out RaycastHit hit, 2f, ~0, QueryTriggerInteraction.Ignore)) start = hit.point;
            return AccessAudit.Flood(start, e.OutWorld, Vector3.Cross(Vector3.up, e.OutWorld), 0.25f, p =>
            {
                Vector3 l = e.transform.InverseTransformPoint(p);
                return e.Room.Contains(new Vector2(l.x, l.z));
            }).ToList();
        }

        static List<int> Storeys(BuildingEntrance e, List<Vector3> walk)
        {
            var list = new List<int>();
            for (int f = 0; f < e.Floors; f++)
                if (walk.Count(p => OnFloor(e, p, f)) > 60) list.Add(f);
            return list;
        }

        static bool OnFloor(BuildingEntrance e, Vector3 p, int floor) => Mathf.Abs(p.y - e.transform.position.y - floor * e.FloorHeight) < 0.12f;

        /// <summary>The walkable point of a floor nearest to a wish (building frame), clear of stairs, the door and other story objects.</summary>
        static Vector3 Spot(BuildingEntrance e, List<Vector3> walk, int floor, Vector2 wish, float apart)
        {
            Vector3 best = Vector3.zero;
            float bestScore = float.MaxValue;
            Rect stairs = Rect.MinMaxRect(e.Stairs.xMin - 0.6f, e.Stairs.yMin - 0.6f, e.Stairs.xMax + 0.6f, e.Stairs.yMax + 0.6f);
            foreach (Vector3 p in walk)
            {
                if (!OnFloor(e, p, floor)) continue;
                Vector3 l = e.transform.InverseTransformPoint(p);
                var at = new Vector2(l.x, l.z);
                if ((e.HasStairs && stairs.Contains(at)) || (floor == 0 && (l - e.Door).sqrMagnitude < 2.5f * 2.5f)) continue;
                float score = (at - wish).sqrMagnitude;
                if (score >= bestScore || s_Used.Any(u => (u - p).sqrMagnitude < apart * apart)) continue;
                best = p;
                bestScore = score;
            }
            if (bestScore == float.MaxValue) throw new System.Exception($"[IslandStory] No free spot on floor {floor} of {e.name}");
            s_Used.Add(best);
            return best;
        }

        static float Random(Vector3 p) => Mathf.Repeat(p.x * 0.731f + p.z * 0.377f, 1f);

        // ── Objects ──────────────────────────────────────────────────────────────

        static GameObject Solid(string name, Vector3 centre, Quaternion rotation, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(s_Root, false);
            go.transform.SetPositionAndRotation(centre, rotation);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        static void Pickup(string name, string id, string display, Vector3 centre, Quaternion rotation, Vector3 size, string[] required, string[] set, string locked) =>
            Solid(name, centre, rotation, size, M.YellowPaint).AddComponent<ItemPickup>().Configure(id, display, 1, required, set, locked);

        static void Volume(string name, Vector3 centre, Quaternion rotation, Vector3 size, string cutscene, string[] set, string[] required, string[] blocked = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(s_Root, false);
            go.transform.SetPositionAndRotation(centre, rotation);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            go.AddComponent<StoryTrigger>().Configure(cutscene, set, required, blocked);
        }

        static void OnFlag(string flag, bool show, GameObject target)
        {
            var activator = new GameObject($"OnFlag {flag} {(show ? "show" : "hide")} {target.name}").AddComponent<StoryFlagActivator>();
            activator.transform.SetParent(s_Root, false);
            if (show) activator.Configure(flag, target);
            else activator.ConfigureDeactivate(flag, target);
        }

        static void Combine(string result, string[] required)
        {
            var go = new GameObject("All of " + result);
            go.transform.SetParent(s_Root, false);
            go.AddComponent<StoryFlagCombiner>().Configure(result, required);
        }

        static GameObject Person(string name, string look, Vector3 position, float yaw)
        {
            CharacterDefinition definition = Characters.ZombieAssets.Living(look);
            var go = new GameObject(name);
            go.transform.SetParent(s_Root, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = 0.3f;
            capsule.height = definition.Height;
            capsule.center = new Vector3(0f, definition.Height * 0.5f, 0f);
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            visual.AddComponent<CharacterVisual>().Configure(definition, false);
            return go;
        }

        static void ZombieAt(Transform parent, string look, Vector3 position, float yaw, string name) =>
            Characters.ZombiePopulation.Spawn(parent, Characters.ZombieAssets.Get(look), position, yaw, name, false);
    }
}
