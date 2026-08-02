using System;
using System.Reflection;
using System.Collections.Generic;
using Game.Core.Events;
using Game.Core.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class StatusEffectsTests
    {
        [Test]
        public void StatusEffects_ExposesReadOnlyCollectionView()
        {
            var enemy = new EnemyState("enemy", 20);

            Assert.That(
                enemy.StatusEffects,
                Is.AssignableTo<IReadOnlyList<StatusEffectRuntime>>());
            Assert.That(
                enemy.StatusEffects,
                Is.Not.AssignableTo<List<StatusEffectRuntime>>());
        }

        [Test]
        public void StatusChangeNotifications_FireOnceForApplyReapplyAdvanceAndRemove()
        {
            var enemy = new EnemyState("enemy", 20);
            var notifications = new List<StatusEffectsChangedEventArgs>();
            enemy.OnStatusEffectsChanged += notifications.Add;

            StatusEffects.ApplySlow(enemy, 2, "first");
            Assert.That(notifications, Has.Count.EqualTo(1));
            Assert.That(
                notifications[0].Kind,
                Is.EqualTo(StatusEffectsChangeKind.Applied));
            Assert.That(notifications[0].StatusEffectId, Is.EqualTo(StatusEffects.SlowId));

            StatusEffects.ApplySlow(enemy, 1, "second");
            Assert.That(notifications, Has.Count.EqualTo(2));
            Assert.That(
                notifications[1].Kind,
                Is.EqualTo(StatusEffectsChangeKind.Reapplied));

            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(notifications, Has.Count.EqualTo(3));
            Assert.That(
                notifications[2].Kind,
                Is.EqualTo(StatusEffectsChangeKind.Advanced));

            StatusEffects.AdvanceActionTime(
                enemy,
                6f,
                new StatusTimingConfig());
            Assert.That(notifications, Has.Count.EqualTo(4));
            Assert.That(
                notifications[3].Kind,
                Is.EqualTo(StatusEffectsChangeKind.Removed));
            Assert.That(enemy.StatusEffects, Is.Empty);
        }

        [Test]
        public void AdvanceCardTurn_MixedStatusesPublishesOneLogicalNotification()
        {
            var enemy = new EnemyState("enemy", 30);
            StatusEffects.ApplySlow(enemy, 2, "slow");
            StatusEffects.ApplyBurn(enemy, 2, "burn");
            int notifications = 0;
            enemy.OnStatusEffectsChanged += _ => notifications++;

            StatusEffects.AdvanceCardTurn(enemy, new DamageResolver());

            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(enemy.StatusEffects, Has.Count.EqualTo(2));
        }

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

            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void AdvanceActionTime_ReachesUnitBoundaryAcrossTwoTicks()
        {
            var enemy = new EnemyState("enemy", 20);
            var config = new StatusTimingConfig();
            StatusEffects.ApplySlow(enemy, 2, "card.slow");

            StatusEffects.AdvanceActionTime(enemy, 2.9f, config);
            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(2.9f).Within(0.0001f));

            StatusEffects.AdvanceActionTime(enemy, 0.1f, config);
            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(1));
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

            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(1));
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

            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(1));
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

            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(2));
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

            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(1));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(1.5f).Within(0.0001f));
        }

        [Test]
        public void AdvanceActionTime_UsesCustomUnitSeconds()
        {
            var enemy = new EnemyState("enemy", 20);
            var config = new StatusTimingConfig(5f, true, true);
            StatusEffects.ApplySlow(enemy, 2, "card.slow");

            StatusEffects.AdvanceActionTime(enemy, 5f, config);

            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(1));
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

            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(4));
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
            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(0.6f).Within(0.0001f));

            StatusEffects.AdvanceCardTurn(enemy);
            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(1));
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

            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(2));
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

            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(1f));
        }

        [Test]
        public void Runtime_StackCountIsIndependentFromRemainingUnits()
        {
            var runtime = new StatusEffectRuntime(
                StatusEffects.BurnId,
                strength: 0,
                remainingUnits: 3,
                stackCount: 2,
                sourceId: "card.burn");

            Assert.That(runtime.StackCount, Is.EqualTo(2));

            runtime.StackCount = 4;

            Assert.That(runtime.RemainingUnits, Is.EqualTo(3));
            runtime.RemainingUnits = 1;
            Assert.That(runtime.StackCount, Is.EqualTo(4));
        }

        [Test]
        public void ApplyBurn_CreatesStacksWithoutDuration()
        {
            var enemy = new EnemyState("enemy", 20);

            StatusEffects.ApplyBurn(enemy, 2, "card.flamethrower");

            Assert.That(enemy.StatusEffects, Has.Count.EqualTo(1));
            StatusEffectRuntime burn = enemy.StatusEffects[0];
            Assert.That(burn.StatusEffectId, Is.EqualTo(StatusEffects.BurnId));
            Assert.That(burn.StackCount, Is.EqualTo(2));
            Assert.That(burn.Strength, Is.Zero);
            Assert.That(burn.RemainingUnits, Is.Zero);
            Assert.That(burn.UnitProgressSeconds, Is.Zero);
            Assert.That(burn.SourceId, Is.EqualTo("card.flamethrower"));
        }

        [Test]
        public void ApplyBurn_ReapplicationAddsCapsAndPreservesProgress()
        {
            var enemy = new EnemyState("enemy", 20);
            var resolver = new DamageResolver();
            StatusEffects.ApplyBurn(enemy, 4, "first");
            StatusEffects.AdvanceActionTime(
                enemy,
                1.25f,
                new StatusTimingConfig(),
                resolver);

            StatusEffects.ApplyBurn(enemy, 2, "second");

            StatusEffectRuntime burn = enemy.StatusEffects[0];
            Assert.That(burn.StackCount, Is.EqualTo(5));
            Assert.That(burn.UnitProgressSeconds, Is.EqualTo(1.25f));
            Assert.That(burn.SourceId, Is.EqualTo("second"));
        }

        [TestCase("latest-source")]
        [TestCase("")]
        [TestCase(null)]
        public void ApplyBurn_ReapplicationTransfersSubsequentDamageRequestSource(
            string latestSourceId)
        {
            var enemy = new EnemyState("enemy", 20);
            StatusEffects.ApplyBurn(enemy, 1, "first-source");

            StatusEffects.ApplyBurn(enemy, 1, latestSourceId);

            MethodInfo createRequest = typeof(StatusEffects).GetMethod(
                "CreateBurnDamageRequest",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(createRequest, Is.Not.Null);
            var request = (DamageRequest)createRequest.Invoke(
                null,
                new object[] { enemy.StatusEffects[0] });
            Assert.That(request.SourceId, Is.EqualTo(latestSourceId));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void ApplyBurn_InvalidValuesThrowWithoutMutation(int stacks)
        {
            var enemy = new EnemyState("enemy", 20);

            Assert.Throws<ArgumentOutOfRangeException>(
                () => StatusEffects.ApplyBurn(enemy, stacks, "burn"));

            Assert.That(enemy.StatusEffects, Is.Empty);
        }

        [Test]
        public void AdvanceCardTurn_BurnRespectsBlockAndDoesNotPublishAttack()
        {
            var enemy = new EnemyState("enemy", 20);
            var resolver = new DamageResolver();
            int attackEvents = 0;
            resolver.AttackResolved += _ => attackEvents++;
            enemy.GainBlock(3);
            StatusEffects.ApplyBurn(enemy, 2, "card.flamethrower");

            StatusEffects.AdvanceCardTurn(enemy, resolver);

            Assert.That(enemy.Block, Is.Zero);
            Assert.That(enemy.CurrentHealth, Is.EqualTo(19));
            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(1));
            Assert.That(attackEvents, Is.Zero);
        }

        [Test]
        public void AdvanceCardTurn_LastBurnStackDealsDamageThenRemovesEffect()
        {
            var enemy = new EnemyState("enemy", 20);
            StatusEffects.ApplyBurn(enemy, 1, "card.flamethrower");
            var notifications = new List<StatusEffectsChangedEventArgs>();
            enemy.OnStatusEffectsChanged += notifications.Add;

            StatusEffects.AdvanceCardTurn(enemy, new DamageResolver());

            Assert.That(enemy.CurrentHealth, Is.EqualTo(18));
            Assert.That(enemy.StatusEffects, Is.Empty);
            Assert.That(notifications, Has.Count.EqualTo(1));
            Assert.That(
                notifications[0].Kind,
                Is.EqualTo(StatusEffectsChangeKind.Removed));
            Assert.That(notifications[0].StatusEffectId, Is.EqualTo(StatusEffects.BurnId));
        }

        [Test]
        public void TriggerBurn_DealsCurrentStackDamageWithoutChangingState()
        {
            var enemy = new EnemyState("enemy", 20);
            StatusEffects.ApplyBurn(enemy, 4, "card.ignite");
            StatusEffects.AdvanceActionTime(
                enemy,
                1.25f,
                new StatusTimingConfig(),
                new DamageResolver());

            DamageResult result = StatusEffects.TriggerBurn(
                enemy,
                new DamageResolver());

            Assert.That(result.FinalDamage, Is.EqualTo(8));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(12));
            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(4));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.EqualTo(1.25f));
        }

        [Test]
        public void ConsumeBurn_RemovesBeforeReturningCapturedStacks()
        {
            var enemy = new EnemyState("enemy", 20);
            StatusEffects.ApplyBurn(enemy, 5, "card.incinerate");

            int consumed = StatusEffects.ConsumeBurn(enemy);

            Assert.That(consumed, Is.EqualTo(5));
            Assert.That(StatusEffects.HasBurn(enemy), Is.False);
        }

        [Test]
        public void AdvanceCardTurn_MixedSlowAndBurnProcessesBothDuringReverseRemoval()
        {
            var enemy = new EnemyState("enemy", 20);
            StatusEffects.ApplySlow(enemy, 2, "card.slow");
            StatusEffects.ApplyBurn(enemy, 1, "card.flamethrower");

            StatusEffects.AdvanceCardTurn(enemy, new DamageResolver());

            Assert.That(enemy.CurrentHealth, Is.EqualTo(18));
            Assert.That(StatusEffects.HasBurn(enemy), Is.False);
            Assert.That(StatusEffects.HasSlow(enemy), Is.True);
            Assert.That(enemy.StatusEffects, Has.Count.EqualTo(1));
            Assert.That(enemy.StatusEffects[0].StatusEffectId, Is.EqualTo(StatusEffects.SlowId));
            Assert.That(enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(1));
        }

        [Test]
        public void AdvanceActionTime_BurnTicksAtTwoPointNinePlusPointOne()
        {
            var enemy = new EnemyState("enemy", 20);
            var resolver = new DamageResolver();
            StatusEffects.ApplyBurn(enemy, 3, "card.flamethrower");

            StatusEffects.AdvanceActionTime(
                enemy,
                2.9f,
                new StatusTimingConfig(),
                resolver);
            Assert.That(enemy.CurrentHealth, Is.EqualTo(20));
            Assert.That(
                enemy.StatusEffects[0].UnitProgressSeconds,
                Is.EqualTo(2.9f).Within(0.0001f));

            StatusEffects.AdvanceActionTime(
                enemy,
                0.1f,
                new StatusTimingConfig(),
                resolver);

            Assert.That(enemy.CurrentHealth, Is.EqualTo(14));
            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.Zero);
        }

        [Test]
        public void AdvanceActionTime_BurnLargeDeltaProcessesEveryUnitOnce()
        {
            var enemy = new EnemyState("enemy", 100);
            StatusEffects.ApplyBurn(enemy, 3, "card.flamethrower");

            StatusEffects.AdvanceActionTime(
                enemy,
                10.5f,
                new StatusTimingConfig(),
                new DamageResolver());

            Assert.That(enemy.CurrentHealth, Is.EqualTo(88));
            Assert.That(enemy.StatusEffects, Is.Empty);
        }

        [Test]
        public void AdvanceActionTime_BurnStopsSequentialTicksOnDeath()
        {
            var enemy = new EnemyState("enemy", 5);
            StatusEffects.ApplyBurn(enemy, 3, "card.flamethrower");

            StatusEffects.AdvanceActionTime(
                enemy,
                9f,
                new StatusTimingConfig(),
                new DamageResolver());

            Assert.That(enemy.IsDead, Is.True);
            Assert.That(enemy.CurrentHealth, Is.Zero);
            Assert.That(enemy.StatusEffects, Has.Count.EqualTo(1));
            Assert.That(enemy.StatusEffects[0].StackCount, Is.EqualTo(2));
            Assert.That(enemy.StatusEffects[0].UnitProgressSeconds, Is.Zero);
        }
    }
}
