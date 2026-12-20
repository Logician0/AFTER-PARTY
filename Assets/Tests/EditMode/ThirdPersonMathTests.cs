using Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Third person movement and camera helpers (D-163).</summary>
    public class ThirdPersonMathTests
    {
        [Test]
        public void ForwardFollowsTheCamera()
        {
            Vector3 d = ThirdPersonMath.CameraRelative(new Vector2(0f, 1f), 90f);
            Assert.AreEqual(1f, d.x, 1e-4f);
            Assert.AreEqual(0f, d.z, 1e-4f);
            Assert.AreEqual(1f, ThirdPersonMath.CameraRelative(new Vector2(1f, 1f), 0f).magnitude, 1e-4f, "diagonals are not faster");
        }

        [Test]
        public void ReversalTurnsOnTheSpotFirst()
        {
            Assert.AreEqual(0f, ThirdPersonMath.FacingSpeedShare(Vector3.forward, Vector3.back), 1e-4f);
            Assert.AreEqual(1f, ThirdPersonMath.FacingSpeedShare(Vector3.forward, Vector3.forward), 1e-4f);
            Assert.Greater(ThirdPersonMath.FacingSpeedShare(Vector3.forward, Vector3.right), 0f);
        }

        [Test]
        public void TurnsWiderWhenSprinting() =>
            Assert.Greater(ThirdPersonMath.TurnRate(0f), ThirdPersonMath.TurnRate(PlayerMovementMath.k_SprintSpeed));

        [Test]
        public void CameraSnapsInAndEasesOut()
        {
            Assert.AreEqual(0.8f, ThirdPersonMath.CameraDistance(2.7f, 0.8f, 3f, 0.016f), 1e-4f, "blocked: at once");
            float back = ThirdPersonMath.CameraDistance(0.8f, 2.7f, 3f, 0.1f);
            Assert.AreEqual(1.1f, back, 1e-4f, "clear again: eases out");
        }
    }
}
