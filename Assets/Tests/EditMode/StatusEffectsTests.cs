using System;
using Game.Core.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class StatusEffectsTests
    {
        [Test]
        public void Slow_LastForTwoCompletedEnemyTurns()
        {
            var enemy = new EnemyState("enemy", 20);

            StatusEffects.ApplySlow(enemy, 2, "card.slow");
            Assert.That(StatusEffects.HasSlow(enemy), Is.True);

            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(StatusEffects.HasSlow(enemy), Is.True);

            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(StatusEffects.HasSlow(enemy), Is.False);
        }

        [Test]
        public void Slow_ReapplicationAddsRemainingTurns()
        {
            var enemy = new EnemyState("enemy", 20);
            StatusEffects.ApplySlow(enemy, 1, "first");
            StatusEffects.ApplySlow(enemy, 2, "second");

            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(StatusEffects.HasSlow(enemy), Is.True);
            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(StatusEffects.HasSlow(enemy), Is.True);
            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(StatusEffects.HasSlow(enemy), Is.False);
        }

        [Test]
        public void ApplySlow_NonPositiveTurns_ThrowsWithoutMutation()
        {
            var enemy = new EnemyState("enemy", 20);

            Assert.Throws<ArgumentOutOfRangeException>(
                () => StatusEffects.ApplySlow(enemy, 0, "card.slow"));

            Assert.That(enemy.StatusEffects, Is.Empty);
        }

        [Test]
        public void ApplySlow_OverflowingReapplication_ThrowsWithoutChangingTurns()
        {
            var enemy = new EnemyState("enemy", 20);
            StatusEffects.ApplySlow(enemy, int.MaxValue, "card.slow");

            Assert.Throws<OverflowException>(
                () => StatusEffects.ApplySlow(enemy, 1, "card.slow"));

            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void AdvanceActionTime_ReachesUnitBoundaryAcrossTwoTicks()
        {
            var enemy = new EnemyState("enemy", 20);
            var config = new StatusTimingConfig();
            StatusEffects.ApplySlow(enemy, 2, "card.slow");

            StatusEffects.AdvanceActionTime(enemy, 2.9f, config);
            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(2.9f).Within(0.0001f));

            StatusEffects.AdvanceActionTime(enemy, 0.1f, config);
            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(1));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void AdvanceActionTime_NormalizesTwoPointEightPlusPointTwoBoundary()
        {
            var enemy = new EnemyState("enemy", 20);
            var config = new StatusTimingConfig();
            StatusEffects.ApplySlow(enemy, 2, "card.slow");

            StatusEffects.AdvanceActionTime(enemy, 2.8f, config);
            StatusEffects.AdvanceActionTime(enemy, 0.2f, config);

            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(1));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(0f));
        }

        [Test]
        public void AdvanceActionTime_NormalizesThirtyRepeatedPointOneTicks()
        {
            var enemy = new EnemyState("enemy", 20);
            var config = new StatusTimingConfig();
            StatusEffects.ApplySlow(enemy, 2, "card.slow");

            for (int index = 0; index < 30; index++)
            {
                StatusEffects.AdvanceActionTime(enemy, 0.1f, config);
            }

            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(1));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(0f));
        }

        [Test]
        public void AdvanceActionTime_SplitTicksAccumulateWithoutLosingProgress()
        {
            var enemy = new EnemyState("enemy", 20);
            var config = new StatusTimingConfig();
            StatusEffects.ApplySlow(enemy, 2, "card.slow");

            StatusEffects.AdvanceActionTime(enemy, 1.25f, config);
            StatusEffects.AdvanceActionTime(enemy, 1.5f, config);

            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(2.75f).Within(0.0001f));
        }

        [Test]
        public void AdvanceActionTime_ExactSixSecondsExpiresTwoUnits()
        {
            var enemy = new EnemyState("enemy", 20);
            StatusEffects.ApplySlow(enemy, 2, "card.slow");

            StatusEffects.AdvanceActionTime(enemy, 6f, new StatusTimingConfig());

            Assert.That(StatusEffects.HasSlow(enemy), Is.False);
            Assert.That(enemy.StatusEffects, Is.Empty);
        }

        [Test]
        public void AdvanceActionTime_LargeDeltaConsumesMultipleUnitsInOneCall()
        {
            var enemy = new EnemyState("enemy", 20);
            StatusEffects.ApplySlow(enemy, 4, "card.slow");

            StatusEffects.AdvanceActionTime(enemy, 10.5f, new StatusTimingConfig());

            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(1));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(1.5f).Within(0.0001f));
        }

        [Test]
        public void AdvanceActionTime_UsesCustomUnitSeconds()
        {
            var enemy = new EnemyState("enemy", 20);
            var config = new StatusTimingConfig(5f, true, true);
            StatusEffects.ApplySlow(enemy, 2, "card.slow");

            StatusEffects.AdvanceActionTime(enemy, 5f, config);

            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(1));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void ApplySlow_ReapplicationPreservesPartialActionProgress()
        {
            var enemy = new EnemyState("enemy", 20);
            var config = new StatusTimingConfig();
            StatusEffects.ApplySlow(enemy, 2, "first");
            StatusEffects.AdvanceActionTime(enemy, 1.4f, config);

            StatusEffects.ApplySlow(enemy, 2, "second");

            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(4));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(1.4f).Within(0.0001f));
        }

        [Test]
        public void AdvanceCardTurn_PreservesPartialProgressForFivePointFourSecondRoundTrip()
        {
            var enemy = new EnemyState("enemy", 20);
            var config = new StatusTimingConfig();
            StatusEffects.ApplySlow(enemy, 2, "card.slow");

            // Six seconds minus 0.6 seconds leaves 5.4 seconds, which is ceil(5.4 / 3) = two turns.
            StatusEffects.AdvanceActionTime(enemy, 0.6f, config);
            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(0.6f).Within(0.0001f));

            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(1));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(0.6f).Within(0.0001f));

            StatusEffects.AdvanceActionTime(enemy, 2.4f, config);
            Assert.That(enemy.StatusEffects, Is.Empty);
        }

        [TestCase(-0.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void AdvanceActionTime_InvalidDeltaThrowsWithoutMutation(float deltaSeconds)
        {
            var enemy = new EnemyState("enemy", 20);
            var config = new StatusTimingConfig();
            StatusEffects.ApplySlow(enemy, 2, "card.slow");
            StatusEffects.AdvanceActionTime(enemy, 1f, config);

            Assert.Throws<ArgumentOutOfRangeException>(
                () => StatusEffects.AdvanceActionTime(enemy, deltaSeconds, config));

            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(1f));
        }

        [Test]
        public void AdvanceActionTime_ZeroDoesNotChangeRuntime()
        {
            var enemy = new EnemyState("enemy", 20);
            var config = new StatusTimingConfig();
            StatusEffects.ApplySlow(enemy, 2, "card.slow");
            StatusEffects.AdvanceActionTime(enemy, 1f, config);

            StatusEffects.AdvanceActionTime(enemy, 0f, config);

            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(1f));
        }
    }
}
