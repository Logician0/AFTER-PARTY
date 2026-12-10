using Game.Core;
using Game.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Minimal placeholder HUD built in code: crosshair, interaction prompt, stamina bar.
    /// Replaced by the real HUD in Phase 16 (Bible 23.2).
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        [SerializeField] FirstPersonController m_Player;

        Text m_Prompt;
        Text m_Objective;
        Image m_StaminaFill;
        GameObject m_Root;

        public void Configure(FirstPersonController player) => m_Player = player;

        void Awake()
        {
            m_Root = UiFactory.CreateCanvas("HUD", 10);
            UiFactory.CreateImage(m_Root.transform, "Crosshair", new Color(1f, 1f, 1f, 0.8f), new Vector2(4f, 4f), Vector2.one * 0.5f, Vector2.zero);

            m_Prompt = UiFactory.CreateText(m_Root.transform, "Prompt", 22, TextAnchor.MiddleCenter);
            RectTransform promptRect = m_Prompt.rectTransform;
            promptRect.anchorMin = promptRect.anchorMax = new Vector2(0.5f, 0.42f);
            promptRect.sizeDelta = new Vector2(600f, 40f);
            m_Prompt.text = "";

            m_Objective = UiFactory.CreateText(m_Root.transform, "Objective", 20, TextAnchor.UpperLeft);
            RectTransform objectiveRect = m_Objective.rectTransform;
            objectiveRect.anchorMin = objectiveRect.anchorMax = objectiveRect.pivot = new Vector2(0f, 1f);
            objectiveRect.anchoredPosition = new Vector2(32f, -28f);
            objectiveRect.sizeDelta = new Vector2(700f, 80f);
            m_Objective.text = "";

            Image back = UiFactory.CreateImage(m_Root.transform, "StaminaBack", new Color(0f, 0f, 0f, 0.5f), new Vector2(204f, 10f), new Vector2(0.5f, 0.06f), Vector2.zero);
            m_StaminaFill = UiFactory.CreateImage(back.transform, "Fill", new Color(0.9f, 0.85f, 0.4f, 0.9f), new Vector2(200f, 6f), new Vector2(0f, 0.5f), new Vector2(102f, 0f));
            m_StaminaFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            m_StaminaFill.rectTransform.anchoredPosition = new Vector2(2f, 0f);
        }

        void OnEnable()
        {
            GameEvents.InteractionPromptChanged += OnPrompt;
            GameEvents.ObjectiveChanged += OnObjective;
            GameEvents.CutsceneStarted += OnCutsceneStarted;
            GameEvents.CutsceneFinished += OnCutsceneFinished;
        }

        void OnDisable()
        {
            GameEvents.InteractionPromptChanged -= OnPrompt;
            GameEvents.ObjectiveChanged -= OnObjective;
            GameEvents.CutsceneStarted -= OnCutsceneStarted;
            GameEvents.CutsceneFinished -= OnCutsceneFinished;
        }

        void OnDestroy()
        {
            if (m_Root != null) Destroy(m_Root);
        }

        void OnPrompt(string text) => m_Prompt.text = text ?? "";
        void OnObjective(string text) => m_Objective.text = string.IsNullOrEmpty(text) ? "" : "Objective\n" + text;
        void OnCutsceneStarted(string id) => m_Root.SetActive(false);
        void OnCutsceneFinished(string id) => m_Root.SetActive(true);

        void Update()
        {
            if (m_Player == null) return;
            float fraction = m_Player.Stamina / PlayerMovementMath.k_MaxStamina;
            m_StaminaFill.rectTransform.sizeDelta = new Vector2(200f * fraction, 6f);
        }
    }
}
