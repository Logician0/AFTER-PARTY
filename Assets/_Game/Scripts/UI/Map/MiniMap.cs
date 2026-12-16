using Game.Core;
using Game.Cutscenes;
using Game.World;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The small map in the lower left corner (D-159). The player's arrow stays just below the middle and points up;
    /// the map turns and moves under it, so whatever lies ahead is at the top. Shows farther when driving fast.
    /// </summary>
    public class MiniMap : MonoBehaviour
    {
        public static readonly Vector2 k_Size = new Vector2(330f, 220f);
        /// <summary>How far below the middle the player stands, in window heights.</summary>
        public const float k_Below = 0.16f;
        const float k_ScaleOnFoot = 1.25f, k_ScaleFast = 0.55f, k_FastSpeed = 20f;
        const float k_IconSize = 24f;

        [SerializeField] MapNavigator m_Navigator;

        GameObject m_Root;
        MapWindowGraphic m_Window;
        MapRouteGraphic m_Route;
        MapIconGraphic m_Icons;
        Text m_District;
        float m_Scale = k_ScaleOnFoot;

        public MapView View => m_Window.View;
        public bool IsShown => m_Root != null && m_Root.activeSelf;

        public void Configure(MapNavigator navigator) => m_Navigator = navigator;

        void Start() => Build();

        /// <summary>Makes the window. Public for editor pictures.</summary>
        public GameObject Build()
        {
            MapData data = m_Navigator.Data;
            m_Root = UiFactory.CreateCanvas("Minimap", 8);
            var corner = new GameObject("Corner", typeof(RectTransform)).GetComponent<RectTransform>();
            corner.SetParent(m_Root.transform, false);
            corner.anchorMin = corner.anchorMax = Vector2.zero;
            corner.sizeDelta = Vector2.zero;
            corner.anchoredPosition = new Vector2(36f, 36f) + k_Size * 0.5f;

            var frame = Add<MapWindowGraphic>(corner, "Frame");
            frame.View = new MapView { Size = k_Size + Vector2.one * 8f, Scale = 1f };
            frame.Corner = 20f;
            frame.color = new Color(0.05f, 0.06f, 0.07f, 0.85f);
            m_Window = Add<MapWindowGraphic>(corner, "Map");
            m_Window.Picture = data.Map;
            m_Window.WorldSize = data.WorldSize;
            m_Window.color = new Color(1f, 1f, 1f, 0.96f);
            m_Route = Add<MapRouteGraphic>(corner, "Route");
            m_Icons = Add<MapIconGraphic>(corner, "Icons");
            m_Icons.Sheet = data.Icons;

            m_District = UiFactory.CreateText(corner, "District", 18, TextAnchor.LowerLeft);
            m_District.rectTransform.sizeDelta = new Vector2(k_Size.x, 26f);
            m_District.rectTransform.anchoredPosition = new Vector2(4f, k_Size.y * 0.5f + 20f);
            m_District.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f);
            return m_Root;
        }

        internal static T Add<T>(Transform parent, string name) where T : Graphic
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(parent, false);
            var graphic = go.AddComponent<T>();
            graphic.raycastTarget = false;
            graphic.rectTransform.sizeDelta = Vector2.zero;
            return graphic;
        }

        void OnDestroy()
        {
            if (m_Root != null) Destroy(m_Root);
        }

        void LateUpdate()
        {
            bool show = !(Services.TryGet(out CutscenePlayer scene) && scene.IsBlocking) && !(Services.TryGet(out IslandMapScreen map) && map.IsOpen);
            if (m_Root.activeSelf != show) m_Root.SetActive(show);
            if (!show) return;
            float scale = Mathf.Lerp(k_ScaleOnFoot, k_ScaleFast, m_Navigator.Speed / k_FastSpeed);
            m_Scale = Mathf.Lerp(m_Scale, scale, 1f - Mathf.Exp(-2f * Time.deltaTime));
            Show(m_Navigator.Position, m_Navigator.Heading);
        }

        /// <summary>The view of the minimap for a player at a place, facing a heading.</summary>
        public static MapView ViewFrom(Vector2 position, float heading, float scale) => new MapView
        {
            Centre = position, Turn = heading, Scale = scale, Size = k_Size, Anchor = new Vector2(0f, -k_Size.y * k_Below),
        };

        /// <summary>Draws the map round a place. Public for editor pictures.</summary>
        public void Show(Vector2 position, float heading)
        {
            MapData data = m_Navigator.Data;
            MapView view = ViewFrom(position, heading, m_Scale);
            m_Window.View = m_Route.View = m_Icons.View = view;

            m_Icons.Blips.Clear();
            float reach = k_Size.magnitude / view.Scale;
            foreach (MapPlace place in data.Places)
            {
                bool home = place.Icon == MapIcon.Home;
                if (place.Tier == MapTier.Close) continue; // only on the big map, close up
                if (!home && (place.World - position).sqrMagnitude > reach * reach) continue;
                m_Icons.Blips.Add(new MapBlip { World = place.World, Icon = place.Icon, KeepInside = home, Ring = place.Story, Size = place.Tier == MapTier.Main ? k_IconSize * 1.15f : k_IconSize });
            }
            foreach (Game.Vehicles.DrivableVehicle vehicle in m_Navigator.Vehicles)
                if (vehicle != null && !vehicle.IsDriven) m_Icons.Blips.Add(new MapBlip { World = new Vector2(vehicle.transform.position.x, vehicle.transform.position.z), Icon = MapIcon.Car, Size = k_IconSize });
            m_Icons.Blips.Add(new MapBlip { World = position + Vector2.up * 5000f, Icon = MapIcon.North, KeepInside = true, Size = k_IconSize * 0.9f });
            if (m_Navigator.Mission is { } mission) m_Icons.Blips.Add(new MapBlip { World = mission, Icon = MapIcon.Objective, KeepInside = true, Size = k_IconSize });
            if (m_Navigator.Marker is { } marker) m_Icons.Blips.Add(new MapBlip { World = marker, Icon = MapIcon.Marker, KeepInside = true, Size = k_IconSize * 1.5f });
            m_Icons.Blips.Add(new MapBlip { World = position, Icon = MapIcon.Player, Size = k_IconSize * 1.15f });

            m_Route.Path.Clear();
            m_Route.Path.AddRange(m_Navigator.Route);
            m_Route.color = m_Navigator.RouteColour;
            string district = DistrictMap.DisplayName(DistrictMap.Classify(position.x, position.y, float.MaxValue));
            if (m_District.text != district) m_District.text = district;
            m_Window.SetVerticesDirty();
            m_Route.SetVerticesDirty();
            m_Icons.SetVerticesDirty();
        }
    }
}
