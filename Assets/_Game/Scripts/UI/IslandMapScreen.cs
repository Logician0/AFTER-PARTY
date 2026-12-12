using System;
using System.Collections.Generic;
using Game.Core;
using Game.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>A named pin on the island map.</summary>
    [Serializable]
    public struct MapPin
    {
        public string Label;
        public Vector2 World; // world x, z
    }

    /// <summary>
    /// Full screen island map on M (gamepad Select): the generated top down map with district tints, location
    /// pins and the player's position and heading. Pauses nothing; movement input is locked while it is open.
    /// </summary>
    public class IslandMapScreen : MonoBehaviour
    {
        [SerializeField] Texture2D m_Map;
        [SerializeField] Vector2 m_WorldSize = new Vector2(4500f, 3000f);
        [SerializeField] FirstPersonController m_Player;
        [SerializeField] List<MapPin> m_Pins = new List<MapPin>();

        GameObject m_Root;
        RectTransform m_Image;
        RectTransform m_Marker;
        RectTransform m_Goal;

        public bool IsOpen => m_Root != null && m_Root.activeSelf;

        public void Configure(Texture2D map, Vector2 worldSize, FirstPersonController player, IEnumerable<MapPin> pins)
        {
            m_Map = map;
            m_WorldSize = worldSize;
            m_Player = player;
            m_Pins = new List<MapPin>(pins);
        }

        void Start()
        {
            m_Root = UiFactory.CreateCanvas("Island Map", 50);
            UiFactory.CreateFullscreenImage(m_Root.transform, "Dim", new Color(0f, 0f, 0f, 0.85f));
            var go = new GameObject("Map", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(m_Root.transform, false);
            var raw = go.GetComponent<RawImage>();
            raw.texture = m_Map;
            m_Image = raw.rectTransform;
            m_Image.anchorMin = m_Image.anchorMax = new Vector2(0.5f, 0.5f);
            float aspect = m_WorldSize.x / m_WorldSize.y;
            m_Image.sizeDelta = new Vector2(1500f, 1500f / aspect);

            foreach (MapPin pin in m_Pins)
            {
                Image dot = UiFactory.CreateImage(m_Image, "Pin " + pin.Label, new Color(1f, 0.85f, 0.2f), new Vector2(10f, 10f), Vector2.zero, Vector2.zero);
                Place(dot.rectTransform, pin.World);
                Text label = UiFactory.CreateText(dot.transform, "Label", 15, TextAnchor.MiddleLeft);
                label.rectTransform.sizeDelta = new Vector2(260f, 24f);
                label.rectTransform.anchoredPosition = new Vector2(136f, 0f);
                label.text = pin.Label;
            }
            m_Goal = UiFactory.CreateImage(m_Image, "Objective", new Color(0.2f, 0.9f, 1f), new Vector2(18f, 18f), Vector2.zero, Vector2.zero).rectTransform;
            m_Goal.localRotation = Quaternion.Euler(0f, 0f, 45f);
            m_Marker = UiFactory.CreateImage(m_Image, "Player", new Color(1f, 0.2f, 0.2f), new Vector2(16f, 22f), Vector2.zero, Vector2.zero).rectTransform;
            Text hint = UiFactory.CreateText(m_Root.transform, "Hint", 18, TextAnchor.LowerCenter);
            UiFactory.Stretch(hint.rectTransform);
            hint.rectTransform.offsetMin = new Vector2(0f, 20f);
            hint.text = "M: close map";
            m_Root.SetActive(false);
        }

        void OnDestroy()
        {
            if (m_Root != null) Destroy(m_Root);
        }

        void Place(RectTransform rect, Vector2 world)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.anchoredPosition = new Vector2(world.x / m_WorldSize.x * m_Image.sizeDelta.x, world.y / m_WorldSize.y * m_Image.sizeDelta.y);
        }

        /// <summary>Opens or closes the map.</summary>
        public void Toggle()
        {
            if (m_Root == null) return;
            bool open = !m_Root.activeSelf;
            m_Root.SetActive(open);
            if (m_Player != null && m_Player.enabled) m_Player.InputLocked = open;
        }

        void Update()
        {
            bool pressed = (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame) ||
                           (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame);
            if (pressed) Toggle();
            if (!IsOpen || m_Player == null) return;
            Transform t = Game.Vehicles.DrivableVehicle.Driven != null ? Game.Vehicles.DrivableVehicle.Driven.transform : m_Player.transform;
            Place(m_Marker, new Vector2(t.position.x, t.position.z));
            m_Marker.localRotation = Quaternion.Euler(0f, 0f, -t.eulerAngles.y);
            Game.Story.ObjectiveStep step = Services.Get<Game.Story.ObjectiveTracker>()?.CurrentStep;
            m_Goal.gameObject.SetActive(step != null && step.HasTarget);
            if (step != null && step.HasTarget) Place(m_Goal, new Vector2(step.Target.x, step.Target.z));
        }
    }
}
