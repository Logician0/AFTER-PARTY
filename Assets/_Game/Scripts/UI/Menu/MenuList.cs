using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>A column of large buttons for mouse, keyboard and gamepad, used by the main menu and the pause screen.</summary>
    public sealed class MenuList
    {
        const float k_Row = 84f, k_Gap = 12f;
        static readonly Color k_Plain = new Color(0.05f, 0.05f, 0.08f, 0.72f), k_Chosen = new Color(0.93f, 0.42f, 0.2f, 0.95f);

        readonly List<(Image back, Action act)> m_Rows = new List<(Image, Action)>();
        readonly RectTransform m_Parent;
        readonly float m_Width;
        Vector2 m_LastPointer = Vector2.one * -1f;

        public int Count => m_Rows.Count;
        public int Selected { get; private set; }

        /// <summary>Rows go down from the top left corner of a parent.</summary>
        public MenuList(RectTransform parent, float width) => (m_Parent, m_Width) = (parent, width);

        public void Clear()
        {
            foreach ((Image back, Action _) in m_Rows) UnityEngine.Object.Destroy(back.gameObject);
            m_Rows.Clear();
            Selected = 0;
        }

        /// <summary>Adds a button; the note is a smaller second line.</summary>
        public void Add(string title, string note, Action act)
        {
            Image back = UiFactory.CreateImage(m_Parent, title, k_Plain, new Vector2(m_Width, k_Row), new Vector2(0f, 1f), Vector2.zero);
            back.rectTransform.pivot = new Vector2(0f, 1f);
            back.rectTransform.anchoredPosition = new Vector2(0f, -m_Rows.Count * (k_Row + k_Gap));
            Line(back.transform, title, 30, FontStyle.Bold, string.IsNullOrEmpty(note) ? 0f : 13f, Color.white);
            if (!string.IsNullOrEmpty(note)) Line(back.transform, note, 19, FontStyle.Normal, -19f, new Color(1f, 1f, 1f, 0.8f));
            m_Rows.Add((back, act));
            Paint();
        }

        static void Line(Transform parent, string text, int size, FontStyle style, float y, Color colour)
        {
            Text line = UiFactory.CreateText(parent, "Text", size, TextAnchor.MiddleLeft);
            UiFactory.Stretch(line.rectTransform);
            line.rectTransform.offsetMin = new Vector2(24f, y);
            line.rectTransform.offsetMax = new Vector2(-12f, y);
            line.fontStyle = style;
            line.color = colour;
            line.text = text;
        }

        public void Select(int index)
        {
            if (m_Rows.Count == 0) return;
            Selected = (index + m_Rows.Count) % m_Rows.Count;
            Paint();
        }

        /// <summary>Does what the chosen button is for.</summary>
        public void Press()
        {
            if (Selected < m_Rows.Count) m_Rows[Selected].act?.Invoke();
        }

        void Paint()
        {
            for (int i = 0; i < m_Rows.Count; i++) m_Rows[i].back.color = i == Selected ? k_Chosen : k_Plain;
        }

        /// <summary>Reads the devices; call once a frame while the list shows.</summary>
        public void Tick()
        {
            Keyboard keys = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if ((keys != null && (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame)) || (pad != null && pad.dpad.down.wasPressedThisFrame)) Select(Selected + 1);
            if ((keys != null && (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame)) || (pad != null && pad.dpad.up.wasPressedThisFrame)) Select(Selected - 1);
            if ((keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)) || (pad != null && pad.buttonSouth.wasPressedThisFrame))
            {
                Press();
                return;
            }
            if (Mouse.current is not { } mouse) return;
            Vector2 pointer = mouse.position.ReadValue();
            bool moved = pointer != m_LastPointer, click = mouse.leftButton.wasPressedThisFrame;
            m_LastPointer = pointer;
            if (!moved && !click) return;
            for (int i = 0; i < m_Rows.Count; i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(m_Rows[i].back.rectTransform, pointer)) continue;
                if (i != Selected) Select(i);
                if (click) Press();
                return;
            }
        }
    }
}
