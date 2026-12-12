using System.Linq;
using Game.Characters;
using Game.Combat;
using Game.Core;
using Game.Puzzles;
using Game.Story;
using Game.UI;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Logic behind story chapters 6 to 8 (D-149).</summary>
    public class IslandStoryTests
    {
        StoryState m_State;

        [SetUp]
        public void SetUp()
        {
            m_State = new StoryState();
            Services.Register(m_State);
        }

        [TearDown]
        public void TearDown()
        {
            Services.Clear();
            GameEvents.Reset();
        }

        [Test]
        public void FollowerWalksTheLeadersPathAndKeepsItsDistance()
        {
            var trail = new FootprintTrail(0.4f);
            // The leader walks 5 m east, then 5 m north, round a corner.
            for (int i = 0; i <= 10; i++) trail.Record(new Vector3(i * 0.5f, 0f, 0f));
            for (int i = 1; i <= 10; i++) trail.Record(new Vector3(5f, 0f, i * 0.5f));
            var leader = new Vector3(5f, 0f, 5f);
            Vector3 follower = Vector3.zero;
            for (int i = 0; i < 400; i++)
            {
                follower = trail.Advance(follower, leader, 2f, 0.05f);
                bool onPath = Mathf.Abs(follower.z) < 0.01f || Mathf.Abs(follower.x - 5f) < 0.01f;
                Assert.IsTrue(onPath, "never cuts the corner: " + follower);
            }
            Assert.That((leader - follower).magnitude, Is.InRange(1.5f, 2.05f));
        }

        [Test]
        public void EncounterIsClearedWhenAllAreDeadOrGone()
        {
            var members = new GameObject("Members");
            var bodies = new Health[2];
            for (int i = 0; i < 2; i++)
            {
                bodies[i] = new GameObject("Infected").AddComponent<Health>();
                bodies[i].Configure(10f);
                bodies[i].transform.SetParent(members.transform, false);
            }
            members.SetActive(false);
            var group = new GameObject("Encounter").AddComponent<EncounterGroup>();
            group.Configure("appear", "cleared", members, 30f);
            group.Evaluate();
            Assert.IsFalse(members.activeSelf, "hidden before its flag");
            m_State.Set("appear");
            group.Evaluate();
            Assert.IsTrue(members.activeSelf);
            Assert.AreEqual(2, group.Remaining);
            bodies[0].TakeDamage(new DamageInfo(100f, null, Vector3.zero, Vector3.forward));
            group.Evaluate();
            Assert.IsFalse(m_State.Has("cleared"), "one is left");
            bodies[1].transform.position = new Vector3(500f, 0f, 0f);
            group.Evaluate();
            Assert.IsTrue(m_State.Has("cleared"), "a stray does not block the story");
            Object.DestroyImmediate(members);
            Object.DestroyImmediate(group.gameObject);
        }

        [Test]
        public void BreakersKeepTheirSize()
        {
            var panel = new GameObject("Panel").AddComponent<CircuitPanel>();
            GameObject breaker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            breaker.transform.localScale = new Vector3(0.12f, 0.3f, 0.08f);
            panel.Configure(new[] { true }, "solved", new[] { breaker.GetComponent<Renderer>() });
            panel.Toggle(0);
            Assert.AreEqual(0.12f, breaker.transform.localScale.x, 1e-4f);
            Assert.AreEqual(0.3f, breaker.transform.localScale.y, 1e-4f);
            Assert.IsTrue(m_State.Has("solved"));
            Object.DestroyImmediate(breaker);
            Object.DestroyImmediate(panel.gameObject);
        }

        [Test]
        public void ObjectiveMarkerStaysOnScreen()
        {
            Assert.AreEqual(new Vector2(0.5f, 0.5f), ObjectiveMarkerHud.Place(new Vector3(0.5f, 0.5f, 10f)));
            Vector2 right = ObjectiveMarkerHud.Place(new Vector3(3f, 0.4f, 10f));
            Assert.That(right.x, Is.InRange(0.9f, 1f));
            Vector2 behind = ObjectiveMarkerHud.Place(new Vector3(0.9f, 0.4f, -5f));
            Assert.That(behind.x, Is.InRange(0f, 0.1f), "behind and left once mirrored");
            Assert.AreEqual("85 m", ObjectiveMarkerHud.Distance(85.2f));
            Assert.AreEqual("1.2 km", ObjectiveMarkerHud.Distance(1234f));
        }

        [Test]
        public void ObjectiveWithATargetIsReported()
        {
            var steps = new[]
            {
                new ObjectiveStep { Text = "a", DoneFlag = "one" },
                new ObjectiveStep { Text = "b", RequiredFlag = "one", HasTarget = true, Target = Vector3.one },
            };
            Assert.IsFalse(ObjectiveTracker.Active(m_State, steps).HasTarget);
            m_State.Set("one");
            Assert.AreEqual(Vector3.one, ObjectiveTracker.Active(m_State, steps).Target);
        }
    }
}
