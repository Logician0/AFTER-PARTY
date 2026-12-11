using System;

namespace Game.Core
{
    /// <summary>Small global event bus (Bible 4.5). Systems publish here instead of referencing each other.</summary>
    public static class GameEvents
    {
        /// <summary>A story flag was set. Argument: flag id.</summary>
        public static event Action<string> StoryFlagSet;

        /// <summary>A cutscene started. Argument: cutscene id.</summary>
        public static event Action<string> CutsceneStarted;

        /// <summary>A cutscene ended (finished or skipped). Argument: cutscene id.</summary>
        public static event Action<string> CutsceneFinished;

        /// <summary>The interaction prompt changed. Argument: text, or null to hide it.</summary>
        public static event Action<string> InteractionPromptChanged;

        /// <summary>The active objective text changed. Argument: text, or null when there is none.</summary>
        public static event Action<string> ObjectiveChanged;

        /// <summary>The player died.</summary>
        public static event Action PlayerDied;

        /// <summary>The player respawned after death.</summary>
        public static event Action PlayerRespawned;

        /// <summary>A loud sound at a position with a radius in metres (gunshots). Zombies inside it are alerted.</summary>
        public static event Action<UnityEngine.Vector3, float> NoiseMade;

        /// <summary>Short message for the player (soft boundaries, hints), shown a few seconds.</summary>
        public static event Action<string> Notice;
        public static void RaiseNotice(string text) => Notice?.Invoke(text);

        public static void RaiseStoryFlagSet(string flag) => StoryFlagSet?.Invoke(flag);
        public static void RaiseCutsceneStarted(string id) => CutsceneStarted?.Invoke(id);
        public static void RaiseCutsceneFinished(string id) => CutsceneFinished?.Invoke(id);
        public static void RaiseInteractionPromptChanged(string text) => InteractionPromptChanged?.Invoke(text);
        public static void RaiseObjectiveChanged(string text) => ObjectiveChanged?.Invoke(text);
        public static void RaisePlayerDied() => PlayerDied?.Invoke();
        public static void RaisePlayerRespawned() => PlayerRespawned?.Invoke();
        public static void RaiseNoise(UnityEngine.Vector3 position, float radius) => NoiseMade?.Invoke(position, radius);

        /// <summary>Clears all listeners. Used by tests and on returning to the main menu.</summary>
        public static void Reset()
        {
            StoryFlagSet = null;
            CutsceneStarted = null;
            CutsceneFinished = null;
            InteractionPromptChanged = null;
            ObjectiveChanged = null;
            PlayerDied = null;
            PlayerRespawned = null;
            NoiseMade = null;
            Notice = null;
        }
    }
}
