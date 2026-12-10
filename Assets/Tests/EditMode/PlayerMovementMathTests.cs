using Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Movement and stamina rules from Bible 9.2 and 9.3.</summary>
    public class PlayerMovementMathTests
    {
        const float k_Full = PlayerMovementMath.k_MaxStamina;

        [Test] public void NoInputMeansNoSpeed() => Assert.AreEqual(0f, PlayerMovementMath.TargetSpeed(0f, false, true, k_Full));
        [Test] public void FullStickJogs() => Assert.AreEqual(3.5f, PlayerMovementMath.TargetSpeed(1f, false, false, k_Full));
        [Test] public void LightStickWalks() => Assert.AreEqual(1.8f, PlayerMovementMath.TargetSpeed(0.3f, false, false, k_Full));
        [Test] public void SprintWithStamina() => Assert.AreEqual(6.0f, PlayerMovementMath.TargetSpeed(1f, false, true, k_Full));
        [Test] public void SprintWithoutStaminaJogs() => Assert.AreEqual(3.5f, PlayerMovementMath.TargetSpeed(1f, false, true, 0f));
        [Test] public void CrouchOverridesSprint() => Assert.AreEqual(1.2f, PlayerMovementMath.TargetSpeed(1f, true, true, k_Full));

        [Test]
        public void SprintDrains12PerSecond() =>
            Assert.AreEqual(88f, PlayerMovementMath.StepStamina(100f, true, 0f, 1f), 1e-4f);

        [Test]
        public void NoRegenBeforeDelay() =>
            Assert.AreEqual(50f, PlayerMovementMath.StepStamina(50f, false, 1.0f, 0.5f));

        [Test]
        public void Regen15PerSecondAfterDelay() =>
            Assert.AreEqual(65f, PlayerMovementMath.StepStamina(50f, false, 2f, 1f), 1e-4f);

        [Test]
        public void StaminaClampsToRange()
        {
            Assert.AreEqual(k_Full, PlayerMovementMath.StepStamina(99f, false, 5f, 1f));
            Assert.AreEqual(0f, PlayerMovementMath.StepStamina(5f, true, 0f, 1f));
        }

        [Test]
        public void JumpVelocityReachesHeight() =>
            Assert.AreEqual(Mathf.Sqrt(40f), PlayerMovementMath.JumpVelocity(1f, -20f), 1e-4f);
    }
}
