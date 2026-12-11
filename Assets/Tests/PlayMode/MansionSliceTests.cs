using System.Collections;
using Game.Core;
using Game.Cutscenes;
using Game.Cctv;
using Game.Interaction;
using Game.Player;
using Game.Story;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>End to end check of the generated mansion slice: opening chain, jacket, CCTV (placeholder story).</summary>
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

        [UnityTest]
        public IEnumerator StoryChainPlaysThrough()
        {
            yield return SceneManager.LoadSceneAsync("MansionSlice", LoadSceneMode.Single);
            yield return null;

            var cutscenes = Services.Get<CutscenePlayer>();
            var state = Services.Get<StoryState>();
            Assert.IsNotNull(cutscenes, "CutscenePlayer registered");
            Assert.IsNotNull(state, "StoryState registered");
            Assert.IsTrue(cutscenes.IsPlaying, "opening plays on start");
            Assert.AreEqual(CutsceneIds.k_Laboratory, cutscenes.CurrentId);

            var controller = Object.FindAnyObjectByType<FirstPersonController>();
            Assert.IsTrue(controller.InputLocked, "player locked during cutscene");

            yield return SkipCutscenesUntil(cutscenes, () => state.Has("opening_done"));
            Assert.IsTrue(state.Has("opening_done"));
            Assert.IsTrue(state.Has(StoryState.SeenFlag(CutsceneIds.k_Party)));
            Assert.IsFalse(controller.InputLocked, "player free after opening");

            var monitor = GameObject.Find("Story_CctvMonitor").GetComponent<CctvConsole>();
            var jacket = GameObject.Find("Story_ForgottenJacket").GetComponent<InteractableEvent>();
            Assert.IsFalse(monitor.CanInteract(controller.gameObject), "CCTV locked until the jacket is found");

            jacket.Interact(controller.gameObject);
            Assert.AreEqual(CutsceneIds.k_ForgottenJacket, cutscenes.CurrentId);
            yield return SkipCutscenesUntil(cutscenes, () => state.Has("mansion_jacket_found"));
            Assert.IsFalse(jacket.CanInteract(controller.gameObject), "jacket is single use");

            Assert.IsTrue(monitor.CanInteract(controller.gameObject));
            monitor.Interact(controller.gameObject);
            Assert.IsTrue(monitor.IsOpen);
            Assert.IsTrue(controller.InputLocked, "player sits at the console");
            Assert.AreEqual(3, monitor.Investigation.Required);
            yield return null;

            // Walk every camera and mark every recording; non evidence clips must not count.
            for (int cam = 0; cam < 5 && !monitor.IsComplete; cam++)
            {
                for (int rec = 0; rec < 5 && !monitor.IsComplete; rec++)
                {
                    monitor.StepRecording(1);
                    if (monitor.CurrentRecording == null) break;
                    StringAssert.Contains("PLACEHOLDER", monitor.Screen.CaptionText);
                    monitor.MarkEvidence();
                }
                if (!monitor.IsComplete) monitor.StepCamera(1);
                yield return null;
            }
            Assert.IsTrue(monitor.IsComplete, "all three clues found");
            Assert.IsFalse(monitor.IsOpen, "console closes for the outbreak cutscene");
            Assert.IsTrue(state.Has(CctvInvestigation.ClueFlag("guest_turns")));
            yield return SkipCutscenesUntil(cutscenes, () => state.Has("mansion_cctv_reviewed"));
            Assert.IsTrue(state.Has(StoryState.SeenFlag(CutsceneIds.k_CctvOutbreak)));
            Assert.AreEqual(1f, Time.timeScale);

            yield return null;
            var zombies = Object.FindObjectsByType<Game.AI.ZombieBrain>();
            Assert.AreEqual(4, zombies.Length, "outbreak activates the zombies");
            foreach (var zombie in zombies)
                Assert.IsTrue(zombie.GetComponent<UnityEngine.AI.NavMeshAgent>().isOnNavMesh, $"{zombie.name} is on the baked NavMesh");

            yield return null;
            var weapons = controller.GetComponent<PlayerWeapons>();
            Assert.AreEqual("fists", weapons.Current.Id);
            var pistol = GameObject.Find("Pickup_Pistol (after CCTV)").GetComponent<WeaponPickup>();
            Assert.IsFalse(state.Has("mansion_escaped"));
            pistol.Interact(controller.gameObject);
            Assert.AreEqual("pistol", weapons.Current.Id, "pistol is equipped on pickup");
            Assert.AreEqual(12, weapons.Magazine);
            Assert.AreEqual(12, weapons.Reserve("ammo_9mm"));
            Assert.IsTrue(state.Has("mansion_pistol_taken"));

            // Vehicle repair: collect all ten parts, fit them, start the car.
            var vehicle = Object.FindAnyObjectByType<Game.Vehicles.VehicleRepair>();
            var bag = controller.GetComponent<Game.Inventory.PlayerItems>().Bag;
            Assert.AreEqual(10, vehicle.Progress.Required);
            Assert.IsTrue(vehicle.IsActive, "mission opens once the pistol is taken");
            Assert.IsFalse(vehicle.CanInteract(controller.gameObject), "nothing to fit yet");

            var parts = Object.FindObjectsByType<Game.Inventory.ItemPickup>();
            Assert.AreEqual(10, parts.Length);
            parts[0].Interact(controller.gameObject);
            Assert.AreEqual(1.5f, vehicle.HoldSeconds, "fitting is a hold");
            vehicle.Interact(controller.gameObject);
            Assert.AreEqual(1, vehicle.Progress.Fitted);
            StringAssert.Contains("[fitted]", Game.UI.RepairChecklistHud.Build(vehicle, bag));
            for (int i = 1; i < parts.Length; i++) parts[i].Interact(controller.gameObject);
            vehicle.Interact(controller.gameObject);
            Assert.IsTrue(state.Has("mansion_vehicle_repaired"));
            Assert.AreEqual("Start the engine", vehicle.Prompt);
            vehicle.Interact(controller.gameObject);
            Assert.IsTrue(state.Has("mansion_vehicle_started"));
            Assert.IsFalse(vehicle.IsActive);
            yield return null;
            Assert.AreEqual(0, Object.FindObjectsByType<Game.Inventory.ItemPickup>().Length, "parts consumed");
        }

        [UnityTest]
        public IEnumerator DoorsOpen()
        {
            yield return SceneManager.LoadSceneAsync("MansionSlice", LoadSceneMode.Single);
            var doors = Object.FindObjectsByType<Door>();
            Assert.AreEqual(4, doors.Length, "front, kitchen, garage and bedroom doors");
            Door door = doors[0];
            float before = door.transform.eulerAngles.y;
            Services.Get<CutscenePlayer>().Skip();
            door.Interact(null);
            Assert.IsTrue(door.IsOpen);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.6f);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(before, door.transform.eulerAngles.y)), Is.GreaterThan(80f));
        }
    }
}
