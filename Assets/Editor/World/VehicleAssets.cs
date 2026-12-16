using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.World;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Wrecked and abandoned vehicles (D-138) from the Owner approved CC-BY Sketchfab models, converted by
    /// tools/art/blender_sketchfab.py: one static prefab each (URP materials from the manifest, a box collider,
    /// culled when small on screen), then placed along the island's roads and at locations with a fixed seed.
    /// </summary>
    public static class VehicleAssets
    {
        const string k_Root = "Assets/_Game/Art/Vehicles";
        const int k_Seed = 7319;

        /// <summary>Road traffic left where it stopped: crashed, abandoned and burnt cars.</summary>
        static readonly string[] k_RoadWrecks =
        {
            "wreck_suv_crashed", "wreck_sedan_abandoned", "wreck_pickup_rusty", "wreck_sedan_burnt", "wreck_wagon_burnt",
            "wreck_sedan_gutted", "jeep_offroad", "wreck_sedan_abandoned", "wreck_suv_crashed",
        };

        /// <summary>Vehicles that belong to a place.</summary>
        static readonly Dictionary<string, string[]> k_AtLocations = new Dictionary<string, string[]>
        {
            { "Main Resort", new[] { "golf_cart", "golf_cart", "golf_cart", "wreck_sedan_abandoned" } },
            { "Golf Resort", new[] { "golf_cart", "golf_cart", "golf_cart", "golf_cart" } },
            { "Yacht Marina", new[] { "golf_cart", "jeep_offroad", "wreck_suv_crashed" } },
            { "Coastal Town", new[] { "bus_destroyed", "wreck_police_burnt", "wreck_sedan_burnt", "wreck_pickup_rusty" } },
            { "Island Medical Center", new[] { "ambulance", "ambulance", "wreck_police_burnt2" } },
            { "Shopping District", new[] { "bus_destroyed", "wreck_sedan_gutted", "wreck_wagon_burnt", "wreck_sedan_abandoned" } },
            { "Industrial Complex", new[] { "wreck_pickup_rusty", "wreck_pickup_rusty" } },
            { "Power Plant", new[] { "wreck_pickup_rusty" } },
            { "Rural Farm", new[] { "wreck_pickup_rusty", "jeep_offroad" } },
            { "Survivor Settlement", new[] { "wreck_police_burnt", "bus_destroyed" } },
            { "Research Lab", new[] { "wreck_police_burnt2", "jeep_offroad", "ambulance" } },
            { "Helipad", new[] { "heli_crashed" } },
        };

        static readonly string[] k_All =
        {
            "wreck_suv_crashed", "wreck_sedan_abandoned", "wreck_pickup_rusty", "wreck_sedan_burnt", "wreck_wagon_burnt",
            "wreck_police_burnt", "wreck_police_burnt2", "wreck_sedan_gutted", "ambulance", "heli_crashed",
            "bus_destroyed", "jeep_offroad",
        };

        [MenuItem("Game/World/Build Vehicle Prefabs")]
        public static Dictionary<string, GameObject> BuildPrefabs()
        {
            var result = new Dictionary<string, GameObject>();
            foreach (string id in k_All) result[id] = BuildPrefab(id);
            result["golf_cart"] = InteriorProps.Prefab("golf_cart"); // the same cart as on the course (D-158)
            AssetDatabase.SaveAssets();
            return result;
        }

        static GameObject BuildPrefab(string id)
        {
            string folder = $"{k_Root}/{id}";
            ImportedModels.Manifest manifest = ImportedModels.Read(folder, id);
            string fbx = $"{folder}/{id}.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
            if (importer == null) throw new FileNotFoundException("[VehicleAssets] Missing " + fbx);
            if (importer.animationType != ModelImporterAnimationType.None || importer.importAnimation)
            {
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.SaveAndReimport();
            }

            var root = new GameObject("VEH_" + id);
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in renderers)
                r.sharedMaterials = r.sharedMaterials.Select(m =>
                    ImportedModels.Build(folder, id, ImportedModels.Find(manifest, m != null ? m.name : ""), false)).ToArray();

            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
            model.transform.position -= Vector3.up * bounds.min.y; // lowest point (the tyres) on the pivot
            bounds.center -= Vector3.up * bounds.min.y;
            var box = root.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = new Vector3(bounds.size.x * 0.92f, bounds.size.y * 0.85f, bounds.size.z * 0.95f);

            var lod = root.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(id == "heli_crashed" || id == "bus_destroyed" ? 0.012f : 0.02f, renderers) });
            lod.RecalculateBounds();
            GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            foreach (Transform t in root.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;

            Directory.CreateDirectory($"{k_Root}/Prefabs");
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{k_Root}/Prefabs/VEH_{id}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// Places wrecks on the roads (one every 140 to 260 m, pushed to the verge and skewed, with an occasional
        /// two or three car pile-up) and the vehicles that belong to locations. Returns the root.
        /// </summary>
        public static GameObject Place(WorldPlan plan)
        {
            Dictionary<string, GameObject> prefabs = BuildPrefabs();
            var random = new System.Random(k_Seed);
            var root = new GameObject("Vehicles (wrecked and abandoned)");
            var roads = new GameObject("Road Wrecks").transform;
            roads.SetParent(root.transform, false);
            int count = 0;
            foreach (List<Vector3> road in plan.Roads)
            {
                float next = 60f + (float)random.NextDouble() * 120f, walked = 0f;
                for (int i = 1; i < road.Count; i++)
                {
                    Vector3 a = road[i - 1], b = road[i];
                    float segment = Vector3.Distance(a, b);
                    while (walked + segment >= next)
                    {
                        Vector3 p = Vector3.Lerp(a, b, (next - walked) / segment);
                        Vector3 along = (b - a).normalized;
                        int cars = random.NextDouble() < 0.18 ? 2 + random.Next(2) : 1;
                        for (int c = 0; c < cars; c++)
                        {
                            float side = random.NextDouble() < 0.5 ? -1f : 1f;
                            Vector3 right = Vector3.Cross(Vector3.up, along).normalized;
                            Vector3 spot = p + right * side * (1.8f + (float)random.NextDouble() * 2.2f) + along * (c * 5.5f);
                            float yaw = Quaternion.LookRotation(along).eulerAngles.y + (random.NextDouble() < 0.5 ? 0f : 180f)
                                        + (float)(random.NextDouble() - 0.5) * (cars > 1 ? 120f : 50f);
                            string id = k_RoadWrecks[random.Next(k_RoadWrecks.Length)];
                            if (Put(plan, prefabs[id], roads, spot, yaw, $"{id} road {count}")) count++;
                        }
                        next += 140f + (float)random.NextDouble() * 120f;
                    }
                    walked += segment;
                }
            }

            foreach (Location location in plan.Locations)
            {
                if (!k_AtLocations.TryGetValue(location.Name, out string[] ids)) continue;
                var group = new GameObject(location.Name).transform;
                group.SetParent(root.transform, false);
                Rect pad = location.Pad;
                foreach (string id in ids)
                {
                    for (int tries = 0; tries < 25; tries++)
                    {
                        var spot = new Vector3(pad.xMin + 8f + (float)random.NextDouble() * (pad.width - 16f), 0f,
                            pad.yMin + 8f + (float)random.NextDouble() * (pad.height - 16f));
                        if (Put(plan, prefabs[id], group, spot, (float)random.NextDouble() * 360f, $"{id} {location.Name}"))
                        {
                            count++;
                            break;
                        }
                    }
                }
            }
            Debug.Log($"[VehicleAssets] {count} vehicles placed");
            return root;
        }

        /// <summary>Sets a vehicle on the ground, tilted to the slope; refuses spots under or inside buildings, in water or near the mansion.</summary>
        /// <summary>Abandoned cars along city kerbs, parallel to the street, after the outbreak (D-146).</summary>
        public static int PlaceStreetCars(WorldPlan plan, Transform city)
        {
            Dictionary<string, GameObject> prefabs = BuildPrefabs();
            var random = new System.Random(k_Seed + 17);
            var parent = new GameObject("Street Cars").transform;
            parent.SetParent(city, false);
            int count = 0;
            foreach (List<Vector3> street in plan.City.Streets)
            {
                float total = (street.Count - 1) * 10f;
                for (float s = 10f; s < total - 10f && count < 450; s += 11f)
                {
                    if (random.NextDouble() > 0.14) continue;
                    float side = random.NextDouble() < 0.5 ? -1f : 1f;
                    Vector3 a = CityPlanner.At(street, s), d = CityPlanner.At(street, s + 2f) - CityPlanner.At(street, s - 2f);
                    var right = new Vector3(d.z, 0f, -d.x).normalized;
                    Vector3 spot = a + right * side * (CityPlanner.k_StreetHalf - 1.4f);
                    float yaw = Quaternion.LookRotation(new Vector3(d.x, 0f, d.z)).eulerAngles.y + (side > 0f ? 0f : 180f) + (float)(random.NextDouble() - 0.5) * 8f;
                    string id = k_RoadWrecks[random.Next(k_RoadWrecks.Length)];
                    if (Put(plan, prefabs[id], parent, spot, yaw, $"{id} street {count}")) count++;
                }
            }
            return count;
        }

        /// <summary>Abandoned cars left in car park bays (D-147).</summary>
        public static int PlaceParked(WorldPlan plan, Transform city, List<(Vector3 at, float yaw)> bays)
        {
            Dictionary<string, GameObject> prefabs = BuildPrefabs();
            var random = new System.Random(k_Seed + 29);
            var parent = new GameObject("Parked Cars").transform;
            parent.SetParent(city, false);
            int count = 0;
            foreach ((Vector3 at, float yaw) in bays)
            {
                string id = k_RoadWrecks[random.Next(k_RoadWrecks.Length)];
                if (Put(plan, prefabs[id], parent, at, yaw + (float)(random.NextDouble() - 0.5) * 6f, $"{id} parked {count}", at.y + 0.02f)) count++;
            }
            return count;
        }

        /// <summary>Places a wreck on the ground (or on a given surface height, skipping the clearance check: car park bays).</summary>
        static bool Put(WorldPlan plan, GameObject prefab, Transform parent, Vector3 spot, float yaw, string name, float surface = float.NaN)
        {
            bool bay = !float.IsNaN(surface);
            float y = bay ? surface + 0.06f : plan.Map.Sample(spot.x, spot.z);
            if (y < 0.6f) return false;                                                      // beach edge and sea
            if ((spot - plan.MansionSite).sqrMagnitude < 70f * 70f) return false;            // the mansion grounds stay clean
            spot.y = y - 0.06f; // settle the tyres into the road surface, never above it
            if (!bay && Physics.CheckSphere(spot + Vector3.up * 1.2f, 2.8f, ~0, QueryTriggerInteraction.Ignore)) return false; // buildings, other wrecks
            Vector3 n = Normal(plan.Map, spot.x, spot.z);
            if (bay) n = Vector3.up;
            if (n.y < 0.9f) return false;                                                    // too steep
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(spot, Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, yaw, 0f));
            Physics.SyncTransforms();
            return true;
        }

        static Vector3 Normal(IslandMap map, float x, float z)
        {
            const float d = 2f;
            float hx = map.Sample(x + d, z) - map.Sample(x - d, z), hz = map.Sample(x, z + d) - map.Sample(x, z - d);
            return new Vector3(-hx, 2f * d, -hz).normalized;
        }
    }
}
