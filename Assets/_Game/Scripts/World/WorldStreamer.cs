using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.World
{
    /// <summary>
    /// Loads terrain tile scenes (Tile_X_Z, additive) in the 3 by 3 neighbourhood of the player's tile and
    /// unloads tiles once the player is further than the unload distance (Bible 7.2). While a tile is not
    /// loaded its low detail far proxy shows instead, so the whole island is always visible.
    /// Scenes load by name from the build list; Addressables replace this with the content pipeline (BACKLOG).
    /// </summary>
    public class WorldStreamer : MonoBehaviour
    {
        [SerializeField] Transform m_Target;
        [Tooltip("Tiles that have a terrain scene; ocean only tiles are absent.")]
        [SerializeField] List<Vector2Int> m_LandTiles = new List<Vector2Int>();
        [Tooltip("Far proxy per land tile, same order as Land Tiles.")]
        [SerializeField] List<GameObject> m_FarProxies = new List<GameObject>();
        [SerializeField] float m_UnloadDistance = 600f;
        [SerializeField] float m_CheckInterval = 0.25f;

        readonly Dictionary<Vector2Int, AsyncOperation> m_Loading = new Dictionary<Vector2Int, AsyncOperation>();
        readonly HashSet<Vector2Int> m_Loaded = new HashSet<Vector2Int>();
        readonly HashSet<Vector2Int> m_Unloading = new HashSet<Vector2Int>();
        HashSet<Vector2Int> m_LandSet;
        float m_Timer;

        public IReadOnlyCollection<Vector2Int> Loaded => m_Loaded;
        public bool IsLoaded(Vector2Int tile) => m_Loaded.Contains(tile);
        public bool IsLand(Vector2Int tile) => LandSet.Contains(tile);
        public int LandTileCount => m_LandTiles.Count;

        HashSet<Vector2Int> LandSet => m_LandSet ??= new HashSet<Vector2Int>(m_LandTiles);

        public void Configure(Transform target, List<Vector2Int> landTiles, List<GameObject> farProxies)
        {
            m_Target = target;
            m_LandTiles = landTiles;
            m_FarProxies = farProxies;
            m_LandSet = null;
        }

        void Start()
        {
            if (m_Target == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null) m_Target = player.transform;
            }
            Refresh();
        }

        void Update()
        {
            m_Timer -= Time.unscaledDeltaTime;
            if (m_Timer > 0f) return;
            m_Timer = m_CheckInterval;
            Refresh();
        }

        /// <summary>Tiles that should be loaded for a position: land tiles in the 3 by 3 neighbourhood.</summary>
        public List<Vector2Int> Wanted(Vector3 position)
        {
            var wanted = WorldGrid.Neighbourhood(WorldGrid.TileOf(position));
            wanted.RemoveAll(tile => !LandSet.Contains(tile));
            return wanted;
        }

        void Refresh()
        {
            if (m_Target == null) return;
            Vector3 position = m_Target.position;

            foreach (Vector2Int tile in Wanted(position))
                if (!m_Loaded.Contains(tile) && !m_Loading.ContainsKey(tile) && !m_Unloading.Contains(tile))
                    Load(tile);

            var toUnload = new List<Vector2Int>();
            foreach (Vector2Int tile in m_Loaded)
                if (WorldGrid.DistanceToTile(position, tile) > m_UnloadDistance) toUnload.Add(tile);
            foreach (Vector2Int tile in toUnload) Unload(tile);
        }

        void Load(Vector2Int tile)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(WorldGrid.TileName(tile), LoadSceneMode.Additive);
            if (op == null) return;
            m_Loading[tile] = op;
            op.completed += _ =>
            {
                m_Loading.Remove(tile);
                m_Loaded.Add(tile);
                SetProxy(tile, false);
            };
        }

        void Unload(Vector2Int tile)
        {
            m_Loaded.Remove(tile);
            SetProxy(tile, true);
            AsyncOperation op = SceneManager.UnloadSceneAsync(WorldGrid.TileName(tile));
            if (op == null) return;
            m_Unloading.Add(tile);
            op.completed += _ => m_Unloading.Remove(tile);
        }

        void SetProxy(Vector2Int tile, bool visible)
        {
            int index = m_LandTiles.IndexOf(tile);
            if (index >= 0 && index < m_FarProxies.Count && m_FarProxies[index] != null) m_FarProxies[index].SetActive(visible);
        }
    }
}
