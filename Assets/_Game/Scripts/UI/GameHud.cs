using Game.Combat;
using Game.Core;
using Game.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Minimal placeholder HUD built in code: crosshair, interaction prompt, stamina bar.
    /// Replaced by the real HUD in Phase 16 (Bible 23.2).
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        [SerializeField] FirstPersonController m_Player;

        Text m_Prompt;
        Text m_Objective;
        Image m_StaminaFill;
        Image m_HealthFill;
        Image m_DamageFlash;
        Text m_Banner;
        Health m_PlayerHealth;
        PlayerWeapons m_Weapons;
        Text m_WeaponText;
        Image m_Crosshair;
        float m_HitTimer;
        GameObject m_Root;

        public void Configure(FirstPersonController player) => m_Player = player;

        void Awake()
        {
            m_Root = UiFactory.CreateCanvas("HUD", 10);
            m_Crosshair = UiFactory.CreateImage(m_Root.transform, "Crosshair", new Color(1f, 1f, 1f, 0.8f), new Vector2(4f, 4f), Vector2.one * 0.5f, Vector2.zero);

            m_WeaponText = UiFactory.CreateText(m_Root.transform, "Weapon", 24, TextAnchor.LowerRight);
            RectTransform weaponRect = m_WeaponText.rectTransform;
            weaponRect.anchorMin = weaponRect.anchorMax = weaponRect.pivot = new Vector2(1f, 0f);
            weaponRect.anchoredPosition = new Vector2(-36f, 32f);
            weaponRect.sizeDelta = new Vector2(500f, 70f);
            m_WeaponText.text = "";

            m_Prompt = UiFactory.CreateText(m_Root.transform, "Prompt", 22, TextAnchor.MiddleCenter);
            RectTransform promptRect = m_Prompt.rectTransform;
            promptRect.anchorMin = promptRect.anchorMax = new Vector2(0.5f, 0.42f);
            promptRect.sizeDelta = new Vector2(600f, 40f);
            m_Prompt.text = "";

            m_Objective = UiFactory.CreateText(m_Root.transform, "Objective", 20, TextAnchor.UpperLeft);
            RectTransform objectiveRect = m_Objective.rectTransform;
            objectiveRect.anchorMin = objectiveRect.anchorMax = objectiveRect.pivot = new Vector2(0f, 1f);
            objectiveRect.anchoredPosition = new Vector2(32f, -28f);
            objectiveRect.sizeDelta = new Vector2(700f, 80f);
            m_Objective.text = "";

            Image back = UiFactory.CreateImage(m_Root.transform, "StaminaBack", new Color(0f, 0f, 0f, 0.5f), new Vector2(204f, 10f), new Vector2(0.5f, 0.06f), Vector2.zero);
            m_StaminaFill = UiFactory.CreateImage(back.transform, "Fill", new Color(0.9f, 0.85f, 0.4f, 0.9f), new Vector2(200f, 6f), new Vector2(0f, 0.5f), new Vector2(102f, 0f));
            m_StaminaFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            m_StaminaFill.rectTransform.anchoredPosition = new Vector2(2f, 0f);

            Image healthBack = UiFactory.CreateImage(m_Root.transform, "HealthBack", new Color(0f, 0f, 0f, 0.5f), new Vector2(204f, 14f), new Vector2(0.5f, 0.08f), Vector2.zero);
            m_HealthFill = UiFactory.CreateImage(healthBack.transform, "Fill", new Color(0.8f, 0.15f, 0.15f, 0.9f), new Vector2(200f, 10f), new Vector2(0f, 0.5f), Vector2.zero);
            m_HealthFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            m_HealthFill.rectTransform.anchoredPosition = new Vector2(2f, 0f);

            m_DamageFlash = UiFactory.CreateFullscreenImage(m_Root.transform, "DamageFlash", new Color(0.6f, 0f, 0f, 0f));
            m_Banner = UiFactory.CreateText(m_Root.transform, "Banner", 48, TextAnchor.MiddleCenter);
            UiFactory.Stretch(m_Banner.rectTransform);
            m_Banner.text = "";
            m_Notice = UiFactory.CreateText(m_Root.transform, "Notice", 26, TextAnchor.UpperCenter);
            UiFactory.Stretch(m_Notice.rectTransform);
            m_Notice.rectTransform.offsetMax = new Vector2(0f, -150f);
            m_Notice.text = "";
        }

        Text m_Notice;
        float m_NoticeTimer;

        /// <summary>Text of the current notice (tests).</summary>
        public string NoticeText => m_Notice != null ? m_Notice.text : "";

        void OnNotice(string text)
        {
            m_Notice.text = text ?? "";
            m_NoticeTimer = 4f;
        }

        void OnEnable()
        {
            GameEvents.InteractionPromptChanged += OnPrompt;
            GameEvents.Notice += OnNotice;
            GameEvents.ObjectiveChanged += OnObjective;
            GameEvents.CutsceneStarted += OnCutsceneStarted;
            GameEvents.CutsceneFinished += OnCutsceneFinished;
            GameEvents.PlayerDied += OnPlayerDied;
            GameEvents.PlayerRespawned += OnPlayerRespawned;
            if (m_Player != null) m_PlayerHealth = m_Player.GetComponent<Health>();
            if (m_PlayerHealth != null) m_PlayerHealth.Damaged += OnPlayerDamaged;
            if (m_Player != null) m_Weapons = m_Player.GetComponent<PlayerWeapons>();
            if (m_Weapons != null)
            {
                m_Weapons.Equipped += OnWeaponEquipped;
                m_Weapons.AmmoChanged += RefreshWeapon;
                m_Weapons.HitConfirmed += OnHit;
            }
        }

        void OnDisable()
        {
            GameEvents.InteractionPromptChanged -= OnPrompt;
            GameEvents.Notice -= OnNotice;
            GameEvents.ObjectiveChanged -= OnObjective;
            GameEvents.CutsceneStarted -= OnCutsceneStarted;
            GameEvents.CutsceneFinished -= OnCutsceneFinished;
            GameEvents.PlayerDied -= OnPlayerDied;
            GameEvents.PlayerRespawned -= OnPlayerRespawned;
            if (m_PlayerHealth != null) m_PlayerHealth.Damaged -= OnPlayerDamaged;
            if (m_Weapons != null)
            {
                m_Weapons.Equipped -= OnWeaponEquipped;
                m_Weapons.AmmoChanged -= RefreshWeapon;
                m_Weapons.HitConfirmed -= OnHit;
            }
        }

        void OnWeaponEquipped(Game.Combat.WeaponDefinition weapon) => RefreshWeapon();

        void OnHit(bool headshot)
        {
            m_HitTimer = 0.12f;
            m_Crosshair.color = headshot ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.25f, 0.25f);
            m_Crosshair.rectTransform.sizeDelta = new Vector2(10f, 10f);
        }

        void RefreshWeapon()
        {
            Game.Combat.WeaponDefinition weapon = m_Weapons.Current;
            if (weapon == null) { m_WeaponText.text = ""; return; }
            m_WeaponText.text = weapon.UsesAmmo
                ? $"{weapon.DisplayName}\n{m_Weapons.Magazine} / {m_Weapons.Reserve(weapon.AmmoId)}"
                : weapon.DisplayName;
        }

        void OnDestroy()
        {
            if (m_Root != null) Destroy(m_Root);
        }

        void OnPrompt(string text) => m_Prompt.text = text ?? "";
        void OnObjective(string text) => m_Objective.text = string.IsNullOrEmpty(text) ? "" : "Objective\n" + text;
        void OnPlayerDamaged(DamageInfo damage) => m_DamageFlash.color = new Color(0.6f, 0f, 0f, 0.35f);
        void OnPlayerDied() => m_Banner.text = "You died";
        void OnPlayerRespawned() => m_Banner.text = "";
        // Radio style scenes keep the HUD (master spec 7).
        void OnCutsceneStarted(string id)
        {
            if (!Services.TryGet(out Game.Cutscenes.CutscenePlayer player) || player.IsBlocking) m_Root.SetActive(false);
        }
        void OnCutsceneFinished(string id) => m_Root.SetActive(true);

        void Update()
        {
            if (m_Player == null) return;
            float fraction = m_Player.Stamina / PlayerMovementMath.k_MaxStamina;
            m_StaminaFill.rectTransform.sizeDelta = new Vector2(200f * fraction, 6f);
            if (m_PlayerHealth != null) m_HealthFill.rectTransform.sizeDelta = new Vector2(200f * m_PlayerHealth.Fraction, 10f);
            if (m_HitTimer > 0f && (m_HitTimer -= Time.deltaTime) <= 0f)
            {
                m_Crosshair.color = new Color(1f, 1f, 1f, 0.8f);
                m_Crosshair.rectTransform.sizeDelta = new Vector2(4f, 4f);
            }
            Color flash = m_DamageFlash.color;
            flash.a = Mathf.MoveTowards(flash.a, 0f, Time.unscaledDeltaTime * 0.8f);
            m_DamageFlash.color = flash;
            if (m_NoticeTimer > 0f && (m_NoticeTimer -= Time.unscaledDeltaTime) <= 0f) m_Notice.text = "";
        }
    }
}
