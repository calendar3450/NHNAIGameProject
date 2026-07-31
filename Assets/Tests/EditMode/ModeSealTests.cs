using System;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// 보스 '기관 군신상' 모드 전환 봉인의 순수 로직 검증:
    /// BattleContext 봉인 상태 전이, BattleModePolicy 봉인 게이트, 카드 턴 완료 시 봉인 감소.
    /// </summary>
    public sealed class ModeSealTests
    {
        private static BattleContext CreateContext()
        {
            return new BattleContext(
                new PlayerState(),
                new[] { new EnemyState("seal-test-enemy", 300) });
        }

        [Test]
        public void ActivateModeSeal_SetsSealedStateAndTurns()
        {
            BattleContext context = CreateContext();

            context.ActivateModeSeal(3);

            Assert.That(context.IsModeSwitchSealed, Is.True);
            Assert.That(context.ModeSealRemainingCardTurns, Is.EqualTo(3));
        }

        [Test]
        public void ActivateModeSeal_ZeroTurns_IsTimeBasedSeal()
        {
            BattleContext context = CreateContext();

            context.ActivateModeSeal(0);

            Assert.That(context.IsModeSwitchSealed, Is.True);
            Assert.That(context.ModeSealRemainingCardTurns, Is.Zero);

            // 시간 기반 봉인은 턴 감소로 풀리지 않는다 — 시전자가 직접 해제한다
            context.TickModeSealCardTurn();
            Assert.That(context.IsModeSwitchSealed, Is.True);
        }

        [Test]
        public void ActivateModeSeal_NegativeTurns_Throws()
        {
            BattleContext context = CreateContext();

            Assert.Throws<ArgumentOutOfRangeException>(
                () => context.ActivateModeSeal(-1));
        }

        [Test]
        public void ClearModeSeal_ResetsStateAndIsIdempotent()
        {
            BattleContext context = CreateContext();
            context.ActivateModeSeal(3);

            context.ClearModeSeal();

            Assert.That(context.IsModeSwitchSealed, Is.False);
            Assert.That(context.ModeSealRemainingCardTurns, Is.Zero);

            Assert.DoesNotThrow(() => context.ClearModeSeal());
        }

        [Test]
        public void TickModeSealCardTurn_DecrementsAndClearsAtZero()
        {
            BattleContext context = CreateContext();
            context.ActivateModeSeal(3);

            context.TickModeSealCardTurn();
            Assert.That(context.IsModeSwitchSealed, Is.True);
            Assert.That(context.ModeSealRemainingCardTurns, Is.EqualTo(2));

            context.TickModeSealCardTurn();
            Assert.That(context.IsModeSwitchSealed, Is.True);

            context.TickModeSealCardTurn();
            Assert.That(context.IsModeSwitchSealed, Is.False);
            Assert.That(context.ModeSealRemainingCardTurns, Is.Zero);
        }

        [Test]
        public void TickModeSealCardTurn_WithoutActiveSeal_DoesNothing()
        {
            BattleContext context = CreateContext();

            Assert.DoesNotThrow(() => context.TickModeSealCardTurn());
            Assert.That(context.IsModeSwitchSealed, Is.False);
            Assert.That(context.ModeSealRemainingCardTurns, Is.Zero);
        }

        [Test]
        public void ReactivatingSeal_RefreshesDurationWithoutStacking()
        {
            BattleContext context = CreateContext();
            context.ActivateModeSeal(3);
            context.TickModeSealCardTurn();

            context.ActivateModeSeal(3);

            Assert.That(context.ModeSealRemainingCardTurns, Is.EqualTo(3));
        }

        [Test]
        public void CanEnterCardMode_WhileSealed_False()
        {
            var policy = new BattleModePolicy(20f);

            // 봉인만 아니면 진입 가능한 스냅숏 — 봉인이 유일한 차단 사유임을 확인한다
            Assert.That(
                policy.CanEnterCardMode(
                    elapsedSeconds: 30f,
                    candidateCount: 1,
                    isTransitioning: false,
                    hasCooldownBypass: false,
                    isModeSwitchSealed: false),
                Is.True);
            Assert.That(
                policy.CanEnterCardMode(
                    elapsedSeconds: 30f,
                    candidateCount: 1,
                    isTransitioning: false,
                    hasCooldownBypass: false,
                    isModeSwitchSealed: true),
                Is.False);
        }

        [Test]
        public void CanEnterCardMode_SealOverridesCooldownBypass()
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(
                policy.CanEnterCardMode(
                    elapsedSeconds: 0f,
                    candidateCount: 1,
                    isTransitioning: false,
                    hasCooldownBypass: true,
                    isModeSwitchSealed: true),
                Is.False);
        }

        [Test]
        public void CanReturnToActionMode_WhileSealed_False()
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(
                policy.CanReturnToActionMode(
                    completedTurns: 3,
                    currentEnergy: 3,
                    CardTurnPhase.PlayerCardPhase,
                    isCardTurnResolving: false,
                    isTransitioning: false,
                    isModeSwitchSealed: false),
                Is.True);
            Assert.That(
                policy.CanReturnToActionMode(
                    completedTurns: 3,
                    currentEnergy: 3,
                    CardTurnPhase.PlayerCardPhase,
                    isCardTurnResolving: false,
                    isTransitioning: false,
                    isModeSwitchSealed: true),
                Is.False);
        }

        [Test]
        public void LegacyOverloads_TreatSealAsInactive()
        {
            var policy = new BattleModePolicy(20f);

            // 기존 4·5인자 호출은 봉인 없음으로 동작해야 한다 (하위 호환)
            Assert.That(
                policy.CanEnterCardMode(30f, candidateCount: 1, isTransitioning: false),
                Is.True);
            Assert.That(
                policy.CanReturnToActionMode(
                    completedTurns: 3,
                    currentEnergy: 3,
                    CardTurnPhase.PlayerCardPhase,
                    isCardTurnResolving: false,
                    isTransitioning: false),
                Is.True);
        }

        [Test]
        public void CardTurnCompletion_TicksSealDown()
        {
            var player = new PlayerState();
            var enemy = new EnemyState("seal-turn-enemy", 300);
            var context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = enemy
            };
            var deck = new DeckRuntime(Array.Empty<CardData>());
            EnemyActionData action =
                ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = "seal-turn-action";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = 3;
            action.HitCount = 1;
            var turnController = new CardTurnController(
                context,
                deck,
                action,
                new EnemyCardActionResolver(new DamageResolver()));
            try
            {
                Assert.That(turnController.StartTurn().Succeeded, Is.True);
                context.ActivateModeSeal(1);

                Assert.That(turnController.RequestEndTurn().Succeeded, Is.True);
                Assert.That(turnController.ResolveEnemyAction().Succeeded, Is.True);

                // 카드 턴 1턴 완료 → 잔여 1턴 봉인이 해제된다
                Assert.That(context.IsModeSwitchSealed, Is.False);
                Assert.That(context.ModeSealRemainingCardTurns, Is.Zero);
            }
            finally
            {
                turnController.Dispose();
                UnityEngine.Object.DestroyImmediate(action);
            }
        }
    }
}
