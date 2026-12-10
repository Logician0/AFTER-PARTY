using System.Collections.Generic;
using Game.Core;
using Game.Story;
using NUnit.Framework;

namespace Game.Tests
{
    public class StoryTests
    {
        [TearDown] public void TearDown() => GameEvents.Reset();

        [Test]
        public void SetReturnsTrueOnlyOnce()
        {
            var state = new StoryState();
            Assert.IsTrue(state.Set("a"));
            Assert.IsFalse(state.Set("a"));
            Assert.IsTrue(state.Has("a"));
            Assert.IsFalse(state.Has("b"));
        }

        [Test]
        public void SetRaisesEventOnce()
        {
            var raised = new List<string>();
            GameEvents.StoryFlagSet += raised.Add;
            var state = new StoryState();
            state.Set("x");
            state.Set("x");
            CollectionAssert.AreEqual(new[] { "x" }, raised);
        }

        [Test]
        public void EmptyFlagsIgnored()
        {
            var state = new StoryState();
            Assert.IsFalse(state.Set(""));
            Assert.IsFalse(state.Has(null));
        }

        [Test] public void SeenFlagUsesPrefix() => Assert.AreEqual("seen:CS_01_001_x", StoryState.SeenFlag("CS_01_001_x"));

        [Test]
        public void ConditionsNeedAllRequiredAndNoBlocked()
        {
            var state = new StoryState();
            state.Set("a");
            Assert.IsTrue(StoryConditions.Met(state, new[] { "a" }, new[] { "b" }));
            Assert.IsFalse(StoryConditions.Met(state, new[] { "a", "c" }, null));
            state.Set("b");
            Assert.IsFalse(StoryConditions.Met(state, new[] { "a" }, new[] { "b" }));
        }

        [Test]
        public void NullStateOnlyPassesEmptyConditions()
        {
            Assert.IsTrue(StoryConditions.Met(null, new string[0], new[] { "b" }));
            Assert.IsFalse(StoryConditions.Met(null, new[] { "a" }, null));
        }

        [Test]
        public void ObjectivePicksFirstAvailableUnfinishedStep()
        {
            var steps = new[]
            {
                new ObjectiveStep { Text = "one", RequiredFlag = "start", DoneFlag = "one_done" },
                new ObjectiveStep { Text = "two", RequiredFlag = "one_done", DoneFlag = "two_done" },
            };
            var state = new StoryState();
            Assert.IsNull(ObjectiveTracker.Evaluate(state, steps));
            state.Set("start");
            Assert.AreEqual("one", ObjectiveTracker.Evaluate(state, steps));
            state.Set("one_done");
            Assert.AreEqual("two", ObjectiveTracker.Evaluate(state, steps));
            state.Set("two_done");
            Assert.IsNull(ObjectiveTracker.Evaluate(state, steps));
        }
    }
}
