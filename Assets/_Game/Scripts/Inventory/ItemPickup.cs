using Game.Interaction;
using UnityEngine;

namespace Game.Inventory
{
    /// <summary>An item lying in the world. Interact to put it in the player's bag.</summary>
    public class ItemPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] string m_ItemId = "";
        [SerializeField] string m_DisplayName = "";
        [SerializeField, Min(1)] int m_Amount = 1;

        public string ItemId => m_ItemId;
        public string Prompt => "Take " + m_DisplayName.ToLowerInvariant();
        public float HoldSeconds => 0f;

        public void Configure(string itemId, string displayName, int amount = 1)
        {
            m_ItemId = itemId;
            m_DisplayName = displayName;
            m_Amount = amount;
        }

        public bool CanInteract(GameObject interactor) => interactor != null && interactor.GetComponent<PlayerItems>() != null;

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            interactor.GetComponent<PlayerItems>().Bag.Add(m_ItemId, m_Amount);
            Destroy(gameObject);
        }
    }
}
