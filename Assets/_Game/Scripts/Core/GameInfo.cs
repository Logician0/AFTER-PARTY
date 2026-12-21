namespace Game.Core
{
    /// <summary>Build wide identity constants.</summary>
    public static class GameInfo
    {
        public const string k_GameName = "After the Party";
        public const string k_Version = "0.0.1";

        /// <summary>Save file format version (Bible 28.1). Bump when the save schema changes.</summary>
        public const int k_SaveVersion = 1;
    }
}
