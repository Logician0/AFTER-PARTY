using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Loads the rooms round the player and removes those left behind (D-157). The island has some 12,000 storeys with
    /// about 400,000 pieces of furniture; only the few dozen one can see into or walk through exist at a time.
    /// </summary>
    public sealed class InteriorStreamer : MonoBehaviour
    {
        /// <summary>Storeys closer than this are loaded, further than k_Hide removed (metres, see BuildingInterior.Distance).</summary>
        public const float k_Show = 24f, k_Hide = 34f;
        const int k_AtOnce = 3;          // loads running side by side
        const int k_Slices = 12;         // frames for one look at all buildings
        const int k_UnloadAfter = 1500;  // storeys removed before everything unused is looked for; that takes a long frame

        static InteriorStreamer s_Instance;

        readonly Dictionary<string, int> m_Users = new Dictionary<string, int>(); // storeys standing per prefab
        readonly List<(string path, Mesh mesh)> m_Left = new List<(string, Mesh)>(); // walls and floors of the storeys removed in the last frame
        readonly List<(BuildingInterior building, BuildingInterior.Storey storey, float distance)> m_Wanted = new List<(BuildingInterior, BuildingInterior.Storey, float)>();
        Transform m_Eye;
        Vector3 m_Last;
        int m_Slice, m_Running, m_Removed;

        /// <summary>Storeys standing now (tests and profiling).</summary>
        public int Shown { get; private set; }

        /// <summary>Makes sure somebody streams the rooms.</summary>
        public static void Ensure()
        {
            if (s_Instance != null || !Application.isPlaying) return;
            s_Instance = new GameObject("Interior Streamer").AddComponent<InteriorStreamer>();
            AsyncInstantiateOperation.SetIntegrationTimeMS(1.5f);
        }

        void Update()
        {
            if (m_Eye == null)
            {
                Camera camera = Camera.main;
                if (camera == null) return;
                m_Eye = camera.transform;
                m_Last = Vector3.positiveInfinity;
            }
            Vector3 eye = m_Eye.position;
            bool jumped = (eye - m_Last).sqrMagnitude > 15f * 15f; // first frame, a loaded save, a teleport
            m_Last = eye;
            IReadOnlyList<BuildingInterior> all = BuildingInterior.All;
            if (jumped) Look(all, eye, 0, 1, true);
            else
            {
                m_Slice = (m_Slice + 1) % k_Slices;
                Look(all, eye, m_Slice, k_Slices, false);
            }
            Load();
            Free();
            if (m_Removed < k_UnloadAfter) return;
            m_Removed = 0;
            Resources.UnloadUnusedAssets();
        }

        void Look(IReadOnlyList<BuildingInterior> all, Vector3 eye, int first, int step, bool now)
        {
            for (int i = first; i < all.Count; i += step)
            {
                BuildingInterior b = all[i];
                Vector3 d = b.transform.position - eye;
                if (d.x * d.x + d.z * d.z > 130f * 130f && !HasRooms(b)) continue; // the widest building is under 190 m
                foreach (BuildingInterior.Storey s in b.Storeys)
                {
                    float distance = b.Distance(s, eye);
                    if (s.Inside != null)
                    {
                        if (distance < k_Hide) continue;
                        Leave(s);
                        b.Hide(s);
                        Shown--;
                        m_Removed++;
                    }
                    else if (distance < 0.5f || now && distance < 5f) LoadNow(b, s); // nobody may fall through a floor that is not there yet
                    else if (distance < k_Show && !s.Loading) { s.Loading = true; m_Wanted.Add((b, s, distance)); }
                }
            }
        }

        void Enter(string path)
        {
            m_Users.TryGetValue(path, out int n);
            m_Users[path] = n + 1;
            Shown++;
        }

        /// <summary>Notes the meshes only this storey uses (BuildingKit names them ..._In0 and so on); furniture is shared and stays.</summary>
        void Leave(BuildingInterior.Storey storey)
        {
            m_Users[storey.Path]--;
            if (m_Users[storey.Path] > 0) return;
            foreach (MeshFilter part in storey.Inside.GetComponentsInChildren<MeshFilter>(true))
                if (part.sharedMesh != null && part.sharedMesh.name.Contains("_In")) m_Left.Add((storey.Path, part.sharedMesh));
            foreach (MeshCollider part in storey.Inside.GetComponentsInChildren<MeshCollider>(true))
                if (part.sharedMesh != null && part.sharedMesh.name.Contains("_In") && !m_Left.Exists(l => l.mesh == part.sharedMesh)) m_Left.Add((storey.Path, part.sharedMesh));
        }

        /// <summary>Frees the noted meshes once their storeys are gone; a search for everything unused would stop the game for a moment.</summary>
        void Free()
        {
            if (m_Left.Count == 0 || m_Running > 0) return; // a storey on its way may be one of them
            foreach ((string path, Mesh mesh) in m_Left)
                if (mesh != null && m_Users[path] == 0) Resources.UnloadAsset(mesh);
            m_Left.Clear();
        }

        static bool HasRooms(BuildingInterior b)
        {
            foreach (BuildingInterior.Storey s in b.Storeys) if (s.Inside != null) return true;
            return false;
        }

        void LoadNow(BuildingInterior building, BuildingInterior.Storey storey)
        {
            var prefab = Resources.Load<GameObject>(storey.Path);
            if (prefab == null) { Debug.LogError("[InteriorStreamer] No rooms at " + storey.Path); return; }
            building.Show(storey, Instantiate(prefab));
            Enter(storey.Path);
        }

        void Load()
        {
            while (m_Running < k_AtOnce && m_Wanted.Count > 0)
            {
                int best = 0;
                for (int i = 1; i < m_Wanted.Count; i++) if (m_Wanted[i].distance < m_Wanted[best].distance) best = i;
                (BuildingInterior building, BuildingInterior.Storey storey, float _) = m_Wanted[best];
                m_Wanted.RemoveAt(best);
                if (building == null || storey.Inside != null || building.Distance(storey, m_Last) > k_Hide) { storey.Loading = false; continue; }
                m_Running++;
                ResourceRequest request = Resources.LoadAsync<GameObject>(storey.Path);
                request.completed += _ =>
                {
                    var prefab = request.asset as GameObject;
                    if (this == null) return;
                    if (prefab == null || building == null || storey.Inside != null) { storey.Loading = false; m_Running--; return; }
                    AsyncInstantiateOperation<GameObject> making = InstantiateAsync(prefab, building.transform);
                    making.completed += __ =>
                    {
                        if (this == null) return;
                        m_Running--;
                        GameObject inside = making.Result[0];
                        if (building == null || storey.Inside != null) { storey.Loading = false; Destroy(inside); return; }
                        building.Show(storey, inside);
                        Enter(storey.Path);
                    };
                };
            }
        }
    }
}
