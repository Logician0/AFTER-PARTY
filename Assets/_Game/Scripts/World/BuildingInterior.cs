using System.Collections.Generic;
using Game.Interaction;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// The rooms of one building, storey by storey (D-157). In the authored Island scene every storey stands ready
    /// under the building, for the light bake, the NavMesh and the audits. In the game the scene holds only the outside of the
    /// buildings (InteriorSceneStrip takes the storeys out) and InteriorStreamer loads a storey when somebody comes near;
    /// until then its windows are drawn as closed dark glass.
    /// </summary>
    public sealed class BuildingInterior : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Storey
        {
            [Tooltip("Prefab in a Resources folder.")]
            public string Path;
            [Tooltip("From the building's frame to the room's.")]
            public Matrix4x4 ToRoom = Matrix4x4.identity;
            [Tooltip("The storey's space in the room's frame.")]
            public Bounds Space;
            [Tooltip("The storey as authored; null in the game.")]
            public GameObject Inside;

            [System.NonSerialized] public bool Loading;
            [System.NonSerialized] public bool[] Lights; // as the player left them
        }

        [SerializeField] Storey[] m_Storeys = new Storey[0];
        [Tooltip("Window panes: one submesh per storey, then the glass outside any room.")]
        [SerializeField] MeshRenderer m_Glass;
        [SerializeField] Material m_ShutGlass;

        static readonly List<BuildingInterior> s_All = new List<BuildingInterior>();
        Material[] m_Clear;

        /// <summary>Every building with rooms that is in the world now.</summary>
        public static IReadOnlyList<BuildingInterior> All => s_All;
        public IReadOnlyList<Storey> Storeys => m_Storeys;

        public void Configure(Storey[] storeys, MeshRenderer glass, Material shutGlass)
        {
            m_Storeys = storeys;
            m_Glass = glass;
            m_ShutGlass = shutGlass;
        }

        void Awake()
        {
            if (m_Glass == null) return;
            m_Clear = m_Glass.sharedMaterials;
            ShowGlass();
        }

        void OnEnable()
        {
            s_All.Add(this);
            if (System.Array.Exists(m_Storeys, s => s.Inside == null)) InteriorStreamer.Ensure();
        }

        void OnDisable() => s_All.Remove(this);

        /// <summary>Metres from a point to a storey; 0 inside it. Height counts double: one looks into a window from below, not from the roof.</summary>
        public float Distance(Storey storey, Vector3 world)
        {
            Vector3 p = storey.ToRoom.MultiplyPoint3x4(transform.InverseTransformPoint(world));
            Vector3 d = p - storey.Space.ClosestPoint(p);
            d.y *= 2f;
            return d.magnitude;
        }

        /// <summary>Takes the authored storeys out of the scene (builds and play mode).</summary>
        public int Strip()
        {
            int n = 0;
            foreach (Storey s in m_Storeys)
            {
                if (s.Inside == null) continue;
                DestroyImmediate(s.Inside);
                s.Inside = null;
                n++;
            }
            return n;
        }

        /// <summary>Puts a loaded storey in place and opens its windows.</summary>
        public void Show(Storey storey, GameObject inside)
        {
            storey.Loading = false;
            storey.Inside = inside;
            inside.transform.SetParent(transform, false);
            inside.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (storey.Lights != null)
            {
                LightSwitch[] switches = inside.GetComponentsInChildren<LightSwitch>(true);
                for (int i = 0; i < switches.Length && i < storey.Lights.Length; i++)
                    if (switches[i].IsOn != storey.Lights[i]) switches[i].Interact(null);
            }
            ShowGlass();
        }

        /// <summary>Closes the windows and removes a storey; its light switches are remembered.</summary>
        public void Hide(Storey storey)
        {
            if (storey.Inside == null) return;
            LightSwitch[] switches = storey.Inside.GetComponentsInChildren<LightSwitch>(true);
            storey.Lights = new bool[switches.Length];
            for (int i = 0; i < switches.Length; i++) storey.Lights[i] = switches[i].IsOn;
            Destroy(storey.Inside);
            storey.Inside = null;
            ShowGlass();
        }

        void ShowGlass()
        {
            if (m_Glass == null || m_Clear == null || m_ShutGlass == null) return;
            var materials = (Material[])m_Clear.Clone();
            for (int i = 0; i < m_Storeys.Length && i < materials.Length; i++)
                if (m_Storeys[i].Inside == null) materials[i] = m_ShutGlass;
            m_Glass.sharedMaterials = materials;
        }
    }
}
