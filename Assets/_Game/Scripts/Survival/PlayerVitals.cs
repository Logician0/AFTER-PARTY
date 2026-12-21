using Game.Combat;
using Game.Core;
using Game.Player;
using Game.World;
using UnityEngine;

namespace Game.Survival
{
    /// <summary>
    /// The player's hunger and thirst: they run down over time, slow stamina recovery when low, hurt when empty, and let
    /// wounds heal when both are well filled. Stands still while the game is paused and while the player is dead.
    /// </summary>
    [DefaultExecutionOrder(60)] // after ColdClimate, which sets Chill too
    public class PlayerVitals : MonoBehaviour
    {
        const float k_WarnAgainAbove = 15f;

        readonly Vitals m_Vitals = new Vitals();
        Health m_Health;
        FirstPersonController m_Controller;
        ColdClimate m_Climate;
        float m_Hurt, m_HurtTimer, m_SinceHit = 99f;
        bool m_WarnedFood, m_WarnedWater;

        /// <summary>Numbers in use; tests may give their own.</summary>
        public SurvivalTuning Tuning { get; set; }
        public float Food => m_Vitals.Food;
        public float Water => m_Vitals.Water;

        void Awake()
        {
            if (Tuning == null) Tuning = SurvivalData.Tuning;
            m_Health = GetComponent<Health>();
            m_Controller = GetComponent<FirstPersonController>();
        }

        void Start() => m_Climate = FindAnyObjectByType<ColdClimate>();

        void OnEnable()
        {
            GameEvents.PlayerRespawned += OnRespawned;
            if (m_Health != null) m_Health.Damaged += OnDamaged;
        }

        void OnDisable()
        {
            GameEvents.PlayerRespawned -= OnRespawned;
            if (m_Health != null) m_Health.Damaged -= OnDamaged;
        }

        void OnDamaged(DamageInfo damage) => m_SinceHit = 0f;

        void OnRespawned()
        {
            m_Vitals.Lift(Tuning.RespawnLevel);
            m_Hurt = m_HurtTimer = 0f;
        }

        public void Restore(float food, float water) => m_Vitals.Set(food, water);

        /// <summary>Whether eating or drinking this would do any good now.</summary>
        public bool Wants(float food, float water) =>
            Tuning.Enabled && ((food > 0f && Food < Vitals.k_Max - 0.5f) || (water > 0f && Water < Vitals.k_Max - 0.5f));

        public void Consume(float food, float water) => m_Vitals.Add(food, water);

        void Update() => Tick(Time.deltaTime);

        /// <summary>Lets time pass. Public for tests.</summary>
        public void Tick(float seconds)
        {
            if (seconds <= 0f || (m_Health != null && m_Health.IsDead)) return;
            bool sprinting = m_Controller != null && m_Controller.LastInput.Sprint && m_Controller.PlanarVelocity.sqrMagnitude > 16f;
            m_Hurt += m_Vitals.Step(Tuning, seconds, sprinting);
            m_SinceHit += seconds;
            if (m_Controller != null)
                m_Controller.Chill = Mathf.Max(m_Climate != null ? m_Climate.Chill : 0f, m_Vitals.IsLow(Tuning) ? Tuning.LowStaminaSlowdown : 0f);
            Warn(ref m_WarnedFood, Food, "You are hungry. Find something to eat.");
            Warn(ref m_WarnedWater, Water, "You are thirsty. Find something to drink.");
            if (m_Health == null) return;

            if (m_Vitals.CanHeal(Tuning) && m_SinceHit > Tuning.HealDelay) m_Health.Heal(Tuning.HealPerSecond * seconds);
            m_HurtTimer += seconds;
            if (m_HurtTimer < Tuning.HurtEvery) return;
            m_HurtTimer = 0f;
            float hurt = m_Hurt;
            m_Hurt = 0f;
            if (hurt > 0f) m_Health.TakeDamage(new DamageInfo(hurt, null, transform.position, Vector3.zero));
        }

        void Warn(ref bool warned, float level, string text)
        {
            if (!warned && Tuning.Enabled && level < Tuning.LowLevel)
            {
                warned = true;
                GameEvents.RaiseNotice(text);
            }
            else if (level > Tuning.LowLevel + k_WarnAgainAbove) warned = false;
        }
    }
}
