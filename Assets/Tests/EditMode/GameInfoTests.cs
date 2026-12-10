using Game.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Phase 0 smoke test: proves the test pipeline and runtime assembly compile and run.</summary>
    public class GameInfoTests
    {
        [Test]
        public void VersionIsSet() => Assert.IsFalse(string.IsNullOrEmpty(GameInfo.k_Version));

        [Test]
        public void SaveVersionIsPositive() => Assert.Greater(GameInfo.k_SaveVersion, 0);
    }
}
