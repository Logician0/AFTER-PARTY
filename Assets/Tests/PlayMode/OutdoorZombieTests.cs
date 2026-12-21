using System.Collections;
using Game.AI;
using Game.Characters;
using Game.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>The infected in the open, where no NavMesh was made in the editor (B-023), and their runners and crawlers.</summary>
    public class OutdoorZombieTests
    {
        GameObject m_Place;
        GameObject m_Player;
        Health m_PlayerHealth;

        [SetUp]
        public void SetUp()
        {
            NavMesh.RemoveAllNavMeshData();
            m_Place = new GameObject("Place");
            Box("Ground", new Vector3(0f, 9.5f, 0f), new Vector3(90f, 1f, 90f));
            // A building's corner in the straight line: a wall with two wings that point at the zombie.
            Box("Wall", new Vector3(0f, 11.5f, 3f), new Vector3(16f, 3f, 0.4f));
            Box("Left wing", new Vector3(-8f, 11.5f, 0f), new Vector3(0.4f, 3f, 6f));
            Box("Right wing", new Vector3(8f, 11.5f, 0f), new Vector3(0.4f, 3f, 6f));

            m_Player = new GameObject("TestPlayer") { tag = "Player" };
            m_Player.transform.position = new Vector3(0f, 10f, 7f);
            m_Player.AddComponent<CapsuleCollider>().center = Vector3.up;
            m_PlayerHealth = m_Player.AddComponent<Health>();
            m_PlayerHealth.Configure(1000f);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (ZombieBrain z in Object.FindObjectsByType<ZombieBrain>()) Object.Destroy(z.gameObject);
            foreach (LocalNavMesh mesh in Object.FindObjectsByType<LocalNavMesh>()) Object.Destroy(mesh.gameObject);
            Object.Destroy(m_Player);
            Object.Destroy(m_Place);
        }

        void Box(string name, Vector3 at, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(m_Place.transform);
            box.transform.position = at;
            box.transform.localScale = size;
        }

        ZombieBrain Spawn(Vector3 position, ZombieGait.Kind kind)
        {
            var go = new GameObject("Outdoor zombie " + kind);
            go.SetActive(false);
            go.transform.position = position;
            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f;
            agent.enabled = false; // as the island's are
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = Vector3.up * 0.9f;
            capsule.height = 1.8f;
            capsule.radius = 0.3f;
            go.AddComponent<Health>().Configure(60f);
            var brain = go.AddComponent<ZombieBrain>();
            ZombieGait.Set(brain, kind);
#if UNITY_EDITOR
            var body = new GameObject("Visual");
            body.transform.SetParent(go.transform, false); // asleep until it knows its outfit
            var visual = body.AddComponent<CharacterVisual>();
            visual.Configure(UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterDefinition>(
                "Assets/_Game/Data/Characters/Humans/CHR_zombie_casual_m.asset"), false);
#endif
            go.SetActive(true);
            return brain;
        }

        [UnityTest]
        public IEnumerator GoesRoundABuildingToThePlayer()
        {
            ZombieBrain zombie = Spawn(new Vector3(0f, 10f, -1f), ZombieGait.Kind.Walker);
            yield return null;
            Time.timeScale = 4f;
            float widest = 0f, end = Time.time + 60f;
            while (m_PlayerHealth.Current >= m_PlayerHealth.Max && Time.time < end)
            {
                zombie.Alert(); // it heard the player behind the wall
                widest = Mathf.Max(widest, Mathf.Abs(zombie.transform.position.x));
                yield return null;
            }
            Assert.That(LocalNavMesh.Builds, Is.GreaterThan(0), "ground to walk on was built");
            Assert.That(m_PlayerHealth.Current, Is.LessThan(m_PlayerHealth.Max), "it found the way and hit the player");
            Assert.That(widest, Is.GreaterThan(7.5f), "round the wing, not through the wall");
            Assert.That(zombie.transform.position.y, Is.EqualTo(10f).Within(0.15f), "feet on the ground");
        }

        [UnityTest]
        public IEnumerator RunnersAreFasterThanWalkersAndCrawlersSlower()
        {
            m_Player.transform.position = new Vector3(0f, 10f, 40f);
            ZombieBrain walker = Spawn(new Vector3(-20f, 10f, -5f), ZombieGait.Kind.Walker);
            ZombieBrain runner = Spawn(new Vector3(0f, 10f, 12f), ZombieGait.Kind.Runner);
            ZombieBrain crawler = Spawn(new Vector3(20f, 10f, -5f), ZombieGait.Kind.Crawler);
            var all = new[] { walker, runner, crawler };
            float end = Time.time + 3f;
            while (Time.time < end) // until the ground is there and they are under way
            {
                foreach (ZombieBrain z in all) z.Alert();
                yield return null;
            }
            var from = new Vector3[3];
            for (int i = 0; i < 3; i++) from[i] = all[i].transform.position;
            float began = Time.time;
            while (Time.time - began < 2f)
            {
                foreach (ZombieBrain z in all) z.Alert();
                yield return null;
            }
            var speed = new float[3];
            for (int i = 0; i < 3; i++) speed[i] = Vector3.Distance(from[i], all[i].transform.position) / (Time.time - began);
            Assert.That(speed[0], Is.EqualTo(1.7f).Within(0.3f), "walker");
            Assert.That(speed[1], Is.EqualTo(ZombieGait.k_RunnerSpeed).Within(0.5f), "runner");
            Assert.That(speed[2], Is.EqualTo(ZombieGait.k_CrawlerSpeed).Within(0.2f), "crawler");
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator CrawlerLiesOnTheGroundAndDies()
        {
            ZombieBrain crawler = Spawn(new Vector3(-20f, 10f, -10f), ZombieGait.Kind.Crawler);
            yield return null;
            Animator animator = crawler.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // no camera looks at it here
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual("AC_Crawler", animator.runtimeAnimatorController.name);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head), hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Assert.That(hips.position.y - 10f, Is.InRange(0.03f, 0.35f), "hips on the ground");
            Assert.That(head.position.y - 10f, Is.InRange(0.2f, 0.8f), "head low");
            crawler.GetComponent<Health>().TakeDamage(new DamageInfo(500f, null, crawler.transform.position, Vector3.forward));
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(ZombieState.Dead, crawler.State);
            Assert.That(head.position.y - 10f, Is.InRange(-0.05f, 0.35f), "head down");
        }
#endif

        [Test]
        public void KindsAreFixedAndMixed()
        {
            int runners = 0, crawlers = 0;
            for (int i = 0; i < 1000; i++)
            {
                ZombieGait.Kind kind = ZombieGait.Of("Crowd Main Resort", "Zombie casual_m " + i);
                Assert.AreEqual(kind, ZombieGait.Of("Crowd Main Resort", "Zombie casual_m " + i));
                if (kind == ZombieGait.Kind.Runner) runners++;
                if (kind == ZombieGait.Kind.Crawler) crawlers++;
            }
            Assert.That(runners, Is.InRange(140, 260));
            Assert.That(crawlers, Is.InRange(70, 170));
        }
    }
}
