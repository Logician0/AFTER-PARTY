using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Combat;
using Game.Core;
using Game.Explore;
using Game.Player;
using Game.Save;
using Game.Story;
using Game.UI;
using Game.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>The main menu, the pause screen and Test and Explore, from the menu to the island and back.</summary>
    [Timeout(900000)] // the island takes minutes to load in the editor
    public class ExploreTests
    {
        static int s_SceneCounter;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameSession.Mode = GameMode.Story;
            SaveManager.Pending = null;
            Time.timeScale = 1f;
            var streamer = Object.FindAnyObjectByType<WorldStreamer>();
            if (streamer != null) Object.DestroyImmediate(streamer);
            yield return new WaitForSeconds(0.5f);
            Scene empty = SceneManager.CreateScene($"ExploreEmpty_{++s_SceneCounter}");
            SceneManager.SetActiveScene(empty);
            List<Scene> scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToList();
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
        public IEnumerator BootOpensTheMenuWithBothWaysToPlay()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return WaitFor(() => Object.FindAnyObjectByType<MainMenuScreen>()?.List != null, 10f);
            var menu = Object.FindAnyObjectByType<MainMenuScreen>();
            Assert.IsNotNull(menu);
            Assert.AreEqual(3, menu.List.Count, "Play, Test and Explore, Quit; no New Story without a save");
            Assert.AreEqual("Island", GameSession.WorldScene);
            Shoot("menu");
        }

        [UnityTest]
        public IEnumerator PauseStopsTheStoryAndLetsItGoOn()
        {
            yield return SceneManager.LoadSceneAsync("MansionSlice", LoadSceneMode.Single);
            yield return null;
            var cutscenes = Services.Get<Game.Cutscenes.CutscenePlayer>();
            for (int i = 0; i < 300 && cutscenes.IsPlaying; i++) { cutscenes.Skip(); yield return null; }
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            var pause = player.GetComponent<PauseScreen>();
            Assert.IsNull(player.GetComponent<ExploreMode>(), "the story has no explore tools");
            pause.Open();
            Assert.IsTrue(pause.IsOpen && player.InputLocked);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(4, pause.List.Count);
            Shoot("pause");
            pause.Close();
            Assert.IsFalse(pause.IsOpen || player.InputLocked);
            Assert.AreEqual(1f, Time.timeScale);
            player.GetComponent<InventoryScreen>().Open();
            pause.Open();
            Assert.IsFalse(pause.IsOpen, "not over the bag");
        }

        [UnityTest]
        public IEnumerator ExploreTheIslandFromTheMenu()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return WaitFor(() => Object.FindAnyObjectByType<MainMenuScreen>()?.List != null, 10f);
            GameLauncher.Launch(GameMode.Explore);
            yield return WaitFor(() => !GameLauncher.Busy, 600f);
            for (int i = 0; i < 30; i++) yield return null;
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            var explore = player.GetComponent<ExploreMode>();
            Assert.IsNotNull(explore);
            Assert.IsFalse(player.InputLocked, "the player is free");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(Services.Get<StoryState>().Has(StoryFlags.IslandUnlocked), "the whole island is open");
            yield return WaitFor(() => player.IsGrounded, 10f);
            Assert.IsTrue(player.IsGrounded, "stands in front of the house");
            Assert.Greater(player.GetComponent<PlayerWeapons>().Count, 1, "has weapons");
            yield return WaitFor(() => false, 1f);
            Shoot("explore_start");

            var health = player.GetComponent<Health>();
            health.TakeDamage(new DamageInfo { Amount = 1000f });
            Assert.IsFalse(health.IsDead, "nothing hurts");

            // The main places can be reached on foot: some of them, all when EXPLORE_ALL is set (minutes in the editor).
            bool all = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("EXPLORE_ALL"));
            List<MapPlace> main = Services.Get<MapNavigator>().Data.Places.Where(p => p.Tier == MapTier.Main).ToList();
            var wrong = new List<string>();
            foreach (MapPlace place in all ? main : main.Where((_, i) => i % 8 == 0))
            {
                explore.TeleportTo(place.World, place.Name);
                yield return WaitFor(() => !ArrivalHold.Active, 70f);
                yield return WaitFor(() => player.IsGrounded, 5f);
                Vector3 p = player.transform.position;
                float away = Vector2.Distance(new Vector2(p.x, p.z), place.World);
                if (!player.IsGrounded || p.y < -0.5f || away > 95f) wrong.Add($"{place.Name}: {p}, {away:0} m away, grounded {player.IsGrounded}");
                if (place.Name.Contains("Marina") || place.Name.Contains("Golf") || place.Name.Contains("Summit")) { yield return WaitFor(() => false, 1f); Shoot("place_" + place.Name.Replace(' ', '_')); }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));

            // Up, along and down again.
            float ground = player.transform.position.y;
            Assert.IsTrue(explore.SetFlying(true));
            for (int i = 0; i < 40; i++) explore.Fly(default, 1f, 0.1f);
            Assert.Greater(player.transform.position.y, ground + 50f, "flies up");
            Vector3 before = player.transform.position;
            for (int i = 0; i < 10; i++) explore.Fly(new PlayerInputFrame { Move = Vector2.up, Sprint = true }, 0f, 0.1f);
            Assert.Greater(Vector3.Distance(before, player.transform.position), 20f, "flies forward");
            yield return WaitFor(() => false, 1f);
            Assert.Greater(player.transform.position.y, ground + 30f, "stays up there");
            Shoot("explore_flying");
            MapPlace mansion = main.First(p => p.Name.Contains("Mansion"));
            explore.TeleportTo(mansion.World, mansion.Name);
            yield return WaitFor(() => !ArrivalHold.Active, 70f);
            Assert.IsTrue(explore.IsFlying && player.transform.position.y > 15f, "arrives in the air");
            yield return WaitFor(() => false, 1f);
            Shoot("explore_mansion_from_above");
            Assert.IsTrue(explore.SetFlying(false));
            yield return WaitFor(() => player.IsGrounded, 5f);
            Assert.IsTrue(player.IsGrounded && !explore.IsFlying, "walks again");

            explore.Places.Open();
            explore.Places.Search("hotel");
            Assert.Greater(explore.Places.Found.Count, 0);
            Shoot("explore_places");
            explore.Places.Close();
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator ExploringNeverTouchesTheStorySave()
        {
            string path = SaveFiles.DefaultPath;
            byte[] before = File.Exists(path) ? File.ReadAllBytes(path) : null;
            GameSession.Mode = GameMode.Explore;
            yield return SceneManager.LoadSceneAsync("MansionSlice", LoadSceneMode.Single);
            for (int i = 0; i < 10; i++) yield return null;
            try
            {
                SaveManager.WriteToDisk = true; // as in the real game
                Assert.IsNotNull(Services.Get<SaveManager>().Save(), "quick save works in memory");
            }
            finally { SaveManager.WriteToDisk = false; }
            Assert.AreEqual(before, File.Exists(path) ? File.ReadAllBytes(path) : null);
        }

        /// <summary>A picture of the game with its screens, only when EXPLORE_SHOTS names a folder.</summary>
        static void Shoot(string name)
        {
            string folder = System.Environment.GetEnvironmentVariable("EXPLORE_SHOTS");
            if (string.IsNullOrEmpty(folder)) return;
            Camera camera = Camera.main;
            var film = new RenderTexture(1920, 1080, 24);
            Canvas[] canvases = Object.FindObjectsByType<Canvas>().Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.name != "Loading Cover").ToArray();
            camera.targetTexture = film;
            foreach (Canvas c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = camera; c.planeDistance = 0.4f; }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            camera.targetTexture = null;
            foreach (Canvas c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
            RenderTexture.active = film;
            var picture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            RenderTexture.active = null;
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            film.Release();
        }
    }
}
