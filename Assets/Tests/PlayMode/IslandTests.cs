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

        [UnityTest]
        public IEnumerator EstateCheckpointAndOceanAreSoftBoundaries()
        {
            yield return SceneManager.LoadSceneAsync("Island", LoadSceneMode.Single);
            Services.Get<Game.Cutscenes.CutscenePlayer>()?.Skip();
            yield return new WaitForSeconds(0.5f);
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            var guard = Object.FindAnyObjectByType<PlayAreaGuard>();
            Assert.IsNotNull(guard, "the island has a play area guard");
            var state = Services.Get<StoryState>();
            string notice = null;
            GameEvents.Notice += t => notice = t;
            guard.Enforce();
            Vector3 home = player.transform.position;
            Assert.AreEqual(PlayAreaBlock.None, guard.LastBlock, "the player starts inside the estate");

            Put(player.transform, home + new Vector3(400f, 50f, 0f));
            guard.Enforce();
            Assert.AreEqual(PlayAreaBlock.Estate, guard.LastBlock, "the estate keeps the player in before the exit");
            Assert.Less(Vector3.Distance(player.transform.position, home), 1f, "sent back, not killed");
            Assert.IsNotEmpty(notice);

            state.Set(StoryFlags.IslandUnlocked);
            Put(player.transform, new Vector3(1500f, 60f, 2430f));
            guard.Enforce();
            Assert.AreEqual(PlayAreaBlock.NorthernCheckpoint, guard.LastBlock, "the north gate blocks premature approach");
            Assert.Less(Vector3.Distance(player.transform.position, home), 1f);

            Put(player.transform, new Vector3(20f, 5f, 20f));
            guard.Enforce();
            Assert.AreEqual(PlayAreaBlock.Ocean, guard.LastBlock, "the quarantine line in the sea");

            state.Set(StoryFlags.CheckpointReady);
            Put(player.transform, new Vector3(1500f, 60f, 2430f));
            guard.Enforce();
            Assert.AreEqual(PlayAreaBlock.None, guard.LastBlock, "open after the checkpoint objectives");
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
            map.Toggle();
            Assert.IsTrue(map.IsOpen);
            map.Toggle();
            Assert.IsFalse(map.IsOpen);
        }

        [UnityTest]
        public IEnumerator SaveInVehicleRestoresTheDrive()
        {
            Game.Save.SaveManager.WriteToDisk = false;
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
    }
}
