using System.IO;
using Game.Cctv;
using Game.Core;
using Game.Story;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class CctvTests
    {
        CctvArchive m_Archive;

        [SetUp]
        public void SetUp()
        {
            m_Archive = ScriptableObject.CreateInstance<CctvArchive>();
            m_Archive.SetRecordings(new[]
            {
                new CctvRecording { Id = "b", CameraId = "CAM 1", Timestamp = "23:30", ClueId = "two" },
                new CctvRecording { Id = "a", CameraId = "CAM 1", Timestamp = "22:10" },
                new CctvRecording { Id = "c", CameraId = "CAM 2", Timestamp = "23:00", ClueId = "one" },
                new CctvRecording { Id = "d", CameraId = "CAM 2", Timestamp = "23:05", ClueId = "one" },
            });
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Archive);
            GameEvents.Reset();
        }

        [Test]
        public void ForCameraFiltersAndSortsByTime()
        {
            var cam1 = m_Archive.ForCamera("CAM 1");
            Assert.AreEqual(2, cam1.Count);
            Assert.AreEqual("a", cam1[0].Id);
            Assert.AreEqual(0, m_Archive.ForCamera("CAM 9").Count);
        }

        [Test]
        public void VideoSlotPath()
        {
            string root = Path.Combine("x", "StreamingAssets");
            Assert.AreEqual(Path.Combine(root, "Cctv", "a.mp4"), CctvArchive.VideoPath(m_Archive.Recordings[1], root));
            Assert.IsFalse(CctvArchive.HasVideo(m_Archive.Recordings[1], root));
        }

        [Test]
        public void CluesAreCountedOnceAndSavedAsFlags()
        {
            var state = new StoryState();
            var investigation = new CctvInvestigation(m_Archive.Recordings, state);
            Assert.AreEqual(2, investigation.Required, "duplicate clue ids count once");

            Assert.IsFalse(investigation.Mark(m_Archive.Recordings[1]), "no clue in this clip");
            Assert.IsTrue(investigation.Mark(m_Archive.Recordings[2]));
            Assert.IsFalse(investigation.Mark(m_Archive.Recordings[3]), "same clue from another clip");
            Assert.IsFalse(investigation.IsComplete);
            Assert.IsTrue(investigation.Mark(m_Archive.Recordings[0]));
            Assert.IsTrue(investigation.IsComplete);
            Assert.IsTrue(state.Has(CctvInvestigation.ClueFlag("one")));
        }

        [Test]
        public void ProgressRestoresFromStoryState()
        {
            var state = new StoryState();
            state.Set(CctvInvestigation.ClueFlag("two"));
            var investigation = new CctvInvestigation(m_Archive.Recordings, state);
            Assert.AreEqual(1, investigation.Found);
            Assert.IsTrue(investigation.IsFound(m_Archive.Recordings[0]));
        }

        [Test]
        public void NoCluesNeverCompletes()
        {
            var investigation = new CctvInvestigation(new CctvRecording[0], null);
            Assert.IsFalse(investigation.IsComplete);
        }
    }
}
