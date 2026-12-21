using System.Collections.Generic;
using System.Text;
using Game.Core;
using Game.Player;
using Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.Explore
{
    /// <summary>The teleport list on T: type to search all places of the map, click or press Enter to go there.</summary>
    public class PlacesScreen : MonoBehaviour
    {
        const int k_Rows = 14;
        const float k_Row = 46f, k_Width = 760f;
        static readonly Color k_Plain = new Color(1f, 1f, 1f, 0.05f), k_Chosen = new Color(0.93f, 0.42f, 0.2f, 0.95f);

        readonly List<(Image back, RawImage icon, Text name, Text far)> m_Rows = new List<(Image, RawImage, Text, Text)>();
        readonly StringBuilder m_Search = new StringBuilder();
        ExploreMode m_Explore;
        FirstPersonController m_Player;
        MapNavigator m_Map;
        GameObject m_Root;
        Text m_Line, m_Count;
        List<MapPlace> m_Found = new List<MapPlace>();
        int m_Selected, m_First, m_OpenedFrame;
        bool m_WasLocked;
        Vector2 m_LastPointer;

        public bool IsOpen => m_Root != null && m_Root.activeSelf;

        /// <summary>The places listed now.</summary>
        public IReadOnlyList<MapPlace> Found => m_Found;

        void Awake()
        {
            m_Explore = GetComponent<ExploreMode>();
            m_Player = GetComponent<FirstPersonController>();
        }

        void OnDestroy()
        {
            Listen(false);
            if (m_Root != null) Destroy(m_Root);
        }

        /// <summary>Opens the list; the game stands still meanwhile.</summary>
        public void Open()
        {
            m_Map = Services.Get<MapNavigator>();
            if (IsOpen || m_Map == null || m_Map.Data == null) return;
            if (m_Root == null) Build();
            m_WasLocked = m_Player.InputLocked;
            m_Player.InputLocked = true;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            m_Root.SetActive(true);
            m_OpenedFrame = Time.frameCount;
            Listen(true);
            Search("");
        }

        public void Close()
        {
            if (!IsOpen) return;
            Listen(false);
            m_Root.SetActive(false);
            Time.timeScale = 1f;
            m_Player.InputLocked = m_WasLocked;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Listen(bool on)
        {
            if (Keyboard.current == null) return;
            Keyboard.current.onTextInput -= Type;
            if (on) Keyboard.current.onTextInput += Type;
        }

        void Type(char c)
        {
            if (char.IsControl(c) || c > 0xF700 || Time.frameCount <= m_OpenedFrame + 1 || m_Search.Length > 40) return; // not the T that opened it, not arrow keys
            Search(m_Search.ToString() + c);
        }

        /// <summary>Lists the places that fit a text.</summary>
        public void Search(string text)
        {
            m_Search.Clear().Append(text);
            m_Found = PlaceFinder.Find(m_Map.Data.Places, text, m_Map.Position);
            m_Selected = m_First = 0;
            Draw();
        }

        /// <summary>Goes to the place with a number in the list.</summary>
        public void Go(int index)
        {
            if (index < 0 || index >= m_Found.Count) return;
            MapPlace place = m_Found[index];
            Close();
            m_Explore.TeleportTo(place.World, place.Name);
        }

        void Update()
        {
            if (!IsOpen || Time.frameCount == m_OpenedFrame) return;
            if (Keyboard.current is { } keys)
            {
                if (keys.escapeKey.wasPressedThisFrame) { Close(); return; }
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) { Go(m_Selected); return; }
                if (keys.backspaceKey.wasPressedThisFrame && m_Search.Length > 0) Search(m_Search.ToString(0, m_Search.Length - 1));
                int step = (keys.downArrowKey.wasPressedThisFrame ? 1 : 0) - (keys.upArrowKey.wasPressedThisFrame ? 1 : 0) +
                           (keys.pageDownKey.wasPressedThisFrame ? k_Rows : 0) - (keys.pageUpKey.wasPressedThisFrame ? k_Rows : 0);
                if (step != 0) Select(m_Selected + step);
            }
            if (Mouse.current is not { } mouse) return;
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f)
            {
                m_First = Mathf.Clamp(m_First - (int)Mathf.Sign(wheel) * 2, 0, Mathf.Max(0, m_Found.Count - k_Rows));
                Draw();
            }
            Vector2 pointer = mouse.position.ReadValue();
            bool click = mouse.leftButton.wasPressedThisFrame;
            if (!click && wheel == 0f && pointer == m_LastPointer) return;
            m_LastPointer = pointer;
            for (int i = 0; i < k_Rows && m_First + i < m_Found.Count; i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(m_Rows[i].back.rectTransform, pointer)) continue;
                m_Selected = m_First + i;
                if (click) Go(m_Selected); else Draw();
                return;
            }
        }

        void Select(int index)
        {
            m_Selected = Mathf.Clamp(index, 0, Mathf.Max(0, m_Found.Count - 1));
            m_First = Mathf.Clamp(m_First, m_Selected - k_Rows + 1, m_Selected);
            m_First = Mathf.Max(0, m_First);
            Draw();
        }

        void Draw()
        {
            m_Line.text = m_Search.Length > 0 ? m_Search + "|" : "<color=#FFFFFF80>Type to search, for example hotel or beach</color>";
            m_Count.text = m_Found.Count == 0 ? "Nothing found" : m_Found.Count + " places";
            for (int i = 0; i < k_Rows; i++)
            {
                (Image back, RawImage icon, Text name, Text far) = m_Rows[i];
                int index = m_First + i;
                back.gameObject.SetActive(index < m_Found.Count);
                if (index >= m_Found.Count) continue;
                MapPlace place = m_Found[index];
                back.color = index == m_Selected ? k_Chosen : k_Plain;
                icon.uvRect = MapData.IconUv(place.Icon);
                name.text = place.Name;
                float metres = Vector2.Distance(place.World, m_Map.Position);
                far.text = metres < 1000f ? $"{metres:0} m" : $"{metres / 1000f:0.0} km";
            }
        }

        void Build()
        {
            m_Root = UiFactory.CreateCanvas("Places", 60);
            UiFactory.CreateFullscreenImage(m_Root.transform, "Dark", new Color(0f, 0f, 0f, 0.5f));
            Image panel = UiFactory.CreateImage(m_Root.transform, "Panel", new Color(0.05f, 0.06f, 0.08f, 0.94f), new Vector2(k_Width + 48f, 210f + k_Rows * k_Row), Vector2.one * 0.5f, Vector2.zero);
            Text title = Line(panel.transform, "Title", 34, TextAnchor.MiddleLeft, -18f, 44f);
            title.fontStyle = FontStyle.Bold;
            title.text = "Teleport";
            m_Count = Line(panel.transform, "Count", 20, TextAnchor.MiddleRight, -18f, 44f);
            Image box = UiFactory.CreateImage(panel.transform, "Search", new Color(1f, 1f, 1f, 0.12f), new Vector2(k_Width, 48f), new Vector2(0.5f, 1f), new Vector2(0f, -96f));
            m_Line = UiFactory.CreateText(box.transform, "Text", 24, TextAnchor.MiddleLeft);
            UiFactory.Stretch(m_Line.rectTransform);
            m_Line.rectTransform.offsetMin = new Vector2(16f, 0f);
            for (int i = 0; i < k_Rows; i++)
            {
                Image back = UiFactory.CreateImage(panel.transform, "Place", k_Plain, new Vector2(k_Width, k_Row - 4f), new Vector2(0.5f, 1f), new Vector2(0f, -156f - i * k_Row));
                var icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                icon.transform.SetParent(back.transform, false);
                icon.texture = m_Map.Data.Icons;
                icon.raycastTarget = false;
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                icon.rectTransform.sizeDelta = Vector2.one * 32f;
                icon.rectTransform.anchoredPosition = new Vector2(28f, 0f);
                Text name = UiFactory.CreateText(back.transform, "Name", 23, TextAnchor.MiddleLeft);
                UiFactory.Stretch(name.rectTransform);
                name.rectTransform.offsetMin = new Vector2(58f, 0f);
                name.rectTransform.offsetMax = new Vector2(-120f, 0f);
                Text far = UiFactory.CreateText(back.transform, "Far", 20, TextAnchor.MiddleRight);
                UiFactory.Stretch(far.rectTransform);
                far.rectTransform.offsetMax = new Vector2(-16f, 0f);
                m_Rows.Add((back, icon, name, far));
            }
            Text hint = Line(panel.transform, "Hint", 19, TextAnchor.MiddleCenter, -166f - k_Rows * k_Row + 22f, 34f);
            hint.text = "Click or Enter: go there     Scroll: more places     Esc: close";
        }

        static Text Line(Transform parent, string name, int size, TextAnchor anchor, float top, float height)
        {
            Text line = UiFactory.CreateText(parent, name, size, anchor);
            line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            line.rectTransform.pivot = new Vector2(0.5f, 1f);
            line.rectTransform.sizeDelta = new Vector2(k_Width, height);
            line.rectTransform.anchoredPosition = new Vector2(0f, top);
            return line;
        }
    }
}
