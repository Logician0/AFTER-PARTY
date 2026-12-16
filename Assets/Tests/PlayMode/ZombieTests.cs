using System.Collections;
using Game.AI;
using Game.Combat;
using Game.Player;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace Game.Tests
{
    public class ZombieTests
    {
        GameObject m_Ground;
        GameObject m_Player;
        Health m_PlayerHealth;

        [SetUp]
        public void SetUp()
        {
            m_Ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            m_Ground.transform.localScale = new Vector3(5f, 1f, 5f);
            var surface = m_Ground.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            m_Player = new GameObject("TestPlayer") { tag = "Player" };
            m_Player.transform.position = new Vector3(0f, 0f, 6f);
            var capsule = m_Player.AddComponent<CapsuleCollider>();
            capsule.center = Vector3.up;
            m_PlayerHealth = m_Player.AddComponent<Health>();
            m_PlayerHealth.Configure(100f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (ZombieBrain z in Object.FindObjectsByType<ZombieBrain>()) Object.Destroy(z.gameObject);
            Object.Destroy(m_Player);
            Object.Destroy(m_Ground);
            Time.timeScale = 1f;
        }

        static ZombieBrain SpawnZombie(Vector3 position, float health = 60f)
        {
            var go = new GameObject("TestZombie");
            go.SetActive(false);
            go.transform.position = position;
            go.AddComponent<NavMeshAgent>().radius = 0.3f;
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = Vector3.up * 0.9f;
            capsule.height = 1.8f;
            capsule.radius = 0.3f;
            go.AddComponent<Health>().Configure(health);
            var brain = go.AddComponent<ZombieBrain>();
            go.SetActive(true);
            return brain;
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator CrowdTimingVariesWithoutChangingGlobalPlayback()
        {
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<Game.Characters.CharacterDefinition>(
                "Assets/_Game/Data/Characters/Humans/CHR_zombie_business_m.asset");
            Assert.IsNotNull(definition);
            Animator AddBody(float x)
            {
                ZombieBrain zombie = SpawnZombie(new Vector3(x, 0f, -4f));
                var visual = zombie.gameObject.AddComponent<Game.Characters.CharacterVisual>();
                visual.Apply(definition);
                return visual.Animator;
            }

            Animator first = AddBody(-2f);
            Animator second = AddBody(2f);
            yield return null;
            foreach (Animator animator in new[] { first, second })
            {
                Assert.That(animator.GetFloat("GaitRate"), Is.InRange(0.96f, 1.04f));
                Assert.That(animator.GetFloat("GaitPhase"), Is.InRange(0f, 1f));
                Assert.AreEqual(1f, animator.speed);
            }
            Assert.AreNotEqual(first.GetFloat("GaitPhase"), second.GetFloat("GaitPhase"));
        }
#endif

        [UnityTest]
        public IEnumerator ChasesAndHurtsThePlayer()
        {
            ZombieBrain zombie = SpawnZombie(new Vector3(0f, 0f, -4f));
            yield return null;
            Assert.AreSame(m_Player.transform, zombie.Target, "targets the object tagged Player");

            Time.timeScale = 4f;
            float start = Time.realtimeSinceStartup;
            while (m_PlayerHealth.Current >= m_PlayerHealth.Max && Time.realtimeSinceStartup - start < 6f)
                yield return null;
            Time.timeScale = 1f;

            Assert.That(m_PlayerHealth.Current, Is.LessThan(m_PlayerHealth.Max), "zombie reached and hit the player");
            Assert.That(Vector3.Distance(zombie.transform.position, m_Player.transform.position), Is.LessThan(2.5f));
        }

        [UnityTest]
        public IEnumerator DoesNotNoticePlayerBehindIt()
        {
            ZombieBrain zombie = SpawnZombie(new Vector3(0f, 0f, 0f));
            zombie.transform.rotation = Quaternion.LookRotation(Vector3.back); // player is at +z, 6 m away
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(ZombieState.Idle, zombie.State);
        }

        [UnityTest]
        public IEnumerator GunshotAlertsZombieBehindWalls()
        {
            ZombieBrain zombie = SpawnZombie(new Vector3(0f, 0f, 0f));
            zombie.transform.rotation = Quaternion.LookRotation(Vector3.back);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(ZombieState.Idle, zombie.State);
            Game.Core.GameEvents.RaiseNoise(m_Player.transform.position, 35f);
            yield return new WaitForSeconds(0.2f);
            Assert.AreNotEqual(ZombieState.Idle, zombie.State, "heard the shot");
        }

        [UnityTest]
        public IEnumerator DiesFromPunches()
        {
            ZombieBrain zombie = SpawnZombie(new Vector3(0f, 0f, 1.2f), health: 24f);
            zombie.transform.rotation = Quaternion.LookRotation(Vector3.forward);

            var fighter = new GameObject("Fighter");
            fighter.SetActive(false);
            fighter.transform.position = new Vector3(0f, 0f, 0f);
            fighter.AddComponent<CharacterController>();
            var controller = fighter.AddComponent<FirstPersonController>();
            var eye = new GameObject("Eye").transform;
            eye.SetParent(fighter.transform, false);
            eye.localPosition = new Vector3(0f, 1.3f, 0f);
            controller.Configure(eye, readDeviceInput: false);
            var weapons = fighter.AddComponent<PlayerWeapons>();
            fighter.SetActive(true);
            yield return null;

            Assert.AreEqual("fists", weapons.Current.Id, "starts with fists");
            Assert.IsNotNull(weapons.TryAttack(), "first punch lands");
            yield return new WaitForSeconds(0.6f);
            weapons.TryAttack();
            yield return null;

            Assert.AreEqual(ZombieState.Dead, zombie.State);
            Assert.IsFalse(zombie.GetComponent<NavMeshAgent>().enabled);
            Object.Destroy(fighter);
        }
    }
}
