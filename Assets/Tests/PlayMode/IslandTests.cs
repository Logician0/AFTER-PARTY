using System.Collections;
using Game.Core;
using System.Linq;
using Game.Player;
using Game.Sky;
using Game.Story;
using Game.UI;
using Game.Vehicles;
using Game.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>The generated Island scene: tiles stream around the player and the ground holds them.</summary>
    [Timeout(600000)] // the Island scene holds the whole furnished city (D-147); loading it takes minutes
    public class IslandTests
    {
        static int s_SceneCounter;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            var streamer = Object.FindAnyObjectByType<WorldStreamer>();
            if (streamer != null) Object.DestroyImmediate(streamer); // stop streaming before unloading
            yield return new WaitForSeconds(0.5f);                  // let pending tile loads finish
            Scene empty = SceneManager.CreateScene($"IslandEmpty_{++s_SceneCounter}");
            SceneManager.SetActiveScene(empty);
            var scenes = new System.Collections.Generic.List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++) scenes.Add(SceneManager.GetSceneAt(i));
            foreach (Scene scene in scenes)
                if (scene != empty && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            Services.Clear();
            GameEvents.Reset();
        }

        static IEnumerator WaitFor(System.Func<bool> condition, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator TilesStreamAroundThePlayer()
        {
            yield return SceneManager.LoadSceneAsync("Island", LoadSceneMode.Single);
            var streamer = Object.FindAnyObjectByType<WorldStreamer>();
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            Assert.IsNotNull(streamer);
            Assert.That(streamer.LandTileCount, Is.InRange(40, 54));

            Vector2Int home = WorldGrid.TileOf(player.transform.position);
            yield return WaitFor(() => streamer.IsLoaded(home), 10f);
            Assert.IsTrue(streamer.IsLoaded(home), "player's tile loads");
            Assert.LessOrEqual(streamer.Loaded.Count, 9, "3 by 3 neighbourhood at most");
            Transform proxies = GameObject.Find("Far Land (proxies)").transform;
            Assert.IsFalse(proxies.Find("Far_" + WorldGrid.TileName(home)).gameObject.activeSelf, "far proxy hidden while the tile is loaded");

            // The terrain under the mansion pad matches the mansion grounds height.
            Terrain terrain = GameObject.Find("Terrain_" + WorldGrid.TileName(home)).GetComponent<Terrain>();
            Vector3 p = player.transform.position;
            Assert.AreEqual(p.y, terrain.SampleHeight(p) + terrain.transform.position.y, 0.5f, "terrain pad sits under the mansion");
            Assert.IsTrue(terrain.TryGetComponent(out GrassField _), "the tile draws its grass (D-155)");
            Assert.Greater(terrain.terrainData.treeInstanceCount, 20, "the tile has trees and rocks (city lawns are sparse, D-146)");
            Assert.IsNotNull(GameObject.Find("Rivers"), "river water is always loaded");

            // Move far east: old tiles unload, new ones load, proxies swap back.
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.position = new Vector3(3300f, 200f, 1300f);
            cc.enabled = true;
            Vector2Int far = WorldGrid.TileOf(player.transform.position);
            yield return WaitFor(() => streamer.IsLoaded(far) && !streamer.IsLoaded(home), 10f);
            Assert.IsTrue(streamer.IsLoaded(far));
            Assert.IsFalse(streamer.IsLoaded(home), "home tile unloaded");
            Assert.IsTrue(proxies.Find("Far_" + WorldGrid.TileName(home)).gameObject.activeSelf, "far proxy back after unload");
        }

        [UnityTest]
        public IEnumerator FallingOffTheWorldRecovers()
        {
            yield return SceneManager.LoadSceneAsync("Island", LoadSceneMode.Single);
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            var recovery = player.GetComponent<FallRecovery>();
            yield return new WaitForSeconds(1.5f);
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.position = new Vector3(100f, -90f, 100f);
            cc.enabled = true;
            yield return null;
            yield return null;
            Assert.AreEqual(1, recovery.Recoveries);
            Assert.Greater(player.transform.position.y, 0f);
        }

        static void Put(Transform t, Vector3 p)
        {
            var cc = t.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            t.position = p;
            if (cc != null) cc.enabled = true;
        }

        /// <summary>Owner (D-156): no estate or checkpoint limits; only the open sea past the quarantine line sends the player back.</summary>
        [UnityTest]
        public IEnumerator WholeIslandIsOpenAndOnlyTheSeaIsABoundary()
        {
            yield return SceneManager.LoadSceneAsync("Island", LoadSceneMode.Single);
            Services.Get<Game.Cutscenes.CutscenePlayer>()?.Skip();
            yield return new WaitForSeconds(0.5f);
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            var guard = Object.FindAnyObjectByType<PlayAreaGuard>();
            Assert.IsNotNull(guard, "the island has a play area guard");
            var state = Services.Get<StoryState>();
            Assert.IsFalse(state.Has(StoryFlags.IslandUnlocked), "a new game, before the estate exit");
            string notice = null;
            GameEvents.Notice += t => notice = t;
            guard.Enforce();
            Vector3 home = player.transform.position;
            Assert.AreEqual(PlayAreaBlock.None, guard.LastBlock);

            Put(player.transform, home + new Vector3(400f, 50f, 0f));
            guard.Enforce();
            Assert.AreEqual(PlayAreaBlock.None, guard.LastBlock, "out of the estate on foot before the story exit");
            Put(player.transform, new Vector3(1500f, 60f, 2430f));
            guard.Enforce();
            Assert.AreEqual(PlayAreaBlock.None, guard.LastBlock, "the north is open too");

            Put(player.transform, new Vector3(20f, 5f, 20f));
            guard.Enforce();
            Assert.AreEqual(PlayAreaBlock.Ocean, guard.LastBlock, "the quarantine line in the sea");
            Assert.Less(Vector3.Distance(player.transform.position, new Vector3(1500f, 60f, 2430f)), 1f, "sent back, not killed");
            Assert.IsNotEmpty(notice);

            var gate = GameObject.Find("Story_GateControl").GetComponent<Game.Interaction.InteractableEvent>();
            Assert.IsTrue(gate.CanInteract(player.gameObject), "the garage gate opens on foot at any time");
        }

        [UnityTest]
        public IEnumerator DayNightWeatherAndMapRun()
        {
            yield return SceneManager.LoadSceneAsync("Island", LoadSceneMode.Single);
            Services.Get<Game.Cutscenes.CutscenePlayer>()?.Skip();
            yield return null;
            var cycle = Object.FindAnyObjectByType<DayNightCycle>();
            Assert.IsNotNull(cycle);
            Assert.That(cycle.Hour, Is.InRange(7.9f, 8.5f), "the morning after starts at 08:00");
            Light sun = RenderSettings.sun;
            cycle.Hour = 0f;
            cycle.Apply();
            Assert.IsFalse(sun.enabled, "no sun at midnight");
            cycle.Hour = 12f;
            cycle.Apply();
            Assert.IsTrue(sun.enabled);
            var weather = Object.FindAnyObjectByType<WeatherSystem>();
            weather.Forced = Weather.Rain;
            yield return null;
            Assert.AreEqual(Weather.Rain, weather.Current);
            Assert.IsTrue(weather.GetComponentInChildren<ParticleSystem>().isPlaying, "rain falls");
            var map = Object.FindAnyObjectByType<IslandMapScreen>();
            Assert.IsNotNull(map);
            var mini = Object.FindAnyObjectByType<MiniMap>();
            for (int i = 0; i < 60 && Services.TryGet(out Game.Cutscenes.CutscenePlayer opening) && opening.IsBlocking; i++)
            {
                opening.Skip(); // one scene may follow another
                yield return null;
            }
            yield return null;
            Assert.IsTrue(mini.IsShown, "the minimap is on the screen");
            map.Toggle();
            Assert.IsTrue(map.IsOpen);
            Assert.AreEqual(0f, Time.timeScale, "the game stands still behind the map");
            yield return null;
            Assert.IsFalse(mini.IsShown);
            map.Toggle();
            Assert.IsFalse(map.IsOpen);
            Assert.AreEqual(1f, Time.timeScale);

            var navigator = Services.Get<MapNavigator>();
            navigator.SetMarker(new Vector2(2900f, 1300f));
            for (float until = Time.realtimeSinceStartup + 10f; navigator.Route.Count == 0 && Time.realtimeSinceStartup < until;) yield return null;
            Assert.Greater(navigator.Route.Count, 5, "a way to the marker");
            navigator.SetMarker(navigator.Position + Vector2.one * 3f);
            yield return null;
            yield return null;
            Assert.IsNull(navigator.Marker, "a marker that is reached goes away");
        }

        [UnityTest]
        public IEnumerator TheBigMapFollowsKeysAndMouse()
        {
            yield return SceneManager.LoadSceneAsync("Island", LoadSceneMode.Single);
            for (int i = 0; i < 60; i++)
            {
                if (Services.TryGet(out Game.Cutscenes.CutscenePlayer opening) && opening.IsBlocking) opening.Skip();
                yield return null;
            }
            InputSettings settings = InputSystem.settings;
            InputSettings.BackgroundBehavior before = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            // A batch run has no focused game view, which would swallow the keys.
            InputSettings.EditorInputBehaviorInPlayMode routed = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            var keys = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var map = Object.FindAnyObjectByType<IslandMapScreen>();
                var navigator = Services.Get<MapNavigator>();
                Assert.IsFalse(navigator.Player.InputLocked, "the player is free to move");
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.M));
                yield return null;
                Assert.IsTrue(keys.mKey.isPressed, "the simulated key arrives");
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return null;
                Assert.IsTrue(map.IsOpen, "M opens the map");

                var at = new Vector2(Screen.width * 0.7f, Screen.height * 0.6f);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
                yield return null;
                float scale = map.View.Scale;
                Vector2 under = map.WorldAt(at);
                for (int i = 0; i < 6; i++)
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = at, scroll = new Vector2(0f, 1f) });
                    yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
                    yield return null;
                }
                for (int i = 0; i < 90; i++) yield return null;
                Assert.Greater(map.View.Scale, scale * 2f, "the wheel zooms in");
                Assert.Less(Vector2.Distance(under, map.WorldAt(at)), 3f, "towards the pointer");
                Assert.Greater(map.DetailCells, 0, "and loads the details");

                Vector2 centre = map.View.Centre;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at - new Vector2(60f, 0f) }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at - new Vector2(60f, 0f) });
                yield return null;
                yield return null;
                Assert.Greater(map.View.Centre.x, centre.x + 1f, "dragging moves the map");
                Assert.IsNull(navigator.Marker, "dragging sets no marker");

                Vector2 wanted = map.WorldAt(at);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
                yield return null;
                yield return null;
                Assert.IsTrue(navigator.Marker.HasValue, "a click sets the marker");
                Assert.Less(Vector2.Distance(wanted, navigator.Marker.Value), 25f, "where it was clicked, or on the symbol there");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Right));
                yield return null;
                yield return null;
                Assert.IsNull(navigator.Marker, "a right click removes it");
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.M));
                yield return null;
                yield return null;
                Assert.IsFalse(map.IsOpen, "M closes the map");
            }
            finally
            {
                InputSystem.RemoveDevice(keys);
                InputSystem.RemoveDevice(mouse);
                settings.backgroundBehavior = before;
#if UNITY_EDITOR
                settings.editorInputBehaviorInPlayMode = routed;
#endif
            }
        }

        [UnityTest]
        public IEnumerator SaveInVehicleRestoresTheDrive()
        {
            yield return SceneManager.LoadSceneAsync("Island", LoadSceneMode.Single);
            Services.Get<Game.Cutscenes.CutscenePlayer>()?.Skip();
            yield return new WaitForSeconds(0.5f);
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            var vehicle = Object.FindObjectsByType<DrivableVehicle>().First(v => v.name.StartsWith("SUV_BlackLuxury"));
            Vector3 spot = vehicle.transform.position + vehicle.transform.forward * 6f;
            vehicle.transform.position = spot;
            vehicle.GetComponent<Rigidbody>().position = spot;
            Services.Get<StoryState>().Set(StoryFlags.EngineStarted); // the SUV drives only after the repair
            vehicle.Enter(player.gameObject);
            Assert.AreSame(vehicle, DrivableVehicle.Driven);
            var manager = Services.Get<Game.Save.SaveManager>();
            Game.Save.SaveData save = manager.Save();
            Assert.IsTrue(save.InVehicle && save.HasVehicle);

            manager.Load(save);
            yield return null;
            yield return null;
            yield return new WaitForSeconds(0.3f);
            vehicle = DrivableVehicle.Driven;
            Assert.IsNotNull(vehicle, "back in the driver's seat");
            StringAssert.StartsWith("SUV_BlackLuxury", vehicle.name);
            Assert.Less(Vector2.Distance(new Vector2(vehicle.transform.position.x, vehicle.transform.position.z), new Vector2(spot.x, spot.z)), 1.5f);
            Assert.Greater(vehicle.transform.position.y, spot.y - 2f, "no falling through the ground");
        }

        [UnityTest]
        public IEnumerator EveryListedPlaceStandsOnTheIsland()
        {
            yield return SceneManager.LoadSceneAsync("Island", LoadSceneMode.Single);
            string path = System.IO.Path.Combine(Application.dataPath, "..", LocationCatalogue.k_Path);
            var ids = LocationCatalogue.Parse(System.IO.File.ReadAllText(path)).Select(e => e.Id).ToList();
            var markers = Object.FindObjectsByType<PlaceMarker>();
            CollectionAssert.AreEquivalent(ids, markers.Select(m => m.Id).ToList(), "one marker per place of the Owner's list");
        }

        static IEnumerator SkipScenes(System.Func<bool> done, string what)
        {
            var scenes = Services.Get<Game.Cutscenes.CutscenePlayer>();
            float end = Time.realtimeSinceStartup + 20f;
            while (!done() && Time.realtimeSinceStartup < end)
            {
                if (scenes.IsPlaying) scenes.Skip();
                yield return null;
            }
            Assert.IsTrue(done(), what);
        }

        static void Use(string name, GameObject player)
        {
            GameObject go = GameObject.Find(name);
            Assert.IsNotNull(go, name);
            var target = go.GetComponent<Game.Interaction.IInteractable>();
            Assert.IsTrue(target.CanInteract(player), name + " can be used");
            target.Interact(player);
        }

        /// <summary>Puts the player beside an object, on the floor it stands on.</summary>
        static IEnumerator GoTo(GameObject player, Vector3 at)
        {
            Put(player.transform, at + Vector3.up * 0.2f);
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
        }

        /// <summary>The same as MansionSliceTests.BedroomDoorOpens..., in the scene the Owner plays: walk up, look, press E, walk out.</summary>
        [UnityTest]
        public IEnumerator WakeUpRoomDoorOpensOnTheIsland()
        {
            yield return SceneManager.LoadSceneAsync("Island", LoadSceneMode.Single);
            yield return null;
            var state = Services.Get<StoryState>();
            yield return SkipScenes(() => state.Has(StoryFlags.BedroomReady), "opening done");
            var controller = Object.FindAnyObjectByType<FirstPersonController>();
            var door = GameObject.Find("Door (Wall_West)").GetComponent<Game.Interaction.Door>();
            yield return GoTo(controller.gameObject, door.transform.TransformPoint(new Vector3(0.8f, 0.1f, 1.4f)));
            controller.enabled = false; // hold the view still
            controller.CameraPivot.rotation = Quaternion.LookRotation(door.transform.TransformPoint(new Vector3(0.6f, 1.1f, 0f)) - controller.CameraPivot.position);
            yield return null;
            yield return null;
            var interactor = controller.GetComponent<PlayerInteractor>();
            Assert.AreSame(door, interactor.Current, "the door is what the player looks at");
            interactor.HandleInput(new PlayerInputFrame { InteractPressed = true, InteractHeld = true }, 0.02f);
            yield return new WaitForSeconds(0.8f);
            Assert.IsTrue(door.IsOpen, "one press opens it");
            Vector3 from = door.transform.TransformPoint(new Vector3(0.8f, 1.1f, 1.4f)), to = door.transform.TransformPoint(new Vector3(0.8f, 1.1f, -1.4f));
            Assert.IsFalse(Physics.SphereCast(from, 0.35f, (to - from).normalized, out RaycastHit hit, 2.8f, ~0, QueryTriggerInteraction.Ignore), "the way out is free");
        }

        [UnityTest]
        public IEnumerator ChaptersSixToEightPlayThroughWithoutVideos()
        {
            yield return SceneManager.LoadSceneAsync("Island", LoadSceneMode.Single);
            yield return null;
            var state = Services.Get<StoryState>();
            GameObject player = Object.FindAnyObjectByType<FirstPersonController>().gameObject;
            player.GetComponent<Game.Combat.Health>().Configure(100000f);
            yield return SkipScenes(() => state.Has(StoryFlags.BedroomReady), "opening done");

            // Everything up to the estate exit counts as played.
            var tracker = Services.Get<ObjectiveTracker>();
            var until = new[] { StoryFlags.JacketMissingNoticed, StoryFlags.BloodInspected, StoryFlags.BedroomDoorUnlocked, StoryFlags.FlashlightTaken,
                StoryFlags.FirstEncounterStarted, StoryFlags.SecurityRoomReached, StoryFlags.CctvSeen, StoryFlags.TitleShown, StoryFlags.GuardSpoken,
                StoryFlags.CabinetKeyTaken, StoryFlags.WeaponUnlocked, "mansion_pistol_taken", StoryFlags.AirfieldKnown, StoryFlags.SuvInspected, StoryFlags.SuvRepaired,
                StoryFlags.EngineStarted, StoryFlags.EstateGateOpen, StoryFlags.IslandUnlocked, StoryFlags.EstateExitCrossed };
            foreach (string flag in until) state.Set(flag);
            for (int i = 0; i < 3 && !tracker.CurrentStep.HasTarget; i++) yield return null;
            Assert.IsTrue(tracker.CurrentStep.HasTarget, "first island objective has a place: " + tracker.Current);

            // Chapter 6: the closed checkpoint brings the radio call.
            yield return GoTo(player, tracker.CurrentStep.Target + Vector3.up * 2f);
            yield return SkipScenes(() => state.Has(StoryFlags.CasinoMarked), "CS_019 at the checkpoint");

            // Chapter 7: casino.
            yield return GoTo(player, GameObject.Find("Story_CasinoEntered").transform.position);
            yield return SkipScenes(() => state.Has(StoryFlags.CasinoReached), "inside the casino");
            yield return new WaitForSeconds(0.7f);
            var encounter = Object.FindAnyObjectByType<EncounterGroup>();
            Assert.AreEqual(7, encounter.Remaining, "casino infected");
            var lounge = GameObject.Find("Story_VipDoor").GetComponent<Game.Interaction.InteractableEvent>();
            Assert.IsFalse(lounge.CanInteract(player), "the lounge is locked without power and card");
            foreach (var h in GameObject.Find("Casino Infected").GetComponentsInChildren<Game.Combat.Health>())
                h.TakeDamage(new Game.Combat.DamageInfo(1000f, player, h.transform.position, Vector3.forward));
            yield return WaitFor(() => state.Has(StoryFlags.CasinoCleared), 3f);
            Assert.IsTrue(state.Has(StoryFlags.CasinoCleared));
            var card = GameObject.Find("Story_VipCard").GetComponent<Game.Inventory.ItemPickup>();
            card.Interact(player);
            Assert.IsFalse(state.Has(StoryFlags.VipCardTaken), "no card before the power is back");
            Use("Story_VipBreaker_2", player);
            Use("Story_VipBreaker_3", player);
            Assert.IsTrue(state.Has(StoryFlags.VipPowerOn), "the breaker label restores the power");
            Use("Story_VipCard", player);
            yield return GoTo(player, tracker.CurrentStep.Target - GameObject.Find("Story_VipDoor").transform.forward * 1.5f);
            Use("Story_VipDoor", player);
            yield return SkipScenes(() => state.Has(StoryFlags.MarcusJoined), "CS_020");
            Assert.IsNull(GameObject.Find("Story_VipDoor"), "the lounge is open");

            // Marcus follows, also over a long distance.
            var marcus = Object.FindAnyObjectByType<Game.Characters.Companion>();
            Assert.IsTrue(marcus.Joined);
            yield return GoTo(player, tracker.CurrentStep.Target);
            yield return null;
            yield return null;
            Assert.Less(Vector3.Distance(marcus.transform.position, player.transform.position), 6f, "Marcus catches up");

            // Chapter 8: hotel.
            yield return SkipScenes(() => state.Has(StoryFlags.SurvivorsMet), "CS_021 on the upper floor");
            var generator = GameObject.Find("Story_HotelGenerator").GetComponent<Game.Interaction.InteractableEvent>();
            Assert.IsFalse(generator.CanInteract(player), "no generator before the hotel is secured and supplied");
            for (int i = 1; i <= 3; i++) Use($"Story_Boards_{i}", player);
            Assert.IsTrue(state.Has(StoryFlags.HotelSecured), "three windows secure the hotel");
            foreach (string crate in new[] { "Story_Food", "Story_Water", "Story_Medicine" }) Use(crate, player);
            Use("Story_SupplyTable", player);
            Use("Story_HotelGenerator", player);
            yield return SkipScenes(() => state.Has(StoryFlags.HotelSafehouseReady), "CS_022");
            Use("Story_SafehouseBed", player);

            // A save made here brings Marcus and the finished hotel back.
            Game.Save.SaveManager saves = Services.Get<Game.Save.SaveManager>();
            Assert.IsTrue(saves.LastSave.Flags.Contains(StoryFlags.HotelSafehouseReady));
            saves.Load(saves.LastSave);
            yield return null;
            yield return WaitFor(() => Services.Get<StoryState>() is { } s && s != state, 120f);
            yield return null;
            yield return null;
            Assert.IsTrue(Services.Get<StoryState>().Has(StoryFlags.HotelSafehouseReady));
            Assert.IsTrue(Object.FindAnyObjectByType<Game.Characters.Companion>().Joined, "Marcus is still with the player after a load");
            Assert.IsNull(GameObject.Find("Story_Food"), "supplies do not come back");
        }
    }
}
