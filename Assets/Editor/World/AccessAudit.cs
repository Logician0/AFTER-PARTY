using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.World;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Can a person get into every building? Floods the ground a walking player can cover (body 0.33 m wide and
    /// 1.8 m tall, steps up to 0.45 m) from outside each front door, and reports every door it cannot get through.
    /// Run with tools/unity.sh audit-access after a world build; it also takes the few shut in city buildings out. Mission placement uses the same flood.
    /// </summary>
    public static class AccessAudit
    {
        const float k_Radius = 0.33f, k_Height = 1.8f, k_Step = 0.45f;

        /// <summary>More shut in city buildings than this is a planning fault, not a few odd corners.</summary>
        const int k_MostRemoved = 25;

        /// <summary>Report of the last run, one line per sealed building.</summary>
        public const string k_Report = "Logs/access_audit.txt";

        public static void Run()
        {
            EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            foreach (string tile in Directory.GetFiles("Assets/_Game/Scenes/World/Tiles", "*.unity"))
                if (!Path.GetFileName(tile).StartsWith("._")) EditorSceneManager.OpenScene(tile, OpenSceneMode.Additive);
            Physics.SyncTransforms();
            BuildingEntrance[] all = Object.FindObjectsByType<BuildingEntrance>(FindObjectsSortMode.None);
            var sealedDoors = new List<string>();
            var shutLots = new List<GameObject>();
            var kinds = new Dictionary<string, (int total, int bad)>();
            foreach (BuildingEntrance e in all)
            {
                string kind = System.Text.RegularExpressions.Regex.Replace(e.name, @"_\d+_", "_");
                kinds.TryGetValue(kind, out (int total, int bad) tally);
                tally.total++;
                string problem = Problem(e);
                if (problem != null)
                {
                    tally.bad++;
                    if (e.transform.parent != null && e.name.StartsWith("CityLibrary")) shutLots.Add(e.transform.parent.gameObject);
                    sealedDoors.Add($"{Trail(e.transform)} at {e.DoorWorld:F1}: {problem}");
                }
                kinds[kind] = tally;
            }
            File.WriteAllLines(k_Report, sealedDoors);
            foreach (KeyValuePair<string, (int total, int bad)> k in kinds.Where(k => k.Value.bad > 0).OrderByDescending(k => k.Value.bad))
                Debug.Log($"[AccessAudit] {k.Key}: {k.Value.bad} of {k.Value.total} sealed");
            Debug.Log($"[AccessAudit] {all.Length - sealedDoors.Count} of {all.Length} front doors can be walked through");
            if (shutLots.Count == 0) return;
            if (shutLots.Count > k_MostRemoved)
            {
                Debug.LogError($"[AccessAudit] {shutLots.Count} city buildings are shut in: fix the planner, none removed");
                return;
            }
            // A handful of infill buildings end up on ground nobody can walk to: the city does without them.
            UnityEngine.SceneManagement.Scene island = shutLots[0].scene;
            foreach (GameObject lot in shutLots) Object.DestroyImmediate(lot);
            EditorSceneManager.MarkSceneDirty(island);
            EditorSceneManager.SaveScene(island);
            Debug.Log($"[AccessAudit] removed {shutLots.Count} shut in city buildings");
        }

        static string Trail(Transform t) => t.parent != null ? t.parent.name + "/" + t.name : t.name;

        /// <summary>Why a person cannot walk in, or null when they can.</summary>
        static string Problem(BuildingEntrance e)
        {
            Vector3 inside = e.DoorWorld - e.OutWorld * 1.2f;
            if (!Stand(inside + Vector3.up * 0.1f, out Vector3 start, out string blocker)) return "no room behind the door (" + blocker + ")";
            Vector3 right = Vector3.Cross(Vector3.up, e.OutWorld);
            float best = 0f;
            foreach (Vector3 p in Flood(start, e.OutWorld, right, 0.4f, c => Vector3.Dot(c - e.DoorWorld, e.OutWorld) > -1.7f && (c - e.DoorWorld).sqrMagnitude < 14f * 14f))
            {
                best = Mathf.Max(best, Vector3.Dot(p - e.DoorWorld, e.OutWorld));
                if (best >= 6.5f) return null;
            }
            Vector3 stuck = e.DoorWorld + e.OutWorld * (best + 0.4f);
            string why = Stand(stuck + Vector3.up * 0.1f, out Vector3 at, out string hit) ? $"step of {at.y - e.DoorWorld.y:F2} m" : hit;
            return $"stopped {best:F1} m out ({why}); ground in front {Profile(e)}";
        }

        /// <summary>Heights of the terrain against the floor every metre from the door, and what else lies on the way.</summary>
        static string Profile(BuildingEntrance e)
        {
            var parts = new List<string>();
            for (float t = 0.5f; t < 11f; t += 1f)
            {
                Vector3 p = e.DoorWorld + e.OutWorld * t;
                string ground = "none";
                var others = new List<string>();
                foreach (RaycastHit hit in Physics.RaycastAll(p + Vector3.up * 40f, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                {
                    float y = hit.point.y - e.DoorWorld.y;
                    if (hit.collider is TerrainCollider) ground = y.ToString("F1");
                    else if (Mathf.Abs(y) < 2.5f) others.Add($"{hit.collider.name.Split('_').Last()} {y:F1}");
                }
                parts.Add(others.Count > 0 ? $"{ground} ({string.Join(", ", others)})" : ground);
            }
            return string.Join(" | ", parts);
        }

        /// <summary>The ground under a point and whether a person fits there.</summary>
        static bool Stand(Vector3 near, out Vector3 ground, out string blocker)
        {
            ground = near;
            blocker = "no ground";
            if (!Physics.Raycast(near + Vector3.up * 0.9f, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore)) return false;
            ground = hit.point;
            Collider[] hits = Physics.OverlapCapsule(ground + Vector3.up * (k_Step + k_Radius), ground + Vector3.up * (k_Height - k_Radius), k_Radius, ~0, QueryTriggerInteraction.Ignore);
            blocker = hits.Length > 0 ? hits[0].name : null;
            return hits.Length == 0;
        }

        /// <summary>
        /// Every spot a person can walk to from a start point, on a grid along two directions, nearest first. Follows
        /// stairs, so several storeys can come back from one flood.
        /// </summary>
        public static IEnumerable<Vector3> Flood(Vector3 start, Vector3 forward, Vector3 right, float cell, System.Func<Vector3, bool> within)
        {
            var seen = new HashSet<Vector3Int> { Vector3Int.zero };
            var open = new Queue<(Vector2Int at, Vector3 p)>();
            open.Enqueue((Vector2Int.zero, start));
            yield return start;
            while (open.Count > 0)
            {
                (Vector2Int at, Vector3 p) = open.Dequeue();
                foreach (Vector2Int d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    Vector2Int n = at + d;
                    Vector3 to = start + forward * (n.y * cell) + right * (n.x * cell);
                    to.y = p.y;
                    if (!within(to) || !Stand(to, out Vector3 ground, out _) || Mathf.Abs(ground.y - p.y) > k_Step) continue;
                    var key = new Vector3Int(n.x, Mathf.RoundToInt((ground.y - start.y) / 1.6f), n.y);
                    if (!seen.Add(key)) continue;
                    open.Enqueue((n, ground));
                    yield return ground;
                }
            }
        }
    }
}
