using System.Collections.Generic;
using Game.Core;
using Game.Cutscenes;
using Game.Player;
using Game.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The big island map on M (gamepad Select). Drag or use the movement keys to move it, scroll to zoom, click to set the
    /// marker, right click to remove it. The game stands still while it is open (D-159).
    /// </summary>
    public class IslandMapScreen : MonoBehaviour
    {
        const float k_MaxScale = 8f, k_StartScale = 0.8f;
        const float k_IconSize = 30f;
        const float k_PlaceScale = 0.42f, k_ShopScale = 0.75f, k_CloseScale = 1.5f; // zoom from which places, the main shops and every shop show
        const float k_Grab = 20f;      // a click this near a symbol means the symbol
        const int k_Names = 110;

        [SerializeField] MapNavigator m_Navigator;

        GameObject m_Root;
        MapWindowGraphic m_Window;
        MapRouteGraphic m_Route;
        MapIconGraphic m_Icons;
        RectTransform m_Area;
        Text m_Hover;
        Image m_Cross;
        MapDetailLayer m_Detail;
        readonly List<Text> m_Names = new List<Text>();
        readonly List<Rect> m_Taken = new List<Rect>();
        MapView m_View;
        float m_ScaleWanted;   // the zoom glides towards this
        Vector2 m_ZoomAbout;   // and keeps this point of the window in place
        bool m_WasLocked, m_CursorWasLocked, m_Dragging;
        float m_TimeScale = 1f;
        Vector2 m_Pressed, m_LastPointer;

        public bool IsOpen => m_Root != null && m_Root.activeSelf;

        /// <summary>What the window shows now.</summary>
        public MapView View => m_View;

        /// <summary>Close up cells drawn now.</summary>
        public int DetailCells => m_Detail?.Count ?? 0;

        /// <summary>The place on the island under a point of the screen.</summary>
        public Vector2 WorldAt(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Area, screen, null, out Vector2 local);
            return m_View.ToWorld(local);
        }

        public void Configure(MapNavigator navigator) => m_Navigator = navigator;

        void Awake() => Services.Register(this);

        void Start()
        {
            Build();
            m_Root.SetActive(false);
        }

        void OnEnable() => GameEvents.CutsceneStarted += OnCutscene;

        void OnDisable() => GameEvents.CutsceneStarted -= OnCutscene;

        void OnDestroy()
        {
            Close();
            Services.Unregister(this);
            if (m_Root != null) Destroy(m_Root);
        }

        // The cutscene takes over time and input, so the map lets go of them first.
        void OnCutscene(string id) => Close();

        /// <summary>Makes the screen. Public for editor pictures.</summary>
        public GameObject Build()
        {
            MapData data = m_Navigator.Data;
            m_Root = UiFactory.CreateCanvas("Island Map", 50);
            UiFactory.CreateFullscreenImage(m_Root.transform, "Sea", new Color(0.13f, 0.21f, 0.28f, 1f));
            m_Area = UiFactory.CreateFullscreenImage(m_Root.transform, "Area", Color.clear).rectTransform;
            m_Window = MiniMap.Add<MapWindowGraphic>(m_Area, "Map");
            m_Window.Picture = data.Map;
            m_Window.WorldSize = data.WorldSize;
            m_Window.Corner = 1f;
            if (data.Detail != null) m_Detail = new MapDetailLayer(new MapDetail(data.Detail.bytes), m_Area);
            m_Route = MiniMap.Add<MapRouteGraphic>(m_Area, "Route");
            m_Icons = MiniMap.Add<MapIconGraphic>(m_Area, "Icons");
            m_Icons.Sheet = data.Icons;
            m_Icons.Margin = 0f;
            m_Names.Clear();
            for (int i = 0; i < k_Names; i++)
            {
                Text name = UiFactory.CreateText(m_Area, "Name", 16, TextAnchor.MiddleCenter);
                name.rectTransform.sizeDelta = new Vector2(240f, 22f);
                name.horizontalOverflow = HorizontalWrapMode.Overflow;
                name.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
                m_Names.Add(name);
            }
            m_Cross = UiFactory.CreateImage(m_Area, "Cross", new Color(1f, 1f, 1f, 0.9f), new Vector2(8f, 8f), Vector2.one * 0.5f, Vector2.zero);
            m_Cross.enabled = false;
            m_Hover = UiFactory.CreateText(m_Area, "Hover", 22, TextAnchor.LowerCenter);
            m_Hover.rectTransform.sizeDelta = new Vector2(500f, 30f);
            m_Hover.fontStyle = FontStyle.Bold;
            m_Hover.gameObject.AddComponent<Outline>().effectColor = Color.black;
            Key(data);

            Image bar = UiFactory.CreateImage(m_Root.transform, "Bar", new Color(0.05f, 0.06f, 0.07f, 0.85f), new Vector2(0f, 46f), Vector2.zero, Vector2.zero);
            bar.rectTransform.anchorMax = new Vector2(1f, 0f);
            bar.rectTransform.pivot = new Vector2(0.5f, 0f);
            Text hint = UiFactory.CreateText(bar.transform, "Hint", 20, TextAnchor.MiddleCenter);
            UiFactory.Stretch(hint.rectTransform);
            hint.text = "Click: set marker     Right click: remove marker     Drag: move     Scroll: zoom in and out     Space: back to you     " +
                        (GameSession.Exploring ? "T: go to the marker     " : "") + "M: close";
            return m_Root;
        }

        /// <summary>The key on the left: every symbol that is on the island, with its meaning.</summary>
        void Key(MapData data)
        {
            var kinds = new SortedSet<MapIcon> { MapIcon.Player, MapIcon.Marker, MapIcon.Objective, MapIcon.Home, MapIcon.Car };
            foreach (MapPlace place in data.Places) kinds.Add(place.Icon);
            float row = Mathf.Min(25f, 960f / (kinds.Count + 1)); // all of it fits above the bar
            Image panel = UiFactory.CreateImage(m_Root.transform, "Key", new Color(0.05f, 0.06f, 0.07f, 0.8f), new Vector2(196f, (kinds.Count + 1) * row + 16f), new Vector2(0f, 0.5f), Vector2.zero);
            panel.rectTransform.pivot = new Vector2(0f, 0.5f);
            panel.rectTransform.anchoredPosition = new Vector2(12f, 23f);
            float y = -8f - row * 0.5f;
            void Row(MapIcon icon, string text, bool ring)
            {
                var picture = new GameObject("Symbol", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                picture.transform.SetParent(panel.transform, false);
                picture.raycastTarget = false;
                picture.texture = data.Icons;
                picture.uvRect = MapData.IconUv(icon);
                picture.rectTransform.anchorMin = picture.rectTransform.anchorMax = new Vector2(0f, 1f);
                picture.rectTransform.sizeDelta = Vector2.one * Mathf.Min(21f, row - 1f);
                picture.rectTransform.anchoredPosition = new Vector2(22f, y);
                Text label = UiFactory.CreateText(panel.transform, "Meaning", row < 22f ? 14 : 16, TextAnchor.MiddleLeft);
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0f, 1f);
                label.rectTransform.sizeDelta = new Vector2(180f, row);
                label.rectTransform.anchoredPosition = new Vector2(130f, y);
                label.text = text;
                if (ring) label.color = MapNavigator.k_MissionColour;
                y -= row;
            }
            foreach (MapIcon icon in kinds) Row(icon, MapData.IconName(icon), false);
            Row(MapIcon.Story, "Gold ring: story place", true);
        }

        /// <summary>Opens or closes the map.</summary>
        public void Toggle()
        {
            if (m_Root == null) return;
            if (IsOpen) Close(); else Open();
        }

        void Open()
        {
            FirstPersonController player = m_Navigator.Player;
            m_WasLocked = player != null && player.InputLocked;
            if (player != null) player.InputLocked = true;
            m_CursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            m_TimeScale = Time.timeScale;
            Time.timeScale = 0f;
            m_Root.SetActive(true);
            m_Dragging = false;
            Canvas.ForceUpdateCanvases();
            LookAt(m_Navigator.Position, k_StartScale, m_Area.rect.size);
        }

        void Close()
        {
            if (!IsOpen) return;
            m_Root.SetActive(false);
            m_Detail?.Clear();
            Time.timeScale = m_TimeScale;
            if (m_Navigator.Player != null) m_Navigator.Player.InputLocked = m_WasLocked;
            if (!m_CursorWasLocked) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>Centres the map on a place at a zoom (canvas units per metre). Public for editor pictures.</summary>
        public void LookAt(Vector2 world, float scale, Vector2 size)
        {
            m_View = new MapView { Centre = world, Scale = scale, Size = size };
            m_ScaleWanted = scale;
            m_Detail?.Show(m_View, Vector2.zero, 0f, !Application.isPlaying);
            Draw(null);
        }

        void Update()
        {
            Keyboard keys = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if ((keys != null && keys.mKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame) ||
                (IsOpen && ((keys != null && keys.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))))
            {
                if (IsOpen || CanOpen()) Toggle();
                return;
            }
            if (!IsOpen) return;

            float dt = Time.unscaledDeltaTime;
            Vector2 move = Vector2.zero;
            float zoom = 0f;
            if (keys != null)
            {
                move.x += (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1f : 0f);
                move.y += (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1f : 0f);
                zoom += (keys.equalsKey.isPressed ? 2f : 0f) - (keys.minusKey.isPressed ? 2f : 0f);
                if (keys.spaceKey.wasPressedThisFrame) m_View.Centre = m_Navigator.Position;
                if (keys.deleteKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame) m_Navigator.ClearMarker();
            }
            bool onPad = pad != null && pad.wasUpdatedThisFrame;
            if (pad != null)
            {
                move += pad.leftStick.ReadValue();
                zoom += (pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue()) * 2f;
                if (pad.buttonSouth.wasPressedThisFrame) Mark(Vector2.zero);
                if (pad.buttonWest.wasPressedThisFrame) m_Navigator.ClearMarker();
            }
            m_View.Centre += move * (700f * dt / m_View.Scale);
            if (zoom != 0f) Zoom(Mathf.Exp(zoom * dt * 1.5f), Vector2.zero);

            Vector2? pointer = null;
            if (Mouse.current is { } mouse && RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Area, mouse.position.ReadValue(), null, out Vector2 at))
            {
                pointer = at;
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0f) Zoom(Mathf.Exp(Mathf.Clamp(wheel, -3f, 3f) * 0.22f), at);
                if (mouse.leftButton.wasPressedThisFrame) (m_Pressed, m_LastPointer, m_Dragging) = (at, at, false);
                if (mouse.leftButton.isPressed)
                {
                    if ((at - m_Pressed).sqrMagnitude > 64f) m_Dragging = true;
                    if (m_Dragging) m_View.Centre -= (at - m_LastPointer) / m_View.Scale;
                    m_LastPointer = at;
                }
                if (mouse.leftButton.wasReleasedThisFrame && !m_Dragging) Mark(at);
                if (mouse.rightButton.wasPressedThisFrame) m_Navigator.ClearMarker();
            }
            Glide(dt);
            m_View.Size = m_Area.rect.size;
            m_View.Centre = new Vector2(Mathf.Clamp(m_View.Centre.x, 0f, m_Navigator.Data.WorldSize.x), Mathf.Clamp(m_View.Centre.y, 0f, m_Navigator.Data.WorldSize.y));
            m_Cross.enabled = onPad;
            m_Detail?.Show(m_View, onPad ? Vector2.zero : pointer ?? Vector2.zero, dt);
            Draw(onPad ? Vector2.zero : pointer);
        }

        /// <summary>Not over a cutscene, the camera screens or while dead; driving is fine.</summary>
        bool CanOpen()
        {
            if (Services.TryGet(out CutscenePlayer scene) && scene.IsBlocking) return false;
            FirstPersonController player = m_Navigator.Player;
            return DrivableVehicle.Driven != null || player == null || !player.InputLocked;
        }

        /// <summary>Asks for another zoom; the point of the window given stays where it is.</summary>
        void Zoom(float factor, Vector2 about)
        {
            float least = Mathf.Min(m_View.Size.x / m_Navigator.Data.WorldSize.x, m_View.Size.y / m_Navigator.Data.WorldSize.y);
            m_ScaleWanted = Mathf.Clamp(m_ScaleWanted * factor, least, k_MaxScale);
            m_ZoomAbout = about;
        }

        void Glide(float seconds)
        {
            if (Mathf.Abs(m_ScaleWanted / m_View.Scale - 1f) < 0.0005f) return;
            Vector2 held = m_View.ToWorld(m_ZoomAbout);
            m_View.Scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(m_View.Scale), Mathf.Log(m_ScaleWanted), 1f - Mathf.Exp(-12f * seconds)));
            m_View.Centre += held - m_View.ToWorld(m_ZoomAbout);
        }

        /// <summary>Sets the marker at a point of the window, on the symbol there if any; on the marker itself it removes it.</summary>
        void Mark(Vector2 local)
        {
            if (m_Navigator.Marker is { } old && (m_View.ToLocal(old) + Vector2.up * 12f - local).sqrMagnitude < k_Grab * k_Grab)
            {
                m_Navigator.ClearMarker();
                return;
            }
            m_Navigator.SetMarker(PlaceAt(local) is { } place ? place.World : m_View.ToWorld(local));
        }

        bool Shows(MapPlace place) => place.Story || place.Tier == MapTier.Main || m_View.Scale >= (place.Tier == MapTier.Close ? k_CloseScale : place.Tier == MapTier.Shop ? k_ShopScale : k_PlaceScale);

        MapPlace? PlaceAt(Vector2 local)
        {
            MapPlace? best = null;
            float nearest = k_Grab * k_Grab;
            foreach (MapPlace place in m_Navigator.Data.Places)
            {
                float d = (m_View.ToLocal(place.World) - local).sqrMagnitude;
                if (d < nearest && Shows(place)) (nearest, best) = (d, place);
            }
            return best;
        }

        void Draw(Vector2? pointer)
        {
            MapData data = m_Navigator.Data;
            m_Window.View = m_Route.View = m_Icons.View = m_View;
            m_Icons.Blips.Clear();
            m_Taken.Clear();
            int names = 0;
            for (int tier = (int)MapTier.Close; tier >= 0; tier--) // the important ones lie on top
                foreach (MapPlace place in data.Places)
                    if ((int)place.Tier == tier && Shows(place))
                        m_Icons.Blips.Add(new MapBlip { World = place.World, Icon = place.Icon, Ring = place.Story, Size = tier == 0 ? k_IconSize * 1.15f : tier == 1 ? k_IconSize * 0.9f : k_IconSize * 0.75f });
            for (int tier = 0; tier <= (m_View.Scale > 2.6f ? 3 : m_View.Scale > 1.2f ? 2 : m_View.Scale > 0.7f ? 1 : 0); tier++)
                foreach (MapPlace place in data.Places)
                    if ((int)place.Tier == tier && names < m_Names.Count && Name(m_Names[names], place)) names++;
            if (m_Detail != null && m_View.Scale > 1.3f)
                foreach (MapLabel label in m_Detail.Labels)
                    if (names < m_Names.Count && (label.Street || m_View.Scale > 3f) && Name(m_Names[names], label)) names++;
            for (int i = names; i < m_Names.Count; i++) m_Names[i].enabled = false;

            foreach (DrivableVehicle vehicle in m_Navigator.Vehicles)
                if (vehicle != null && !vehicle.IsDriven) m_Icons.Blips.Add(new MapBlip { World = new Vector2(vehicle.transform.position.x, vehicle.transform.position.z), Icon = MapIcon.Car, Size = k_IconSize });
            if (m_Navigator.Mission is { } mission) m_Icons.Blips.Add(new MapBlip { World = mission, Icon = MapIcon.Objective, Size = k_IconSize * 1.1f });
            m_Icons.Blips.Add(new MapBlip { World = m_Navigator.Position, Icon = MapIcon.Player, Angle = m_Navigator.Heading, Size = k_IconSize * 1.2f });
            if (m_Navigator.Marker is { } marker) m_Icons.Blips.Add(new MapBlip { World = marker, Icon = MapIcon.Marker, Size = k_IconSize * 1.7f });

            m_Route.Path.Clear();
            m_Route.Path.AddRange(m_Navigator.Route);
            m_Route.color = m_Navigator.RouteColour;
            MapPlace? under = pointer.HasValue ? PlaceAt(pointer.Value) : null;
            m_Hover.enabled = under.HasValue;
            if (under is { } over)
            {
                m_Hover.text = over.Name;
                m_Hover.rectTransform.anchoredPosition = m_View.ToLocal(over.World) + Vector2.up * 34f;
            }
            m_Window.SetVerticesDirty();
            m_Route.SetVerticesDirty();
            m_Icons.SetVerticesDirty();
        }

        /// <summary>Writes a place's name under its symbol if the room is free.</summary>
        bool Name(Text label, MapPlace place)
        {
            Vector2 at = m_View.ToLocal(place.World) + Vector2.down * 30f;
            if (!m_View.Contains(at, 0f)) return false;
            float width = place.Name.Length * 8.5f;
            var room = new Rect(at.x - width * 0.5f, at.y - 9f, width, 20f);
            foreach (Rect taken in m_Taken) if (taken.Overlaps(room)) return false;
            m_Taken.Add(room);
            label.enabled = true;
            if (label.text != place.Name) label.text = place.Name;
            label.rectTransform.anchoredPosition = at;
            label.rectTransform.localRotation = Quaternion.identity;
            label.color = Color.white;
            return true;
        }

        /// <summary>Writes a street's name along the street, or the name of a building on it.</summary>
        bool Name(Text label, MapLabel name)
        {
            Vector2 at = m_View.ToLocal(name.World);
            if (!m_View.Contains(at, 0f)) return false;
            float width = name.Text.Length * 8.5f, turn = name.Street ? 90f - name.Yaw : 0f; // yaw runs from north, letters from east
            turn = Mathf.Repeat(turn + 90f, 180f) - 90f;                                       // never upside down
            float c = Mathf.Abs(Mathf.Cos(turn * Mathf.Deg2Rad)), s = Mathf.Abs(Mathf.Sin(turn * Mathf.Deg2Rad));
            var size = new Vector2(width * c + 18f * s, width * s + 18f * c);
            var room = new Rect(at - size * 0.5f, size);
            foreach (Rect taken in m_Taken) if (taken.Overlaps(room)) return false;
            m_Taken.Add(room);
            label.enabled = true;
            if (label.text != name.Text) label.text = name.Text;
            label.rectTransform.anchoredPosition = at;
            label.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
            label.color = name.Street ? new Color(1f, 0.95f, 0.8f) : new Color(0.85f, 0.88f, 0.9f);
            return true;
        }
    }
}
