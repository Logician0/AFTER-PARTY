using Game.Combat;
using Game.Core;
using Game.Interaction;
using Game.Save;
using UnityEngine;

namespace Game.Story
{
    /// <summary>A bed in a safe house: resting restores health and saves the game.</summary>
    public class SafehouseBed : MonoBehaviour, IInteractable
    {
        [SerializeField] string m_RequiredFlag = "";

        public string Prompt => "Rest and save";
        public float HoldSeconds => 1f;

        public void Configure(string requiredFlag) => m_RequiredFlag = requiredFlag;

        public bool CanInteract(GameObject interactor) =>
            string.IsNullOrEmpty(m_RequiredFlag) || Services.Get<StoryState>()?.Has(m_RequiredFlag) == true;

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            if (interactor != null && interactor.TryGetComponent(out Health health)) health.ResetFull();
            Services.Get<SaveManager>()?.Save();
            GameEvents.RaiseNotice("Rested. Game saved");
        }
    }
}
