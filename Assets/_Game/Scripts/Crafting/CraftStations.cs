using System.Collections.Generic;
using Game.Inventory;
using Game.Survival;
using UnityEngine;

namespace Game.Crafting
{
    /// <summary>Which crafting stations stand near a place: kitchens, stoves and work benches that are in the world already.</summary>
    public static class CraftStations
    {
        public const float k_Reach = 3f;

        public static HashSet<string> Near(Vector3 position)
        {
            var found = new HashSet<string>();
            foreach (Collider c in Physics.OverlapSphere(position + Vector3.up, k_Reach, ~0, QueryTriggerInteraction.Ignore))
                if (SurvivalData.Loot.UseOf(c.transform, out _) is { } use && use.Station.Length > 0) found.Add(use.Station);
            return found;
        }

        /// <summary>How a station is called on screen.</summary>
        public static string Name(string station) => station switch { "kitchen" => "a stove or kitchen", "workbench" => "a workbench", _ => station };
    }
}
