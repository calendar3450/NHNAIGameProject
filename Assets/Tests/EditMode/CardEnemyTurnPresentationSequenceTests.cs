using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Cards.Presentation;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardEnemyTurnPresentationSequenceTests
    {
        private readonly List<ScriptableObject> _assets =
            new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject asset in _assets)
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }

            _assets.Clear();
        }

        [Test]
        public void Sequence_ResolvesOnce_AndCompletesOnlyAfterOneSecondGate()
        {
            Fixture fixture = CreateFixture();
            var clock = new FakeClock();
            var sequence = new CardEnemyTurnPresentationSequence(clock);
            int resolveCount = 0;
            int completeCount = 0;
            int visualCount = 0;
            Assert.That(
                sequence.TryStart(
                    () =>
                    {
                        resolveCount++;
                        return fixture.Controller.ResolveEnemyAction();
                    },
                    _ => visualCount++,
                    () =>
                    {
                        completeCount++;
                        return fixture.Controller.CompleteResolvedEnemyTurn();
                    }),
                Is.True);

            sequence.Tick();

            Assert.That(resolveCount, Is.EqualTo(1));
            Assert.That(visualCount, Is.EqualTo(1));
            Assert.That(completeCount, Is.Zero);
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(
                fixture.Controller.Phase,
                Is.EqualTo(CardTurnPhase.EnemyActionPhase));

            clock.DeltaTime = 0.99f;
            sequence.Tick();
            Assert.That(completeCount, Is.Zero);
            Assert.That(
                sequence.State,
                Is.EqualTo(CardEnemyTurnPresentationState.WaitingForGate));

            clock.DeltaTime = 0.01f;
            sequence.Tick();
            sequence.Tick();

            Assert.That(resolveCount, Is.EqualTo(1));
            Assert.That(completeCount, Is.EqualTo(1));
            Assert.That(
                sequence.State,
                Is.EqualTo(CardEnemyTurnPresentationState.Completed));
            Assert.That(
                fixture.Controller.Phase,
                Is.EqualTo(CardTurnPhase.PlayerCardPhase));
        }

        [Test]
        public void Sequence_PausedClock_DoesNotAdvanceGate()
        {
            Fixture fixture = CreateFixture();
            var clock = new FakeClock();
            var sequence = CreateStartedSequence(fixture, clock);
            sequence.Tick();

            for (int i = 0; i < 10; i++)
            {
                clock.DeltaTime = 0f;
                sequence.Tick();
            }

            Assert.That(sequence.ElapsedGateSeconds, Is.Zero);
            Assert.That(
                sequence.State,
                Is.EqualTo(CardEnemyTurnPresentationState.WaitingForGate));

            clock.DeltaTime = 1f;
            sequence.Tick();
            Assert.That(
                sequence.State,
                Is.EqualTo(CardEnemyTurnPresentationState.Completed));
        }

        [Test]
        public void Sequence_ConfiguredWindup_DelaysImpactUntilEmphasisCompletes()
        {
            Fixture fixture = CreateFixture();
            var clock = new FakeClock();
            var sequence = new CardEnemyTurnPresentationSequence(
                clock,
                gateSeconds: 1f,
                windupSeconds: 0.25f);
            int impactCount = 0;
            sequence.TryStart(
                fixture.Controller.ResolveEnemyAction,
                _ => impactCount++,
                fixture.Controller.CompleteResolvedEnemyTurn);

            clock.DeltaTime = 0.24f;
            sequence.Tick();
            Assert.That(impactCount, Is.Zero);
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(100));

            clock.DeltaTime = 0.01f;
            sequence.Tick();
            Assert.That(impactCount, Is.EqualTo(1));
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
        }

        [Test]
        public void Sequence_DuplicateStart_IsIgnoredWithoutReplacingCallbacks()
        {
            Fixture fixture = CreateFixture();
            var clock = new FakeClock();
            var sequence = CreateStartedSequence(fixture, clock);
            int replacementResolveCount = 0;

            bool duplicate = sequence.TryStart(
                () =>
                {
                    replacementResolveCount++;
                    return fixture.Controller.ResolveEnemyAction();
                },
                null,
                fixture.Controller.CompleteResolvedEnemyTurn);
            sequence.Tick();

            Assert.That(duplicate, Is.False);
            Assert.That(replacementResolveCount, Is.Zero);
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
        }

        [Test]
        public void Sequence_PreImpactFailure_DoesNotCompleteOrMutateCombatState()
        {
            Fixture fixture = CreateFixture();
            var clock = new FakeClock();
            var sequence = new CardEnemyTurnPresentationSequence(clock);
            int completeCount = 0;
            fixture.Action.DamagePerHit = 0;
            sequence.TryStart(
                fixture.Controller.ResolveEnemyAction,
                null,
                () =>
                {
                    completeCount++;
                    return fixture.Controller.CompleteResolvedEnemyTurn();
                });

            sequence.Tick();
            clock.DeltaTime = 2f;
            sequence.Tick();

            Assert.That(
                sequence.State,
                Is.EqualTo(
                    CardEnemyTurnPresentationState.FailedBeforeImpact));
            Assert.That(
                sequence.ResolutionResult.FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidEnemyAction));
            Assert.That(completeCount, Is.Zero);
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(100));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
            Assert.That(fixture.Controller.HasResolvedEnemyAction, Is.False);
        }

        [Test]
        public void Sequence_VisualFailure_AfterImpact_CompletesWithoutReplay()
        {
            Fixture fixture = CreateFixture();
            var clock = new FakeClock();
            var sequence = new CardEnemyTurnPresentationSequence(clock);
            int resolveCount = 0;
            int completeCount = 0;
            sequence.TryStart(
                () =>
                {
                    resolveCount++;
                    return fixture.Controller.ResolveEnemyAction();
                },
                _ => throw new InvalidOperationException("visual failure"),
                () =>
                {
                    completeCount++;
                    return fixture.Controller.CompleteResolvedEnemyTurn();
                });

            sequence.Tick();
            clock.DeltaTime = 1f;
            sequence.Tick();
            sequence.Tick();

            Assert.That(sequence.VisualException, Is.TypeOf<InvalidOperationException>());
            Assert.That(resolveCount, Is.EqualTo(1));
            Assert.That(completeCount, Is.EqualTo(1));
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(
                sequence.State,
                Is.EqualTo(CardEnemyTurnPresentationState.Completed));
        }

        [Test]
        public void Sequence_Cancel_PreventsAllFutureCallbacks()
        {
            Fixture fixture = CreateFixture();
            var clock = new FakeClock { DeltaTime = 2f };
            var sequence = CreateStartedSequence(fixture, clock);

            sequence.Cancel();
            sequence.Tick();

            Assert.That(
                sequence.State,
                Is.EqualTo(CardEnemyTurnPresentationState.Cancelled));
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(100));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
        }

        private CardEnemyTurnPresentationSequence CreateStartedSequence(
            Fixture fixture,
            FakeClock clock)
        {
            var sequence = new CardEnemyTurnPresentationSequence(clock);
            sequence.TryStart(
                fixture.Controller.ResolveEnemyAction,
                null,
                fixture.Controller.CompleteResolvedEnemyTurn);
            return sequence;
        }

        private Fixture CreateFixture()
        {
            EnemyActionData action =
                ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = "enemy-attack";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = 3;
            action.HitCount = 1;
            _assets.Add(action);

            var cards = new List<CardData>();
            for (int i = 0; i < CardTurnController.CardsPerTurn; i++)
            {
                CardEffectData effect =
                    ScriptableObject.CreateInstance<CardEffectData>();
                effect.EffectType = CardEffectType.Damage;
                effect.TargetRule = CardTargetRule.SelectedTarget;
                effect.BaseValue = 1;
                _assets.Add(effect);

                CardData card = ScriptableObject.CreateInstance<CardData>();
                card.Id = $"card-{i}";
                card.DisplayName = card.Id;
                card.CardType = CardType.Attack;
                card.TargetType = CardTargetType.SingleEnemy;
                card.Effects = new[] { effect };
                _assets.Add(card);
                cards.Add(card);
            }

            var deck = new DeckRuntime(cards, new FixedRandom());
            var player = new PlayerState();
            var enemy = new EnemyState("enemy", 100);
            var context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = enemy
            };
            var damageResolver = new DamageResolver();
            var controller = new CardTurnController(
                context,
                deck,
                action,
                new EnemyCardActionResolver(damageResolver),
                damageResolver);
            controller.StartTurn();
            controller.RequestEndTurn();
            return new Fixture(action, context, controller);
        }

        private sealed class FakeClock : ICardPresentationClock
        {
            public float DeltaTime { get; set; }
        }

        private sealed class FixedRandom : IRandomProvider
        {
            public int Range(int minInclusive, int maxExclusive) => minInclusive;
            public float Value => 0f;
        }

        private sealed class Fixture
        {
            public Fixture(
                EnemyActionData action,
                BattleContext context,
                CardTurnController controller)
            {
                Action = action;
                Context = context;
                Controller = controller;
            }

            public EnemyActionData Action { get; }
            public BattleContext Context { get; }
            public CardTurnController Controller { get; }
        }
    }
}
