using UnityEngine;

namespace Game.Characters
{
    /// <summary>
    /// Spawns a character's body under this transform from a <see cref="CharacterDefinition"/>. This is the
    /// only component that knows about meshes, so models, textures and animations can be swapped without
    /// touching gameplay, AI or missions. Without a model it builds a grey-box capsule body with a facing nose.
    /// </summary>
    public class CharacterVisual : MonoBehaviour
    {
        const string k_InstanceName = "Body";

        [SerializeField] CharacterDefinition m_Definition;
        [Tooltip("Hide the head (first person player) so it does not block the camera. Shadows still cast.")]
        [SerializeField] bool m_FirstPersonBody;

        GameObject m_Instance;

        public CharacterDefinition Definition => m_Definition;
        public Animator Animator { get; private set; }
        public GameObject Instance => m_Instance;

        void Awake()
        {
            if (m_Instance == null) Apply(m_Definition);
        }

        public void Configure(CharacterDefinition definition, bool firstPersonBody)
        {
            m_Definition = definition;
            m_FirstPersonBody = firstPersonBody;
        }

        /// <summary>Replaces the current body with the given definition's model or placeholder.</summary>
        public void Apply(CharacterDefinition definition)
        {
            m_Definition = definition;
            if (m_Instance != null) Destroy(m_Instance);

            m_Instance = definition != null && definition.ModelPrefab != null
                ? Instantiate(definition.ModelPrefab, transform)
                : BuildPlaceholder(definition);
            m_Instance.name = k_InstanceName;
            m_Instance.transform.localPosition = Vector3.zero;
            m_Instance.transform.localRotation = Quaternion.identity;

            Animator = m_Instance.GetComponentInChildren<Animator>();
            if (Animator != null && definition != null && definition.Animator != null)
                Animator.runtimeAnimatorController = definition.Animator;

            if (m_FirstPersonBody) HideForFirstPerson(m_Instance);
        }

        GameObject BuildPlaceholder(CharacterDefinition definition)
        {
            float height = definition != null ? definition.Height : 1.8f;
            Color color = definition != null ? definition.PlaceholderColor : Color.grey;

            var root = new GameObject(k_InstanceName);
            root.transform.SetParent(transform, false);

            GameObject body = CreatePart(PrimitiveType.Capsule, root.transform, "Torso", color);
            body.transform.localScale = new Vector3(0.5f, height * 0.5f * 0.82f, 0.35f);
            body.transform.localPosition = new Vector3(0f, height * 0.41f, 0f);

            GameObject head = CreatePart(PrimitiveType.Sphere, root.transform, "Head", color * 1.1f);
            head.transform.localScale = Vector3.one * 0.24f;
            head.transform.localPosition = new Vector3(0f, height - 0.14f, 0f);

            GameObject nose = CreatePart(PrimitiveType.Cube, head.transform, "Facing", Color.black);
            nose.transform.localScale = new Vector3(0.25f, 0.2f, 0.4f);
            nose.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            return root;
        }

        static GameObject CreatePart(PrimitiveType type, Transform parent, string name, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            Object.Destroy(part.GetComponent<Collider>());
            var renderer = part.GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            block.SetTexture("_BaseMap", Texture2D.whiteTexture); // never leave the base map empty (D-121)
            renderer.SetPropertyBlock(block);
            return part;
        }

        /// <summary>
        /// Makes the head (and everything under it) shadow-only so it never blocks the first person camera.
        /// If the model has no transform named "Head", nothing is hidden.
        /// </summary>
        static void HideForFirstPerson(GameObject instance)
        {
            Transform head = FindHead(instance);
            if (head == null) return;
            foreach (Renderer renderer in head.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }

        /// <summary>Returns the first transform named like "Head" under the instance, or null.</summary>
        public static Transform FindHead(GameObject instance)
        {
            foreach (Transform t in instance.GetComponentsInChildren<Transform>())
                if (t.name.Contains("Head")) return t;
            return null;
        }
    }
}
