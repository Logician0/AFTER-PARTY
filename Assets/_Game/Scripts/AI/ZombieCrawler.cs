using Game.Characters;
using UnityEngine;

namespace Game.AI
{
    /// <summary>A zombie that drags itself along on its arms: lying collider, crawl animations, body along the slope.</summary>
    [DefaultExecutionOrder(-10)] // its animations must be there before the brain sets their parameters
    public sealed class ZombieCrawler : MonoBehaviour
    {
        const float k_BodyLength = 1.9f, k_BodyRadius = 0.24f, k_BodyBehind = 0.4f;
        const float k_TiltSpeed = 90f;

        Transform m_Body;
        Vector3 m_Checked = Vector3.positiveInfinity;
        Vector3 m_Ground = Vector3.up;

        void Awake()
        {
            if (!TryGetComponent(out CapsuleCollider body)) return;
            body.direction = 2;
            body.radius = k_BodyRadius;
            body.height = k_BodyLength;
            body.center = new Vector3(0f, k_BodyRadius + 0.02f, -k_BodyBehind);
        }

        void Start()
        {
            var visual = GetComponentInChildren<CharacterVisual>();
            if (visual == null || visual.Animator == null) return;
            visual.Animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("AC_Crawler");
            m_Body = visual.transform;
        }

        void LateUpdate()
        {
            if (m_Body == null) return;
            if ((transform.position - m_Checked).sqrMagnitude > 0.04f)
            {
                m_Checked = transform.position;
                m_Ground = Slope();
            }
            Quaternion lying = Quaternion.FromToRotation(Vector3.up, m_Ground) * transform.rotation;
            m_Body.rotation = Quaternion.RotateTowards(m_Body.rotation, lying, k_TiltSpeed * Time.deltaTime);
        }

        /// <summary>The lie of the ground between the hands and the feet.</summary>
        Vector3 Slope()
        {
            Vector3 hands = transform.position + transform.forward * 0.4f, feet = transform.position - transform.forward * 1.2f;
            if (!Ground(ref hands) || !Ground(ref feet) || Mathf.Abs(hands.y - feet.y) > 1.2f) return Vector3.up;
            return Vector3.Cross(hands - feet, transform.right).normalized;
        }

        bool Ground(ref Vector3 at)
        {
            if (!Physics.Raycast(at + Vector3.up, Vector3.down, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore)
                || hit.transform.IsChildOf(transform)) return false;
            at.y = hit.point.y;
            return true;
        }
    }
}
