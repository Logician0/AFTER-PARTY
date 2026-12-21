using Game.Core;
using Game.Save;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>The first screen of the game: Play (the story) or Test and Explore (free look at the island).</summary>
    public class MainMenuScreen : MonoBehaviour
    {
        GameObject m_Root;
        Text m_Question;
        SaveData m_Saved;

        /// <summary>The buttons shown now (tests).</summary>
        public MenuList List { get; private set; }

        void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            m_Saved = SaveManager.Stored();
            Build();
            Main();
            LoadingCover.Hide();
        }

        void Update()
        {
            if (!GameLauncher.Busy) List.Tick();
        }

        void OnDestroy()
        {
            if (m_Root != null) Destroy(m_Root);
        }

        void Build()
        {
            m_Root = UiFactory.CreateCanvas("Main Menu", 10);
            var picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)).GetComponent<RawImage>();
            picture.transform.SetParent(m_Root.transform, false);
            picture.texture = Resources.Load<Texture2D>("Menu/MenuPicture");
            picture.raycastTarget = false;
            var fitter = picture.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = picture.texture != null ? picture.texture.width / (float)picture.texture.height : 16f / 9f;

            Text title = UiFactory.CreateText(m_Root.transform, "Title", 84, TextAnchor.UpperLeft);
            Place(title.rectTransform, new Vector2(120f, -110f), new Vector2(1100f, 110f));
            title.fontStyle = FontStyle.Bold;
            title.text = GameInfo.k_GameName.ToUpperInvariant();
            title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3f, -3f);
            m_Question = UiFactory.CreateText(m_Root.transform, "Question", 26, TextAnchor.UpperLeft);
            Place(m_Question.rectTransform, new Vector2(124f, -226f), new Vector2(760f, 80f));
            m_Question.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
            var column = new GameObject("Buttons", typeof(RectTransform)).GetComponent<RectTransform>();
            column.SetParent(m_Root.transform, false);
            Place(column, new Vector2(120f, -330f), new Vector2(620f, 600f));
            List = new MenuList(column, 620f);
        }

        static void Place(RectTransform rect, Vector2 topLeft, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = topLeft;
            rect.sizeDelta = size;
        }

        void Main()
        {
            List.Clear();
            m_Question.text = "";
            List.Add("Play", m_Saved != null ? "Continue your story" : "Follow the story", () => GameLauncher.Launch(GameMode.Story, m_Saved));
            if (m_Saved != null) List.Add("New Story", "Start again from the beginning", AskNew);
            List.Add("Test and Explore", "Teleport, fly or walk anywhere on the island", () => GameLauncher.Launch(GameMode.Explore));
            List.Add("Quit", "", GameLauncher.Quit);
        }

        void AskNew()
        {
            List.Clear();
            m_Question.text = "Your saved story will be replaced at the first checkpoint. Start again?";
            List.Add("Keep my story", "Go back", Main);
            List.Add("Start again", "", () => GameLauncher.Launch(GameMode.Story));
        }
    }
}
