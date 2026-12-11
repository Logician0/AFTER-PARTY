using System.Collections;
using Game.Core;
using Game.Cutscenes;
using Game.Story;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    public class CutscenePlayerTests
    {
        const string k_Id = "CS_99_001_placeholder_test";

        GameObject m_Host;
        CutscenePlayer m_Player;
        CutsceneCatalog m_Catalog;
        StoryState m_State;

        [SetUp]
        public void SetUp()
        {
            m_State = new StoryState();
            Services.Register(m_State);

            m_Catalog = ScriptableObject.CreateInstance<CutsceneCatalog>();
            m_Catalog.SetEntries(new[] { new CutsceneEntry { Id = k_Id, Title = "Test", PlaceholderSeconds = 0.2f } });

            m_Host = new GameObject("CutsceneHost");
            m_Host.SetActive(false);
            m_Player = m_Host.AddComponent<CutscenePlayer>();
            m_Player.Configure(m_Catalog);
            m_Host.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(m_Host);
            Object.Destroy(m_Catalog);
            Services.Clear();
            GameEvents.Reset();
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator PlaceholderPausesThenFinishes()
        {
            bool finished = false;
            m_Player.Play(k_Id, () => finished = true);
            Assert.IsTrue(m_Player.IsPlaying);
            Assert.AreEqual(0f, Time.timeScale, "gameplay paused");

            yield return new WaitForSecondsRealtime(0.6f);

            Assert.IsTrue(finished);
            Assert.IsFalse(m_Player.IsPlaying);
            Assert.AreEqual(1f, Time.timeScale, "gameplay resumed");
            Assert.IsTrue(m_State.Has(StoryState.SeenFlag(k_Id)));
        }

        [UnityTest]
        public IEnumerator SecondRequestIsQueued()
        {
            int finished = 0;
            m_Player.Play(k_Id, () => finished++);
            m_Player.Play(k_Id, () => finished++);
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(2, finished);
        }

        [Test]
        public void UnknownIdFinishesImmediately()
        {
            bool finished = false;
            m_Player.Play("CS_00_000_missing", () => finished = true);
            Assert.IsTrue(finished);
            Assert.IsFalse(m_Player.IsPlaying);
        }

        [Test]
        public void SkipEndsAtOnce()
        {
            bool finished = false;
            m_Player.Play(k_Id, () => finished = true);
            m_Player.Skip();
            Assert.IsTrue(finished);
            Assert.AreEqual(1f, Time.timeScale);
        }
        [UnityTest]
        public IEnumerator ManifestSceneWithoutVideoFallsBackAndCommits()
        {
            CutscenePlayer.CardSecondsOverride = 0.05f;
            try
            {
                bool finished = false;
                m_Player.Play("CS_012", () => finished = true); // no video exists: caption fallback
                Assert.IsTrue(m_Player.IsPlaying);
                Assert.AreEqual(0f, Time.timeScale);
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.IsTrue(finished);
                Assert.IsTrue(m_State.Has(Game.Story.StoryFlags.WeaponUnlocked), "natural end commits");
            }
            finally { CutscenePlayer.CardSecondsOverride = 0f; }
        }

        [Test]
        public void SkipReachesTheSameStateAsWatching()
        {
            m_Player.Play("CS_009");
            m_Player.Skip(); // CS_009 chains to CS_010
            Assert.AreEqual("CS_010", m_Player.CurrentId);
            m_Player.Skip();
            Assert.IsFalse(m_Player.IsPlaying);
            Assert.IsTrue(m_State.Has(Game.Story.StoryFlags.CctvSeen));
            Assert.IsTrue(m_State.Has(Game.Story.StoryFlags.TitleShown));
            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void RadioSceneDoesNotPauseGameplay()
        {
            m_Player.Play("CS_019");
            Assert.IsTrue(m_Player.IsPlaying);
            Assert.IsFalse(m_Player.IsBlocking);
            Assert.AreEqual(1f, Time.timeScale);
            StringAssert.Contains("Marcus", m_Player.CurrentCaption);
            m_Player.Skip();
            Assert.IsTrue(m_State.Has(Game.Story.StoryFlags.CasinoMarked));
        }
    }
}
