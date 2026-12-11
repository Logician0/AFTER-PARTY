using System.Collections.Generic;
using System.Linq;
using Game.AI;
using Game.Characters;
using Game.Combat;
using Game.World;
using UnityEngine;
using UnityEngine.AI;
using Group = Game.EditorTools.Characters.ZombieAssets.Group;

namespace Game.EditorTools.Characters
{
    /// <summary>
    /// Places the island's zombies (D-130): each location gets a crowd dressed for what it was (resort guests in
    /// swimwear and party clothes, office workers in town, guards at industry and the lab). Deterministic seed.
    /// The crowds stay inactive until the outbreak flag, then wake by distance (<see cref="ZombieCrowd"/>).
    /// </summary>
    public static class ZombiePopulation
    {
        const int k_Seed = 4242;

        static readonly Dictionary<string, Group[]> k_Themes = new Dictionary<string, Group[]>
        {
            { "Main Resort", new[] { Group.Beach, Group.Party, Group.Party, Group.Casual, Group.Guard } },
            { "Yacht Marina", new[] { Group.Party, Group.Beach, Group.Business } },
            { "Reef Bay", new[] { Group.Beach, Group.Beach, Group.Casual } },
            { "Coastal Town", new[] { Group.Casual, Group.Casual, Group.Business, Group.Beach } },
            { "Island Medical Center", new[] { Group.Casual, Group.Business, Group.Guard } },
            { "Shopping District", new[] { Group.Casual, Group.Business, Group.Party, Group.Casual } },
            { "Industrial Complex", new[] { Group.Guard, Group.Casual } },
            { "Power Plant", new[] { Group.Guard, Group.Casual } },
            { "Rural Farm", new[] { Group.Casual } },
            { "Survivor Settlement", new[] { Group.Casual, Group.Guard } },
            { "Research Lab", new[] { Group.Guard, Group.Business } },
            { "Helipad", new[] { Group.Guard, Group.Business } },
        };

        /// <summary>Animal zombies by location (D-138): strays and guard dogs in town, K9 units at secured sites, farm stock.</summary>
        static readonly Dictionary<string, string[]> k_Animals = new Dictionary<string, string[]>
        {
            { "Main Resort", new[] { "labrador", "pitbull" } },
            { "Yacht Marina", new[] { "labrador" } },
            { "Reef Bay", new[] { "chimp", "chimp" } },
            { "Coastal Town", new[] { "pitbull", "pitbull", "labrador" } },
            { "Island Medical Center", new[] { "police_dog" } },
            { "Shopping District", new[] { "pitbull", "labrador" } },
            { "Industrial Complex", new[] { "police_dog", "pitbull" } },
            { "Power Plant", new[] { "police_dog" } },
            { "Rural Farm", new[] { "boar", "boar", "labrador" } },
            { "Survivor Settlement", new[] { "boar", "chimp" } },
            { "Research Lab", new[] { "police_dog", "police_dog", "chimp" } },
            { "Helipad", new[] { "police_dog" } },
        };

        /// <summary>Spawns the crowds; returns the (inactive) root.</summary>
        public static GameObject Build(WorldPlan plan)
        {
            var definitions = new Dictionary<string, CharacterDefinition>();
            foreach (var v in ZombieAssets.k_Variants) definitions[v.id] = ZombieAssets.Get(v.id);
            var root = new GameObject("Island Zombies (appear after CCTV outbreak)");
            var random = new System.Random(k_Seed);
            int total = 0;
            foreach (Location location in plan.Locations)
            {
                if (!k_Themes.TryGetValue(location.Name, out Group[] groups)) continue;
                var crowd = new GameObject("Crowd " + location.Name);
                crowd.transform.SetParent(root.transform, false);
                crowd.transform.position = location.Position;
                crowd.AddComponent<ZombieCrowd>().Configure(170f, 210f);
                int count = Mathf.Clamp(Mathf.RoundToInt(location.Size.x * location.Size.y / 900f), 4, 18);
                for (int i = 0, tries = 0; i < count && tries < count * 20; tries++)
                {
                    Rect pad = location.Pad;
                    var point = new Vector3(pad.xMin + 4f + (float)random.NextDouble() * (pad.width - 8f), location.Position.y,
                        pad.yMin + 4f + (float)random.NextDouble() * (pad.height - 8f));
                    // Not inside or under a building: nothing may stand above the spot.
                    if (Physics.SphereCast(point + Vector3.up * 40f, 0.5f, Vector3.down, out RaycastHit hit, 39.4f, ~0, QueryTriggerInteraction.Ignore)
                        && hit.point.y > location.Position.y + 0.3f) continue;
                    Group group = groups[random.Next(groups.Length)];
                    string[] ids = ZombieAssets.Ids(group);
                    string id = ids[random.Next(ids.Length)];
                    Spawn(crowd.transform, definitions[id], point, (float)random.NextDouble() * 360f, $"Zombie {id} {i + 1}",
                        dances: group == Group.Party && random.NextDouble() < 0.6);
                    i++;
                    total++;
                }
            }
            total += SpawnAnimals(plan, root.transform, random);
            total += SpawnWildPacks(plan, root.transform, random);
            root.SetActive(false);
            Debug.Log($"[ZombiePopulation] {total} zombies in {root.transform.childCount} crowds");
            return root;
        }

        /// <summary>
        /// Zombie animal packs in the jungle between the cities (Owner, D-146): every 220 to 380 m along the island
        /// roads outside the city cores, two or three boars, chimps or dogs a little off the road, waking by distance.
        /// </summary>
        static int SpawnWildPacks(WorldPlan plan, Transform root, System.Random random)
        {
            string[] kinds = { "boar", "boar", "chimp", "pitbull", "boar", "chimp" };
            int total = 0, packs = 0;
            foreach (List<Vector3> road in plan.Roads)
            {
                float next = 150f + (float)random.NextDouble() * 150f, walked = 0f;
                for (int i = 1; i < road.Count; i++)
                {
                    Vector3 a = road[i - 1], b = road[i];
                    float segment = Vector3.Distance(a, b);
                    while (walked + segment >= next)
                    {
                        Vector3 p = Vector3.Lerp(a, b, (next - walked) / segment);
                        next += 220f + (float)random.NextDouble() * 160f;
                        if (Game.World.DistrictMap.InCityCore(p.x, p.z) || plan.TryGetPad(p.x, p.z, 40f, out _)) continue;
                        Vector3 right = Vector3.Cross(Vector3.up, (b - a).normalized);
                        Vector3 centre = p + right * (random.NextDouble() < 0.5 ? -1f : 1f) * (12f + (float)random.NextDouble() * 10f);
                        var crowd = new GameObject($"Crowd Jungle Pack {++packs}");
                        crowd.transform.SetParent(root, false);
                        crowd.transform.position = centre;
                        crowd.AddComponent<ZombieCrowd>().Configure(120f, 160f);
                        int n = 2 + random.Next(2);
                        string kind = kinds[random.Next(kinds.Length)];
                        for (int k = 0; k < n; k++)
                        {
                            var spot = centre + new Vector3((float)random.NextDouble() * 8f - 4f, 0f, (float)random.NextDouble() * 8f - 4f);
                            spot.y = plan.Map.Sample(spot.x, spot.z);
                            if (spot.y < 1f) continue;
                            SpawnAnimal(crowd.transform, kind, spot, (float)random.NextDouble() * 360f, $"Animal {kind} jungle {packs}.{k + 1}");
                            total++;
                        }
                    }
                    walked += segment;
                }
            }
            return total;
        }

        static int SpawnAnimals(WorldPlan plan, Transform root, System.Random random)
        {
            int total = 0;
            foreach (Location location in plan.Locations)
            {
                if (!k_Animals.TryGetValue(location.Name, out string[] kinds)) continue;
                Transform crowd = root.Find("Crowd " + location.Name);
                if (crowd == null) continue;
                for (int i = 0; i < kinds.Length; i++)
                {
                    Rect pad = location.Pad;
                    var point = new Vector3(pad.xMin + 6f + (float)random.NextDouble() * (pad.width - 12f), location.Position.y,
                        pad.yMin + 6f + (float)random.NextDouble() * (pad.height - 12f));
                    if (Physics.SphereCast(point + Vector3.up * 40f, 0.8f, Vector3.down, out RaycastHit hit, 39.4f, ~0, QueryTriggerInteraction.Ignore)
                        && hit.point.y > location.Position.y + 0.3f) continue;
                    SpawnAnimal(crowd, kinds[i], point, (float)random.NextDouble() * 360f, $"Animal {kinds[i]} {i + 1}");
                    total++;
                }
            }
            return total;
        }

        /// <summary>One animal zombie: the same brain and health as a walker, tuned for its body (D-138).</summary>
        public static GameObject SpawnAnimal(Transform parent, string id, Vector3 position, float yaw, string name)
        {
            AnimalAssets.Kind kind = AnimalAssets.Find(id);
            CharacterDefinition definition = AnimalAssets.Get(id);
            var zombie = new GameObject(name);
            zombie.transform.SetParent(parent, true);
            zombie.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            float height = definition.Height;
            var agent = zombie.AddComponent<NavMeshAgent>();
            agent.radius = Mathf.Clamp(height * 0.4f, 0.3f, 0.7f);
            agent.height = height;
            agent.acceleration = 14f;
            agent.enabled = false; // direct steering outdoors until the island NavMesh (B-023)
            var capsule = zombie.AddComponent<CapsuleCollider>();
            capsule.direction = 2; // lying along the body
            capsule.radius = Mathf.Clamp(height * 0.35f, 0.25f, 0.6f);
            capsule.height = Mathf.Max(capsule.radius * 2f, height * 1.6f);
            capsule.center = new Vector3(0f, height * 0.55f, 0f);
            zombie.AddComponent<Health>().Configure(kind.Health);
            zombie.AddComponent<ZombieBrain>().ConfigureBody(kind.Chase, kind.Reach, kind.Damage, Mathf.Max(0.5f, height * 0.85f), kind.Windup,
                toppleOnDeath: definition.Animator is UnityEditor.Animations.AnimatorController c && c.layers[0].stateMachine.states
                    .Any(s => s.state.name == "Death" && s.state.speed == 0f));
            zombie.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(zombie.transform, false);
            visual.AddComponent<CharacterVisual>().Configure(definition, false);
            return zombie;
        }

        /// <summary>One zombie with brain, health, collider and its outfit (shared with the mansion's zombies).</summary>
        public static GameObject Spawn(Transform parent, CharacterDefinition definition, Vector3 position, float yaw, string name,
            bool dances, bool useNavMesh = false)
        {
            var zombie = new GameObject(name);
            zombie.transform.SetParent(parent, true);
            zombie.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var agent = zombie.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f;
            agent.height = definition.Height;
            agent.acceleration = 8f;
            agent.enabled = useNavMesh; // outdoors they steer directly until the island has a full NavMesh (B-023)
            var capsule = zombie.AddComponent<CapsuleCollider>();
            capsule.radius = 0.3f;
            capsule.height = definition.Height;
            capsule.center = new Vector3(0f, definition.Height * 0.5f, 0f);
            zombie.AddComponent<Health>().Configure(60f);
            zombie.AddComponent<ZombieBrain>().SetDancesWhenIdle(dances);
            zombie.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(zombie.transform, false);
            visual.AddComponent<CharacterVisual>().Configure(definition, false);
            return zombie;
        }
    }
}
