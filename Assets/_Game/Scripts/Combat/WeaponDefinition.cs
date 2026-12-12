using UnityEngine;

namespace Game.Combat
{
    public enum WeaponKind
    {
        Melee,
        Firearm,
    }

    /// <summary>
    /// Data for one weapon (Bible 15). Gameplay reads only this asset, so tuning and final models change here.
    /// Milestone 3 values are placeholders until the Owner's design document arrives.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Combat/Weapon Definition", fileName = "WPN_New")]
    public class WeaponDefinition : ScriptableObject
    {
        [SerializeField] string m_Id = "";
        [SerializeField] string m_DisplayName = "";
        [SerializeField] WeaponKind m_Kind;

        [Header("Hit")]
        [SerializeField, Min(0f)] float m_Damage = 10f;
        [SerializeField, Min(0.1f)] float m_Range = 1.7f;
        [Tooltip("Melee sweep radius in metres.")]
        [SerializeField, Min(0f)] float m_Radius = 0.35f;
        [Tooltip("Seconds between attacks or shots.")]
        [SerializeField, Min(0.05f)] float m_Cooldown = 0.5f;
        [SerializeField, Min(0f)] float m_StaminaCost;
        [SerializeField, Min(1f)] float m_HeadshotMultiplier = 1f;

        [Header("Firearm")]
        [SerializeField, Min(0)] int m_MagazineSize;
        [SerializeField, Min(0f)] float m_ReloadSeconds = 1.5f;
        [SerializeField] string m_AmmoId = "";
        [SerializeField, Min(0f)] float m_SpreadDegrees;
        [Tooltip("Zombies within this many metres hear the shot.")]
        [SerializeField, Min(0f)] float m_NoiseRadius;

        [Header("Look")]
        [Tooltip("Final model. Empty uses a grey box of View Size.")]
        [SerializeField] GameObject m_ModelPrefab;
        [SerializeField] Vector3 m_ViewSize = new Vector3(0.05f, 0.05f, 0.4f);
        [SerializeField] Color m_PlaceholderColor = Color.gray;

        public string Id => m_Id;
        public string DisplayName => m_DisplayName;
        public WeaponKind Kind => m_Kind;
        public float Damage => m_Damage;
        public float Range => m_Range;
        public float Radius => m_Radius;
        public float Cooldown => m_Cooldown;
        public float StaminaCost => m_StaminaCost;
        public float HeadshotMultiplier => m_HeadshotMultiplier;
        public int MagazineSize => m_MagazineSize;
        public float ReloadSeconds => m_ReloadSeconds;
        public string AmmoId => m_AmmoId;
        public float SpreadDegrees => m_SpreadDegrees;
        public float NoiseRadius => m_NoiseRadius;
        public GameObject ModelPrefab => m_ModelPrefab;
        public Vector3 ViewSize => m_ViewSize;
        public Color PlaceholderColor => m_PlaceholderColor;
        public bool UsesAmmo => m_Kind == WeaponKind.Firearm && m_MagazineSize > 0;

        /// <summary>Sets the core values from code (scene builders and tests).</summary>
        public void Configure(string id, string displayName, WeaponKind kind, float damage, float range, float cooldown,
            float staminaCost = 0f, float radius = 0.35f, int magazineSize = 0, float reloadSeconds = 1.5f,
            string ammoId = "", float spreadDegrees = 0f, float noiseRadius = 0f, float headshotMultiplier = 1f)
        {
            m_Id = id;
            m_DisplayName = displayName;
            m_Kind = kind;
            m_Damage = damage;
            m_Range = range;
            m_Cooldown = cooldown;
            m_StaminaCost = staminaCost;
            m_Radius = radius;
            m_MagazineSize = magazineSize;
            m_ReloadSeconds = reloadSeconds;
            m_AmmoId = ammoId ?? "";
            m_SpreadDegrees = spreadDegrees;
            m_NoiseRadius = noiseRadius;
            m_HeadshotMultiplier = headshotMultiplier;
        }

        public void ConfigureLook(Vector3 viewSize, Color color)
        {
            m_ViewSize = viewSize;
            m_PlaceholderColor = color;
        }

        /// <summary>The model held in first person; the barrel or blade points along +z.</summary>
        public void ConfigureModel(GameObject prefab) => m_ModelPrefab = prefab;

        /// <summary>Bare hands, used when no fists asset is assigned.</summary>
        public static WeaponDefinition CreateFists()
        {
            var fists = CreateInstance<WeaponDefinition>();
            fists.name = "WPN_Fists (runtime)";
            fists.Configure("fists", "Fists", WeaponKind.Melee, 12f, 1.7f, 0.55f, staminaCost: 6f);
            fists.ConfigureLook(Vector3.zero, Color.clear);
            return fists;
        }
    }
}
