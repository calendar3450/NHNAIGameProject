using System;
using Game.ActionMode;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class DashPolicyTests
    {
        private static DashPolicy Default() => new DashPolicy(
            cooldownSeconds: 1.5f, dashDurationSeconds: 0.25f,
            invincibleDurationSeconds: 0.25f, dashSpeed: 12f);

        [Test]
        public void TryStartDash_Succeeds_AndSetsDashingInvincible()
        {
            DashPolicy dash = Default();

            bool started = dash.TryStartDash(Vector2.up);

            Assert.That(started, Is.True);
            Assert.That(dash.IsDashing, Is.True);
            Assert.That(dash.IsInvincible, Is.True);
            Assert.That(dash.DashDirection, Is.EqualTo(Vector2.up));
        }

        [Test]
        public void TryStartDash_NormalizesDirection()
        {
            DashPolicy dash = Default();

            dash.TryStartDash(new Vector2(3f, 4f));

            Assert.That(dash.DashDirection.magnitude, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void TryStartDash_ZeroDirection_Fails()
        {
            DashPolicy dash = Default();

            Assert.That(dash.TryStartDash(Vector2.zero), Is.False);
            Assert.That(dash.IsDashing, Is.False);
        }

        [Test]
        public void TryStartDash_DuringCooldown_Fails()
        {
            DashPolicy dash = Default();
            dash.TryStartDash(Vector2.right);
            dash.Tick(0.5f);   // 대시 종료, 쿨다운 1.0 남음

            Assert.That(dash.IsDashing, Is.False);
            Assert.That(dash.TryStartDash(Vector2.right), Is.False);
        }

        [Test]
        public void TryStartDash_WhileDashing_Fails()
        {
            DashPolicy dash = Default();
            dash.TryStartDash(Vector2.right);
            dash.Tick(0.1f);   // 아직 대시 중

            Assert.That(dash.IsDashing, Is.True);
            Assert.That(dash.TryStartDash(Vector2.up), Is.False);
        }

        [Test]
        public void TryStartDash_AfterExactCooldown_Succeeds()
        {
            DashPolicy dash = Default();
            dash.TryStartDash(Vector2.right);

            dash.Tick(1.5f);   // 정확히 쿨다운 경과 (COMBAT_RULES 16: 1.5초)

            Assert.That(dash.CanDash, Is.True);
            Assert.That(dash.TryStartDash(Vector2.left), Is.True);
        }

        [Test]
        public void Invincibility_EndsAfterDuration()
        {
            DashPolicy dash = Default();
            dash.TryStartDash(Vector2.right);

            dash.Tick(0.25f);

            Assert.That(dash.IsInvincible, Is.False);
            Assert.That(dash.IsDashing, Is.False);
        }

        [Test]
        public void Invincibility_ActiveJustBeforeDuration()
        {
            DashPolicy dash = Default();
            dash.TryStartDash(Vector2.right);

            dash.Tick(0.24f);

            Assert.That(dash.IsInvincible, Is.True);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Constructor_NonPositiveCooldown_Throws(float cooldown)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DashPolicy(cooldownSeconds: cooldown));
        }

        [Test]
        public void Tick_NegativeDeltaTime_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Default().Tick(-0.1f));
        }
    }
}
