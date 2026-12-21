using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>A dark cover with a short text over everything while something loads. Stays across scenes, fades when done.</summary>
    public sealed class LoadingCover : MonoBehaviour
    {
        const float k_Fade = 0.35f;

        static LoadingCover s_Cover;

        CanvasGroup m_Group;
        Text m_Text;
        bool m_Wanted;

        /// <summary>Whether the cover hides the game now.</summary>
        public static bool IsShown => s_Cover != null && s_Cover.m_Wanted;

        public static void Show(string text)
        {
            if (s_Cover == null) Build();
            s_Cover.m_Wanted = true;
            s_Cover.m_Group.alpha = 1f;
            s_Cover.m_Text.text = text;
            s_Cover.gameObject.SetActive(true);
        }

        public static void Hide()
        {
            if (s_Cover != null) s_Cover.m_Wanted = false;
        }

        static void Build()
        {
            GameObject root = UiFactory.CreateCanvas("Loading Cover", 200);
            if (Application.isPlaying) DontDestroyOnLoad(root);
            s_Cover = root.AddComponent<LoadingCover>();
            s_Cover.m_Group = root.AddComponent<CanvasGroup>();
            UiFactory.CreateFullscreenImage(root.transform, "Dark", new Color(0.04f, 0.04f, 0.06f, 1f));
            s_Cover.m_Text = UiFactory.CreateText(root.transform, "Text", 34, TextAnchor.MiddleCenter);
            UiFactory.Stretch(s_Cover.m_Text.rectTransform);
        }

        void Update()
        {
            if (m_Wanted) return;
            m_Group.alpha -= Mathf.Min(Time.unscaledDeltaTime, 0.05f) / k_Fade;
            if (m_Group.alpha <= 0f) gameObject.SetActive(false);
        }
    }
}
