using UnityEngine;

namespace Game.Characters
{
    /// <summary>
    /// Data for one character's look: model, animator, size. Gameplay, AI and missions refer to characters by
    /// <see cref="Id"/> only, so the Owner's final models (matching their reference sheets) replace the
    /// placeholders by changing this asset, with no code or mission changes.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Character Definition", fileName = "CHR_New")]
    public class CharacterDefinition : ScriptableObject
    {
        [SerializeField] string m_Id = "character_id";
        [SerializeField] string m_DisplayName = "Character";
        [SerializeField] CharacterRole m_Role = CharacterRole.Npc;
        [Tooltip("Final model prefab (humanoid rig, pivot at the feet). Leave empty to use the placeholder.")]
        [SerializeField] GameObject m_ModelPrefab;
        [Tooltip("Optional animator controller applied to the model's Animator.")]
        [SerializeField] RuntimeAnimatorController m_Animator;
        [SerializeField] float m_Height = 1.8f;
        [Tooltip("Placeholder body colour while there is no model.")]
        [SerializeField] Color m_PlaceholderColor = new Color(0.6f, 0.6f, 0.6f);
        [TextArea, SerializeField] string m_ReferenceNotes = "PLACEHOLDER: awaiting Owner character sheet.";

        public string Id => m_Id;
        public string DisplayName => m_DisplayName;
        public CharacterRole Role => m_Role;
        public GameObject ModelPrefab => m_ModelPrefab;
        public RuntimeAnimatorController Animator => m_Animator;
        public float Height => m_Height;
        public Color PlaceholderColor => m_PlaceholderColor;
        public bool IsPlaceholder => m_ModelPrefab == null;

        /// <summary>Assigns the model prefab and animator (editor tools building generated characters).</summary>
        public void SetModel(GameObject prefab, RuntimeAnimatorController animator)
        {
            m_ModelPrefab = prefab;
            m_Animator = animator;
        }

        /// <summary>Sets fields from code (editor setup tools and tests).</summary>
        public void Configure(string id, string displayName, CharacterRole role, Color placeholderColor, float height = 1.8f, string notes = null)
        {
            m_Id = id;
            m_DisplayName = displayName;
            m_Role = role;
            m_PlaceholderColor = placeholderColor;
            m_Height = height;
            if (notes != null) m_ReferenceNotes = notes;
        }
    }

    public enum CharacterRole
    {
        Player,
        Companion,
        Npc,
        PartyGuest,
        Survivor,
        Zombie,
    }
}
