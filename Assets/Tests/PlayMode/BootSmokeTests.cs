using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>Phase 0 smoke test: PlayMode runs and frames advance.</summary>
    public class BootSmokeTests
    {
        [UnityTest]
        public IEnumerator FramesAdvance()
        {
            int start = Time.frameCount;
            yield return null;
            yield return null;
            Assert.Greater(Time.frameCount, start);
        }

        [Test]
        public void TestsNeverWriteThePlayersSave() => Assert.IsFalse(Game.Save.SaveManager.WriteToDisk);
    }
}
