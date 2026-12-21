using System;
using System.Collections.Generic;
using System.Text;
using Game.Combat;
using Game.Core;
using Game.Crafting;
using Game.Cutscenes;
using Game.Inventory;
using Game.Player;
using Game.Story;
using Game.Survival;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The bag (Tab, gamepad down) and the crafting page (C). Mouse: click to select, drag to move or join stacks.
    /// Keyboard: arrows or WASD to select, E to use or make, X to split, G to drop, R to sort. The game stands still
    /// while it is open, like the big map.
    /// </summary>
    public class InventoryScreen : MonoBehaviour
    {
        const int k_Columns = 6;
        const float k_Cell = 112f, k_Gap = 8f, k_Left = 32f, k_Top = 116f, k_Right = 776f, k_RightWidth = 472f, k_Row = 50f;

        static readonly Color k_Panel = new Color(0.06f, 0.07f, 0.08f, 0.96f), k_Field = new Color(0.15f, 0.17f, 0.19f, 1f),
            k_Chosen = new Color(0.72f, 0.56f, 0.22f, 1f), k_Off = new Color(1f, 1f, 1f, 0.4f);

        /// <summary>Something that can be clicked while it is shown.</summary>
        sealed class Button
        {
            public Image Back;
            public Text Label;
            public Action Click;
            public bool Enabled = true;
        }

        PlayerItems m_Items;
        FirstPersonController m_Player;
        PlayerVitals m_Vitals;
        Health m_Health;
        GameObject m_Root, m_BagPage, m_CraftPage;
        Text m_Status, m_Title, m_Detail, m_Story, m_Message;
        readonly List<Image> m_SlotBacks = new List<Image>();
        readonly List<Image> m_SlotTints = new List<Image>();
        readonly List<Text> m_SlotTexts = new List<Text>();
        readonly List<Button> m_Rows = new List<Button>();
        readonly List<Button> m_Buttons = new List<Button>();
        Button m_BagTab, m_CraftTab, m_Use, m_Split, m_Drop, m_Make;
        HashSet<string> m_Stations = new HashSet<string>();
        int m_DragFrom = -1;
        bool m_ReleaseAfterScene;

        public bool IsOpen => m_Root != null && m_Root.activeSelf;
        public bool Crafting { get; private set; }
        public int SelectedSlot { get; private set; }
        public int SelectedRecipe { get; private set; }
        /// <summary>What the player was last told on the screen (tests).</summary>
        public string Message => m_Message != null ? m_Message.text : "";
        public string DetailText => m_Detail != null ? m_Detail.text : "";

        ItemBag Bag => m_Items.Bag;
        IReadOnlyList<Recipe> Recipes => SurvivalData.Recipes.Recipes;

        void Awake()
        {
            m_Items = GetComponent<PlayerItems>();
            m_Player = GetComponent<FirstPersonController>();
            m_Health = GetComponent<Health>();
            Services.Register(this);
        }

        void Start()
        {
            m_Vitals = GetComponent<PlayerVitals>();
            Build();
            m_Root.SetActive(false);
            Bag.Changed += Refresh;
        }

        void OnEnable()
        {
            GameEvents.CutsceneStarted += OnCutsceneStarted;
            GameEvents.CutsceneFinished += OnCutsceneFinished;
            GameEvents.PlayerDied += Close;
        }

        void OnDisable()
        {
            GameEvents.CutsceneStarted -= OnCutsceneStarted;
            GameEvents.CutsceneFinished -= OnCutsceneFinished;
            GameEvents.PlayerDied -= Close;
        }

        void OnDestroy()
        {
            Close();
            Bag.Changed -= Refresh;
            Services.Unregister(this);
            if (m_Root != null) Destroy(m_Root);
        }

        // A blocking scene has already taken over time and input; the clock it goes back to is ours, still stopped.
        void OnCutsceneStarted(string id)
        {
            if (!IsOpen) return;
            if (!Services.TryGet(out CutscenePlayer scene) || !scene.IsBlocking) { Close(); return; }
            m_Root.SetActive(false);
            m_ReleaseAfterScene = true;
        }

        void OnCutsceneFinished(string id)
        {
            if (!m_ReleaseAfterScene) return;
            m_ReleaseAfterScene = false;
            Time.timeScale = 1f;
        }

        bool CanOpen() => m_Root != null && !m_Player.InputLocked && Time.timeScale > 0f && (m_Health == null || !m_Health.IsDead);

        /// <summary>Opens the bag or the crafting page. Returns false when it is not the time for it.</summary>
        public bool Open(bool crafting = false)
        {
            if (!IsOpen)
            {
                if (!CanOpen()) return false;
                m_Player.InputLocked = true;
                Time.timeScale = 0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                m_Root.SetActive(true);
                m_Stations = CraftStations.Near(transform.position);
            }
            m_DragFrom = -1;
            Crafting = crafting;
            Say("");
            Refresh();
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            m_Root.SetActive(false);
            Time.timeScale = 1f;
            if (m_Health == null || !m_Health.IsDead) m_Player.InputLocked = false; // the dead stay locked until they respawn
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void Select(int index)
        {
            if (Crafting) SelectedRecipe = Mathf.Clamp(index, 0, Mathf.Max(0, Recipes.Count - 1));
            else SelectedSlot = Mathf.Clamp(index, 0, Bag.Slots.Count - 1);
            Say("");
            Refresh();
        }

        /// <summary>Uses the selected item.</summary>
        public bool Use()
        {
            bool used = m_Items.TryUse(SelectedSlot, out string text);
            Say(text);
            Refresh();
            return used;
        }

        public void Split()
        {
            if (Bag.Split(SelectedSlot)) Say("");
            else if (!Bag.Slots[SelectedSlot].IsEmpty) Say(Bag.Slots[SelectedSlot].Count < 2 ? "There is only one" : "No empty slot for the other half");
        }

        public void Drop()
        {
            string name = NameAt(SelectedSlot);
            if (m_Items.Drop(SelectedSlot)) Say("Dropped " + name);
        }

        /// <summary>Makes the selected recipe once.</summary>
        public CraftState Make()
        {
            if (Recipes.Count == 0) return CraftState.Unknown;
            Recipe recipe = Recipes[SelectedRecipe];
            CraftState state = RecipeBook.Craft(recipe, Bag, m_Stations, Services.Get<StoryState>());
            Say(state == CraftState.Ready ? $"Made {recipe.Output.Count} {Bag.Catalogue.NameOf(recipe.Output.Id).ToLowerInvariant()}" : Reason(state, recipe));
            Refresh();
            return state;
        }

        /// <summary>Why a recipe cannot be made, in the player's words.</summary>
        public static string Reason(CraftState state, Recipe recipe) => state switch
        {
            CraftState.Unknown => "You do not know how to make this yet",
            CraftState.NoStation => "Stand next to " + CraftStations.Name(recipe.Station),
            CraftState.MissingItems => "You are missing ingredients",
            CraftState.NoRoom => "Your bag is full",
            _ => "",
        };

        string NameAt(int slot) => Bag.Slots[slot].IsEmpty ? "" : Bag.Catalogue.NameOf(Bag.Slots[slot].Id).ToLowerInvariant();

        void Say(string text)
        {
            if (m_Message != null) m_Message.text = text;
        }

        void Update()
        {
            Keyboard keys = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool Hit(Key key) => keys != null && keys[key].wasPressedThisFrame;
            bool Pad(Func<Gamepad, ButtonControl> button) => pad != null && button(pad).wasPressedThisFrame;

            if (!IsOpen)
            {
                if (Hit(Key.Tab) || Pad(p => p.dpad.down)) Open();
                else if (Hit(Key.C)) Open(true);
                return;
            }
            if (Hit(Key.Escape) || Pad(p => p.buttonEast) ||
                Hit(Crafting ? Key.C : Key.Tab)) { Close(); return; }
            if (Hit(Key.Tab) || Hit(Key.C) || Pad(p => p.leftShoulder) || Pad(p => p.rightShoulder)) { Open(!Crafting); return; }

            int x = (Hit(Key.RightArrow) || Hit(Key.D) || Pad(p => p.dpad.right) ? 1 : 0) -
                    (Hit(Key.LeftArrow) || Hit(Key.A) || Pad(p => p.dpad.left) ? 1 : 0);
            int y = (Hit(Key.DownArrow) || Hit(Key.S) || Pad(p => p.dpad.down) ? 1 : 0) -
                    (Hit(Key.UpArrow) || Hit(Key.W) || Pad(p => p.dpad.up) ? 1 : 0);
            if (Crafting && y != 0) Select(SelectedRecipe + y);
            else if (!Crafting && (x != 0 || y != 0))
            {
                int next = SelectedSlot + x + y * k_Columns;
                if (next >= 0 && next < Bag.Slots.Count) Select(next);
            }
            if (Hit(Key.E) || Hit(Key.Enter) || Pad(p => p.buttonSouth)) { if (Crafting) Make(); else Use(); }
            if (!Crafting)
            {
                if (Hit(Key.X) || Pad(p => p.buttonWest)) Split();
                if (Hit(Key.G) || Pad(p => p.buttonNorth)) Drop();
                if (Hit(Key.R)) Bag.Sort();
            }
            if (IsOpen && Mouse.current is { } mouse) Point(mouse);
        }

        void Point(Mouse mouse)
        {
            Vector2 at = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                m_DragFrom = Crafting ? -1 : m_SlotBacks.FindIndex(s => Over(s, at));
                if (m_DragFrom >= 0) { Select(m_DragFrom); return; }
                Button hit = m_Buttons.Find(b => b.Enabled && b.Back.gameObject.activeInHierarchy && Over(b.Back, at));
                hit?.Click();
            }
            if (!mouse.leftButton.wasReleasedThisFrame || m_DragFrom < 0) return;
            int to = m_SlotBacks.FindIndex(s => Over(s, at));
            if (to >= 0 && Bag.Move(m_DragFrom, to)) Select(to);
            m_DragFrom = -1;
        }

        static bool Over(Image image, Vector2 screen) => RectTransformUtility.RectangleContainsScreenPoint(image.rectTransform, screen, null);

        void Refresh()
        {
            if (!IsOpen) return;
            m_BagPage.SetActive(!Crafting);
            m_CraftPage.SetActive(Crafting);
            m_BagTab.Back.color = Crafting ? k_Field : k_Chosen;
            m_CraftTab.Back.color = Crafting ? k_Chosen : k_Field;
            string vitals = m_Health != null ? $"Health {Mathf.CeilToInt(m_Health.Current)}     " : "";
            if (m_Vitals != null && m_Vitals.Tuning.Enabled) vitals += $"Food {Mathf.CeilToInt(m_Vitals.Food)}     Water {Mathf.CeilToInt(m_Vitals.Water)}     ";
            m_Status.text = $"{vitals}Weight {Bag.Weight:0.0} / {Bag.MaxWeight:0} kg";
            if (Crafting) RefreshCraft(); else RefreshBag();
        }

        void RefreshBag()
        {
            for (int i = 0; i < m_SlotBacks.Count; i++)
            {
                ItemStack stack = Bag.Slots[i];
                m_SlotBacks[i].color = i == SelectedSlot ? k_Chosen : k_Field;
                m_SlotTints[i].enabled = !stack.IsEmpty;
                m_SlotTexts[i].text = "";
                if (stack.IsEmpty) continue;
                ItemDefinition item = Bag.Catalogue.Find(stack.Id);
                m_SlotTints[i].color = Tint(item.Category);
                m_SlotTexts[i].text = stack.Count > 1 ? $"{item.Name}\n{stack.Count}" : item.Name;
            }
            var story = new List<string>();
            foreach (KeyValuePair<string, int> pair in Bag.StoryItems)
                story.Add(Bag.Catalogue.NameOf(pair.Key) + (pair.Value > 1 ? $" ({pair.Value})" : ""));
            story.Sort(StringComparer.Ordinal);
            m_Story.text = "Story items\n" + (story.Count > 0 ? string.Join(", ", story) : "None");

            ItemStack chosen = Bag.Slots[SelectedSlot];
            ItemDefinition what = chosen.IsEmpty ? null : Bag.Catalogue.Find(chosen.Id);
            m_Title.text = what?.Name ?? "Empty slot";
            m_Detail.text = what == null ? "" :
                $"{what.Category}\n\n{what.Description}\n\n{Effects(what)}Amount {chosen.Count} of {what.StackSize}\nWeight {what.Weight * chosen.Count:0.0} kg";
            Set(m_Use, what != null && what.IsUsable);
            Set(m_Split, chosen.Count > 1);
            Set(m_Drop, what != null);
        }

        void RefreshCraft()
        {
            StoryState story = Services.Get<StoryState>();
            for (int i = 0; i < m_Rows.Count; i++)
            {
                bool ready = RecipeBook.Check(Recipes[i], Bag, m_Stations, story) == CraftState.Ready;
                m_Rows[i].Back.color = i == SelectedRecipe ? k_Chosen : k_Field;
                m_Rows[i].Label.color = ready ? Color.white : k_Off;
            }
            if (Recipes.Count == 0) return;
            Recipe recipe = Recipes[SelectedRecipe];
            CraftState state = RecipeBook.Check(recipe, Bag, m_Stations, story);
            ItemDefinition result = Bag.Catalogue.Find(recipe.Output.Id);
            m_Title.text = Label(recipe);
            var text = new StringBuilder(result.Description).Append("\n\n").Append(Effects(result)).Append("\nNeeds\n");
            foreach (ItemStack part in recipe.Ingredients)
            {
                int have = Bag.Count(part.Id);
                text.Append($"<color={(have >= part.Count ? "#9fd89f" : "#e08a7a")}>{Bag.Catalogue.NameOf(part.Id)}   {have} / {part.Count}</color>\n");
            }
            if (recipe.Station.Length > 0)
                text.Append($"\n<color={(m_Stations.Contains(recipe.Station) ? "#9fd89f" : "#e08a7a")}>Made at {CraftStations.Name(recipe.Station)}</color>\n");
            text.Append("\n").Append(state == CraftState.Ready ? "Ready to make" : Reason(state, recipe));
            m_Detail.text = text.ToString();
            Set(m_Make, state == CraftState.Ready);
        }

        string Label(Recipe recipe) => (string.IsNullOrEmpty(recipe.Name) ? Bag.Catalogue.NameOf(recipe.Output.Id) : recipe.Name) + (recipe.Output.Count > 1 ? $" ({recipe.Output.Count})" : "");

        static string Effects(ItemDefinition item)
        {
            var text = new StringBuilder();
            if (item.Food != 0f) text.Append($"Food {item.Food:+0;-0}\n");
            if (item.Water != 0f) text.Append($"Water {item.Water:+0;-0}\n");
            if (item.Health != 0f) text.Append($"Health {item.Health:+0;-0}\n");
            if (item.AmmoCount > 0) text.Append($"Rounds +{item.AmmoCount}\n");
            return text.ToString();
        }

        static Color Tint(ItemCategory category) => category switch
        {
            ItemCategory.Food => new Color(0.75f, 0.46f, 0.18f),
            ItemCategory.Drink => new Color(0.24f, 0.5f, 0.78f),
            ItemCategory.Medical => new Color(0.72f, 0.24f, 0.24f),
            ItemCategory.Ammo => new Color(0.62f, 0.58f, 0.24f),
            _ => new Color(0.42f, 0.45f, 0.47f),
        };

        static void Set(Button button, bool enabled)
        {
            button.Enabled = enabled;
            button.Label.color = enabled ? Color.white : k_Off;
        }

        void Build()
        {
            m_Root = UiFactory.CreateCanvas("Inventory", 40);
            UiFactory.CreateFullscreenImage(m_Root.transform, "Shade", new Color(0f, 0f, 0f, 0.45f));
            Transform panel = UiFactory.CreateImage(m_Root.transform, "Panel", k_Panel, new Vector2(1280f, 800f), Vector2.one * 0.5f, Vector2.zero).transform;
            m_BagTab = MakeButton(panel, "Bag  (Tab)", k_Left, 28f, 180f, 48f, () => Open());
            m_CraftTab = MakeButton(panel, "Craft  (C)", k_Left + 188f, 28f, 180f, 48f, () => Open(true));
            m_Status = Words(panel, 20, TextAnchor.MiddleRight, 440f, 28f, 808f, 48f);
            m_Title = Words(panel, 30, TextAnchor.UpperLeft, k_Right, k_Top, k_RightWidth, 40f);
            m_Detail = Words(panel, 20, TextAnchor.UpperLeft, k_Right, k_Top + 52f, k_RightWidth, 360f);
            m_Message = Words(panel, 20, TextAnchor.MiddleLeft, k_Right, 536f, k_RightWidth, 32f);
            m_Message.color = new Color(1f, 0.82f, 0.45f);

            m_BagPage = Page(panel, "Bag");
            for (int i = 0; i < Bag.Slots.Count; i++)
            {
                float x = k_Left + i % k_Columns * (k_Cell + k_Gap), y = k_Top + i / k_Columns * (k_Cell + k_Gap);
                Image back = Box(m_BagPage.transform, "Slot " + i, k_Field, x, y, k_Cell, k_Cell);
                m_SlotBacks.Add(back);
                m_SlotTints.Add(Box(back.transform, "Tint", Color.gray, 5f, 5f, k_Cell - 10f, k_Cell - 10f));
                m_SlotTexts.Add(Words(back.transform, 17, TextAnchor.MiddleCenter, 8f, 8f, k_Cell - 16f, k_Cell - 16f));
            }
            m_Story = Words(m_BagPage.transform, 18, TextAnchor.UpperLeft, k_Left, 610f, 712f, 170f);
            m_Use = MakeButton(m_BagPage.transform, "Use  (E)", k_Right, 580f, 232f, 48f, () => Use());
            m_Split = MakeButton(m_BagPage.transform, "Split  (X)", k_Right + 240f, 580f, 232f, 48f, Split);
            m_Drop = MakeButton(m_BagPage.transform, "Drop  (G)", k_Right, 636f, 232f, 48f, Drop);
            MakeButton(m_BagPage.transform, "Sort  (R)", k_Right + 240f, 636f, 232f, 48f, () => Bag.Sort());

            m_CraftPage = Page(panel, "Craft");
            for (int i = 0; i < Recipes.Count; i++)
            {
                int index = i;
                Button row = MakeButton(m_CraftPage.transform, Label(Recipes[i]), k_Left, k_Top + i * k_Row, 712f, k_Row - 6f, () => Select(index));
                row.Label.alignment = TextAnchor.MiddleLeft;
                row.Label.rectTransform.offsetMin = new Vector2(16f, 0f);
                m_Rows.Add(row);
            }
            m_Make = MakeButton(m_CraftPage.transform, "Make  (E)", k_Right, 580f, k_RightWidth, 48f, () => Make());
            Words(panel, 16, TextAnchor.LowerRight, k_Right, 740f, k_RightWidth, 32f).text = "Arrows: select     Esc: close";
        }

        static GameObject Page(Transform parent, string name)
        {
            var page = new GameObject(name, typeof(RectTransform));
            page.transform.SetParent(parent, false);
            UiFactory.Stretch((RectTransform)page.transform);
            return page;
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        static Image Box(Transform parent, string name, Color color, float x, float y, float width, float height)
        {
            Image image = UiFactory.CreateImage(parent, name, color, Vector2.zero, Vector2.zero, Vector2.zero);
            Place(image.rectTransform, x, y, width, height);
            return image;
        }

        static Text Words(Transform parent, int size, TextAnchor alignment, float x, float y, float width, float height)
        {
            Text text = UiFactory.CreateText(parent, "Text", size, alignment);
            Place(text.rectTransform, x, y, width, height);
            return text;
        }

        Button MakeButton(Transform parent, string label, float x, float y, float width, float height, Action click)
        {
            var button = new Button { Back = Box(parent, label, k_Field, x, y, width, height), Click = click };
            button.Label = UiFactory.CreateText(button.Back.transform, "Label", 20, TextAnchor.MiddleCenter);
            UiFactory.Stretch(button.Label.rectTransform);
            button.Label.text = label;
            m_Buttons.Add(button);
            return button;
        }
    }
}
