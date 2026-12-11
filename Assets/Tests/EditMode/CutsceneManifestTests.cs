using System.Linq;
using Game.Cutscenes;
using Game.Puzzles;
using Game.Save;
using Game.Inventory;
using Game.Story;
using Game.Vehicles;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Master spec cross cutting checks: manifest, save round trip, puzzle, repair at 9 of 10 (D-143).</summary>
    public class CutsceneManifestTests
    {
        [Test]
        public void ManifestIsValid()
        {
            var problems = CutsceneManifest.Validate();
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void ManifestHas57EntriesSplit36And21()
        {
            Assert.AreEqual(57, CutsceneManifest.All.Count);
            Assert.AreEqual(36, CutsceneManifest.All.Count(e => e.Kind == CutsceneKind.Video));
            Assert.AreEqual(21, CutsceneManifest.All.Count(e => e.Kind == CutsceneKind.RealTime));
        }

        [Test]
        public void OpeningVideoNamesKeepTheirExactSpelling()
        {
            Assert.AreEqual("Act_01_The_Last_Party/CS_001_The_Experiment.mp4", CutsceneManifest.Find("CS_001").Video);
            Assert.AreEqual("Act_01_The_Last_Party/CS_009_CCTV_Footage.mp4", CutsceneManifest.Find("CS_009").Video);
            Assert.AreEqual("Act_01_The_Last_Party/CS_010_The_Realization.mp4", CutsceneManifest.Find("CS_010").Video);
        }

        [Test]
        public void OpeningChainsFromOneToSeven()
        {
            ManifestEntry e = CutsceneManifest.Find("CS_001");
            var order = new System.Collections.Generic.List<string>();
            while (e != null) { order.Add(e.Id); e = e.Then != null ? CutsceneManifest.Find(e.Then) : null; }
            CollectionAssert.AreEqual(new[] { "CS_001", "CS_002", "CS_003", "CS_004", "CS_005", "CS_006", "CS_007" }, order);
        }

        [Test]
        public void MissionScenesCommitTheirStateFlags()
        {
            CollectionAssert.Contains(CutsceneManifest.Find("CS_007").Commit, StoryFlags.BedroomReady);
            CollectionAssert.Contains(CutsceneManifest.Find("CS_009").Commit, StoryFlags.CctvSeen);
            CollectionAssert.Contains(CutsceneManifest.Find("CS_010").Commit, StoryFlags.TitleShown);
            CollectionAssert.Contains(CutsceneManifest.Find("CS_012").Commit, StoryFlags.WeaponUnlocked);
            CollectionAssert.Contains(CutsceneManifest.Find("CS_013").Commit, StoryFlags.AirfieldKnown);
            CollectionAssert.Contains(CutsceneManifest.Find("CS_017").Commit, StoryFlags.EstateExitCrossed);
            Assert.IsFalse(CutsceneManifest.Find("CS_019").Blocking, "radio scene keeps controls");
        }

        [Test]
        public void SaveRoundTripsFlagsAndItems()
        {
            var state = new StoryState();
            state.Set(StoryFlags.SuvInspected);
            state.Set(StoryFlags.Taken("suv01_key_fob"));
            var bag = new ItemBag();
            bag.Add("suv01_key_fob");
            SaveData loaded = SaveData.FromJson(SaveData.Capture(state, bag).ToJson());
            Assert.IsNotNull(loaded);

            var state2 = new StoryState();
            var bag2 = new ItemBag();
            loaded.ApplyTo(state2, bag2);
            loaded.ApplyTo(state2, bag2); // applying twice never duplicates
            Assert.IsTrue(state2.Has(StoryFlags.SuvInspected));
            Assert.AreEqual(1, bag2.Count("suv01_key_fob"));
        }

        [Test]
        public void BrokenOrNewerSavesAreRejected()
        {
            Assert.IsNull(SaveData.FromJson(""));
            Assert.IsNull(SaveData.FromJson("{ not json"));
            Assert.IsNull(SaveData.FromJson("{\"Version\": 99}"));
        }

        [Test]
        public void CircuitSolvesOnlyOnThePattern()
        {
            var puzzle = new CircuitPuzzle(new[] { true, false, true });
            int solved = 0;
            puzzle.Solved += () => solved++;
            puzzle.Toggle(0);
            puzzle.Toggle(1);
            Assert.IsFalse(puzzle.IsSolved);
            puzzle.Toggle(1);
            puzzle.Toggle(2);
            Assert.IsTrue(puzzle.IsSolved);
            puzzle.Toggle(0);
            Assert.IsTrue(puzzle.IsSolved, "stays solved");
            Assert.AreEqual(1, solved);
            Assert.AreEqual("ON OFF ON", CircuitPuzzle.Label(new[] { true, false, true }));
        }

        [Test]
        public void RepairIsBlockedAtNineOfTen()
        {
            var parts = Enumerable.Range(1, 10).Select(i => new RepairPart { Id = "suv" + i }).ToList();
            var progress = new RepairProgress(parts, new StoryState());
            var bag = new ItemBag();
            for (int i = 1; i <= 9; i++) bag.Add("suv" + i);
            Assert.AreEqual(9, progress.Collected(bag));
            Assert.IsFalse(progress.ReadyToRepair(bag));
            bag.Add("suv10");
            Assert.IsTrue(progress.ReadyToRepair(bag));
            Assert.AreEqual(10, progress.FitFrom(bag));
            Assert.IsTrue(progress.IsComplete);
        }
    }
}
