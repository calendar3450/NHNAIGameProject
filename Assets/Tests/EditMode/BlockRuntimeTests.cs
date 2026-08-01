using System;
using System.Collections.Generic;
using Game.Core.Events;
using Game.Core.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class BlockRuntimeTests
    {
        [Test]
        public void GainBlock_PreservesLongerLifetimeAndClearsPartialProgress()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            var timing = new StatusTimingConfig();
            player.GainBlock(5);
            runtime.ExtendLifetime(1, maximumUnits: 2);
            runtime.AdvanceActionTime(1.25f, timing);

            player.GainBlock(2);

            Assert.That(player.Block, Is.EqualTo(7));
            Assert.That(runtime.RemainingUnits, Is.EqualTo(2));
            Assert.That(runtime.UnitProgressSeconds, Is.Zero);
        }

        [Test]
        public void ExtendLifetime_AddsUnitsUpToCap()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            player.GainBlock(5);

            runtime.ExtendLifetime(1, maximumUnits: 2);
            runtime.ExtendLifetime(1, maximumUnits: 2);

            Assert.That(runtime.RemainingUnits, Is.EqualTo(2));
        }

        [Test]
        public void ConsumeAll_ClearsBlockWithConsumedReason()
        {
            var player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            BlockChangeReason observedReason = BlockChangeReason.Unknown;
            player.OnBlockChanged += args => observedReason = args.Reason;
            player.GainBlock(5);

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
            player.GainBlock(5);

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
            player.GainBlock(5);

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
            player.GainBlock(5);
            runtime.ExtendLifetime(2, maximumUnits: 3);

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
            player.GainBlock(5);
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
            player.GainBlock(5);
            runtime.ExtendLifetime(1, maximumUnits: 2);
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
            player.GainBlock(5);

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
            player.GainBlock(5);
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
            player.GainBlock(5);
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
    }
}
