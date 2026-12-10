using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Cutscenes;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class CutsceneCatalogTests
    {
        CutsceneCatalog m_Catalog;
        string m_Root;

        [SetUp]
        public void SetUp()
        {
            m_Catalog = ScriptableObject.CreateInstance<CutsceneCatalog>();
            m_Catalog.SetEntries(new[] { new CutsceneEntry { Id = "CS_99_001_test", Title = "Test" } });
            m_Root = Path.Combine(Application.temporaryCachePath, "CutsceneCatalogTests");
            Directory.CreateDirectory(Path.Combine(m_Root, CutsceneCatalog.k_Folder));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Catalog);
            if (Directory.Exists(m_Root)) Directory.Delete(m_Root, true);
        }

        [Test]
        public void LooksUpById()
        {
            Assert.IsTrue(m_Catalog.TryGet("CS_99_001_test", out CutsceneEntry entry));
            Assert.AreEqual("Test", entry.Title);
            Assert.IsFalse(m_Catalog.TryGet("missing", out _));
        }

        [Test]
        public void VideoFileDefaultsToIdMp4()
        {
            m_Catalog.TryGet("CS_99_001_test", out CutsceneEntry entry);
            Assert.AreEqual("CS_99_001_test.mp4", entry.ResolvedVideoFile);
            Assert.AreEqual("CS_99_001_test.srt", entry.ResolvedSubtitleFile);
            Assert.AreEqual(Path.Combine(m_Root, "Cutscenes", "CS_99_001_test.mp4"), CutsceneCatalog.VideoPath(entry, m_Root));
        }

        [Test]
        public void HasVideoOnlyWhenFileExists()
        {
            m_Catalog.TryGet("CS_99_001_test", out CutsceneEntry entry);
            Assert.IsFalse(CutsceneCatalog.HasVideo(entry, m_Root));
            File.WriteAllBytes(CutsceneCatalog.VideoPath(entry, m_Root), new byte[] { 0 });
            Assert.IsTrue(CutsceneCatalog.HasVideo(entry, m_Root));
        }

        [Test]
        public void SlotIdsAreUniqueAndFollowNaming()
        {
            Assert.AreEqual(CutsceneIds.k_All.Length, CutsceneIds.k_All.Distinct().Count());
            foreach (string id in CutsceneIds.k_All)
                StringAssert.IsMatch(@"^CS_\d{2}_\d{3}_[a-z_]+$", id);
        }
    }
}
