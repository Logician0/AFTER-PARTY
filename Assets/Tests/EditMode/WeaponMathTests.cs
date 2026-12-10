using Game.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class WeaponMathTests
    {
        [Test]
        public void ReloadFillsFromReserve()
        {
            Assert.AreEqual(9, WeaponMath.ReloadAmount(3, 12, 30));
            Assert.AreEqual(4, WeaponMath.ReloadAmount(3, 12, 4), "limited by reserve");
            Assert.AreEqual(0, WeaponMath.ReloadAmount(12, 12, 30), "already full");
            Assert.AreEqual(0, WeaponMath.ReloadAmount(0, 12, 0), "no ammo");
        }

        [Test]
        public void HeadshotIsTopOfCollider()
        {
            Assert.IsTrue(WeaponMath.IsHeadshot(1.7f, 1.8f));
            Assert.IsFalse(WeaponMath.IsHeadshot(1.2f, 1.8f));
        }

        [Test]
        public void SpreadStaysInsideCone()
        {
            var random = new System.Random(7);
            for (int i = 0; i < 200; i++)
            {
                Vector3 d = WeaponMath.Spread(Vector3.forward, Vector3.up, 2f, random);
                Assert.That(Vector3.Angle(Vector3.forward, d), Is.LessThanOrEqualTo(2.001f));
                Assert.AreEqual(1f, d.magnitude, 1e-4f);
            }
        }

        [Test]
        public void SpreadIsDeterministicForASeed()
        {
            Vector3 a = WeaponMath.Spread(Vector3.forward, Vector3.up, 3f, new System.Random(42));
            Vector3 b = WeaponMath.Spread(Vector3.forward, Vector3.up, 3f, new System.Random(42));
            Assert.AreEqual(a, b);
            Assert.AreEqual(Vector3.forward, WeaponMath.Spread(Vector3.forward, Vector3.up, 0f, new System.Random(1)));
        }

        [Test]
        public void RuntimeFistsAreMeleeWithoutAmmo()
        {
            WeaponDefinition fists = WeaponDefinition.CreateFists();
            try
            {
                Assert.AreEqual(WeaponKind.Melee, fists.Kind);
                Assert.IsFalse(fists.UsesAmmo);
            }
            finally { Object.DestroyImmediate(fists); }
        }
    }
}
