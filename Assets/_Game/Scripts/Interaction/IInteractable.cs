using UnityEngine;

namespace Game.Interaction
{
    /// <summary>Anything the player can look at and use with the interact key (Bible 9.7).</summary>
    public interface IInteractable
    {
        /// <summary>Short action text shown as "E: {Prompt}".</summary>
        string Prompt { get; }

        /// <summary>Seconds the key must be held. 0 means a single press.</summary>
        float HoldSeconds { get; }

        bool CanInteract(GameObject interactor);

        void Interact(GameObject interactor);
    }
}
