using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// The player's weapons (Milestone 3): fists plus up to three picked up weapons, ammo reserves by ammo id,
    /// melee sweeps and hitscan firearms with magazines and reload. Keys 1 to 4 or the scroll wheel switch.
    /// Inventory, durability and attachments come with Phases 5 and 9.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerWeapons : MonoBehaviour
    {
        public const int k_MaxSlots = 4;

        [SerializeField] WeaponDefinition m_Fists;
        [SerializeField] int m_Seed = 1234;

        readonly List<WeaponDefinition> m_Weapons = new List<WeaponDefinition>();
        readonly Dictionary<WeaponDefinition, int> m_Magazines = new Dictionary<WeaponDefinition, int>();
        readonly Dictionary<string, int> m_Reserve = new Dictionary<string, int>();

        FirstPersonController m_Controller;
        System.Random m_Random;
        float m_CooldownTimer;
        float m_ReloadTimer;

        /// <summary>Raised when the held weapon changes.</summary>
        public event Action<WeaponDefinition> Equipped;
        /// <summary>Raised on every attack, hit or miss (view model animation, audio).</summary>
        public event Action<WeaponDefinition> Attacked;
        /// <summary>Raised when an attack damages something; bool is headshot.</summary>
        public event Action<bool> HitConfirmed;
        /// <summary>Raised when a reload starts, with its duration.</summary>
        public event Action<float> ReloadStarted;
        /// <summary>Raised when magazine or reserve ammo changes.</summary>
        public event Action AmmoChanged;

        public WeaponDefinition Current => m_Weapons.Count > 0 ? m_Weapons[CurrentIndex] : null;
        public int CurrentIndex { get; private set; }
        public int Count => m_Weapons.Count;
        public bool IsReloading => m_ReloadTimer > 0f;
        public int Magazine => Current != null && m_Magazines.TryGetValue(Current, out int rounds) ? rounds : 0;
        public int Reserve(string ammoId) => !string.IsNullOrEmpty(ammoId) && m_Reserve.TryGetValue(ammoId, out int n) ? n : 0;
        public bool Has(WeaponDefinition weapon) => m_Weapons.Contains(weapon);
        /// <summary>Weapons held, fists first (saving).</summary>
        public IReadOnlyList<WeaponDefinition> Owned => m_Weapons;
        /// <summary>Reserve ammo by ammo id (saving).</summary>
        public IReadOnlyDictionary<string, int> Reserves => m_Reserve;

        public void Configure(WeaponDefinition fists) => m_Fists = fists;

        void Awake()
        {
            m_Controller = GetComponent<FirstPersonController>();
            m_Random = new System.Random(m_Seed);
            if (m_Fists == null) m_Fists = WeaponDefinition.CreateFists();
            m_Weapons.Add(m_Fists);
        }

        void Start() => Equipped?.Invoke(Current);

        void Update()
        {
            float dt = Time.deltaTime;
            m_CooldownTimer -= dt;
            if (m_ReloadTimer > 0f)
            {
                m_ReloadTimer -= dt;
                if (m_ReloadTimer <= 0f) FinishReload();
            }

            if (m_Controller.InputLocked) return;
            PlayerInputFrame input = m_Controller.LastInput;
            if (input.WeaponSlot > 0) Equip(input.WeaponSlot - 1);
            else if (input.WeaponCycle != 0 && m_Weapons.Count > 1)
                Equip((CurrentIndex + input.WeaponCycle + m_Weapons.Count) % m_Weapons.Count);
            if (input.ReloadPressed) TryReload();
            if (input.AttackPressed) TryAttack();
        }

        /// <summary>Adds a weapon (with a loaded magazine) and holds it. Returns false if already owned or full.</summary>
        public bool Give(WeaponDefinition weapon, bool equip = true)
        {
            if (weapon == null || m_Weapons.Contains(weapon) || m_Weapons.Count >= k_MaxSlots) return false;
            m_Weapons.Add(weapon);
            if (weapon.UsesAmmo) m_Magazines[weapon] = weapon.MagazineSize;
            if (equip) Equip(m_Weapons.Count - 1);
            AmmoChanged?.Invoke();
            return true;
        }

        public void AddAmmo(string ammoId, int rounds)
        {
            if (string.IsNullOrEmpty(ammoId) || rounds <= 0) return;
            m_Reserve[ammoId] = Reserve(ammoId) + rounds;
            AmmoChanged?.Invoke();
        }

        /// <summary>Switches to a slot. Cancels a reload in progress.</summary>
        public void Equip(int index)
        {
            if (index < 0 || index >= m_Weapons.Count || index == CurrentIndex) return;
            CurrentIndex = index;
            m_ReloadTimer = 0f;
            m_CooldownTimer = Mathf.Max(m_CooldownTimer, 0.25f);
            Equipped?.Invoke(Current);
            AmmoChanged?.Invoke();
        }

        /// <summary>Starts a reload if the magazine is not full and reserve ammo exists.</summary>
        public bool TryReload()
        {
            WeaponDefinition weapon = Current;
            if (weapon == null || !weapon.UsesAmmo || IsReloading) return false;
            if (WeaponMath.ReloadAmount(Magazine, weapon.MagazineSize, Reserve(weapon.AmmoId)) == 0) return false;
            m_ReloadTimer = weapon.ReloadSeconds;
            ReloadStarted?.Invoke(weapon.ReloadSeconds);
            return true;
        }

        void FinishReload()
        {
            WeaponDefinition weapon = Current;
            int moved = WeaponMath.ReloadAmount(Magazine, weapon.MagazineSize, Reserve(weapon.AmmoId));
            m_Magazines[weapon] = Magazine + moved;
            m_Reserve[weapon.AmmoId] = Reserve(weapon.AmmoId) - moved;
            AmmoChanged?.Invoke();
        }

        /// <summary>Attacks with the held weapon if ready. Returns the damaged target, if any.</summary>
        public IDamageable TryAttack()
        {
            WeaponDefinition weapon = Current;
            if (weapon == null || m_CooldownTimer > 0f || IsReloading) return null;

            if (weapon.UsesAmmo && Magazine <= 0)
            {
                TryReload();
                return null;
            }
            if (weapon.StaminaCost > 0f && !m_Controller.TrySpendStamina(weapon.StaminaCost)) return null;

            m_CooldownTimer = weapon.Cooldown;
            Transform eye = m_Controller.CameraPivot != null ? m_Controller.CameraPivot : transform;
            IDamageable target;
            if (weapon.Kind == WeaponKind.Firearm)
            {
                if (weapon.UsesAmmo)
                {
                    m_Magazines[weapon] = Magazine - 1;
                    AmmoChanged?.Invoke();
                }
                if (weapon.NoiseRadius > 0f) GameEvents.RaiseNoise(transform.position, weapon.NoiseRadius);
                Vector3 direction = WeaponMath.Spread(eye.forward, eye.up, weapon.SpreadDegrees, m_Random);
                target = Shoot(weapon, eye.position, direction);
            }
            else
            {
                target = Sweep(weapon, eye.position, eye.forward);
            }
            Attacked?.Invoke(weapon);
            return target;
        }

        IDamageable Shoot(WeaponDefinition weapon, Vector3 origin, Vector3 direction)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin, direction, weapon.Range, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(transform)) continue;
                return Damage(weapon, hit, direction); // first thing in the way stops the bullet
            }
            return null;
        }

        IDamageable Sweep(WeaponDefinition weapon, Vector3 origin, Vector3 direction)
        {
            foreach (RaycastHit hit in Physics.SphereCastAll(origin, weapon.Radius, direction, weapon.Range, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform)) continue;
                IDamageable target = Damage(weapon, hit, direction);
                if (target != null) return target;
            }
            return null;
        }

        IDamageable Damage(WeaponDefinition weapon, RaycastHit hit, Vector3 direction)
        {
            IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
            if (target == null || target.IsDead) return null;
            // A sphere cast that starts inside a collider reports point zero; use the collider centre then.
            Vector3 point = hit.distance <= 0f ? hit.collider.bounds.center : hit.point;
            bool headshot = weapon.HeadshotMultiplier > 1f && WeaponMath.IsHeadshot(point.y, hit.collider.bounds.max.y);
            float amount = weapon.Damage * (headshot ? weapon.HeadshotMultiplier : 1f);
            target.TakeDamage(new DamageInfo(amount, gameObject, point, direction));
            HitConfirmed?.Invoke(headshot);
            return target;
        }
    }
}
