using System.Collections;
using Game.Core;
using Game.Player;
using Game.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>The generated Island scene: tiles stream around the player and the ground holds them.</summary>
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
            Assert.Greater(terrain.terrainData.treeInstanceCount, 100, "the tile has scattered trees and rocks");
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
            player.transform.position = new Vector3(100f, -50f, 100f);
            cc.enabled = true;
            yield return null;
            yield return null;
            Assert.AreEqual(1, recovery.Recoveries);
            Assert.Greater(player.transform.position.y, 0f);
        }
    }
}
