using UnityEngine;

namespace Game.Survival
{
    /// <summary>All numbers of hunger, thirst and healing (Bible 10.1, 10.8).</summary>
    [CreateAssetMenu(menuName = "Game/Survival/Tuning", fileName = "SO_SurvivalTuning")]
    public class SurvivalTuning : ScriptableObject
    {
        [Tooltip("Off: no hunger, thirst or healing over time (the master spec calls them optional).")]
        public bool Enabled = true;

        [Header("Drain")]
        [Tooltip("Real minutes from full to empty.")]
        [Min(0.1f)] public float FoodMinutes = 45f;
        [Min(0.1f)] public float WaterMinutes = 30f;
        [Min(1f)] public float SprintFactor = 1.5f;

        [Header("Low")]
        [Tooltip("Below this the player is warned and gets stamina back more slowly.")]
        [Range(0f, 100f)] public float LowLevel = 25f;
        [Range(0f, 1f)] public float LowStaminaSlowdown = 0.5f;

        [Header("Empty")]
        [Min(0f)] public float StarvePerSecond = 1f;
        [Min(0f)] public float ThirstPerSecond = 1.5f;
        [Tooltip("Hunger and thirst hurt in blows this many seconds apart.")]
        [Min(0.1f)] public float HurtEvery = 4f;

        [Header("Healing over time")]
        [Tooltip("Both must be above this.")]
        [Range(0f, 100f)] public float HealAbove = 50f;
        [Min(0f)] public float HealPerSecond = 0.5f;
        [Tooltip("Seconds after the last hit.")]
        [Min(0f)] public float HealDelay = 8f;

        [Header("After death")]
        [Tooltip("Food and water are at least this after a respawn, so nobody starves again at once.")]
        [Range(1f, 100f)] public float RespawnLevel = 50f;
    }
}
