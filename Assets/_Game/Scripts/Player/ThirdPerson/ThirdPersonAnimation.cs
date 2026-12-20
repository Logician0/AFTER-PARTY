using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Feeds the protagonist's Animator from the third person controller (D-163): ground speed in metres per second
    /// (the blend tree plays each gait at the rate that keeps the feet planted), crouch and grounded (a jump or fall shows as not grounded).
    /// </summary>
    [DefaultExecutionOrder(-40)] // after the controller has moved, before the Animator evaluates
    public class ThirdPersonAnimation : MonoBehaviour
    {
        static readonly int k_Speed = Animator.StringToHash("Speed");
        static readonly int k_Crouch = Animator.StringToHash("Crouch");
        static readonly int k_Grounded = Animator.StringToHash("Grounded");

        [SerializeField] ThirdPersonController m_Controller;
        [SerializeField] Animator m_Animator;
        [SerializeField] Game.Characters.FeetOnGround m_Feet;

        public void Configure(ThirdPersonController controller, Animator animator, Game.Characters.FeetOnGround feet)
        {
            m_Feet = feet;
            m_Controller = controller;
            m_Animator = animator;
        }

        void Update()
        {
            if (m_Controller == null || m_Animator == null) return;
            m_Animator.SetFloat(k_Speed, m_Controller.Speed, 0.08f, Time.deltaTime);
            m_Animator.SetBool(k_Crouch, m_Controller.IsCrouching);
            m_Animator.SetBool(k_Grounded, m_Controller.IsGrounded);
            if (m_Feet != null) m_Feet.enabled = m_Controller.IsGrounded; // in the air the legs tuck up freely
        }
    }
}
