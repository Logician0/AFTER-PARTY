using Game.Core;
using Game.Survival;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Food and water bars over the health bar of GameHud. Hidden in cutscenes and when hunger is switched off.</summary>
    public class VitalsHud : MonoBehaviour
    {
        const float k_Width = 98f;

        PlayerVitals m_Vitals;
        GameObject m_Root;
        Image m_Food, m_Water;
        bool m_Hidden;

        void Awake()
        {
            m_Vitals = GetComponent<PlayerVitals>();
            m_Root = UiFactory.CreateCanvas("Vitals HUD", 10);
            m_Food = Bar("Food", new Color(0.85f, 0.55f, 0.2f, 0.9f), -53f);
            m_Water = Bar("Water", new Color(0.3f, 0.6f, 0.9f, 0.9f), 53f);
        }

        Image Bar(string label, Color color, float x)
        {
            Image back = UiFactory.CreateImage(m_Root.transform, label + "Back", new Color(0f, 0f, 0f, 0.5f), new Vector2(k_Width, 10f), new Vector2(0.5f, 0.1f), new Vector2(x, 0f));
            Image fill = UiFactory.CreateImage(back.transform, "Fill", color, new Vector2(k_Width - 4f, 6f), new Vector2(0f, 0.5f), Vector2.zero);
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.rectTransform.anchoredPosition = new Vector2(2f, 0f);
            Text text = UiFactory.CreateText(back.transform, "Label", 13, TextAnchor.LowerLeft);
            text.rectTransform.sizeDelta = new Vector2(k_Width, 16f);
            text.rectTransform.anchoredPosition = new Vector2(0f, 14f);
            text.text = label;
            return fill;
        }

        void OnEnable()
        {
            GameEvents.CutsceneStarted += OnCutsceneStarted;
            GameEvents.CutsceneFinished += OnCutsceneFinished;
        }

        void OnDisable()
        {
            GameEvents.CutsceneStarted -= OnCutsceneStarted;
            GameEvents.CutsceneFinished -= OnCutsceneFinished;
        }

        void OnCutsceneStarted(string id) => m_Hidden = !Services.TryGet(out Game.Cutscenes.CutscenePlayer player) || player.IsBlocking;
        void OnCutsceneFinished(string id) => m_Hidden = false;

        void OnDestroy()
        {
            if (m_Root != null) Destroy(m_Root);
        }

        void Update()
        {
            m_Root.SetActive(!m_Hidden && m_Vitals.Tuning.Enabled);
            m_Food.rectTransform.sizeDelta = new Vector2((k_Width - 4f) * m_Vitals.Food / Vitals.k_Max, 6f);
            m_Water.rectTransform.sizeDelta = new Vector2((k_Width - 4f) * m_Vitals.Water / Vitals.k_Max, 6f);
        }
    }
}
