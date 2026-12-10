using Game.Core;
using Game.Inventory;
using Game.Story;
using Game.Vehicles;
using NUnit.Framework;

namespace Game.Tests
{
    public class RepairTests
    {
        static readonly RepairPart[] k_Parts =
        {
            new RepairPart { Id = "battery", DisplayName = "Battery" },
            new RepairPart { Id = "fuel", DisplayName = "Fuel" },
            new RepairPart { Id = "keys", DisplayName = "Keys" },
        };

        [TearDown] public void TearDown() => GameEvents.Reset();

        [Test]
        public void BagAddsAndRemoves()
        {
            var bag = new ItemBag();
            int changes = 0;
            bag.Changed += () => changes++;
            bag.Add("a", 2);
            Assert.AreEqual(2, bag.Count("a"));
            Assert.AreEqual(1, bag.Remove("a"));
            Assert.AreEqual(1, bag.Remove("a", 5), "removes only what is there");
            Assert.IsFalse(bag.Has("a"));
            Assert.AreEqual(0, bag.Remove("a"));
            bag.Add("", 1);
            bag.Add("b", 0);
            Assert.AreEqual(3, changes);
        }

        [Test]
        public void FitsOnlyNeededPartsAndConsumesThem()
        {
            var state = new StoryState();
            var progress = new RepairProgress(k_Parts, state);
            var bag = new ItemBag();
            bag.Add("battery");
            bag.Add("rock");
            Assert.AreEqual(1, progress.Fittable(bag));
            Assert.AreEqual(1, progress.FitFrom(bag));
            Assert.IsFalse(bag.Has("battery"));
            Assert.IsTrue(bag.Has("rock"), "unrelated items stay");
            Assert.IsTrue(state.Has(RepairProgress.FittedFlag("battery")));

            bag.Add("battery");
            Assert.AreEqual(0, progress.Fittable(bag), "already fitted");
            Assert.AreEqual(0, progress.FitFrom(bag));
            Assert.IsTrue(bag.Has("battery"));
        }

        [Test]
        public void CompletesWhenAllFitted()
        {
            var progress = new RepairProgress(k_Parts, null);
            var bag = new ItemBag();
            foreach (RepairPart part in k_Parts) bag.Add(part.Id);
            Assert.AreEqual(3, progress.FitFrom(bag));
            Assert.IsTrue(progress.IsComplete);
        }

        [Test]
        public void ProgressRestoresFromFlags()
        {
            var state = new StoryState();
            state.Set(RepairProgress.FittedFlag("fuel"));
            var progress = new RepairProgress(k_Parts, state);
            Assert.AreEqual(1, progress.Fitted);
            Assert.IsTrue(progress.IsFitted("fuel"));
            Assert.IsFalse(new RepairProgress(new RepairPart[0], null).IsComplete, "empty job never completes");
        }
    }
}
