using System.Collections.Generic;
using System.Linq;
using Game.World;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools.World
{
    public static partial class WorldScreenshots
    {
        /// <summary>The ready made models outdoors (D-158) and how far back the camera stands, in sizes of the model.</summary>
        static readonly (string id, float back)[] k_Models =
        {
            ("play_tower", 1.5f), ("fountain_tiered", 2f), ("gazebo_round", 1.8f), ("gazebo_picnic", 2f), ("patio_set", 2f), ("food_cart", 2f), ("street_stall", 2f),
            ("bus_stop", 2f), ("traffic_light", 2f), ("billboard_big", 1.7f), ("vending_machine", 2.5f), ("ticket_gate", 3f), ("shipping_container", 1.7f),
            ("gas_pump", 4f), ("sunchair", 4f), ("yacht_large", 1.2f), ("rowing_boat", 2.2f), ("lifeguard_tower", 1.5f), ("watch_tower", 1.6f), ("radio_tower", 1.1f),
            ("house_atelier", 1.6f), ("house_brooklyn", 1.6f), ("villa_white", 1.1f), ("villa_pool", 1.1f), ("tower_flats", 1.5f), ("golf_cart", 2.2f),
        };

        /// <summary>
        /// One picture of each ready made model where it stands on the island. <c>-only id,id</c> takes some of them;
        /// <c>-lots Park:1,Plaza:0</c> first builds those kinds of city lot again, in place: the island uses their
        /// prefabs, so a change to a lot is seen everywhere without a world build. <c>-views name:x:z:yaw,...</c> adds pictures
        /// at eye height from places on the map.
        /// </summary>
        public static void CaptureModels()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string Option(string name) { int i = System.Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            string lots = Option("-lots");
            if (lots != null)
                foreach (string lot in lots.Split(','))
                {
                    string[] p = lot.Split(':');
                    LocationBuilder.RebuildLot((LotKind)System.Enum.Parse(typeof(LotKind), p[0]), int.Parse(p[1]));
                }
            string[] only = Option("-only")?.Split(',');
            foreach ((string id, float _) in k_Models) if (only == null || only.Contains(id)) InteriorProps.Prefab(id); // a model converted again
            EditorSceneManager.OpenScene(MansionSliceBuilder.k_IslandScenePath, OpenSceneMode.Single);
            foreach (string view in Option("-views")?.Split(',') ?? new string[0])
            {
                string[] p = view.Split(':');
                float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
                EyeShot("view_" + p[0], new Vector3(F(1), 0f, F(2)), F(3));
            }
            Dictionary<string, List<Transform>> standing = Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.InstanceID).GroupBy(g => g.name).ToDictionary(g => g.Key, g => g.Select(x => x.transform).ToList());
            int shots = 0;
            foreach ((string id, float back) in k_Models)
            {
                if (only != null && !only.Contains(id)) continue;
                if (!standing.TryGetValue(id, out List<Transform> all)) { Debug.LogWarning($"[WorldScreenshots] {id}: stands nowhere"); continue; }
                Transform best = null;
                Vector3 from = default, at = default;
                float clearest = -1f;
                foreach (Transform t in all.Take(12))
                {
                    LoadAround(t.position);
                    Physics.SyncTransforms();
                    Bounds b = t.GetComponentInChildren<Renderer>().bounds;
                    float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
                    foreach (float turn in new[] { -35f, 35f, 0f, -70f, 70f })
                    {
                        Vector3 look = t.rotation * Quaternion.Euler(0f, turn, 0f) * Vector3.forward; // models face -z
                        Vector3 eye = b.center - look * (size * back + 1f);
                        eye.y = Mathf.Max(b.min.y + Mathf.Clamp(b.size.y * 0.4f, 1.7f, 12f), b.center.y < Ground(b.center) - 3f ? float.MinValue : Ground(eye) + 1.6f); // stations lie under the ground
                        Vector3 way = b.center - eye;
                        float free = Physics.Raycast(eye, way.normalized, out RaycastHit hit, way.magnitude) ? (hit.transform.IsChildOf(t) ? 1f : hit.distance / way.magnitude) : 1f;
                        if (Physics.CheckSphere(eye, 0.3f)) free *= 0.3f;
                        if (free <= clearest) continue;
                        (clearest, best, from, at) = (free, t, eye, b.center);
                    }
                    if (clearest >= 1f) break;
                }
                Shot("model_" + id, from, Quaternion.LookRotation(at - from), 55f);
                Debug.Log($"[WorldScreenshots] {id}: {all.Count} on the island, pictured at {best.position}");
                shots++;
            }
            Debug.Log($"[WorldScreenshots] Wrote {shots} model shots to {k_Folder}");
        }

        /// <summary>A picture at eye height from a point of the map, with the land round it loaded.</summary>
        public static void EyeShot(string name, Vector3 at, float yaw)
        {
            LoadAround(at);
            at.y = Ground(at) + 1.68f;
            Shot(name, at, Quaternion.Euler(0f, yaw, 0f), 60f);
        }

        static float Ground(Vector3 p)
        {
            foreach (Terrain t in Terrain.activeTerrains)
            {
                Vector3 o = t.transform.position, s = t.terrainData.size;
                if (p.x >= o.x && p.z >= o.z && p.x <= o.x + s.x && p.z <= o.z + s.z) return t.SampleHeight(p) + o.y;
            }
            return float.MinValue;
        }
    }
}
