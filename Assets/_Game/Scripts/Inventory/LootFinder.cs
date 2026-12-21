using Game.Interaction;
using Game.Player;
using Game.Survival;
using UnityEngine;

namespace Game.Inventory
{
    /// <summary>
    /// Makes furniture searchable when the player looks at it. The island has hundreds of thousands of pieces in streamed
    /// rooms; only the one in view gets a LootContainer, and nothing in the rooms had to be authored for it.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class LootFinder : MonoBehaviour
    {
        const float k_Range = 2.5f, k_Every = 0.1f; // the reach of PlayerInteractor

        FirstPersonController m_Controller;
        PlayerInteractor m_Interactor;
        float m_Next;

        void Awake()
        {
            m_Controller = GetComponent<FirstPersonController>();
            m_Interactor = GetComponent<PlayerInteractor>();
        }

        void Update()
        {
            if (Time.time < m_Next || m_Controller.InputLocked || (m_Interactor != null && m_Interactor.Current != null)) return;
            m_Next = Time.time + k_Every;
            Transform eye = m_Controller.CameraPivot != null ? m_Controller.CameraPivot : transform;
            if (Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, k_Range, ~0, QueryTriggerInteraction.Collide)) Offer(hit.collider);
        }

        /// <summary>Makes a piece searchable if it is one. Returns its container, or null.</summary>
        public static LootContainer Offer(Collider collider)
        {
            if (collider.GetComponentInParent<IInteractable>() is { } already) return already as LootContainer;
            LootTables loot = SurvivalData.Loot;
            PropUse use = loot.UseOf(collider.transform, out Transform piece);
            LootTable table = use != null ? loot.Table(use.Loot) : null;
            if (table == null) return null;
            var container = piece.gameObject.AddComponent<LootContainer>();
            container.Configure(use, table, piece.position);
            return container;
        }
    }
}
