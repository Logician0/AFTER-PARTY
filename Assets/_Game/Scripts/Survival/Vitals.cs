using UnityEngine;

namespace Game.Survival
{
    /// <summary>Food and water, 0 to 100. Pure C#, unit tested.</summary>
    public class Vitals
    {
        public const float k_Max = 100f;

        public float Food { get; private set; } = k_Max;
        public float Water { get; private set; } = k_Max;

        public void Set(float food, float water)
        {
            Food = Clean(food);
            Water = Clean(water);
        }

        static float Clean(float value) => float.IsNaN(value) ? k_Max : Mathf.Clamp(value, 0f, k_Max);

        public void Add(float food, float water) => Set(Food + food, Water + water);

        /// <summary>Uses up food and water for a time. Returns the health lost to hunger and thirst in it.</summary>
        public float Step(SurvivalTuning tuning, float seconds, bool sprinting)
        {
            if (!tuning.Enabled || seconds <= 0f) return 0f;
            float use = k_Max / 60f * seconds * (sprinting ? tuning.SprintFactor : 1f);
            Set(Food - use / tuning.FoodMinutes, Water - use / tuning.WaterMinutes);
            return ((Food <= 0f ? tuning.StarvePerSecond : 0f) + (Water <= 0f ? tuning.ThirstPerSecond : 0f)) * seconds;
        }

        public bool CanHeal(SurvivalTuning tuning) => tuning.Enabled && Food > tuning.HealAbove && Water > tuning.HealAbove;
        public bool IsLow(SurvivalTuning tuning) => tuning.Enabled && Mathf.Min(Food, Water) < tuning.LowLevel;

        /// <summary>Lifts both to at least a level (respawn).</summary>
        public void Lift(float level) => Set(Mathf.Max(Food, level), Mathf.Max(Water, level));
    }
}
