using Game.Combat;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// First person view of the held weapon: the definition's model, or a grey box placeholder, under the camera.
    /// Simple procedural swing, recoil, muzzle flash and reload dip until real animations exist (Phase 17).
    /// </summary>
    [RequireComponent(typeof(PlayerWeapons))]
    public class WeaponViewModel : MonoBehaviour
    {
        static readonly Vector3 k_HoldPosition = new Vector3(0.22f, -0.2f, 0.45f);

        PlayerWeapons m_Weapons;
        Transform m_Anchor;
        GameObject m_Model;
        Light m_Flash;
        float m_Kick;
        float m_Swing;
        float m_ReloadTimer;
        float m_ReloadDuration;
        float m_FlashTimer;

        void Awake()
        {
            m_Weapons = GetComponent<PlayerWeapons>();
            Transform pivot = GetComponent<FirstPersonController>().CameraPivot;
            m_Anchor = new GameObject("WeaponAnchor").transform;
            m_Anchor.SetParent(pivot != null ? pivot : transform, false);
            m_Anchor.localPosition = k_HoldPosition;

            m_Flash = new GameObject("MuzzleFlash").AddComponent<Light>();
            m_Flash.transform.SetParent(m_Anchor, false);
            m_Flash.type = LightType.Point;
            m_Flash.range = 6f;
            m_Flash.intensity = 4f;
            m_Flash.color = new Color(1f, 0.8f, 0.5f);
            m_Flash.enabled = false;
        }

        void OnEnable()
        {
            m_Weapons.Equipped += Show;
            m_Weapons.Attacked += OnAttacked;
            m_Weapons.ReloadStarted += OnReload;
        }

        void OnDisable()
        {
            m_Weapons.Equipped -= Show;
            m_Weapons.Attacked -= OnAttacked;
            m_Weapons.ReloadStarted -= OnReload;
        }

        void Show(WeaponDefinition weapon)
        {
            if (m_Model != null) Destroy(m_Model);
            m_ReloadTimer = 0f;
            if (weapon == null) return;
            if (weapon.ModelPrefab != null)
            {
                m_Model = Instantiate(weapon.ModelPrefab, m_Anchor, false);
            }
            else if (weapon.ViewSize != Vector3.zero)
            {
                m_Model = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(m_Model.GetComponent<Collider>());
                m_Model.transform.SetParent(m_Anchor, false);
                m_Model.transform.localScale = weapon.ViewSize;
                m_Model.transform.localPosition = new Vector3(0f, 0f, weapon.ViewSize.z * 0.5f);
                var renderer = m_Model.GetComponent<Renderer>();
                renderer.material.color = weapon.PlaceholderColor;
                renderer.material.SetTexture("_BaseMap", Texture2D.whiteTexture); // never leave the base map empty (D-121)
            }
            if (m_Model == null) return;
            m_Model.name = "ViewModel_" + weapon.Id;
            foreach (Renderer r in m_Model.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Flash.transform.localPosition = new Vector3(0f, 0.04f, weapon.ViewSize.z + 0.05f);
        }

        void OnAttacked(WeaponDefinition weapon)
        {
            if (weapon.Kind == WeaponKind.Firearm)
            {
                m_Kick = 1f;
                m_Flash.enabled = true;
                m_FlashTimer = 0.05f;
            }
            else
            {
                m_Swing = 1f;
            }
        }

        void OnReload(float seconds)
        {
            m_ReloadDuration = seconds;
            m_ReloadTimer = seconds;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            m_Kick = Mathf.MoveTowards(m_Kick, 0f, dt * 8f);
            m_Swing = Mathf.MoveTowards(m_Swing, 0f, dt * 4f);
            m_ReloadTimer = Mathf.Max(0f, m_ReloadTimer - dt);
            m_FlashTimer -= dt;
            if (m_FlashTimer <= 0f) m_Flash.enabled = false;

            float reload = m_ReloadDuration > 0f ? Mathf.Sin(Mathf.PI * (1f - m_ReloadTimer / m_ReloadDuration)) : 0f;
            if (m_ReloadTimer <= 0f) reload = 0f;
            float swing = Mathf.Sin(m_Swing * Mathf.PI);
            m_Anchor.localPosition = k_HoldPosition + new Vector3(-0.12f * swing, -0.15f * reload, -0.06f * m_Kick);
            m_Anchor.localRotation = Quaternion.Euler(-8f * m_Kick + 50f * swing + 30f * reload, -35f * swing, 0f);
        }
    }
}
