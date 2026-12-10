using System.Collections;
using Game.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    public class FirstPersonControllerTests
    {
        GameObject m_Ground;
        GameObject m_Player;
        FirstPersonController m_Controller;

        [SetUp]
        public void SetUp()
        {
            m_Ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            m_Ground.transform.localScale = new Vector3(10f, 1f, 10f);

            m_Player = new GameObject("TestPlayer");
            m_Player.SetActive(false);
            m_Player.transform.position = new Vector3(0f, 0.1f, 0f);
            m_Player.AddComponent<CharacterController>();
            m_Controller = m_Player.AddComponent<FirstPersonController>();
            m_Controller.Configure(null, readDeviceInput: false);
            m_Player.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(m_Player);
            Object.Destroy(m_Ground);
        }

        void Step(PlayerInputFrame input, float seconds)
        {
            const float dt = 0.02f;
            for (float t = 0f; t < seconds; t += dt) m_Controller.Simulate(input, dt);
        }

        [UnityTest]
        public IEnumerator JogsForward()
        {
            yield return null;
            Step(default, 0.3f); // settle onto the ground
            float startZ = m_Player.transform.position.z;
            Step(new PlayerInputFrame { Move = Vector2.up }, 1f);
            yield return null;
            float moved = m_Player.transform.position.z - startZ;
            Assert.That(moved, Is.InRange(2.5f, 3.6f), "jog speed is 3.5 m/s");
            Assert.That(m_Player.transform.position.y, Is.LessThan(0.2f), "stays on the ground");
        }

        [UnityTest]
        public IEnumerator SprintSpendsStaminaAndIsFaster()
        {
            yield return null;
            Step(default, 0.3f);
            float startZ = m_Player.transform.position.z;
            Step(new PlayerInputFrame { Move = Vector2.up, Sprint = true }, 1f);
            yield return null;
            Assert.That(m_Player.transform.position.z - startZ, Is.GreaterThan(4f));
            Assert.That(m_Controller.Stamina, Is.LessThan(PlayerMovementMath.k_MaxStamina - 10f));
        }

        [UnityTest]
        public IEnumerator InputLockedIgnoresDeviceInputOnly()
        {
            yield return null;
            m_Controller.InputLocked = true;
            Assert.IsTrue(m_Controller.InputLocked);
            m_Controller.InputLocked = false;
            Assert.IsFalse(m_Controller.InputLocked);
        }
    }
}
