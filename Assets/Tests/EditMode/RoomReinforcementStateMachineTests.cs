using System;
using Game.Battle;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class RoomReinforcementStateMachineTests
    {
        [Test]
        public void Constructor_InvalidInputs_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new RoomReinforcementStateMachine(-1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RoomReinforcementStateMachine(1, -1));
        }

        [Test]
        public void CardKills_ReserveOnlyOneWave_AndActionResumeExposesOneAttempt()
        {
            var machine = new RoomReinforcementStateMachine(2, 5);

            Assert.That(machine.HandleEnemyDeath(5, false), Is.True);
            Assert.That(machine.State, Is.EqualTo(RoomReinforcementState.PendingMode));
            Assert.That(machine.HandleEnemyDeath(4, false), Is.False);
            Assert.That(machine.HandleEnemyDeath(3, false), Is.False);
            Assert.That(machine.HandleActionModeResumed(), Is.True);
            Assert.That(machine.HandleActionModeResumed(), Is.False);
            Assert.That(machine.BeginSpawnAttempt(), Is.True);
            Assert.That(machine.BeginSpawnAttempt(), Is.False);
            Assert.That(machine.PendingWaveCount, Is.EqualTo(2));
        }

        [Test]
        public void FirstCommit_ReusesThresholdAndRequiresNewQualifyingDeathForSecondWave()
        {
            var machine = new RoomReinforcementStateMachine(2, 5);
            machine.HandleEnemyDeath(5, true);
            machine.BeginSpawnAttempt();

            machine.CompleteSpawnAttempt(ReinforcementSpawnOutcome.Committed);

            Assert.That(machine.State, Is.EqualTo(RoomReinforcementState.Rearming));
            Assert.That(machine.CommittedWaveCount, Is.EqualTo(1));
            Assert.That(machine.PendingWaveCount, Is.EqualTo(1));
            Assert.That(machine.BeginSpawnAttempt(), Is.False);

            Assert.That(machine.HandleEnemyDeath(6, true), Is.False);
            Assert.That(machine.State, Is.EqualTo(RoomReinforcementState.Rearming));
            Assert.That(machine.HandleEnemyDeath(5, true), Is.True);
            Assert.That(machine.State, Is.EqualTo(RoomReinforcementState.PendingPlacement));
        }

        [Test]
        public void CardModeDepletion_FirstCommitStillRequiresOneNewDeathForSecondWave()
        {
            var machine = new RoomReinforcementStateMachine(2, 5);
            Assert.That(machine.HandleEnemyDeath(5, false), Is.True);
            Assert.That(machine.HandleEnemyDeath(0, false), Is.False);
            Assert.That(machine.HandleActionModeResumed(), Is.True);
            Assert.That(machine.BeginSpawnAttempt(), Is.True);

            machine.CompleteSpawnAttempt(ReinforcementSpawnOutcome.Committed);

            Assert.That(machine.State, Is.EqualTo(RoomReinforcementState.Rearming));
            Assert.That(machine.CommittedWaveCount, Is.EqualTo(1));
            Assert.That(machine.BeginSpawnAttempt(), Is.False);
            Assert.That(machine.HandleEnemyDeath(4, true), Is.True);
            Assert.That(machine.State, Is.EqualTo(RoomReinforcementState.PendingPlacement));
        }

        [Test]
        public void PlacementFailure_RemainsReservedUntilExplicitRetryCommits()
        {
            var machine = new RoomReinforcementStateMachine(1, 2);
            machine.HandleEnemyDeath(2, true);
            machine.BeginSpawnAttempt();

            machine.CompleteSpawnAttempt(ReinforcementSpawnOutcome.PlacementUnavailable);

            Assert.That(machine.State, Is.EqualTo(RoomReinforcementState.PendingPlacement));
            Assert.That(machine.PendingWaveCount, Is.EqualTo(1));
            Assert.That(machine.BeginSpawnAttempt(), Is.False);
            Assert.That(machine.RetryPlacement(), Is.True);

            machine.CompleteSpawnAttempt(ReinforcementSpawnOutcome.Committed);

            Assert.That(machine.State, Is.EqualTo(RoomReinforcementState.Exhausted));
            Assert.That(machine.PendingWaveCount, Is.Zero);
        }

        [Test]
        public void MaximumTwoWaves_NoThirdEligibility()
        {
            var machine = new RoomReinforcementStateMachine(2, 5);

            CommitWaveAfterDeath(machine, 5);
            CommitWaveAfterDeath(machine, 4);

            Assert.That(machine.State, Is.EqualTo(RoomReinforcementState.Exhausted));
            Assert.That(machine.HandleEnemyDeath(0, true), Is.False);
            Assert.That(machine.CommittedWaveCount, Is.EqualTo(2));
        }

        [Test]
        public void Cancel_IsIdempotent_AndNewEncounterHasNoCarryOver()
        {
            var cancelled = new RoomReinforcementStateMachine(2, 5);
            cancelled.HandleEnemyDeath(5, false);

            Assert.That(cancelled.Cancel(), Is.True);
            Assert.That(cancelled.Cancel(), Is.False);
            Assert.That(cancelled.State, Is.EqualTo(RoomReinforcementState.Cancelled));
            Assert.That(cancelled.PendingWaveCount, Is.Zero);
            Assert.That(cancelled.HandleActionModeResumed(), Is.False);
            Assert.That(cancelled.HandleEnemyDeath(0, true), Is.False);

            var nextEncounter = new RoomReinforcementStateMachine(1, 3);
            Assert.That(nextEncounter.State, Is.EqualTo(RoomReinforcementState.Planned));
            Assert.That(nextEncounter.PendingWaveCount, Is.EqualTo(1));
        }

        [Test]
        public void FatalSpawnFailure_CancelsWithoutConsumingAsCommitted()
        {
            var machine = new RoomReinforcementStateMachine(1, 2);
            machine.HandleEnemyDeath(2, true);
            machine.BeginSpawnAttempt();

            machine.CompleteSpawnAttempt(ReinforcementSpawnOutcome.FatalFailure);

            Assert.That(machine.State, Is.EqualTo(RoomReinforcementState.Cancelled));
            Assert.That(machine.CommittedWaveCount, Is.Zero);
            Assert.That(machine.PendingWaveCount, Is.Zero);
        }

        private static void CommitWaveAfterDeath(RoomReinforcementStateMachine machine, int liveCount)
        {
            Assert.That(machine.HandleEnemyDeath(liveCount, true), Is.True);
            Assert.That(machine.BeginSpawnAttempt(), Is.True);
            machine.CompleteSpawnAttempt(ReinforcementSpawnOutcome.Committed);
        }
    }
}
