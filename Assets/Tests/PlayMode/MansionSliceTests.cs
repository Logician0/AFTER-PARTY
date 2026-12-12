using System.Collections;
using System.Linq;
using Game.Core;
using Game.Cutscenes;
using Game.Cctv;
using Game.Interaction;
using Game.Inventory;
using Game.Player;
using Game.Story;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>End to end check of the generated mansion slice: master spec missions M01 to M05 with no videos (D-143).</summary>
    public class MansionSliceTests
    {
        static int s_SceneCounter;

        /// <summary>Swaps to an empty scene and unloads the mansion so later tests start clean.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Scene empty = SceneManager.CreateScene($"Empty_{++s_SceneCounter}");
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty) yield return SceneManager.UnloadSceneAsync(scene);
            }
            Services.Clear();
            GameEvents.Reset();
        }

        static IEnumerator SkipCutscenesUntil(CutscenePlayer player, System.Func<bool> done, int maxFrames = 300)
        {
            for (int i = 0; i < maxFrames && !done(); i++)
            {
                player.Skip();
                yield return null;
            }
        }

        static T Find<T>(string name) where T : Component
        {
            GameObject go = GameObject.Find(name);
            Assert.IsNotNull(go, name + " exists");
            return go.GetComponent<T>();
        }

        static IEnumerator Teleport(FirstPersonController player, Vector3 position)
        {
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.position = position;
            cc.enabled = true;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
        }

        static IEnumerator WaitFor(System.Func<bool> done, float seconds = 5f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator StoryChainPlaysThrough()
        {
            yield return SceneManager.LoadSceneAsync("MansionSlice", LoadSceneMode.Single);
            yield return null;

            var cutscenes = Services.Get<CutscenePlayer>();
            var state = Services.Get<StoryState>();
            Assert.IsTrue(cutscenes.IsPlaying, "opening plays on start");
            Assert.AreEqual("CS_001", cutscenes.CurrentId);
            var controller = Object.FindAnyObjectByType<FirstPersonController>();
            GameObject player = controller.gameObject;
            player.GetComponent<Game.Combat.Health>().Configure(100000f); // the chain is checked, not the fights
            Assert.IsTrue(controller.InputLocked, "player locked during cutscene");

            // M01: CS_001 to CS_007 in order with no video files.
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.OpeningDone));
            for (int i = 1; i <= 7; i++) Assert.IsTrue(state.Has(StoryState.SeenFlag($"CS_{i:000}")), $"CS_{i:000} seen");
            Assert.IsTrue(state.Has(StoryFlags.BedroomReady));
            Assert.IsFalse(controller.InputLocked, "player free in the bedroom");
            var pistol = Find<WeaponPickup>("Pickup_Pistol (weapons cabinet)");
            Assert.IsFalse(pistol.CanInteract(player), "no gun before the cabinet");

            // M02: jacket, blood, door, flashlight.
            var bedroomDoor = Object.FindObjectsByType<Door>().First(d => d.name == "Door (Wall_West)");
            Assert.IsTrue(bedroomDoor.IsLocked, "bedroom door locked from inside");
            Assert.IsTrue(bedroomDoor.CanInteract(player), "and it answers when it is used");
            Find<InteractableEvent>("Story_EmptyChair").Interact(player);
            Find<InteractableEvent>("Story_BloodUnderDoor").Interact(player);
            bedroomDoor.Interact(player);
            Assert.IsTrue(state.Has(StoryFlags.BedroomDoorUnlocked));
            Assert.IsTrue(bedroomDoor.IsOpen && !bedroomDoor.IsLocked, "using the door unlocks and opens it");
            Find<InteractableEvent>("Story_Flashlight").Interact(player);
            Assert.IsTrue(state.Has(StoryFlags.FlashlightTaken));
            Assert.IsTrue(player.GetComponent<PlayerFlashlight>().IsOn);

            // CS_008 in the foyer, then the first infected is playable.
            yield return Teleport(controller, new Vector3(2.5f, 0.15f, 6f));
            yield return WaitFor(() => cutscenes.CurrentId == "CS_008" || state.Has(StoryFlags.FirstEncounterStarted));
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.FirstEncounterStarted));
            yield return null;
            Assert.IsTrue(GameObject.Find("Zombie_FirstInfected") != null, "first infected active");

            yield return Teleport(controller, new Vector3(14f, 0.15f, 15f));
            yield return WaitFor(() => state.Has(StoryFlags.SecurityRoomReached));
            Assert.IsTrue(state.Has(StoryFlags.SecurityRoomReached));

            // M03: CCTV, CS_009 and CS_010.
            var monitor = Find<CctvConsole>("Story_CctvMonitor");
            Assert.IsTrue(monitor.CanInteract(player));
            monitor.Interact(player);
            yield return null;
            for (int cam = 0; cam < 5 && !monitor.IsComplete; cam++)
            {
                for (int rec = 0; rec < 6 && !monitor.IsComplete; rec++)
                {
                    monitor.StepRecording(1);
                    if (monitor.CurrentRecording == null) break;
                    monitor.MarkEvidence();
                }
                if (!monitor.IsComplete) monitor.StepCamera(1);
                yield return null;
            }
            Assert.IsTrue(monitor.IsComplete, "three clues found");
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.TitleShown));
            Assert.IsTrue(state.Has(StoryFlags.CctvSeen));
            Assert.AreEqual(1f, Time.timeScale);

            // M04: guard, items, cabinet, handgun, helicopter.
            Find<InteractableEvent>("Story_GuardTalk").Interact(player);
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.GuardSpoken));
            Assert.IsFalse(Find<InteractableEvent>("Story_WeaponsCabinet").CanInteract(player), "cabinet needs the key");
            foreach (string item in new[] { "Story_Radio", "Story_AccessCard", "Story_CabinetKey" }) Find<ItemPickup>(item).Interact(player);
            Assert.IsTrue(state.Has(StoryFlags.RadioTaken) && state.Has(StoryFlags.AccessCardTaken) && state.Has(StoryFlags.CabinetKeyTaken));
            Find<InteractableEvent>("Story_WeaponsCabinet").Interact(player);
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.WeaponUnlocked));
            yield return null;
            var weapons = player.GetComponent<PlayerWeapons>();
            pistol.Interact(player);
            Assert.AreEqual("pistol", weapons.Current.Id);
            Assert.IsTrue(state.Has("mansion_pistol_taken"));
            Find<InteractableEvent>("Story_DamagedHelicopter").Interact(player);
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.AirfieldKnown));

            // M05: inspect, ten parts, repair blocked at 9 of 10.
            var vehicle = Object.FindAnyObjectByType<Game.Vehicles.VehicleRepair>();
            var bag = player.GetComponent<Game.Inventory.PlayerItems>().Bag;
            Assert.IsFalse(vehicle.IsActive, "repair waits for the inspection");
            Find<InteractableEvent>("Story_InspectSuv").Interact(player);
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.SuvInspected));
            yield return null;
            Assert.AreEqual(10, vehicle.Progress.Required);
            var parts = Object.FindObjectsByType<ItemPickup>().Where(p => p.ItemId.StartsWith("suv")).ToList();
            Assert.AreEqual(10, parts.Count, "exactly ten parts");
            Assert.AreEqual(10, parts.Select(p => p.ItemId).Distinct().Count());

            var cageDoor = Object.FindObjectsByType<Door>().First(d => Mathf.Abs(d.transform.position.x - 15f) < 0.2f && d.transform.position.z > 24f);
            cageDoor.Interact(player);
            Assert.IsTrue(cageDoor.IsLocked && !cageDoor.IsOpen, "cage locked");
            StringAssert.Contains("cage key", cageDoor.Prompt);
            Find<ItemPickup>("Item_CageKey").Interact(player);
            cageDoor.Interact(player);
            Assert.IsTrue(cageDoor.IsOpen, "cage key opens it");

            var fuse = parts.First(p => p.ItemId == "suv08_fuse");
            var module = parts.First(p => p.ItemId == "suv10_ignition_module");
            fuse.Interact(player);
            module.Interact(player);
            Assert.IsFalse(bag.Has("suv08_fuse") || bag.Has("suv10_ignition_module"), "locked parts stay put");
            Find<InteractableEvent>("Story_DeskCodeNote").Interact(player); // the code opens the desk
            foreach (ItemPickup part in parts.Where(p => p != fuse)) if (part != null) part.Interact(player);
            yield return null;
            Assert.AreEqual(9, vehicle.Progress.Collected(bag));
            Assert.IsFalse(vehicle.CanInteract(player), "cannot repair at 9 of 10");

            var panel = Object.FindAnyObjectByType<Game.Puzzles.CircuitPanel>();
            var breakers = Object.FindObjectsByType<Game.Puzzles.CircuitBreaker>().OrderBy(b => b.name).ToList();
            for (int i = 0; i < breakers.Count; i++)
                if (panel.Label.Split(' ')[i] == "ON") breakers[i].Interact(player);
            Assert.IsTrue(panel.Puzzle.IsSolved);
            fuse.Interact(player);
            yield return null;
            Assert.AreEqual(10, vehicle.Progress.Collected(bag));
            StringAssert.Contains("10 / 10", Game.UI.RepairChecklistHud.Build(vehicle, bag));

            Find<InteractableEvent>("Story_MarcusPhone").Interact(player);
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.MarcusPhoneFound));
            Assert.AreEqual(0, bag.Count("marcus_phone"), "the phone is not an eleventh part");

            Assert.IsTrue(vehicle.CanInteract(player));
            vehicle.Interact(player);
            Assert.IsTrue(state.Has(StoryFlags.SuvRepaired));
            Assert.AreEqual("Start the engine", vehicle.Prompt);
            vehicle.Interact(player);
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.EngineStarted));
            yield return null;
            Assert.IsNotNull(GameObject.Find("Zombie_Horde_1"), "the engine draws the horde");

            // Gate, drive, exit line (CS_017 only on crossing).
            Find<InteractableEvent>("Story_GateControl").Interact(player);
            yield return null;
            Assert.IsNull(GameObject.Find("Estate_GarageGate"), "gate open");
            Assert.AreEqual("Drive", vehicle.Prompt);
            vehicle.Interact(player);
            var drive = vehicle.GetComponent<Game.Vehicles.DrivableVehicle>();
            Assert.IsTrue(drive.IsDriven);
            Assert.IsFalse(state.Has(StoryFlags.EstateExitCrossed));
            drive.UseOverride = true;
            drive.ThrottleOverride = 1f;
            yield return WaitFor(() => cutscenes.CurrentId == "CS_017" || state.Has(StoryFlags.EstateExitCrossed), 15f);
            drive.ThrottleOverride = 0f;
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.EstateExitCrossed) && !cutscenes.IsPlaying);
            Assert.IsTrue(state.Has(StoryFlags.EstateExitCrossed), "crossed the estate exit");
            Assert.IsTrue(state.Has(StoryFlags.IslandUnlocked));
            Assert.IsTrue(state.Has(StoryState.SeenFlag("CS_018")), "CS_018 follows the exit");
            Assert.Greater(drive.GetComponent<Collider>().bounds.max.x, 47.5f, "the SUV nose crossed the exit line");
        }

        [UnityTest]
        public IEnumerator SaveAndLoadDoNotDuplicatePickups()
        {
            yield return SceneManager.LoadSceneAsync("MansionSlice", LoadSceneMode.Single);
            yield return null;
            var cutscenes = Services.Get<CutscenePlayer>();
            var state = Services.Get<StoryState>();
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.OpeningDone));
            GameObject player = Object.FindAnyObjectByType<FirstPersonController>().gameObject;
            state.Set(StoryFlags.SuvInspected); // checkpoint save happens here
            var manager = Services.Get<Game.Save.SaveManager>();
            Assert.IsNotNull(manager.LastSave, "checkpoint flag saved automatically");
            Object.FindObjectsByType<ItemPickup>().First(p => p.ItemId == "suv02_battery").Interact(player);
            Game.Save.SaveData save = manager.Save();

            manager.Load(save);
            yield return null;
            yield return null;
            cutscenes = Services.Get<CutscenePlayer>();
            state = Services.Get<StoryState>();
            Assert.IsFalse(cutscenes.IsPlaying, "the opening does not replay after a load");
            Assert.IsTrue(state.Has(StoryFlags.SuvInspected));
            player = Object.FindAnyObjectByType<FirstPersonController>().gameObject;
            Assert.AreEqual(1, player.GetComponent<Game.Inventory.PlayerItems>().Bag.Count("suv02_battery"));
            Assert.IsFalse(Object.FindObjectsByType<ItemPickup>().Any(p => p.ItemId == "suv02_battery"), "no duplicate pickup");
            Assert.AreEqual(9, Object.FindObjectsByType<ItemPickup>().Count(p => p.ItemId.StartsWith("suv")));
        }

        /// <summary>The Owner could not leave the first room: walking to the door, looking at it and pressing E must be enough.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator BedroomDoorOpensByLookingAtItAndPressingUse()
        {
            yield return SceneManager.LoadSceneAsync("MansionSlice", LoadSceneMode.Single);
            yield return null;
            var cutscenes = Services.Get<CutscenePlayer>();
            var state = Services.Get<StoryState>();
            yield return SkipCutscenesUntil(cutscenes, () => state.Has(StoryFlags.OpeningDone));
            var controller = Object.FindAnyObjectByType<FirstPersonController>();
            var interactor = controller.GetComponent<PlayerInteractor>();
            var door = Object.FindObjectsByType<Door>().First(d => d.name == "Door (Wall_West)");
            yield return Teleport(controller, new Vector3(-1.4f, 0.15f, 2.8f));
            controller.enabled = false; // hold the view still
            foreach (float height in new[] { 1.1f, 1.6f })
            {
                controller.CameraPivot.rotation = Quaternion.LookRotation(new Vector3(0f, height, 2.6f) - controller.CameraPivot.position);
                yield return null;
                yield return null;
                Assert.AreSame(door, interactor.Current, "the door is what the player looks at");
            }
            interactor.HandleInput(new PlayerInputFrame { InteractPressed = true, InteractHeld = true }, 0.02f);
            yield return new WaitForSeconds(0.8f);
            Assert.IsTrue(door.IsOpen);
            Assert.IsTrue(state.Has(StoryFlags.BedroomDoorUnlocked) && state.Has(StoryFlags.BloodInspected), "the mission goes on");
            Assert.IsFalse(Physics.Raycast(new Vector3(-1f, 1.1f, 2.8f), Vector3.right, 1.6f, ~0, QueryTriggerInteraction.Ignore), "the way out is free");
        }

        /// <summary>Nothing the player must use may hide in a floor, wall or counter: some standing view has to hit it first.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator EveryStoryObjectCanBeLookedAt()
        {
            yield return SceneManager.LoadSceneAsync("MansionSlice", LoadSceneMode.Single);
            yield return null;
            Physics.SyncTransforms();
            GameObject cabinet = GameObject.Find("Story_WeaponsCabinet");
            var things = Object.FindObjectsByType<MonoBehaviour>().Where(b => b is IInteractable && b.TryGetComponent(out Collider _)).ToList();
            Assert.Greater(things.Count, 25);
            var hidden = new System.Collections.Generic.List<string>();
            foreach (MonoBehaviour thing in things)
            {
                var own = thing.GetComponent<Collider>();
                bool inCabinet = thing is WeaponPickup && cabinet != null && Vector3.Distance(thing.transform.position, cabinet.transform.position) < 1.3f;
                if (inCabinet) cabinet.SetActive(false);
                Bounds b = own.bounds;
                bool seen = false;
                for (int a = 0; a < 24 && !seen; a++)
                foreach (float reach in new[] { 0.7f, 1.2f, 1.8f })
                {
                    Vector3 eye = b.center + Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward * (reach + Mathf.Min(b.extents.x, b.extents.z));
                    eye.y = 1.78f;
                    Vector3 to = b.center + Vector3.up * b.extents.y * 0.8f - eye;
                    if (Physics.Raycast(eye, to, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Collide) && hit.collider == own) { seen = true; break; }
                }
                if (inCabinet) cabinet.SetActive(true);
                if (!seen) hidden.Add(thing.name);
            }
            Assert.IsEmpty(hidden, "out of sight: " + string.Join(", ", hidden));
        }

        [UnityTest]
        public IEnumerator DoorsOpen()
        {
            yield return SceneManager.LoadSceneAsync("MansionSlice", LoadSceneMode.Single);
            var doors = Object.FindObjectsByType<Door>();
            Assert.AreEqual(11, doors.Length, "mansion, bedroom, service wing and yard doors");
            Door door = doors.First(d => !d.IsLocked);
            Transform leaf = door.transform.Find("Leaf 1"), other = door.transform.Find("Leaf 2");
            float before = leaf.eulerAngles.y, beforeOther = other.eulerAngles.y;
            Services.Get<CutscenePlayer>().Skip();
            door.Interact(null);
            Assert.IsTrue(door.IsOpen);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.6f);
            Assert.That(Mathf.DeltaAngle(before, leaf.eulerAngles.y), Is.GreaterThan(80f));
            Assert.That(Mathf.DeltaAngle(beforeOther, other.eulerAngles.y), Is.LessThan(-80f), "the leaves open the same way");
        }
    }
}
