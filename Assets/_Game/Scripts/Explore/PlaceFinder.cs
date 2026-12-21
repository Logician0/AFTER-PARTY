using System;
using System.Collections.Generic;
using Game.UI;
using UnityEngine;

namespace Game.Explore
{
    /// <summary>Which places of the map the teleport list shows, and in which order. Pure and tested.</summary>
    public static class PlaceFinder
    {
        static readonly char[] k_Space = { ' ' };

        /// <summary>
        /// Without a search: the main places first, then the other named ones, by name. With one: every place that has all
        /// the words in its name or kind, the main ones first, then the nearest.
        /// </summary>
        public static List<MapPlace> Find(IReadOnlyList<MapPlace> places, string search, Vector2 from)
        {
            string[] words = (search ?? "").Split(k_Space, StringSplitOptions.RemoveEmptyEntries);
            var found = new List<MapPlace>();
            foreach (MapPlace place in places)
                if (words.Length == 0 ? place.Story || place.Tier <= MapTier.Place : Has(place, words)) found.Add(place);
            found.Sort((a, b) =>
            {
                int main = (a.Tier != MapTier.Main).CompareTo(b.Tier != MapTier.Main);
                if (main != 0) return main;
                int next = words.Length == 0 ? string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase) : 0;
                return next != 0 ? next : (a.World - from).sqrMagnitude.CompareTo((b.World - from).sqrMagnitude);
            });
            return found;
        }

        static bool Has(MapPlace place, string[] words)
        {
            string text = place.Name + " " + MapData.IconName(place.Icon);
            foreach (string word in words)
                if (text.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }
    }
}
