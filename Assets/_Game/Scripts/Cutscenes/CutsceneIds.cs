namespace Game.Cutscenes
{
    /// <summary>
    /// Predefined cutscene slots (Bible 21.5 naming CS_chapter_number_slug). Owner videos named
    /// "&lt;id&gt;.mp4" in Assets/StreamingAssets/Cutscenes/ play automatically; until then a placeholder plays.
    /// Order and triggers are PLACEHOLDER until the Owner's design document is converted.
    /// </summary>
    public static class CutsceneIds
    {
        public const string k_Laboratory = "CS_01_001_laboratory";
        public const string k_Helicopter = "CS_01_002_helicopter";
        public const string k_IslandArrival = "CS_01_003_island_arrival";
        public const string k_Party = "CS_01_004_party";
        public const string k_ForgottenJacket = "CS_01_005_forgotten_jacket";
        public const string k_CctvOutbreak = "CS_01_006_cctv_outbreak";

        public static readonly string[] k_All =
        {
            k_Laboratory, k_Helicopter, k_IslandArrival, k_Party, k_ForgottenJacket, k_CctvOutbreak,
        };
    }
}
