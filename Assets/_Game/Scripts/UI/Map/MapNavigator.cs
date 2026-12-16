using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Core;
using Game.Player;
using Game.Story;
using Game.Vehicles;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Where the player is, where they want to go and the way there (D-159). Holds the marker set on the big map and the
    /// route to it, or to the mission when there is no marker. Read by the minimap, the big map, the screen marker and saves.
    /// </summary>
    public class MapNavigator : MonoBehaviour
    {
        /// <summary>A marker this close is reached.</summary>
        public const float k_Arrived = 14f;
        const float k_ShortWay = 45f;   // no line to a goal this near
        const float k_OffRoute = 35f;   // farther from the line than this: a new way is found

        public static readonly Color k_MarkerColour = new Color(0.72f, 0.36f, 1f), k_MissionColour = new Color(1f, 0.8f, 0.2f);

        [SerializeField] MapData m_Data;
        [SerializeField] FirstPersonController m_Player;

        readonly List<Vector2> m_Way = new List<Vector2>(), m_Ahead = new List<Vector2>();
        DrivableVehicle[] m_Vehicles = new DrivableVehicle[0];
        byte[] m_Costs;
        Task<List<Vector2>> m_Search;
        Vector2 m_SearchGoal, m_WayGoal;
        float m_NextSearch;

        public MapData Data => m_Data;
        public FirstPersonController Player => m_Player;
        public IReadOnlyList<DrivableVehicle> Vehicles => m_Vehicles;

        /// <summary>The marker the player set (world x, z), or null.</summary>
        public Vector2? Marker { get; private set; }

        /// <summary>Place of the current mission step (world x, z), or null.</summary>
        public Vector2? Mission
        {
            get
            {
                ObjectiveStep step = Services.Get<ObjectiveTracker>()?.CurrentStep;
                return step != null && step.HasTarget ? new Vector2(step.Target.x, step.Target.z) : (Vector2?)null;
            }
        }

        /// <summary>Where the line on the map leads: the marker first, else the mission.</summary>
        public Vector2? Goal => Marker ?? Mission;

        /// <summary>The way still ahead, from the player to the goal. Empty when near or while the first way is found.</summary>
        public IReadOnlyList<Vector2> Route => m_Ahead;

        public Color RouteColour => Marker.HasValue ? k_MarkerColour : k_MissionColour;

        Transform Viewer => DrivableVehicle.Driven != null ? DrivableVehicle.Driven.transform : m_Player != null ? m_Player.transform : transform;

        /// <summary>The player (or the vehicle they drive) on the map.</summary>
        public Vector2 Position => new Vector2(Viewer.position.x, Viewer.position.z);

        /// <summary>The way the player faces, in degrees from north.</summary>
        public float Heading => Viewer.eulerAngles.y;

        public float Speed => DrivableVehicle.Driven != null ? Mathf.Abs(DrivableVehicle.Driven.Speed) : 0f;

        public void Configure(MapData data, FirstPersonController player)
        {
            m_Data = data;
            m_Player = player;
        }

        void Awake() => Services.Register(this);

        void OnDestroy() => Services.Unregister(this);

        void Start()
        {
            m_Vehicles = FindObjectsByType<DrivableVehicle>();
            LoadCosts();
        }

        void LoadCosts()
        {
            if (m_Costs == null && m_Data != null && m_Data.Costs != null) m_Costs = m_Data.Costs.bytes;
        }

        /// <summary>Finds the way at once instead of in the background (tests and editor pictures).</summary>
        public void FindWayNow()
        {
            LoadCosts();
            m_Way.Clear();
            m_NextSearch = 0f;
            FindWay(Position);
            m_Search?.Wait();
            FindWay(Position);
        }

        /// <summary>Marks a place to go to.</summary>
        public void SetMarker(Vector2 world)
        {
            Marker = new Vector2(Mathf.Clamp(world.x, 0f, m_Data.WorldSize.x), Mathf.Clamp(world.y, 0f, m_Data.WorldSize.y));
            m_NextSearch = 0f;
        }

        public void ClearMarker()
        {
            Marker = null;
            m_NextSearch = 0f;
        }

        void Update()
        {
            Vector2 here = Position;
            if (Marker.HasValue && Vector2.Distance(here, Marker.Value) < k_Arrived)
            {
                ClearMarker();
                GameEvents.RaiseNotice("You have arrived");
            }
            FindWay(here);
        }

        void FindWay(Vector2 here)
        {
            Vector2? goal = Goal;
            if (m_Search != null && m_Search.IsCompleted)
            {
                if (m_Search.IsFaulted) Debug.LogException(m_Search.Exception);
                else if (goal == m_SearchGoal)
                {
                    m_Way.Clear();
                    m_Way.AddRange(m_Search.Result);
                    m_WayGoal = m_SearchGoal;
                }
                m_Search = null;
            }
            m_Ahead.Clear();
            if (goal == null || m_Costs == null || Vector2.Distance(here, goal.Value) < k_ShortWay)
            {
                m_Way.Clear();
                return;
            }
            bool lost = true;
            if (m_Way.Count > 1 && m_WayGoal == goal.Value)
            {
                lost = MapRoute.Nearest(m_Way, here, out int segment, out Vector2 point) > k_OffRoute;
                m_Ahead.Add(here);
                m_Ahead.Add(point);
                for (int i = segment + 1; i < m_Way.Count; i++) m_Ahead.Add(m_Way[i]);
            }
            if (!lost || m_Search != null || Time.unscaledTime < m_NextSearch) return;
            m_NextSearch = Time.unscaledTime + 1.5f;
            m_SearchGoal = goal.Value;
            byte[] costs = m_Costs;
            int width = m_Data.CostWidth;
            float cell = m_Data.WorldSize.x / width;
            Vector2 to = goal.Value;
            m_Search = Task.Run(() => MapRoute.Find(costs, width, cell, here, to));
        }
    }
}
