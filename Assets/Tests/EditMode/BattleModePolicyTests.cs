using System;
using Game.Battle;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class BattleModePolicyTests
    {
        [Test]
        public void CanEnterCardMode_Before20Seconds_False()
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(policy.CanEnterCardMode(19.99f, candidateCount: 1, isTransitioning: false), Is.False);
        }

        [Test]
        public void CanEnterCardMode_AtExactly20Seconds_True()
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(policy.CanEnterCardMode(20f, candidateCount: 1, isTransitioning: false), Is.True);
        }

        [Test]
        public void CanEnterCardMode_NoCandidates_False()
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(policy.CanEnterCardMode(30f, candidateCount: 0, isTransitioning: false), Is.False);
        }

        [Test]
        public void CanEnterCardMode_WhileTransitioning_False()
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(policy.CanEnterCardMode(30f, candidateCount: 2, isTransitioning: true), Is.False);
        }

        [Test]
        public void CanReturnToActionMode_OnlyBlockedByTransition()
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(policy.CanReturnToActionMode(isTransitioning: false), Is.True);
            Assert.That(policy.CanReturnToActionMode(isTransitioning: true), Is.False);
        }

        [Test]
        public void Constructor_NegativeSeconds_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BattleModePolicy(-1f));
        }

        [Test]
        public void ZeroSecondPolicy_AllowsImmediateEntry()
        {
            // 개발용 씬에서 대기 없이 전환을 테스트할 때 사용하는 설정
            var policy = new BattleModePolicy(0f);

            Assert.That(policy.CanEnterCardMode(0f, candidateCount: 1, isTransitioning: false), Is.True);
        }
    }
}
