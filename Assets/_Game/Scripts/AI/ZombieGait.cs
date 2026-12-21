using Game.Characters;
using UnityEngine;

namespace Game.AI
{
    /// <summary>
    /// Makes some of the island's infected people runners and some crawlers. Which ones follows from their names, so
    /// it is the same in every game.
    /// </summary>
    public static class ZombieGait
    {
        public enum Kind { Walker, Runner, Crawler }

        public const float k_RunnerSpeed = 4.2f;   // slower than a sprinting player, faster than a walking one
        public const float k_CrawlerSpeed = 0.8f;  // the pace of the crawl clip (tools/art/blender_crawler_anims.py)
        const int k_RunnerPercent = 20, k_CrawlerPercent = 12;

        /// <summary>The kind that belongs to a zombie of a crowd.</summary>
        public static Kind Of(string crowd, string zombie)
        {
            uint hash = 2166136261;
            foreach (char c in crowd + "/" + zombie) hash = (hash ^ c) * 16777619;
            hash ^= hash >> 15; // names that differ only at the end must not give neighbours
            uint roll = hash * 2654435761 >> 8;
            roll %= 100;
            return roll < k_RunnerPercent ? Kind.Runner : roll < k_RunnerPercent + k_CrawlerPercent ? Kind.Crawler : Kind.Walker;
        }

        /// <summary>Gives a zombie its kind before it wakes. Animals, story actors and the mansion's zombies stay as they are.</summary>
        public static void Give(ZombieBrain brain)
        {
            Transform crowd = brain.transform.parent;
            if (crowd == null || !crowd.TryGetComponent(out ZombieCrowd _)) return;
            var visual = brain.GetComponentInChildren<CharacterVisual>(true);
            if (visual == null || visual.Definition == null || visual.Definition.Role != CharacterRole.Zombie
                || !visual.Definition.Id.StartsWith("zombie_")) return;
            Set(brain, Of(crowd.name, brain.name));
        }

        /// <summary>Makes a zombie move and fight like its kind.</summary>
        public static void Set(ZombieBrain brain, Kind kind)
        {
            if (kind == Kind.Runner)
                brain.ConfigureBody(k_RunnerSpeed, attackRange: 1.6f, damage: 8f, eyeHeight: 1.6f, windup: 0.5f, toppleOnDeath: false);
            else if (kind == Kind.Crawler)
            {
                brain.ConfigureBody(k_CrawlerSpeed, attackRange: 1.35f, damage: 8f, eyeHeight: 1.05f, windup: 0.75f, toppleOnDeath: false);
                brain.SetDancesWhenIdle(false);
                brain.gameObject.AddComponent<ZombieCrawler>();
            }
        }
    }
}
