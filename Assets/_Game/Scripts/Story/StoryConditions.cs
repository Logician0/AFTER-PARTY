namespace Game.Story
{
    /// <summary>Pure condition checks shared by triggers and interactables.</summary>
    public static class StoryConditions
    {
        /// <summary>True when every required flag is set and no blocking flag is set. A null state only passes empty conditions.</summary>
        public static bool Met(StoryState state, string[] required, string[] blockedBy)
        {
            if (required != null)
                foreach (string flag in required)
                    if (!string.IsNullOrEmpty(flag) && (state == null || !state.Has(flag)))
                        return false;

            if (blockedBy != null && state != null)
                foreach (string flag in blockedBy)
                    if (state.Has(flag))
                        return false;

            return true;
        }
    }
}
