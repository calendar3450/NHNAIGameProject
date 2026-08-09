using System;
using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class ActiveRunClockTests
    {
        private ActiveRunClock _clock;

        [SetUp]
        public void SetUp()
        {
            _clock = new ActiveRunClock();
        }

        [Test]
        public void Tick_CountsOnlyPlayableUnpausedTime()
        {
            Assert.That(_clock.TryBeginFirstPlayableFloor(10L, 1), Is.True);

            _clock.Tick(3d, isPaused: false);
            _clock.Tick(5d, isPaused: true);
            _clock.Tick(2d, isPaused: false);

            Assert.That(_clock.CurrentFloorElapsedSeconds, Is.EqualTo(5d));
            Assert.That(_clock.TotalActiveSeconds, Is.EqualTo(5d));
        }

        [Test]
        public void Transition_ExcludesLoadingAndSealsAtNextPlayableEntry()
        {
            _clock.TryBeginFirstPlayableFloor(10L, 1);
            _clock.Tick(12d, isPaused: false);
            Assert.That(_clock.TrySuspendForTransition(10L, 1), Is.True);
            _clock.Tick(100d, isPaused: false);

            bool entered = _clock.TryEnterNextPlayableFloor(10L, 2, out double completedSeconds);

            Assert.That(entered, Is.True);
            Assert.That(completedSeconds, Is.EqualTo(12d));
            Assert.That(_clock.CurrentFloor, Is.EqualTo(2));
            Assert.That(_clock.CurrentFloorElapsedSeconds, Is.Zero);
            Assert.That(_clock.TotalActiveSeconds, Is.EqualTo(12d));
        }

        [Test]
        public void TutorialFloorZero_CanTransitionToFirstDungeonFloor()
        {
            Assert.That(_clock.TryBeginFirstPlayableFloor(10L, 0), Is.True);
            Assert.That(_clock.TrySuspendForTransition(10L, 0), Is.True);

            bool entered = _clock.TryEnterNextPlayableFloor(10L, 1, out double completedSeconds);

            Assert.That(entered, Is.True);
            Assert.That(completedSeconds, Is.Zero);
            Assert.That(_clock.CurrentFloor, Is.EqualTo(1));
        }

        [Test]
        public void DuplicatePlayableFloorCommit_IsIdempotent()
        {
            Assert.That(_clock.TryBeginFirstPlayableFloor(10L, 1), Is.True);
            Assert.That(_clock.TryBeginFirstPlayableFloor(10L, 1), Is.False);
        }

        [Test]
        public void StaleGenerationCannotSuspendCurrentRun()
        {
            _clock.TryBeginFirstPlayableFloor(10L, 1);

            Assert.That(_clock.TrySuspendForTransition(9L, 1), Is.False);
            Assert.That(_clock.IsTicking, Is.True);
        }

        [TestCase(-0.01d)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void Tick_InvalidDelta_Throws(double deltaSeconds)
        {
            _clock.TryBeginFirstPlayableFloor(10L, 1);
            Assert.Throws<ArgumentOutOfRangeException>(() => _clock.Tick(deltaSeconds, false));
        }
    }
}
