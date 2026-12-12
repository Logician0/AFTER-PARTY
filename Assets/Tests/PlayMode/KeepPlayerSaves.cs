using Game.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Runs once before any PlayMode test: saves stay in memory, so a test run never writes over the save file of somebody
    /// who plays the game on this computer.
    /// </summary>
    [SetUpFixture]
    public sealed class KeepPlayerSaves
    {
        [OneTimeSetUp]
        public void KeepSavesInMemory() => SaveManager.WriteToDisk = false;
    }
}
