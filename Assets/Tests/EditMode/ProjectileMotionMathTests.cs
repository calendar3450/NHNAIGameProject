using Game.ActionMode;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class ProjectileMotionMathTests
    {
        [Test]
        public void GetRampedSpeed_ZeroAcceleration_ReturnsBaseSpeed()
        {
            Assert.That(
                ProjectileMotionMath.GetRampedSpeed(6f, 0.5f, 0f, 0f),
                Is.EqualTo(6f));
            Assert.That(
                ProjectileMotionMath.GetRampedSpeed(6f, 0.5f, 0f, 10f),
                Is.EqualTo(6f));
        }

        [Test]
        public void GetRampedSpeed_AtLaunch_StartsAtMultipliedSpeed()
        {
            Assert.That(
                ProjectileMotionMath.GetRampedSpeed(8f, 0.25f, 2f, 0f),
                Is.EqualTo(2f).Within(1e-4f));
        }

        [Test]
        public void GetRampedSpeed_Midway_InterpolatesLinearly()
        {
            // 시작 4 → 최고 8, 절반 지점에서 6
            Assert.That(
                ProjectileMotionMath.GetRampedSpeed(8f, 0.5f, 2f, 1f),
                Is.EqualTo(6f).Within(1e-4f));
        }

        [Test]
        public void GetRampedSpeed_AfterFullAcceleration_StaysAtBaseSpeed()
        {
            Assert.That(
                ProjectileMotionMath.GetRampedSpeed(8f, 0.25f, 2f, 2f),
                Is.EqualTo(8f).Within(1e-4f));
            Assert.That(
                ProjectileMotionMath.GetRampedSpeed(8f, 0.25f, 2f, 100f),
                Is.EqualTo(8f).Within(1e-4f));
        }

        [Test]
        public void RotateTowards_WithinMaxDegrees_SnapsToDesiredDirection()
        {
            Vector2 result = ProjectileMotionMath.RotateTowardsDegrees(
                Vector2.right, Vector2.up, 100f);

            Assert.That(result.x, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(result.y, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void RotateTowards_BeyondMaxDegrees_ClampsRotation()
        {
            // 오른쪽 → 위쪽(90도 차이)을 30도 한계로 회전하면 30도만 돈다
            Vector2 result = ProjectileMotionMath.RotateTowardsDegrees(
                Vector2.right, Vector2.up, 30f);

            float degrees = Mathf.Atan2(result.y, result.x) * Mathf.Rad2Deg;
            Assert.That(degrees, Is.EqualTo(30f).Within(1e-3f));
            Assert.That(result.magnitude, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void RotateTowards_NegativeAngleTarget_RotatesClockwise()
        {
            Vector2 result = ProjectileMotionMath.RotateTowardsDegrees(
                Vector2.right, Vector2.down, 45f);

            float degrees = Mathf.Atan2(result.y, result.x) * Mathf.Rad2Deg;
            Assert.That(degrees, Is.EqualTo(-45f).Within(1e-3f));
        }

        [Test]
        public void RotateTowards_ZeroMaxDegrees_ReturnsCurrentDirection()
        {
            Vector2 result = ProjectileMotionMath.RotateTowardsDegrees(
                Vector2.right, Vector2.up, 0f);

            Assert.That(result, Is.EqualTo(Vector2.right));
        }

        [Test]
        public void RotateTowards_DegenerateDesiredDirection_ReturnsCurrentDirection()
        {
            Vector2 result = ProjectileMotionMath.RotateTowardsDegrees(
                Vector2.right, Vector2.zero, 30f);

            Assert.That(result, Is.EqualTo(Vector2.right));
        }
    }
}
