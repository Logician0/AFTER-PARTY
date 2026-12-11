using System.Collections.Generic;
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
            root.SetActive(false);
            Debug.Log($"[ZombiePopulation] {total} zombies in {root.transform.childCount} crowds");
            return root;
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
