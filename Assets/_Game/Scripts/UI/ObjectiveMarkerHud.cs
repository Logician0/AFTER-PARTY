using Game.Core;
using Game.Cutscenes;
using Game.Story;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Points to the current objective: a marker over the place (held at the screen edge when out of view) with its distance.</summary>
    public class ObjectiveMarkerHud : MonoBehaviour
    {
        GameObject m_Root;
        RectTransform m_Anchor;
        Text m_Distance;

        void Start()
        {
            m_Root = UiFactory.CreateCanvas("Objective Marker", 5);
            m_Anchor = new GameObject("Anchor", typeof(RectTransform)).GetComponent<RectTransform>();
            m_Anchor.SetParent(m_Root.transform, false);
            m_Anchor.sizeDelta = Vector2.zero;
            Image dot = UiFactory.CreateImage(m_Anchor, "Diamond", new Color(0.2f, 0.9f, 1f, 0.9f), new Vector2(14f, 14f), new Vector2(0.5f, 0.5f), Vector2.zero);
            dot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            m_Distance = UiFactory.CreateText(m_Anchor, "Distance", 16, TextAnchor.UpperCenter);
            m_Distance.rectTransform.sizeDelta = new Vector2(160f, 24f);
            m_Distance.rectTransform.anchoredPosition = new Vector2(0f, -24f);
        }

        void OnDestroy()
        {
            if (m_Root != null) Destroy(m_Root);
        }

        void LateUpdate()
        {
            ObjectiveStep step = Services.Get<ObjectiveTracker>()?.CurrentStep;
            Camera view = Camera.main;
            bool show = step != null && step.HasTarget && view != null && !(Services.TryGet(out CutscenePlayer scene) && scene.IsBlocking);
            if (m_Root.activeSelf != show) m_Root.SetActive(show);
            if (!show) return;
            Vector3 target = step.Target + Vector3.up * 1.5f;
            Vector2 at = Place(view.WorldToViewportPoint(target));
            m_Anchor.anchorMin = m_Anchor.anchorMax = at;
            m_Anchor.anchoredPosition = Vector2.zero;
            m_Distance.text = Distance((target - view.transform.position).magnitude);
        }

        /// <summary>Viewport position of the marker, held inside the screen; behind the camera it goes to the nearer side edge.</summary>
        public static Vector2 Place(Vector3 viewport)
        {
            const float edge = 0.05f;
            if (viewport.z <= 0f) return new Vector2(viewport.x > 0.5f ? edge : 1f - edge, 0.5f);
            return new Vector2(Mathf.Clamp(viewport.x, edge, 1f - edge), Mathf.Clamp(viewport.y, 0.1f, 0.92f));
        }

        public static string Distance(float metres) => metres >= 1000f ? $"{metres / 1000f:0.0} km" : $"{Mathf.RoundToInt(metres)} m";
    }
}
