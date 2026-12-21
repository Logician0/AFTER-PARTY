using System.Collections.Generic;
using Game.Combat;
using Game.Interaction;
using Game.World;
using UnityEngine;
using UnityEngine.AI;

namespace Game.AI
{
    /// <summary>
    /// The ground the infected can walk on round the player, so that they go round buildings, through doorways and between
    /// trees (B-023). The island is far too large for one NavMesh and its tiles and rooms come and go, so a piece of it is
    /// built in the background from the colliders that stand there now, and again when the player has moved on. It starts
    /// with the first zombie that hunts somebody where there is no NavMesh.
    /// </summary>
    public sealed class LocalNavMesh : MonoBehaviour
    {
        /// <summary>Metres across; the infected notice the player from 25 m.</summary>
        public const float k_Size = 96f;

        const float k_Up = 40f, k_Down = 30f;
        const float k_Voxel = 0.15f;
        const int k_TileVoxels = 128;                       // tiles of 19.2 m: those that did not change are kept
        const float k_Tile = k_Voxel * k_TileVoxels;
        const float k_Every = 4f;                           // seconds between two builds, for doors, cars and rooms that changed
        const float k_Idle = 20f;                           // seconds without a hunter before it rests
        const float k_WadingDepth = 0.9f;
        const float k_LooseMass = 200f;                     // kg: lighter things are pushed aside, cars are gone round
        const int k_Slices = 5;                             // the colliders are gathered over so many frames

        static LocalNavMesh s_Instance;

        readonly List<NavMeshBuildSource> m_Sources = new List<NavMeshBuildSource>();
        readonly List<NavMeshBuildSource> m_Slice = new List<NavMeshBuildSource>();
        readonly HashSet<Component> m_Taken = new HashSet<Component>();
        readonly List<NavMeshBuildMarkup> m_NoMarkups = new List<NavMeshBuildMarkup>();
        readonly Dictionary<Component, bool> m_Fixed = new Dictionary<Component, bool>();
        readonly Dictionary<Terrain, List<NavMeshBuildSource>> m_Trees = new Dictionary<Terrain, List<NavMeshBuildSource>>();
        Transform m_Centre;
        NavMeshData m_Data;
        NavMeshDataInstance m_Shown;
        AsyncOperation m_Building;
        Bounds m_Bounds;
        int m_NextSlice = -1;
        float m_NextBuild, m_WantedUntil;

        /// <summary>Finished builds since the start (tests and profiling).</summary>
        public static int Builds { get; private set; }

        /// <summary>Longest time in ms one build took from the picture; the rest runs beside the game.</summary>
        public static float WorstMs { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            s_Instance = null;
            Builds = 0;
            WorstMs = 0f;
        }

        /// <summary>A hunter near the target needs ground to walk on.</summary>
        public static void Want(Transform target)
        {
            if (target == null) return;
            if (s_Instance == null) s_Instance = new GameObject("Local NavMesh").AddComponent<LocalNavMesh>();
            s_Instance.m_Centre = target;
            s_Instance.m_WantedUntil = Time.time + k_Idle;
        }

        void OnDestroy()
        {
            if (m_Data != null && m_Building != null && !m_Building.isDone) NavMeshBuilder.Cancel(m_Data);
            m_Shown.Remove();
            if (m_Data != null) Destroy(m_Data);
        }

        void Update()
        {
            if (m_Building != null)
            {
                if (!m_Building.isDone) return;
                m_Building = null;
                Builds++;
                if (!m_Shown.valid)
                {
                    NavMesh.RemoveAllNavMeshData(); // the mansion's own piece: two layers over each other are not connected
                    m_Shown = NavMesh.AddNavMeshData(m_Data);
                }
                m_NextBuild = Time.time + k_Every;
            }
            if (m_NextSlice >= 0)
            {
                Work();
                return;
            }
            if (m_Centre == null || Time.time > m_WantedUntil || Time.time < m_NextBuild) return;
            // As long as the player is on ground that was prepared in the editor (the mansion's), that one serves.
            if (!m_Shown.valid && NavMesh.SamplePosition(m_Centre.position, out _, 2f, NavMesh.AllAreas))
            {
                m_NextBuild = Time.time + 1f;
                return;
            }
            Vector3 at = m_Centre.position;
            m_Bounds = new Bounds(new Vector3(Snap(at.x), Snap(at.y) + (k_Up - k_Down) * 0.5f, Snap(at.z)), new Vector3(k_Size, k_Up + k_Down, k_Size));
            m_Sources.Clear();
            m_Taken.Clear();
            m_NextSlice = 0;
        }

        static float Snap(float value) => Mathf.Round(value / k_Tile) * k_Tile;

        /// <summary>One frame's share of a build: a slice of the colliders, then the trees and the start of the job.</summary>
        void Work()
        {
            float began = Time.realtimeSinceStartup;
            if (m_NextSlice < k_Slices)
            {
                float width = k_Size / k_Slices;
                Gather(new Bounds(new Vector3(m_Bounds.min.x + (m_NextSlice + 0.5f) * width, m_Bounds.center.y, m_Bounds.center.z),
                    new Vector3(width, m_Bounds.size.y, k_Size)));
                m_NextSlice++;
            }
            else
            {
                AddTrees(m_Bounds);
                Build(m_Bounds);
                m_NextSlice = -1;
            }
            WorstMs = Mathf.Max(WorstMs, (Time.realtimeSinceStartup - began) * 1000f);
        }

        void Gather(Bounds bounds)
        {
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, m_NoMarkups, m_Slice);
            foreach (NavMeshBuildSource found in m_Slice)
            {
                NavMeshBuildSource source = found;
                if (source.component != null && (!m_Taken.Add(source.component) || !IsFixed(source.component))) continue;
                if (source.shape == NavMeshBuildSourceShape.Mesh && source.sourceObject is Mesh mesh && !mesh.isReadable)
                {
                    source.shape = NavMeshBuildSourceShape.Box; // a small model without a readable mesh: its box is near enough
                    source.transform *= Matrix4x4.Translate(mesh.bounds.center);
                    source.size = mesh.bounds.size;
                    source.sourceObject = null;
                }
                m_Sources.Add(source);
            }
        }

        void Build(Bounds bounds)
        {
            m_Sources.Add(new NavMeshBuildSource // nobody walks along the sea floor
            {
                shape = NavMeshBuildSourceShape.ModifierBox,
                transform = Matrix4x4.Translate(new Vector3(bounds.center.x, WorldGrid.k_SeaLevel - k_WadingDepth - 50f, bounds.center.z)),
                size = new Vector3(k_Size + 2f, 100f, k_Size + 2f),
                area = NavMesh.GetAreaFromName("Not Walkable"),
            });

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.35f;
            settings.agentHeight = 1.8f;
            settings.agentClimb = 0.45f;
            settings.agentSlope = 45f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = k_Voxel;
            settings.overrideTileSize = true;
            settings.tileSize = k_TileVoxels;
            settings.minRegionArea = 2f;
            settings.buildHeightMesh = true; // feet on the real ground, not on the coarse one
            settings.maxJobWorkers = 2;      // the picture needs the other cores
            if (m_Data == null) m_Data = new NavMeshData(settings.agentTypeID);
            m_Building = NavMeshBuilder.UpdateNavMeshDataAsync(m_Data, settings, m_Sources, bounds);
        }

        /// <summary>Whether a collider belongs to the place. People, animals and loose things move; door leaves cut the ground themselves.</summary>
        bool IsFixed(Component part)
        {
            if (m_Fixed.TryGetValue(part, out bool known)) return known;
            var collider = part as Collider;
            bool stays = collider == null || !collider.isTrigger && !(collider is CharacterController) && (collider.attachedRigidbody == null || collider.attachedRigidbody.mass >= k_LooseMass)
                && part.GetComponentInParent<Health>() == null && part.GetComponentInParent<Door>() == null;
            if (m_Fixed.Count > 60000) m_Fixed.Clear(); // rooms left behind
            m_Fixed[part] = stays;
            return stays;
        }

        /// <summary>The trunks: trees of a terrain are no colliders of their own to the collector.</summary>
        void AddTrees(Bounds bounds)
        {
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                Vector3 origin = terrain.transform.position, size = terrain.terrainData.size;
                if (origin.x > bounds.max.x || origin.z > bounds.max.z || origin.x + size.x < bounds.min.x || origin.z + size.z < bounds.min.z) continue;
                if (!m_Trees.TryGetValue(terrain, out List<NavMeshBuildSource> trunks)) m_Trees[terrain] = trunks = Trunks(terrain);
                foreach (NavMeshBuildSource trunk in trunks)
                    if (bounds.Contains(trunk.transform.GetPosition())) m_Sources.Add(trunk);
            }
        }

        static List<NavMeshBuildSource> Trunks(Terrain terrain)
        {
            TerrainData data = terrain.terrainData;
            TreePrototype[] kinds = data.treePrototypes;
            var radius = new float[kinds.Length];
            for (int i = 0; i < kinds.Length; i++)
                if (kinds[i].prefab != null && kinds[i].prefab.TryGetComponent(out CapsuleCollider trunk)) radius[i] = trunk.radius;
            var found = new List<NavMeshBuildSource>();
            int blocked = NavMesh.GetAreaFromName("Not Walkable");
            foreach (TreeInstance tree in data.treeInstances)
            {
                float r = radius[tree.prototypeIndex] * tree.widthScale;
                if (r < 0.05f) continue;
                Vector3 at = terrain.transform.position + Vector3.Scale(tree.position, data.size);
                found.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Capsule,
                    transform = Matrix4x4.Translate(at + Vector3.up),
                    size = new Vector3(r * 2f, 4f, r * 2f),
                    area = blocked,
                });
            }
            return found;
        }
    }
}
