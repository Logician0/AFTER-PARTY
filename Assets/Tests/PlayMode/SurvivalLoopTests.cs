using System.Collections;
using System.Linq;
using Game.Combat;
using Game.Core;
using Game.Crafting;
using Game.Cutscenes;
using Game.Interaction;
using Game.Inventory;
using Game.Player;
using Game.Save;
using Game.Story;
using Game.Survival;
using Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>The survival loop in the real mansion scene: search, use, craft, drop, die, save and load.</summary>
    public class SurvivalLoopTests
    {
        static int s_SceneCounter;
        FirstPersonController m_Player;
        PlayerItems m_Items;
        PlayerVitals m_Vitals;
        InventoryScreen m_Screen;
        Health m_Health;
        Keyboard m_Keys;
        InputSettings.BackgroundBehavior m_Behaviour;
#if UNITY_EDITOR
        InputSettings.EditorInputBehaviorInPlayMode m_EditorBehaviour;
#endif

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return SceneManager.LoadSceneAsync("MansionSlice", LoadSceneMode.Single);
            yield return Settle();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (m_Keys != null)
            {
                InputSystem.RemoveDevice(m_Keys);
                InputSystem.settings.backgroundBehavior = m_Behaviour;
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = m_EditorBehaviour;
#endif
            }
            m_Keys = null;
            Time.timeScale = 1f;
            Scene empty = SceneManager.CreateScene($"EmptySurvival_{++s_SceneCounter}");
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i) != empty) yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));
            Services.Clear();
            GameEvents.Reset();
        }

        IEnumerator Settle()
        {
            yield return null;
            var cutscenes = Services.Get<CutscenePlayer>();
            for (int i = 0; i < 300 && cutscenes.IsPlaying; i++) { cutscenes.Skip(); yield return null; }
            m_Player = Object.FindAnyObjectByType<FirstPersonController>();
            m_Items = m_Player.GetComponent<PlayerItems>();
            m_Vitals = m_Player.GetComponent<PlayerVitals>();
            m_Screen = m_Player.GetComponent<InventoryScreen>();
            m_Health = m_Player.GetComponent<Health>();
            Assert.IsFalse(m_Player.InputLocked);
        }

        IEnumerator Reload(SaveData data)
        {
            Services.Get<SaveManager>().Load(data);
            yield return null;
            yield return null;
            yield return Settle();
        }

        IEnumerator Stand(Vector3 at)
        {
            var body = m_Player.GetComponent<CharacterController>();
            body.enabled = false;
            m_Player.transform.position = at;
            body.enabled = true;
            yield return new WaitForFixedUpdate();
        }

        IEnumerator Press(Key key)
        {
            if (m_Keys == null)
            {
                // A batch run has no focused window, and keys are ignored without one.
                m_Behaviour = InputSystem.settings.backgroundBehavior;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
                m_EditorBehaviour = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
                m_Keys = InputSystem.AddDevice<Keyboard>();
            }
            m_Keys.MakeCurrent();
            InputSystem.QueueStateEvent(m_Keys, new KeyboardState(key));
            yield return null;
            m_Keys.MakeCurrent();
            InputSystem.QueueStateEvent(m_Keys, new KeyboardState());
            yield return null;
        }

        static LootContainer SearchableThing(string name)
        {
            GameObject go = GameObject.Find(name);
            Assert.IsNotNull(go, name);
            Collider body = go.GetComponentInChildren<Collider>();
            Assert.IsNotNull(body, name + " has a collider to look at");
            LootContainer found = LootFinder.Offer(body);
            Assert.IsNotNull(found, name + " can be searched");
            return found;
        }

        [UnityTest]
        public IEnumerator SearchedFurnitureStaysEmptyAfterLoading()
        {
            LootContainer thing = null;
            foreach (string name in new[] { "Kitchen_Counter", "Supply_Shelf", "Office_Desk", "Garage_Shelf", "Security_Desk", "Garage_Workbench" })
            {
                LootContainer one = SearchableThing(name);
                if (thing == null && one.Left.Any()) thing = one;
            }
            Assert.IsNotNull(thing, "something in the mansion holds something");
            string piece = thing.name, key = thing.Key;
            ItemStack[] finds = thing.Left.ToArray();

            // A bag with no slot left takes nothing, and nothing is lost.
            ItemBag bag = m_Items.Bag;
            for (int i = 0; i < bag.Slots.Count; i++) bag.Add("snack_bar", 10);
            foreach (ItemStack slot in bag.Slots) Assert.AreEqual("snack_bar", slot.Id);
            if (finds.All(f => f.Id != "snack_bar"))
            {
                thing.Interact(m_Player.gameObject);
                Assert.AreEqual(finds.Length, thing.Left.Count());
                Assert.IsTrue(thing.CanInteract(m_Player.gameObject));
            }
            bag.Remove("snack_bar", 999);

            thing.Interact(m_Player.gameObject);
            foreach (ItemStack find in finds) Assert.AreEqual(find.Count, bag.Count(find.Id), find.Id);
            Assert.IsFalse(thing.CanInteract(m_Player.gameObject));
            thing.Interact(m_Player.gameObject);
            foreach (ItemStack find in finds) Assert.AreEqual(find.Count, bag.Count(find.Id), "searched only once");

            SaveData save = SaveData.FromJson(Services.Get<SaveManager>().Save().ToJson());
            for (int round = 0; round < 2; round++)
            {
                yield return Reload(save);
                foreach (ItemStack find in finds) Assert.AreEqual(find.Count, m_Items.Bag.Count(find.Id), find.Id);
                LootContainer again = SearchableThing(piece);
                Assert.AreEqual(key, again.Key);
                Assert.IsFalse(again.CanInteract(m_Player.gameObject));
            }
        }

        [UnityTest]
        public IEnumerator EatDrinkHealAndCraft()
        {
            ItemBag bag = m_Items.Bag;
            m_Vitals.Restore(100f, 100f);
            bag.Add("canned_food", 2);
            Assert.IsTrue(m_Screen.Open());
            Assert.IsTrue(m_Player.InputLocked);
            Assert.AreEqual(0f, Time.timeScale);
            float before = m_Vitals.Food;
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(before, m_Vitals.Food, "no hunger while the bag is open");
            Assert.IsFalse(m_Screen.Use());
            Assert.AreEqual("You are not hungry", m_Screen.Message);
            Assert.AreEqual(2, bag.Count("canned_food"), "nothing is used up for nothing");

            m_Vitals.Restore(40f, 40f);
            Assert.IsTrue(m_Screen.Use());
            Assert.AreEqual(70f, m_Vitals.Food, 0.01f);
            Assert.AreEqual(1, bag.Count("canned_food"));
            bag.Remove("canned_food", 1);

            m_Health.Restore(30f);
            bag.Add("cloth", 3);
            m_Screen.Open(true);
            m_Screen.Select(SurvivalData.Recipes.Recipes.ToList().FindIndex(r => r.Id == "bandage"));
            Assert.AreEqual(CraftState.Ready, m_Screen.Make());
            Assert.AreEqual(1, bag.Count("cloth"));
            Assert.AreEqual(CraftState.MissingItems, m_Screen.Make());
            Assert.AreEqual(1, bag.Count("cloth"));
            Assert.AreEqual(1, bag.Count("bandage"));

            m_Screen.Open();
            m_Screen.Select(bag.Slots.ToList().FindIndex(s => s.Id == "bandage"));
            Assert.IsTrue(m_Screen.Use());
            Assert.AreEqual(55f, m_Health.Current, 0.01f);
            Assert.IsFalse(bag.Has("bandage"));

            var weapons = m_Player.GetComponent<PlayerWeapons>();
            int rounds = weapons.Reserve("ammo_9mm");
            bag.Add("ammo_box_9mm", 1);
            m_Screen.Select(bag.Slots.ToList().FindIndex(s => s.Id == "ammo_box_9mm"));
            Assert.IsTrue(m_Screen.Use());
            Assert.AreEqual(rounds + 10, weapons.Reserve("ammo_9mm"));

            m_Screen.Close();
            Assert.IsFalse(m_Player.InputLocked);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator KitchenAndWorkbenchAreFoundInTheMansion()
        {
            yield return Stand(new Vector3(500f, 50f, 500f));
            Assert.IsEmpty(CraftStations.Near(m_Player.transform.position));
            Vector3 kitchen = GameObject.Find("Kitchen_Counter").GetComponentInChildren<Collider>().bounds.center;
            Vector3 bench = GameObject.Find("Garage_Workbench").GetComponentInChildren<Collider>().bounds.center;
            CollectionAssert.Contains(CraftStations.Near(kitchen + Vector3.down), "kitchen");
            CollectionAssert.Contains(CraftStations.Near(bench + Vector3.down), "workbench");
        }

        [UnityTest]
        public IEnumerator KeysDriveTheScreen()
        {
            m_Items.Bag.Add("cloth", 5);
            yield return Press(Key.Tab);
            Assert.IsTrue(m_Screen.IsOpen);
            Assert.IsFalse(m_Screen.Crafting);
            yield return Press(Key.X);
            Assert.AreEqual(2, m_Items.Bag.Slots[1].Count, "split");
            yield return Press(Key.RightArrow);
            Assert.AreEqual(1, m_Screen.SelectedSlot);
            yield return Press(Key.G);
            Assert.AreEqual(3, m_Items.Bag.Count("cloth"), "dropped");
            yield return Press(Key.C);
            Assert.IsTrue(m_Screen.Crafting);
            yield return Press(Key.DownArrow);
            Assert.AreEqual(1, m_Screen.SelectedRecipe);
            yield return Press(Key.UpArrow);
            yield return Press(Key.E);
            Assert.AreEqual(1, m_Items.Bag.Count("bandage"), "made");
            yield return Press(Key.Escape);
            Assert.IsFalse(m_Screen.IsOpen);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(m_Player.InputLocked);
            m_Player.InputLocked = true;
            yield return Press(Key.Tab);
            Assert.IsFalse(m_Screen.IsOpen, "stays shut while something else has the controls");
            m_Player.InputLocked = false;
        }

        /// <summary>Pictures of the HUD and both pages, only when SURVIVAL_SHOTS names a folder.</summary>
        [UnityTest]
        public IEnumerator Pictures()
        {
            string folder = System.Environment.GetEnvironmentVariable("SURVIVAL_SHOTS");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("SURVIVAL_SHOTS not set");
            ItemBag bag = m_Items.Bag;
            foreach (ItemDefinition item in SurvivalData.Items.Items.Take(16)) bag.Add(item.Id, Mathf.Min(3, item.StackSize));
            bag.Add("suv02_battery");
            m_Vitals.Restore(62f, 38f);
            m_Health.Restore(55f);
            yield return null;
            Shoot(folder, "hud");
            m_Screen.Open();
            Shoot(folder, "bag");
            m_Screen.Open(true);
            m_Screen.Select(2);
            Shoot(folder, "craft");
            m_Screen.Close();
        }

        static void Shoot(string folder, string name)
        {
            var film = new RenderTexture(1920, 1080, 24);
            Camera camera = Camera.main;
            Canvas[] canvases = Object.FindObjectsByType<Canvas>().Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            camera.targetTexture = film;
            foreach (Canvas c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = camera; c.planeDistance = 0.4f; }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            camera.targetTexture = null;
            foreach (Canvas c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
            var picture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            RenderTexture.active = film;
            picture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
            film.Release();
        }

        [UnityTest]
        public IEnumerator CutsceneClosesTheBagAndGivesTheGameBack()
        {
            Assert.IsTrue(m_Screen.Open());
            var cutscenes = Services.Get<CutscenePlayer>();
            cutscenes.Play("CS_002");
            Assert.IsTrue(cutscenes.IsPlaying);
            Assert.IsFalse(m_Screen.IsOpen);
            for (int i = 0; i < 300 && cutscenes.IsPlaying; i++) { cutscenes.Skip(); yield return null; }
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(m_Player.InputLocked);
        }

        [UnityTest]
        public IEnumerator DroppedItemsVitalsAndBagSurviveRepeatedLoads()
        {
            m_Items.Bag.Add("canned_food", 4);
            m_Items.Bag.Add("bottled_water", 2);
            Assert.IsTrue(m_Items.Drop(0));
            Assert.IsFalse(m_Items.Bag.Has("canned_food"));
            m_Vitals.Restore(61f, 47f);
            m_Health.Restore(33f);
            SaveData save = SaveData.FromJson(Services.Get<SaveManager>().Save().ToJson());
            for (int round = 0; round < 2; round++)
            {
                yield return Reload(save);
                Assert.AreEqual(1, DroppedItem.All.Count);
                Assert.AreEqual(4, DroppedItem.All[0].Stack.Count);
                Assert.AreEqual(2, m_Items.Bag.Count("bottled_water"));
                Assert.AreEqual(61f, m_Vitals.Food, 1f);
                Assert.AreEqual(47f, m_Vitals.Water, 1f);
                Assert.AreEqual(33f, m_Health.Current, 1f);
            }
            DroppedItem.All[0].Interact(m_Player.gameObject);
            Assert.AreEqual(4, m_Items.Bag.Count("canned_food"));
            Assert.IsEmpty(DroppedItem.All);
        }

        [UnityTest]
        public IEnumerator HungerKillsAndRespawnGivesAChance()
        {
            m_Vitals.Restore(0f, 0f);
            m_Health.Restore(5f);
            m_Vitals.Tick(4f);
            Assert.IsTrue(m_Health.IsDead);
            Assert.IsFalse(m_Screen.Open(), "the dead do not open bags");
            SaveData save = Services.Get<SaveManager>().Save();
            Assert.AreEqual(m_Health.Max, save.Health, "a save made while dead is a respawn");
            Assert.AreEqual(m_Vitals.Tuning.RespawnLevel, save.Food);
            float end = Time.realtimeSinceStartup + 8f;
            while (m_Health.IsDead && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsFalse(m_Health.IsDead);
            yield return null;
            Assert.GreaterOrEqual(m_Vitals.Food, m_Vitals.Tuning.RespawnLevel - 1f);
            Assert.IsFalse(m_Player.InputLocked);
        }

        [UnityTest]
        public IEnumerator WoundsHealOnlyWhenFedAndLeftAlone()
        {
            m_Vitals.Restore(100f, 100f);
            m_Health.Restore(50f);
            m_Health.TakeDamage(new DamageInfo(10f, null, Vector3.zero, Vector3.zero));
            m_Vitals.Tick(4f);
            Assert.AreEqual(40f, m_Health.Current, 0.1f);
            m_Vitals.Tick(6f);
            Assert.AreEqual(43f, m_Health.Current, 0.2f);
            m_Vitals.Restore(40f, 100f);
            m_Vitals.Tick(6f);
            Assert.AreEqual(43f, m_Health.Current, 0.2f);
            m_Vitals.Restore(10f, 100f);
            m_Vitals.Tick(0.1f);
            Assert.AreEqual(m_Vitals.Tuning.LowStaminaSlowdown, m_Player.Chill, 0.001f);
            m_Vitals.Restore(90f, 90f);
            m_Vitals.Tick(0.1f);
            Assert.AreEqual(0f, m_Player.Chill, 0.001f);
            yield break;
        }
    }
}
