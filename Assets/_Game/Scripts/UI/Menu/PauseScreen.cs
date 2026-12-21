using Game.Core;
using Game.Cutscenes;
using Game.Player;
using Game.Save;
using Game.Story;
using Game.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Esc (gamepad Start) stops the game: go on, save, back to the main menu or quit. Sits on the player.</summary>
    public class PauseScreen : MonoBehaviour
    {
        FirstPersonController m_Player;
        GameObject m_Root;
        bool m_WasFree, m_WasLocked, m_CursorWasLocked;

        public bool IsOpen => m_Root != null && m_Root.activeSelf;

        /// <summary>The buttons (tests).</summary>
        public MenuList List { get; private set; }

        void Awake() => m_Player = GetComponent<FirstPersonController>();

        void Start()
        {
            m_Root = UiFactory.CreateCanvas("Pause", 90);
            UiFactory.CreateFullscreenImage(m_Root.transform, "Dark", new Color(0f, 0f, 0f, 0.55f));
            Text title = UiFactory.CreateText(m_Root.transform, "Title", 54, TextAnchor.LowerLeft);
            title.rectTransform.sizeDelta = new Vector2(560f, 80f);
            title.rectTransform.anchoredPosition = new Vector2(0f, 250f);
            title.fontStyle = FontStyle.Bold;
            title.text = "Paused";
            var column = new GameObject("Buttons", typeof(RectTransform)).GetComponent<RectTransform>();
            column.SetParent(m_Root.transform, false);
            column.sizeDelta = new Vector2(560f, 400f);
            List = new MenuList(column, 560f);
            List.Add("Continue", "", Close);
            if (GameSession.Exploring) List.Add("Main menu", "", GameLauncher.BackToMenu);
            else
            {
                List.Add("Save", "", () => { Save(); Close(); });
                List.Add("Save and go to the main menu", "", () => { Save(); GameLauncher.BackToMenu(); });
            }
            List.Add(GameSession.Exploring ? "Quit" : "Save and quit", "", () => { if (!GameSession.Exploring) Save(); GameLauncher.Quit(); });
            m_Root.SetActive(false);
        }

        // Before the first morning there is nothing to save yet; a save without it would skip the opening.
        static void Save()
        {
            if (Services.Get<StoryState>()?.Has(StoryFlags.OpeningDone) != true || Services.Get<SaveManager>() is not { } saves) return;
            saves.Save();
            GameEvents.RaiseNotice("Game saved");
        }

        /// <summary>No other screen, no scene, not dead; at the wheel is fine.</summary>
        bool Free() => Time.timeScale > 0f && !(Services.TryGet(out CutscenePlayer scene) && scene.IsBlocking) &&
                       (DrivableVehicle.Driven != null || !m_Player.InputLocked);

        void Update()
        {
            bool pressed = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                           (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            if (IsOpen)
            {
                if (pressed) Close(); else List.Tick();
            }
            else if (pressed && m_WasFree) Open(); // the Esc that closed another screen in this frame does not count
        }

        void LateUpdate() => m_WasFree = !IsOpen && Free();

        void OnApplicationFocus(bool focused)
        {
            if (!focused && m_WasFree && !Application.runInBackground) Open();
        }

        public void Open()
        {
            if (IsOpen || m_Root == null || !Free()) return;
            m_WasLocked = m_Player.InputLocked;
            m_Player.InputLocked = true;
            m_CursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0f;
            List.Select(0);
            m_Root.SetActive(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            m_Root.SetActive(false);
            Time.timeScale = 1f;
            m_Player.InputLocked = m_WasLocked;
            if (!m_CursorWasLocked) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void OnDestroy()
        {
            if (m_Root != null) Destroy(m_Root);
        }
    }
}
