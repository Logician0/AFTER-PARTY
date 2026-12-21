using Game.Crafting;
using Game.Inventory;
using UnityEngine;

namespace Game.Survival
{
    /// <summary>The data assets of the survival loop, in Resources/Survival so every scene and build has them.</summary>
    public static class SurvivalData
    {
        static ItemCatalogue s_Items;
        static RecipeBook s_Recipes;
        static LootTables s_Loot;
        static SurvivalTuning s_Tuning;

        public static ItemCatalogue Items => Get(ref s_Items, "SO_Items");
        public static RecipeBook Recipes => Get(ref s_Recipes, "SO_Recipes");
        public static LootTables Loot => Get(ref s_Loot, "SO_Loot");
        public static SurvivalTuning Tuning => Get(ref s_Tuning, "SO_SurvivalTuning");

        static T Get<T>(ref T asset, string name) where T : ScriptableObject
        {
            if (asset == null) asset = Resources.Load<T>("Survival/" + name);
            return asset;
        }
    }
}
