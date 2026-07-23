using Game.ActionMode;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class AimMathTests
    {
        [Test]
        public void GetAimDirection_ReturnsNormalizedDirection()
        {
            Vector2 direction = AimMath.GetAimDirection(new Vector2(1f, 1f), new Vector2(4f, 5f));

            Assert.That(direction.magnitude, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(direction.x, Is.EqualTo(0.6f).Within(1e-4f));
            Assert.That(direction.y, Is.EqualTo(0.8f).Within(1e-4f));
        }

        [Test]
        public void GetAimDirection_SamePoint_ReturnsRight()
        {
            Vector2 direction = AimMath.GetAimDirection(Vector2.one, Vector2.one);

            Assert.That(direction, Is.EqualTo(Vector2.right));
        }

        [Test]
        public void ApplySpread_ZeroSpread_ReturnsSameDirection()
        {
            Vector2 direction = AimMath.ApplySpreadDegrees(Vector2.up, 0f, 0.9f);

            Assert.That(direction, Is.EqualTo(Vector2.up));
        }

        [Test]
        public void ApplySpread_CenterRandom_NoDeviation()
        {
            Vector2 direction = AimMath.ApplySpreadDegrees(Vector2.right, 30f, 0.5f);

            Assert.That(direction.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(direction.y, Is.EqualTo(0f).Within(1e-4f));
        }

        [TestCase(0f, -15f)]   // random 0 → -spread/2
        [TestCase(1f, 15f)]    // random 1 → +spread/2
        public void ApplySpread_RandomBoundaries_RotateByHalfSpread(float random01, float expectedDegrees)
        {
            Vector2 direction = AimMath.ApplySpreadDegrees(Vector2.right, 30f, random01);

            float actualDegrees = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Assert.That(actualDegrees, Is.EqualTo(expectedDegrees).Within(1e-3f));
            Assert.That(direction.magnitude, Is.EqualTo(1f).Within(1e-4f));
        }
    }
}
