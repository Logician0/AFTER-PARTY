using System.Text;
using Game.Core;
using Game.Inventory;
using Game.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Parts checklist under the objective while a repair mission is active: fitted, carried, missing.</summary>
    public class RepairChecklistHud : MonoBehaviour
    {
        [SerializeField] VehicleRepair m_Vehicle;
        [SerializeField] PlayerItems m_Items;

        GameObject m_Root;
        Text m_Text;
        bool m_Hidden;

        public string Text => m_Text != null ? m_Text.text : "";

        public void Configure(VehicleRepair vehicle, PlayerItems items)
        {
            m_Vehicle = vehicle;
            m_Items = items;
        }

        void Awake()
        {
            m_Root = UiFactory.CreateCanvas("Repair Checklist", 11);
            m_Text = UiFactory.CreateText(m_Root.transform, "Checklist", 18, TextAnchor.UpperLeft);
            RectTransform rect = m_Text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(32f, -120f);
            rect.sizeDelta = new Vector2(520f, 400f);
        }

        void OnEnable()
        {
            GameEvents.CutsceneStarted += Hide;
            GameEvents.CutsceneFinished += Show;
        }

        void OnDisable()
        {
            GameEvents.CutsceneStarted -= Hide;
            GameEvents.CutsceneFinished -= Show;
        }

        void Hide(string id) => m_Hidden = true;
        void Show(string id) => m_Hidden = false;

        void OnDestroy()
        {
            if (m_Root != null) Destroy(m_Root);
        }

        void Update()
        {
            bool active = !m_Hidden && m_Vehicle != null && m_Vehicle.IsActive;
            m_Root.SetActive(active);
            if (active) m_Text.text = Build(m_Vehicle, m_Items != null ? m_Items.Bag : null);
        }

        /// <summary>Checklist text. Public for tests.</summary>
        public static string Build(VehicleRepair vehicle, ItemBag bag)
        {
            RepairProgress progress = vehicle.Progress;
            var sb = new StringBuilder();
            sb.Append($"{vehicle.Job.VehicleName} parts  {progress.Collected(bag)} / {progress.Required}\n");
            foreach (RepairPart part in vehicle.Job.Parts)
            {
                string mark = progress.IsFitted(part.Id) ? "[fitted]" : bag != null && bag.Has(part.Id) ? "[found]" : "[  ]";
                sb.Append($"{mark}  {part.DisplayName}");
                if (!progress.IsFitted(part.Id) && !string.IsNullOrEmpty(part.LocationHint)) sb.Append($"   ({part.LocationHint})");
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
