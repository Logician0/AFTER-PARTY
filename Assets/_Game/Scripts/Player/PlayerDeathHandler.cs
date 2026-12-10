using System.Collections;
using Game.Combat;
using Game.Core;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Placeholder death flow: lock input, show "You died", respawn at the spawn point with full health.
    /// The corpse backpack and bed respawn (Bible 10.6) come with the survival phase.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(FirstPersonController))]
    public class PlayerDeathHandler : MonoBehaviour
    {
        [SerializeField] float m_RespawnDelay = 3f;

        Health m_Health;
        FirstPersonController m_Controller;
        Vector3 m_SpawnPosition;
        Quaternion m_SpawnRotation;

        void Awake()
        {
            m_Health = GetComponent<Health>();
            m_Controller = GetComponent<FirstPersonController>();
            m_SpawnPosition = transform.position;
            m_SpawnRotation = transform.rotation;
        }

        void OnEnable() => m_Health.Died += OnDied;
        void OnDisable() => m_Health.Died -= OnDied;

        void OnDied(DamageInfo damage)
        {
            m_Controller.InputLocked = true;
            GameEvents.RaisePlayerDied();
            StartCoroutine(Respawn());
        }

        IEnumerator Respawn()
        {
            yield return new WaitForSeconds(m_RespawnDelay);
            var cc = GetComponent<CharacterController>();
            cc.enabled = false;
            transform.SetPositionAndRotation(m_SpawnPosition, m_SpawnRotation);
            cc.enabled = true;
            m_Health.ResetFull();
            m_Controller.InputLocked = false;
            GameEvents.RaisePlayerRespawned();
        }
    }
}
