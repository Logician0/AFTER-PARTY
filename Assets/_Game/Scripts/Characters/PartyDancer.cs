using UnityEngine;

namespace Game.Characters
{
    /// <summary>Makes a living party guest dance (sets the body animator's Dancing flag once the visual exists).</summary>
    public class PartyDancer : MonoBehaviour
    {
        static readonly int k_Dancing = Animator.StringToHash("Dancing");

        void Start()
        {
            CharacterVisual visual = GetComponentInChildren<CharacterVisual>();
            if (visual != null && visual.Animator != null) visual.Animator.SetBool(k_Dancing, true);
        }
    }
}
