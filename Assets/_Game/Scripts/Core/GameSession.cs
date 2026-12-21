namespace Game.Core
{
    /// <summary>The two ways to play, chosen in the main menu.</summary>
    public enum GameMode { Story, Explore }

    /// <summary>What the player picked in the main menu; lives as long as the program runs.</summary>
    public static class GameSession
    {
        public const string k_BootScene = "Boot", k_MenuScene = "MainMenu";

        /// <summary>Story unless the menu says otherwise, so scenes opened straight from the editor play as always.</summary>
        public static GameMode Mode { get; set; } = GameMode.Story;

        /// <summary>Test and Explore: everything open, nothing written to the story save.</summary>
        public static bool Exploring => Mode == GameMode.Explore;

        /// <summary>The scene with the island (set by the Boot scene).</summary>
        public static string WorldScene { get; set; } = "Island";
    }
}
