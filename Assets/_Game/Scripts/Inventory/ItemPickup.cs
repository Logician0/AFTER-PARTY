using Game.Core;
using Game.Interaction;
using Game.Story;
using UnityEngine;

namespace Game.Inventory
{
    /// <summary>
    /// An item lying in the world. Interact to put it in the player's bag. Optional story conditions gate it
    /// (a locked cage, a puzzle); taking it sets "taken:{item}" plus any extra flags, so a reload never spawns
    /// it twice.
    /// </summary>
    public class ItemPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] string m_ItemId = "";
        [SerializeField] string m_DisplayName = "";
        [SerializeField, Min(1)] int m_Amount = 1;
        [SerializeField] string[] m_RequiredFlags = new string[0];
        [SerializeField] string[] m_SetFlags = new string[0];
        [Tooltip("Prompt while the conditions are not met, e.g. 'Locked'. Empty hides the prompt.")]
        [SerializeField] string m_LockedPrompt = "";

        public string ItemId => m_ItemId;
        public string Prompt => Unlocked ? "Take " + m_DisplayName.ToLowerInvariant() : m_LockedPrompt;
        public float HoldSeconds => 0f;
        bool Unlocked => StoryConditions.Met(Services.Get<StoryState>(), m_RequiredFlags, null);

        public void Configure(string itemId, string displayName, int amount = 1, string[] requiredFlags = null,
            string[] setFlags = null, string lockedPrompt = "")
        {
            m_ItemId = itemId;
            m_DisplayName = displayName;
            m_Amount = amount;
            m_RequiredFlags = requiredFlags ?? new string[0];
            m_SetFlags = setFlags ?? new string[0];
            m_LockedPrompt = lockedPrompt ?? "";
        }

        void Start()
        {
            if (Services.Get<StoryState>()?.Has(StoryFlags.Taken(m_ItemId)) == true) Destroy(gameObject);
        }

        public bool CanInteract(GameObject interactor) =>
            interactor != null && interactor.GetComponent<PlayerItems>() != null && (Unlocked || m_LockedPrompt.Length > 0);

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor) || !Unlocked) return;
            if (!interactor.GetComponent<PlayerItems>().Bag.TryAdd(m_ItemId, m_Amount))
            {
                GameEvents.RaiseNotice("Your bag is full");
                return;
            }
            StoryState state = Services.Get<StoryState>();
            if (state != null)
            {
                state.Set(StoryFlags.Taken(m_ItemId));
                foreach (string flag in m_SetFlags) state.Set(flag);
            }
            Destroy(gameObject);
        }
    }
}
