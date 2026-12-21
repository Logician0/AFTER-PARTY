using System;
using System.Collections.Generic;
using Game.Inventory;
using Game.Story;
using UnityEngine;

namespace Game.Crafting
{
    [Serializable]
    public class Recipe
    {
        public string Id = "";
        [Tooltip("Shown in the list. Empty: the name of what it makes.")]
        public string Name = "";
        public ItemStack Output;
        public List<ItemStack> Ingredients = new List<ItemStack>();
        [Tooltip("Station id the player must stand at (see SO_Loot, Props). Empty: by hand.")]
        public string Station = "";
        [Tooltip("Story flag that makes the recipe known. Empty: always known.")]
        public string RequiredFlag = "";
    }

    /// <summary>Why something can or cannot be made now.</summary>
    public enum CraftState { Ready, Unknown, NoStation, MissingItems, NoRoom }

    /// <summary>Every recipe (Resources/Survival/SO_Recipes). Adding one needs no code.</summary>
    [CreateAssetMenu(menuName = "Game/Survival/Recipe Book", fileName = "SO_Recipes")]
    public class RecipeBook : ScriptableObject
    {
        [SerializeField] List<Recipe> m_Recipes = new List<Recipe>();
        public IReadOnlyList<Recipe> Recipes => m_Recipes;

        public static CraftState Check(Recipe recipe, ItemBag bag, ICollection<string> stations, StoryState story)
        {
            if (!string.IsNullOrEmpty(recipe.RequiredFlag) && story?.Has(recipe.RequiredFlag) != true) return CraftState.Unknown;
            foreach (ItemStack part in recipe.Ingredients) if (bag.Count(part.Id) < part.Count) return CraftState.MissingItems;
            if (!string.IsNullOrEmpty(recipe.Station) && (stations == null || !stations.Contains(recipe.Station))) return CraftState.NoStation;
            return bag.CanExchange(recipe.Ingredients, recipe.Output) ? CraftState.Ready : CraftState.NoRoom;
        }

        /// <summary>Makes a recipe once: ingredients out and result in, or nothing at all.</summary>
        public static CraftState Craft(Recipe recipe, ItemBag bag, ICollection<string> stations, StoryState story)
        {
            CraftState state = Check(recipe, bag, stations, story);
            if (state == CraftState.Ready && !bag.TryExchange(recipe.Ingredients, recipe.Output)) return CraftState.MissingItems;
            return state;
        }
    }
}
