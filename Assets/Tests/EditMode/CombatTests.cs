using Game.AI;
using Game.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class CombatTests
    {
        [Test]
        public void HealthClampsAndKillsOnce()
        {
            var pool = new HealthPool(50f);
            Assert.IsFalse(pool.Damage(20f));
            Assert.AreEqual(30f, pool.Current);
            Assert.IsTrue(pool.Damage(100f), "the killing hit reports true");
            Assert.AreEqual(0f, pool.Current);
            Assert.IsFalse(pool.Damage(10f), "no second death");
        }

        [Test]
        public void HealCapsAtMaxAndNotWhenDead()
        {
            var pool = new HealthPool(100f);
            pool.Damage(30f);
            pool.Heal(50f);
            Assert.AreEqual(100f, pool.Current);
            pool.Damage(200f);
            pool.Heal(10f);
            Assert.IsTrue(pool.IsDead);
            pool.Reset();
            Assert.AreEqual(100f, pool.Current);
        }

        [Test]
        public void NegativeDamageIgnored()
        {
            var pool = new HealthPool(10f);
            pool.Damage(-5f);
            Assert.AreEqual(10f, pool.Current);
        }

        [Test]
        public void ViewConeAndRange()
        {
            Vector3 eye = Vector3.zero;
            Assert.IsTrue(ZombieLogic.InViewCone(eye, Vector3.forward, new Vector3(0f, 0f, 10f), 25f, 140f));
            Assert.IsTrue(ZombieLogic.InViewCone(eye, Vector3.forward, new Vector3(5f, 0f, 5f), 25f, 140f), "45 degrees inside a 140 degree cone");
            Assert.IsFalse(ZombieLogic.InViewCone(eye, Vector3.forward, new Vector3(0f, 0f, -5f), 25f, 140f), "behind");
            Assert.IsFalse(ZombieLogic.InViewCone(eye, Vector3.forward, new Vector3(0f, 0f, 30f), 25f, 140f), "too far");
        }

        [Test]
        public void DecideStates()
        {
            Assert.AreEqual(ZombieState.Idle, ZombieLogic.Decide(false, 1f, 1.6f));
            Assert.AreEqual(ZombieState.Chase, ZombieLogic.Decide(true, 5f, 1.6f));
            Assert.AreEqual(ZombieState.Attack, ZombieLogic.Decide(true, 1.2f, 1.6f));
        }
    }
}
