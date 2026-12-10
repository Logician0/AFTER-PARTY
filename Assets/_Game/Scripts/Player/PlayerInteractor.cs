using Game.Core;
using Game.Interaction;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Looks along the camera for an IInteractable within range (Bible 9.7: 2.5 m), publishes the prompt,
    /// and uses it on press or after a hold.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] float m_Range = 2.5f;
        [SerializeField] LayerMask m_Mask = ~0;

        FirstPersonController m_Controller;
        IInteractable m_Current;
        string m_ShownPrompt;
        float m_HoldTimer;

        public IInteractable Current => m_Current;

        /// <summary>0..1 progress of a hold interaction, for the HUD.</summary>
        public float HoldProgress { get; private set; }

        void Awake() => m_Controller = GetComponent<FirstPersonController>();

        void OnDisable() => ShowPrompt(null);

        void Update()
        {
            if (m_Controller.InputLocked)
            {
                m_Current = null;
                ShowPrompt(null);
                return;
            }

            m_Current = FindTarget();
            ShowPrompt(m_Current != null ? $"E: {m_Current.Prompt}" : null);
            HandleInput(m_Controller.LastInput, Time.deltaTime);
        }

        /// <summary>Applies interact input to the current target. Public for tests.</summary>
        public void HandleInput(PlayerInputFrame input, float deltaTime)
        {
            if (m_Current == null || !input.InteractHeld)
            {
                m_HoldTimer = 0f;
                HoldProgress = 0f;
                return;
            }

            if (m_Current.HoldSeconds <= 0f)
            {
                if (input.InteractPressed) m_Current.Interact(gameObject);
                return;
            }

            m_HoldTimer += deltaTime;
            HoldProgress = Mathf.Clamp01(m_HoldTimer / m_Current.HoldSeconds);
            if (m_HoldTimer >= m_Current.HoldSeconds)
            {
                m_Current.Interact(gameObject);
                m_HoldTimer = float.NegativeInfinity; // require release before repeating
            }
        }

        IInteractable FindTarget()
        {
            Transform eye = m_Controller.CameraPivot != null ? m_Controller.CameraPivot : transform;
            if (!Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, m_Range, m_Mask, QueryTriggerInteraction.Collide))
                return null;

            IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
            return interactable != null && interactable.CanInteract(gameObject) ? interactable : null;
        }

        void ShowPrompt(string text)
        {
            if (text == m_ShownPrompt) return;
            m_ShownPrompt = text;
            GameEvents.RaiseInteractionPromptChanged(text);
        }
    }
}
