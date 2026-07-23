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
        public void CanReturnToActionMode_RequiresThreeTurnsAndThreeEnergy()
        {
            var policy = new BattleModePolicy(20f, cardTurnsBeforeActionMode: 3, actionModeEnergyCost: 3);

            Assert.That(policy.CanReturnToActionMode(completedTurns: 3, currentEnergy: 3, isTransitioning: false), Is.True);
            Assert.That(policy.CanReturnToActionMode(completedTurns: 2, currentEnergy: 3, isTransitioning: false), Is.False, "3턴 미만이면 복귀 불가");
            Assert.That(policy.CanReturnToActionMode(completedTurns: 3, currentEnergy: 2, isTransitioning: false), Is.False, "에너지 3 미만이면 복귀 불가");
            Assert.That(policy.CanReturnToActionMode(completedTurns: 4, currentEnergy: 3, isTransitioning: false), Is.True, "3턴 초과는 허용");
        }

        [Test]
        public void CanReturnToActionMode_BlockedWhileEnemyActionResolving()
        {
            // COMBAT_RULES 8.4: 적 행동 처리 중 전환 불가
            var policy = new BattleModePolicy(20f);

            Assert.That(policy.CanReturnToActionMode(completedTurns: 3, currentEnergy: 3, isTransitioning: true), Is.False);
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
