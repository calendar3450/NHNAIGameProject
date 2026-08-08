using System;
using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class EndlessEnemyScalingPolicyTests
    {
        private EndlessEnemyScalingPolicy _policy;

        [SetUp]
        public void SetUp()
        {
            _policy = new EndlessEnemyScalingPolicy(EndlessRunBalance.CreateDefault());
        }

        [Test]
        public void GetMultiplier_FloorOne_IsOne()
        {
            Assert.That(_policy.GetMultiplier(1), Is.EqualTo(1d));
        }

        [Test]
        public void GetMultiplier_FloorFour_IsCumulativePower()
        {
            Assert.That(_policy.GetMultiplier(4), Is.EqualTo(Math.Pow(1.1d, 3d)).Within(0.0000001d));
        }

        [Test]
        public void ScaleValues_AppliesMultiplierOnceAndUsesExistingRoundingShape()
        {
            Assert.That(_policy.ScaleMaximumHealth(10, 4), Is.EqualTo(13));
            Assert.That(_policy.ScaleDirectDamage(10, 4), Is.EqualTo(13));
        }

        [Test]
        public void ScaleValues_ExtremeFloor_SaturatesWithoutWraparound()
        {
            Assert.That(_policy.ScaleMaximumHealth(int.MaxValue, int.MaxValue), Is.EqualTo(int.MaxValue));
            Assert.That(_policy.ScaleDirectDamage(int.MaxValue, int.MaxValue), Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void GetMultiplier_NonPositiveFloor_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _policy.GetMultiplier(0));
        }
    }
}
