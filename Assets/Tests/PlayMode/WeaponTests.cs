using System.Collections;
using Game.Combat;
using Game.Core;
using Game.Interaction;
using Game.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    public class WeaponTests
    {
        GameObject m_Player;
        GameObject m_Target;
        PlayerWeapons m_Weapons;
        WeaponDefinition m_Pistol;
        WeaponDefinition m_Knife;
        Health m_TargetHealth;

        [SetUp]
        public void SetUp()
        {
            m_Pistol = ScriptableObject.CreateInstance<WeaponDefinition>();
            m_Pistol.Configure("pistol", "Pistol", WeaponKind.Firearm, 30f, 60f, 0.25f, magazineSize: 3, reloadSeconds: 0.3f,
                ammoId: "ammo_test", noiseRadius: 35f, headshotMultiplier: 2.5f);
            m_Knife = ScriptableObject.CreateInstance<WeaponDefinition>();
            m_Knife.Configure("knife", "Knife", WeaponKind.Melee, 25f, 1.8f, 0.45f);

            m_Player = new GameObject("TestPlayer");
            m_Player.SetActive(false);
            m_Player.AddComponent<CharacterController>();
            var controller = m_Player.AddComponent<FirstPersonController>();
            var eye = new GameObject("Eye").transform;
            eye.SetParent(m_Player.transform, false);
            eye.localPosition = new Vector3(0f, 1.2f, 0f);
            controller.Configure(eye, readDeviceInput: false);
            m_Weapons = m_Player.AddComponent<PlayerWeapons>();
            m_Player.AddComponent<WeaponViewModel>();
            m_Player.SetActive(true);

            // 2 m tall target 10 m ahead; its top 0.3 m is the head.
            m_Target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            m_Target.transform.position = new Vector3(0f, 1f, 10f);
            m_Target.transform.localScale = new Vector3(1f, 2f, 1f);
            m_TargetHealth = m_Target.AddComponent<Health>();
            m_TargetHealth.Configure(1000f);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(m_Player);
            Object.Destroy(m_Target);
            Object.Destroy(m_Pistol);
            Object.Destroy(m_Knife);
            GameEvents.Reset();
        }

        [UnityTest]
        public IEnumerator PistolShootsUsesAmmoAndReloads()
        {
            yield return null;
            Assert.IsTrue(m_Weapons.Give(m_Pistol));
            m_Weapons.AddAmmo("ammo_test", 5);
            Assert.AreEqual(3, m_Weapons.Magazine);
            Assert.IsNull(m_Weapons.TryAttack(), "not ready straight after equipping");
            yield return new WaitForSeconds(0.3f);

            Vector3? noise = null;
            GameEvents.NoiseMade += (position, radius) => noise = position;
            Assert.IsNotNull(m_Weapons.TryAttack(), "hits the target 10 m away");
            Assert.AreEqual(970f, m_TargetHealth.Current, 0.01f);
            Assert.AreEqual(2, m_Weapons.Magazine);
            Assert.IsNotNull(noise, "gunshot makes noise");

            Assert.IsNull(m_Weapons.TryAttack(), "cooldown blocks a second shot this frame");

            for (int i = 0; i < 2; i++)
            {
                yield return new WaitForSeconds(0.3f);
                m_Weapons.TryAttack();
            }
            Assert.AreEqual(0, m_Weapons.Magazine);
            yield return new WaitForSeconds(0.3f);
            Assert.IsNull(m_Weapons.TryAttack(), "empty magazine starts a reload instead of firing");
            Assert.IsTrue(m_Weapons.IsReloading);

            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(m_Weapons.IsReloading);
            Assert.AreEqual(3, m_Weapons.Magazine);
            Assert.AreEqual(2, m_Weapons.Reserve("ammo_test"));
        }

        [UnityTest]
        public IEnumerator HeadshotMultipliesDamage()
        {
            yield return null;
            m_Weapons.Give(m_Pistol);
            m_Player.GetComponent<FirstPersonController>().CameraPivot.localPosition = new Vector3(0f, 1.9f, 0f);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.3f);
            bool headshot = false;
            m_Weapons.HitConfirmed += h => headshot = h;
            m_Weapons.TryAttack();
            Assert.IsTrue(headshot);
            Assert.AreEqual(1000f - 75f, m_TargetHealth.Current, 0.01f);
        }

        [UnityTest]
        public IEnumerator SwitchingAndPickups()
        {
            yield return null;
            var knifePickup = new GameObject("KnifePickup").AddComponent<WeaponPickup>();
            knifePickup.Configure(m_Knife, null, 0);
            Assert.IsTrue(knifePickup.CanInteract(m_Player));
            knifePickup.Interact(m_Player);
            Assert.AreEqual("knife", m_Weapons.Current.Id);
            Assert.AreEqual(2, m_Weapons.Count);

            var ammoPickup = new GameObject("AmmoPickup").AddComponent<WeaponPickup>();
            ammoPickup.Configure(null, "ammo_test", 10);
            ammoPickup.Interact(m_Player);
            Assert.AreEqual(10, m_Weapons.Reserve("ammo_test"));
            yield return null;
            Assert.IsTrue(knifePickup == null && ammoPickup == null, "pickups are consumed");

            Assert.IsFalse(m_Weapons.Give(m_Knife), "no duplicates");
            m_Weapons.Equip(0);
            Assert.AreEqual("fists", m_Weapons.Current.Id);
        }

        [UnityTest]
        public IEnumerator KnifeOutOfReachMisses()
        {
            yield return null;
            m_Weapons.Give(m_Knife);
            yield return new WaitForSeconds(0.3f);
            Assert.IsNull(m_Weapons.TryAttack(), "target is 10 m away");
            Assert.AreEqual(1000f, m_TargetHealth.Current);
        }
    }
}
