using System;
using System.Collections.Generic;
using Game.Battle;
using Game.Core.Events;
using Game.Core.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class BlockRuntimeTests
    {
        [Test]
        public void Grant_ShorterLifetime_AddsAmountAndPreservesProgress()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            var timing = new StatusTimingConfig();
            runtime.Grant(5, declaredLifetimeUnits: 2);
            runtime.AdvanceActionTime(1.25f, timing);

            BlockGrantResult result = runtime.Grant(
                2,
                declaredLifetimeUnits: 1);

            Assert.That(player.Block, Is.EqualTo(7));
            Assert.That(runtime.RemainingUnits, Is.EqualTo(2));
            Assert.That(runtime.UnitProgressSeconds, Is.EqualTo(1.25f));
            Assert.That(result.AppliedAmount, Is.EqualTo(2));
            Assert.That(result.LifetimeRefreshed, Is.False);
        }

        [Test]
        public void Grant_LongerAndSameLifetime_UseMaxAndRefreshProgress()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            runtime.Grant(5, declaredLifetimeUnits: 1);
            runtime.AdvanceActionTime(1f, new StatusTimingConfig());

            BlockGrantResult longer = runtime.Grant(
                2,
                declaredLifetimeUnits: 2);
            runtime.AdvanceActionTime(1f, new StatusTimingConfig());
            BlockGrantResult same = runtime.Grant(
                1,
                declaredLifetimeUnits: 2);

            Assert.That(player.Block, Is.EqualTo(8));
            Assert.That(longer.PreviousLifetimeUnits, Is.EqualTo(1));
            Assert.That(longer.CurrentLifetimeUnits, Is.EqualTo(2));
            Assert.That(longer.LifetimeRefreshed, Is.True);
            Assert.That(same.PreviousLifetimeUnits, Is.EqualTo(2));
            Assert.That(same.CurrentLifetimeUnits, Is.EqualTo(2));
            Assert.That(same.LifetimeRefreshed, Is.True);
            Assert.That(runtime.RemainingUnits, Is.EqualTo(2));
            Assert.That(runtime.UnitProgressSeconds, Is.Zero);
        }

        [Test]
        public void Grant_AtCapActualZero_StillRefreshesEligibleLifetime()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            runtime.Grant(12, declaredLifetimeUnits: 1, cap: 12);
            runtime.AdvanceActionTime(1f, new StatusTimingConfig());

            BlockGrantResult result = runtime.Grant(
                7,
                declaredLifetimeUnits: 2,
                cap: 12);

            Assert.That(result.RequestedAmount, Is.EqualTo(7));
            Assert.That(result.AppliedAmount, Is.Zero);
            Assert.That(result.PreviousAmount, Is.EqualTo(12));
            Assert.That(result.CurrentAmount, Is.EqualTo(12));
            Assert.That(result.LifetimeRefreshed, Is.True);
            Assert.That(player.Block, Is.EqualTo(12));
            Assert.That(runtime.RemainingUnits, Is.EqualTo(2));
            Assert.That(runtime.UnitProgressSeconds, Is.Zero);
        }

        [Test]
        public void Grant_ZeroAmount_IsNoOpAndDoesNotRefreshLifetime()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            runtime.Grant(5, declaredLifetimeUnits: 2);
            runtime.AdvanceActionTime(1f, new StatusTimingConfig());

            BlockGrantResult result = runtime.Grant(
                0,
                declaredLifetimeUnits: 2);

            Assert.That(result.AppliedAmount, Is.Zero);
            Assert.That(result.LifetimeRefreshed, Is.False);
            Assert.That(runtime.RemainingUnits, Is.EqualTo(2));
            Assert.That(runtime.UnitProgressSeconds, Is.EqualTo(1f));
        }

        [TestCase(-1, 1, null)]
        [TestCase(1, 0, null)]
        [TestCase(1, -1, null)]
        [TestCase(1, 1, -1)]
        public void Grant_InvalidInput_ThrowsWithoutMutation(
            int amount,
            int declaredLifetimeUnits,
            int? cap)
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            runtime.Grant(5, declaredLifetimeUnits: 2);
            runtime.AdvanceActionTime(1f, new StatusTimingConfig());

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                runtime.Grant(amount, declaredLifetimeUnits, cap));

            Assert.That(player.Block, Is.EqualTo(5));
            Assert.That(runtime.RemainingUnits, Is.EqualTo(2));
            Assert.That(runtime.UnitProgressSeconds, Is.EqualTo(1f));
        }

        [Test]
        public void Grant_Overflow_ThrowsWithoutMutation()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            runtime.Grant(int.MaxValue, declaredLifetimeUnits: 2);
            runtime.AdvanceActionTime(1f, new StatusTimingConfig());

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                runtime.Grant(1, declaredLifetimeUnits: 2));

            Assert.That(player.Block, Is.EqualTo(int.MaxValue));
            Assert.That(runtime.RemainingUnits, Is.EqualTo(2));
            Assert.That(runtime.UnitProgressSeconds, Is.EqualTo(1f));
        }

        [Test]
        public void DirectGainBlock_Overflow_ThrowsWithoutMutation()
        {
            var player = new PlayerState();
            player.GainBlock(int.MaxValue);

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                player.GainBlock(1));

            Assert.That(player.Block, Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void ConsumeAll_ClearsBlockWithConsumedReason()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            BlockChangeReason observedReason = BlockChangeReason.Unknown;
            player.OnBlockChanged += args => observedReason = args.Reason;
            runtime.Grant(5, declaredLifetimeUnits: 1);

            runtime.ConsumeAll();

            Assert.That(player.Block, Is.Zero);
            Assert.That(runtime.RemainingUnits, Is.Zero);
            Assert.That(observedReason, Is.EqualTo(BlockChangeReason.Consumed));
        }

        [Test]
        public void AdvanceActionTime_BeforeBoundaryPreservesBlock()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            runtime.Grant(5, declaredLifetimeUnits: 1);

            runtime.AdvanceActionTime(2.9f, new StatusTimingConfig());

            Assert.That(player.Block, Is.EqualTo(5));
            Assert.That(runtime.RemainingUnits, Is.EqualTo(1));
            Assert.That(runtime.UnitProgressSeconds, Is.EqualTo(2.9f).Within(0.0001f));
        }

        [Test]
        public void AdvanceActionTime_SplitTicksAtExactBoundaryExpireImmediately()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            runtime.Grant(5, declaredLifetimeUnits: 1);

            runtime.AdvanceActionTime(2.9f, new StatusTimingConfig());
            runtime.AdvanceActionTime(0.1f, new StatusTimingConfig());

            Assert.That(player.Block, Is.Zero);
            Assert.That(runtime.RemainingUnits, Is.Zero);
            Assert.That(runtime.UnitProgressSeconds, Is.Zero);
        }

        [Test]
        public void AdvanceActionTime_LargeDeltaConsumesMultipleUnitsInOneCall()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 3);
            runtime.Grant(5, declaredLifetimeUnits: 3);

            runtime.AdvanceActionTime(6.5f, new StatusTimingConfig());

            Assert.That(player.Block, Is.EqualTo(5));
            Assert.That(runtime.RemainingUnits, Is.EqualTo(1));
            Assert.That(runtime.UnitProgressSeconds, Is.EqualTo(0.5f).Within(0.0001f));

            runtime.AdvanceActionTime(1000000f, new StatusTimingConfig());
            Assert.That(player.Block, Is.Zero);
        }

        [Test]
        public void DamageExhaustion_ClearsDurationAndPartialProgress()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 2);
            runtime.Grant(5, declaredLifetimeUnits: 2);
            runtime.AdvanceActionTime(1.5f, new StatusTimingConfig());

            player.ApplyDamage(5);

            Assert.That(player.Block, Is.Zero);
            Assert.That(runtime.RemainingUnits, Is.Zero);
            Assert.That(runtime.UnitProgressSeconds, Is.Zero);
        }

        [Test]
        public void AdvanceUnit_PreservesActionPartialProgress()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 2);
            runtime.Grant(5, declaredLifetimeUnits: 2);
            runtime.AdvanceActionTime(0.6f, new StatusTimingConfig());

            runtime.AdvanceUnit();

            Assert.That(player.Block, Is.EqualTo(5));
            Assert.That(runtime.RemainingUnits, Is.EqualTo(1));
            Assert.That(runtime.UnitProgressSeconds, Is.EqualTo(0.6f).Within(0.0001f));

            runtime.AdvanceActionTime(2.4f, new StatusTimingConfig());
            Assert.That(player.Block, Is.Zero);
        }

        [Test]
        public void Expiry_RaisesOneBlockChangedEvent()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            var changes =
                new List<(int Previous, int Current, BlockChangeReason Reason)>();
            player.OnBlockChanged += args =>
                changes.Add((args.Previous, args.Current, args.Reason));
            runtime.Grant(5, declaredLifetimeUnits: 1);

            runtime.AdvanceActionTime(3f, new StatusTimingConfig());
            runtime.AdvanceActionTime(3f, new StatusTimingConfig());

            Assert.That(
                changes,
                Is.EqualTo(new[]
                {
                    (0, 5, BlockChangeReason.Gain),
                    (5, 0, BlockChangeReason.Expired)
                }));
        }

        [TestCase(-0.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void AdvanceActionTime_InvalidDeltaThrowsWithoutMutation(
            float deltaSeconds)
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            runtime.Grant(5, declaredLifetimeUnits: 1);
            runtime.AdvanceActionTime(1f, new StatusTimingConfig());

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                runtime.AdvanceActionTime(
                    deltaSeconds,
                    new StatusTimingConfig()));

            Assert.That(player.Block, Is.EqualTo(5));
            Assert.That(runtime.RemainingUnits, Is.EqualTo(1));
            Assert.That(runtime.UnitProgressSeconds, Is.EqualTo(1f));
        }

        [Test]
        public void AdvanceActionTime_ZeroIsNoOp()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            runtime.Grant(5, declaredLifetimeUnits: 1);
            runtime.AdvanceActionTime(1f, new StatusTimingConfig());

            runtime.AdvanceActionTime(0f, new StatusTimingConfig());

            Assert.That(player.Block, Is.EqualTo(5));
            Assert.That(runtime.RemainingUnits, Is.EqualTo(1));
            Assert.That(runtime.UnitProgressSeconds, Is.EqualTo(1f));
        }

        [Test]
        public void Dispose_UnsubscribesAndRejectsFurtherAdvance()
        {
            var player = new PlayerState();
            var runtime = new BlockRuntime(player, durationUnits: 1);

            runtime.Dispose();
            runtime.Dispose();
            player.GainBlock(5);

            Assert.That(runtime.RemainingUnits, Is.Zero);
            Assert.That(runtime.UnitProgressSeconds, Is.Zero);
            Assert.Throws<ObjectDisposedException>(() =>
                runtime.AdvanceActionTime(1f, new StatusTimingConfig()));
        }

        [Test]
        public void Registry_AdvancesOwnersWithoutPriorCardModeEntry()
        {
            var player = new PlayerState();
            var enemy = new EnemyState("enemy", 20);
            player.GainBlock(5);
            enemy.GainBlock(7);
            var context = new BattleContext(player, new[] { enemy });

            using var registry = new CombatantBlockRuntimeRegistry(context);

            Assert.That(registry.Count, Is.EqualTo(2));
            registry.AdvanceActionTime(3f, new StatusTimingConfig());

            Assert.That(player.Block, Is.Zero);
            Assert.That(enemy.Block, Is.Zero);
        }
    }
}
