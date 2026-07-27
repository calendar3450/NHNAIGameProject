using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardModeSessionTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _assets.Count; i++)
            {
                UnityEngine.Object.DestroyImmediate(_assets[i]);
            }

            _assets.Clear();
        }

        [Test]
        public void Create_StartsFreshRuntimeWithFiveCardHandAndThreeEnergy()
        {
            Fixture fixture = CreateFixture();

            using (CardModeSession session = fixture.Initializer.Create(
                       fixture.Context,
                       fixture.StarterDeck,
                       fixture.Target,
                       fixture.EnemyAction,
                       new FixedRandom()))
            {
                Assert.That(session.DeckRuntime, Is.Not.Null);
                Assert.That(session.CardBattleController, Is.Not.Null);
                Assert.That(session.CardTurnController, Is.Not.Null);
                Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
                Assert.That(session.DeckRuntime.CurrentEnergy, Is.EqualTo(3));
                Assert.That(session.DeckRuntime.Hand, Has.Count.EqualTo(5));
                Assert.That(session.DeckRuntime.DrawPile, Is.Empty);
                Assert.That(session.CardTurnController.Phase,
                    Is.EqualTo(CardTurnPhase.PlayerCardPhase));
                Assert.That(fixture.Target.CurrentActionId,
                    Is.EqualTo(fixture.EnemyAction.Id));
            }
        }

        [Test]
        public void Create_DuringCardTransition_AllowsAtomicSessionPreparation()
        {
            Fixture fixture = CreateFixture();
            fixture.Context.CurrentBattleMode = BattleMode.ModeTransitionToCard;

            using (CardModeSession session = fixture.Initializer.Create(
                       fixture.Context,
                       fixture.StarterDeck,
                       fixture.Target,
                       fixture.EnemyAction,
                       new FixedRandom()))
            {
                Assert.That(session, Is.Not.Null);
                Assert.That(
                    fixture.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.ModeTransitionToCard),
                    "The owning mode controller commits CardMode only after UI setup succeeds.");
            }
        }

        [Test]
        public void Dispose_ClearsTurnIntentAndBlockSubscriptionWithoutChangingModeOrTarget()
        {
            Fixture fixture = CreateFixture();
            CardModeSession session = fixture.Initializer.Create(
                fixture.Context,
                fixture.StarterDeck,
                fixture.Target,
                fixture.EnemyAction,
                new FixedRandom());
            BlockRuntime blockRuntime = session.CardTurnController.PlayerBlockRuntime;

            session.Dispose();
            session.Dispose();
            fixture.Context.PlayerState.GainBlock(5);

            Assert.That(session.IsDisposed, Is.True);
            Assert.That(fixture.Target.CurrentActionId, Is.Null);
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Context.CurrentBattleMode, Is.EqualTo(BattleMode.CardMode));
            Assert.That(fixture.Context.SelectedCardTarget, Is.SameAs(fixture.Target));
            Assert.That(fixture.Context.IsCardDuelActive, Is.True);
            Assert.That(blockRuntime.RemainingUnits, Is.Zero);
            Assert.Throws<ObjectDisposedException>(() =>
                session.CardTurnController.StartTurn());
        }

        [Test]
        public void ConsecutiveEntries_DoNotRetainDeckTurnOrEnemyIntentState()
        {
            Fixture fixture = CreateFixture();
            CardModeSession first = fixture.Initializer.Create(
                fixture.Context,
                fixture.StarterDeck,
                fixture.Target,
                fixture.EnemyAction,
                new FixedRandom());
            CardRuntime firstCard = first.DeckRuntime.Hand[0];

            first.CardBattleController.TryPlayAttackCard(firstCard, fixture.Target);
            first.CardTurnController.RequestEndTurn();
            first.CardTurnController.CompleteEnemyTurn();
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(first.DeckRuntime.CurrentEnergy, Is.EqualTo(3));
            first.Dispose();

            CardModeSession second = fixture.Initializer.Create(
                fixture.Context,
                fixture.StarterDeck,
                fixture.Target,
                fixture.EnemyAction,
                new FixedRandom());
            try
            {
                Assert.That(second.DeckRuntime, Is.Not.SameAs(first.DeckRuntime));
                Assert.That(second.CardBattleController,
                    Is.Not.SameAs(first.CardBattleController));
                Assert.That(second.CardTurnController,
                    Is.Not.SameAs(first.CardTurnController));
                Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
                Assert.That(second.DeckRuntime.CurrentEnergy, Is.EqualTo(3));
                Assert.That(second.DeckRuntime.Hand, Has.Count.EqualTo(5));
                Assert.That(second.DeckRuntime.DiscardPile, Is.Empty);
                Assert.That(second.CardTurnController.CurrentIntent,
                    Is.SameAs(fixture.EnemyAction));
                Assert.That(fixture.Target.CurrentActionId,
                    Is.EqualTo(fixture.EnemyAction.Id));
            }
            finally
            {
                second.Dispose();
            }
        }

        [Test]
        public void Create_WhenFirstTurnCannotStart_RestoresPriorTurnBookkeeping()
        {
            Fixture fixture = CreateFixture();
            fixture.Context.CardModeCompletedTurns = 2;
            fixture.EnemyAction.DamagePerHit = 0;

            Assert.Throws<InvalidOperationException>(() => fixture.Initializer.Create(
                fixture.Context,
                fixture.StarterDeck,
                fixture.Target,
                fixture.EnemyAction,
                new FixedRandom()));

            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(2));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Target.CurrentActionId, Is.Null);
        }

        private Fixture CreateFixture()
        {
            EnemyState target = new EnemyState("target", 100);
            BattleContext context = new BattleContext(
                new PlayerState(),
                new[] { target })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = target
            };
            return new Fixture(
                context,
                target,
                CreateStarterDeck(),
                CreateEnemyAction(),
                new CardModeSessionInitializer(new DamageResolver()));
        }

        private IReadOnlyList<CardData> CreateStarterDeck()
        {
            CardData[] cards = new CardData[5];
            for (int i = 0; i < cards.Length; i++)
            {
                CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
                effect.EffectType = CardEffectType.Damage;
                effect.TargetRule = CardTargetRule.SelectedTarget;
                effect.BaseValue = 5;
                _assets.Add(effect);

                CardData card = ScriptableObject.CreateInstance<CardData>();
                card.Id = "session-card-" + i;
                card.DisplayName = card.Id;
                card.CardType = CardType.Attack;
                card.TargetType = CardTargetType.SingleEnemy;
                card.Effects = new[] { effect };
                _assets.Add(card);
                cards[i] = card;
            }

            return cards;
        }

        private EnemyActionData CreateEnemyAction()
        {
            EnemyActionData action = ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = "session-enemy-action";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = 3;
            action.HitCount = 1;
            _assets.Add(action);
            return action;
        }

        private sealed class FixedRandom : IRandomProvider
        {
            public int Range(int minInclusive, int maxExclusive) => minInclusive;
            public float Value => 0f;
        }

        private sealed class Fixture
        {
            public Fixture(
                BattleContext context,
                EnemyState target,
                IReadOnlyList<CardData> starterDeck,
                EnemyActionData enemyAction,
                CardModeSessionInitializer initializer)
            {
                Context = context;
                Target = target;
                StarterDeck = starterDeck;
                EnemyAction = enemyAction;
                Initializer = initializer;
            }

            public BattleContext Context { get; }
            public EnemyState Target { get; }
            public IReadOnlyList<CardData> StarterDeck { get; }
            public EnemyActionData EnemyAction { get; }
            public CardModeSessionInitializer Initializer { get; }
        }
    }
}
