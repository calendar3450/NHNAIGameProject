using System;
using System.Reflection;
using Game.Battle;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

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
        public void CanEnterCardMode_BeforeCooldown_WithBypass_True()
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(
                policy.CanEnterCardMode(
                    0f,
                    candidateCount: 1,
                    isTransitioning: false,
                    hasCooldownBypass: true),
                Is.True);
        }

        [Test]
        public void CanEnterCardMode_BypassWithoutCandidate_False()
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(
                policy.CanEnterCardMode(
                    0f,
                    candidateCount: 0,
                    isTransitioning: false,
                    hasCooldownBypass: true),
                Is.False);
        }

        [Test]
        public void CanEnterCardMode_BypassDuringTransition_False()
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(
                policy.CanEnterCardMode(
                    0f,
                    candidateCount: 1,
                    isTransitioning: true,
                    hasCooldownBypass: true),
                Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void CanReturnToActionMode_BeforeThreeCompletedTurns_False(int completedTurns)
        {
            var policy = new BattleModePolicy(20f, cardTurnsBeforeActionMode: 3, actionModeEnergyCost: 3);

            Assert.That(
                policy.CanReturnToActionMode(
                    completedTurns,
                    currentEnergy: 3,
                    CardTurnPhase.PlayerCardPhase,
                    isCardTurnResolving: false,
                    isTransitioning: false),
                Is.False);
        }

        [Test]
        public void CanReturnToActionMode_AllRequirementsMet_True()
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(
                policy.CanReturnToActionMode(
                    completedTurns: 3,
                    currentEnergy: 3,
                    CardTurnPhase.PlayerCardPhase,
                    isCardTurnResolving: false,
                    isTransitioning: false),
                Is.True);
        }

        [TestCase(2, CardTurnPhase.PlayerCardPhase, false, false)]
        [TestCase(3, CardTurnPhase.EnemyActionPhase, false, false)]
        [TestCase(3, CardTurnPhase.PlayerCardPhase, true, false)]
        [TestCase(3, CardTurnPhase.PlayerCardPhase, false, true)]
        public void CanReturnToActionMode_InvalidSnapshot_False(
            int energy,
            CardTurnPhase phase,
            bool isResolving,
            bool isTransitioning)
        {
            var policy = new BattleModePolicy(20f);

            Assert.That(
                policy.CanReturnToActionMode(
                    completedTurns: 3,
                    energy,
                    phase,
                    isResolving,
                    isTransitioning),
                Is.False);
        }

        [Test]
        public void CanReturnToActionMode_UsesConfiguredThresholds()
        {
            var policy = new BattleModePolicy(
                actionSecondsBeforeCardMode: 20f,
                cardTurnsBeforeActionMode: 2,
                actionModeEnergyCost: 1);

            Assert.That(
                policy.CanReturnToActionMode(
                    completedTurns: 2,
                    currentEnergy: 1,
                    CardTurnPhase.PlayerCardPhase,
                    isCardTurnResolving: false,
                    isTransitioning: false),
                Is.True);
            Assert.That(
                policy.CanReturnToActionMode(
                    completedTurns: 1,
                    currentEnergy: 1,
                    CardTurnPhase.PlayerCardPhase,
                    isCardTurnResolving: false,
                    isTransitioning: false),
                Is.False);
            Assert.That(
                policy.CanReturnToActionMode(
                    completedTurns: 2,
                    currentEnergy: 0,
                    CardTurnPhase.PlayerCardPhase,
                    isCardTurnResolving: false,
                    isTransitioning: false),
                Is.False);
        }

        [Test]
        public void Constructor_NegativeSeconds_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BattleModePolicy(-1f));
        }

        [Test]
        public void Constructor_NegativeTurnOrEnergyRequirement_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new BattleModePolicy(20f, cardTurnsBeforeActionMode: -1));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new BattleModePolicy(20f, actionModeEnergyCost: -1));
        }

        [Test]
        public void ZeroSecondPolicy_AllowsImmediateEntry()
        {
            // 개발용 씬에서 대기 없이 전환을 테스트할 때 사용하는 설정
            var policy = new BattleModePolicy(0f);

            Assert.That(policy.CanEnterCardMode(0f, candidateCount: 1, isTransitioning: false), Is.True);
        }

        [TestCase(
            0f,
            0,
            "Card mode: 20s remaining | Nearby enemy: required (within 8m)")]
        [TestCase(
            19.01f,
            1,
            "Card mode: 1s remaining | Nearby enemy: detected")]
        [TestCase(
            20f,
            0,
            "Card mode: ready | Nearby enemy: required (within 8m)")]
        [TestCase(
            20f,
            1,
            "TAB: enter card mode")]
        public void ActionPhaseHint_ReportsTimerAndNearbyEnemyRequirement(
            float elapsedSeconds,
            int candidateCount,
            string expected)
        {
            Assert.That(
                BuildActionPhaseHint(
                    elapsedSeconds,
                    requiredSeconds: 20f,
                    candidateCount,
                    isTransitioning: false,
                    targetSearchRadius: 8f,
                    hasCooldownBypass: false),
                Is.EqualTo(expected));
        }

        [TestCase(1, "TAB: enter card mode")]
        [TestCase(
            0,
            "Card mode: ready | Nearby enemy: required (within 8m)")]
        public void ActionPhaseHint_BypassReportsReady(
            int candidateCount,
            string expected)
        {
            Assert.That(
                BuildActionPhaseHint(
                    elapsedSeconds: 0f,
                    requiredSeconds: 20f,
                    candidateCount,
                    isTransitioning: false,
                    targetSearchRadius: 8f,
                    hasCooldownBypass: true),
                Is.EqualTo(expected));
        }

        [Test]
        public void ActionPhaseHint_WhileTransitioning_ReportsSwitching()
        {
            Assert.That(
                BuildActionPhaseHint(
                    elapsedSeconds: 20f,
                    requiredSeconds: 20f,
                    candidateCount: 1,
                    isTransitioning: true,
                    targetSearchRadius: 8f,
                    hasCooldownBypass: true),
                Is.EqualTo("Card mode: switching..."));
        }

        [Test]
        public void TransitionCommit_SuccessSpendsEnergyExactlyOnce()
        {
            TransitionFixture fixture = CreateTransitionFixture(completedTurns: 3);
            try
            {
                var commit = new CardModeTransitionCommit(
                    fixture.Context,
                    fixture.Deck,
                    fixture.TurnController,
                    new BattleModePolicy());

                Assert.That(commit.TryCommitManual(isTransitioning: false), Is.True);
                Assert.That(fixture.Deck.CurrentEnergy, Is.Zero);
                Assert.That(commit.TryCommitManual(isTransitioning: false), Is.False);
                Assert.That(fixture.Deck.CurrentEnergy, Is.Zero);
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void TransitionCommit_UsesConfiguredEnergyCost()
        {
            TransitionFixture fixture = CreateTransitionFixture(completedTurns: 2);
            try
            {
                var commit = new CardModeTransitionCommit(
                    fixture.Context,
                    fixture.Deck,
                    fixture.TurnController,
                    new BattleModePolicy(
                        actionSecondsBeforeCardMode: 20f,
                        cardTurnsBeforeActionMode: 2,
                        actionModeEnergyCost: 1));

                Assert.That(commit.TryCommitManual(isTransitioning: false), Is.True);
                Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(2));
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void TransitionCommit_RejectedRequestPreservesEnergyAndCommitState()
        {
            TransitionFixture fixture = CreateTransitionFixture(completedTurns: 2);
            try
            {
                var commit = new CardModeTransitionCommit(
                    fixture.Context,
                    fixture.Deck,
                    fixture.TurnController,
                    new BattleModePolicy());

                Assert.That(commit.TryCommitManual(isTransitioning: false), Is.False);
                Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
                Assert.That(commit.IsCommitted, Is.False);
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        public void TransitionCommit_AutomaticTargetDeathExitSpendsNoEnergy()
        {
            TransitionFixture fixture = CreateTransitionFixture(completedTurns: 0);
            try
            {
                fixture.Deck.TrySpendEnergy(2);
                var commit = new CardModeTransitionCommit(
                    fixture.Context,
                    fixture.Deck,
                    fixture.TurnController,
                    new BattleModePolicy());

                Assert.That(commit.TryCommitAutomatic(), Is.True);
                Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(1));
                Assert.That(commit.TryCommitAutomatic(), Is.False);
                Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(1));
            }
            finally
            {
                fixture.Dispose();
            }
        }

        private static TransitionFixture CreateTransitionFixture(int completedTurns)
        {
            var player = new PlayerState();
            var enemy = new EnemyState("transition-test-enemy", 10);
            var context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = enemy,
                CardModeCompletedTurns = completedTurns
            };
            var deck = new DeckRuntime(Array.Empty<CardData>());
            EnemyActionData action =
                ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = "transition-test-action";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = DamageResolver.MinimumDamage;
            action.HitCount = 1;
            var turnController = new CardTurnController(
                context,
                deck,
                action,
                new EnemyCardActionResolver(new DamageResolver()));
            CardTurnResult startResult = turnController.StartTurn();
            Assert.That(startResult.Succeeded, Is.True);
            return new TransitionFixture(
                context, deck, turnController, action);
        }

        private static string BuildActionPhaseHint(
            float elapsedSeconds,
            float requiredSeconds,
            int candidateCount,
            bool isTransitioning,
            float targetSearchRadius,
            bool hasCooldownBypass)
        {
            MethodInfo method = typeof(BattleModeController).GetMethod(
                "BuildActionPhaseHint",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return (string)method.Invoke(
                null,
                new object[]
                {
                    elapsedSeconds,
                    requiredSeconds,
                    candidateCount,
                    isTransitioning,
                    targetSearchRadius,
                    hasCooldownBypass
                });
        }

        private sealed class TransitionFixture : IDisposable
        {
            public TransitionFixture(
                BattleContext context,
                DeckRuntime deck,
                CardTurnController turnController,
                EnemyActionData action)
            {
                Context = context;
                Deck = deck;
                TurnController = turnController;
                Action = action;
            }

            public BattleContext Context { get; }
            public DeckRuntime Deck { get; }
            public CardTurnController TurnController { get; }
            public EnemyActionData Action { get; }

            public void Dispose()
            {
                TurnController.Dispose();
                UnityEngine.Object.DestroyImmediate(Action);
            }
        }
    }
}
