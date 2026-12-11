using Game.Combat;
using Game.Core;
using Game.Player;
using Game.Story;
using UnityEngine;

namespace Game.Interaction
{
    /// <summary>
    /// A weapon or ammo box lying in the world. Interact to take it. Optional story conditions and flags let a
    /// pickup drive the story (e.g. the security room pistol).
    /// </summary>
    public class WeaponPickup : MonoBehaviour, IInteractable
    {
        [Tooltip("Weapon to give. Empty for an ammo box.")]
        [SerializeField] WeaponDefinition m_Weapon;
        [SerializeField] string m_AmmoId = "";
        [SerializeField, Min(0)] int m_Ammo;
        [SerializeField] string[] m_RequiredFlags = new string[0];
        [SerializeField] string[] m_SetFlags = new string[0];

        public WeaponDefinition Weapon => m_Weapon;

        public string Prompt => m_Weapon != null ? "Take " + m_Weapon.DisplayName.ToLowerInvariant() : $"Take ammo ({m_Ammo})";
        public float HoldSeconds => 0f;

        public void Configure(WeaponDefinition weapon, string ammoId, int ammo, string[] requiredFlags = null, string[] setFlags = null)
        {
            m_Weapon = weapon;
            m_AmmoId = ammoId ?? "";
            m_Ammo = ammo;
            m_RequiredFlags = requiredFlags ?? new string[0];
            m_SetFlags = setFlags ?? new string[0];
        }

        string TakenFlag => StoryFlags.Taken("pickup:" + gameObject.name);

        void Start()
        {
            if (Services.Get<StoryState>()?.Has(TakenFlag) == true) Destroy(gameObject);
        }

        public bool CanInteract(GameObject interactor)
        {
            if (!StoryConditions.Met(Services.Get<StoryState>(), m_RequiredFlags, null)) return false;
            var weapons = interactor != null ? interactor.GetComponent<PlayerWeapons>() : null;
            if (weapons == null) return false;
            return m_Weapon == null || !weapons.Has(m_Weapon) || m_Ammo > 0;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            var weapons = interactor.GetComponent<PlayerWeapons>();
            if (m_Weapon != null && !weapons.Give(m_Weapon) && m_Ammo <= 0) return;
            string ammoId = m_Weapon != null && string.IsNullOrEmpty(m_AmmoId) ? m_Weapon.AmmoId : m_AmmoId;
            weapons.AddAmmo(ammoId, m_Ammo);

            StoryState state = Services.Get<StoryState>();
            if (state != null)
            {
                state.Set(TakenFlag);
                foreach (string flag in m_SetFlags) state.Set(flag);
            }
            Destroy(gameObject);
        }
    }
}
