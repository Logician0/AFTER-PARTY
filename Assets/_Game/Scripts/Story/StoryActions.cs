using System;
using Game.Core;
using Game.Cutscenes;

namespace Game.Story
{
    /// <summary>Shared "play a cutscene, then set flags" step used by triggers and interactables.</summary>
    public static class StoryActions
    {
        public static void PlayThenSetFlags(string cutsceneId, string[] setFlags, Action then = null)
        {
            void Finish()
            {
                StoryState state = Services.Get<StoryState>();
                if (state != null && setFlags != null)
                    foreach (string flag in setFlags)
                        state.Set(flag);
                then?.Invoke();
            }

            if (!string.IsNullOrEmpty(cutsceneId) && Services.TryGet(out CutscenePlayer player))
                player.Play(cutsceneId, Finish);
            else
                Finish();
        }
    }
}
