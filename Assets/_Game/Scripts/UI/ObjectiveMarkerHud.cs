using Game.Core;
using Game.Cutscenes;
using Game.Story;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Points to the mission (gold) and to the player's own map marker (purple): a diamond over the place, held at the
    /// screen edge when out of view, with its distance.
    /// </summary>
    public class ObjectiveMarkerHud : MonoBehaviour
    {
        GameObject m_Root;
        Pointer m_Mission, m_Own;

        struct Pointer
        {
            public RectTransform Anchor;
            public Text Distance;
        }

        void Start()
        {
            m_Root = UiFactory.CreateCanvas("Objective Marker", 5);
            m_Mission = Make("Mission", MapNavigator.k_MissionColour);
            m_Own = Make("Own marker", MapNavigator.k_MarkerColour);
        }

        Pointer Make(string name, Color colour)
        {
            var anchor = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            anchor.SetParent(m_Root.transform, false);
            anchor.sizeDelta = Vector2.zero;
            Image dot = UiFactory.CreateImage(anchor, "Diamond", colour, new Vector2(14f, 14f), new Vector2(0.5f, 0.5f), Vector2.zero);
            dot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Text distance = UiFactory.CreateText(anchor, "Distance", 16, TextAnchor.UpperCenter);
            distance.rectTransform.sizeDelta = new Vector2(160f, 24f);
            distance.rectTransform.anchoredPosition = new Vector2(0f, -24f);
            return new Pointer { Anchor = anchor, Distance = distance };
        }

        void OnDestroy()
        {
            if (m_Root != null) Destroy(m_Root);
        }

        void LateUpdate()
        {
            Camera view = Camera.main;
            bool hidden = view == null || (Services.TryGet(out CutscenePlayer scene) && scene.IsBlocking);
            ObjectiveStep step = hidden ? null : Services.Get<ObjectiveTracker>()?.CurrentStep;
            Point(m_Mission, view, step != null && step.HasTarget ? step.Target : (Vector3?)null);
            Vector3? own = null;
            if (!hidden && Services.TryGet(out MapNavigator map) && map.Marker is { } marker)
            {
                own = new Vector3(marker.x, view.transform.position.y - 1.5f, marker.y);
                foreach (Terrain land in Terrain.activeTerrains) // far land is not loaded: the marker then stands level with the player
                {
                    Vector3 from = land.transform.position, size = land.terrainData.size;
                    if (marker.x < from.x || marker.y < from.z || marker.x > from.x + size.x || marker.y > from.z + size.z) continue;
                    own = new Vector3(marker.x, from.y + land.SampleHeight(own.Value), marker.y);
                    break;
                }
            }
            Point(m_Own, view, own);
        }

        static void Point(Pointer pointer, Camera view, Vector3? place)
        {
            if (pointer.Anchor.gameObject.activeSelf != place.HasValue) pointer.Anchor.gameObject.SetActive(place.HasValue);
            if (!place.HasValue) return;
            Vector3 target = place.Value + Vector3.up * 1.5f;
            pointer.Anchor.anchorMin = pointer.Anchor.anchorMax = Place(view.WorldToViewportPoint(target));
            pointer.Anchor.anchoredPosition = Vector2.zero;
            string distance = Distance((target - view.transform.position).magnitude);
            if (pointer.Distance.text != distance) pointer.Distance.text = distance;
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
