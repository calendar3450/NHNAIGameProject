using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardTurnControllerTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject asset in _assets)
            {
                Object.DestroyImmediate(asset);
            }
            _assets.Clear();
        }

        [Test]
        public void FullTurn_DiscardsThenCompletesAndStartsNextTurn()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            List<CardTurnPhase> phases = new List<CardTurnPhase>();
            fixture.Controller.OnPhaseChanged += phase => phases.Add(phase);

            CardTurnResult start = fixture.Controller.StartTurn();
            fixture.Deck.TrySpendEnergy(2);
            CardTurnResult end = fixture.Controller.RequestEndTurn();

            Assert.That(start.CardsDrawn, Is.EqualTo(5));
            Assert.That(fixture.Controller.CurrentIntent, Is.Not.Null);
            Assert.That(fixture.Enemy.CurrentActionId, Is.EqualTo("enemy-attack"));
            Assert.That(end.CardsDiscarded, Is.EqualTo(5));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
            Assert.That(fixture.Context.IsCardTurnResolving, Is.True);
            Assert.That(fixture.Deck.Hand, Is.Empty);
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.EnemyActionPhase));

            CardTurnResult complete = fixture.Controller.CompleteEnemyTurn();

            Assert.That(complete.Succeeded, Is.True);
            Assert.That(complete.EnemyActionResult.DamageResults, Has.Count.EqualTo(1));
            Assert.That(complete.CompletedTurns, Is.EqualTo(1));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(fixture.Deck.Hand, Has.Count.EqualTo(5));
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.PlayerCardPhase));
            Assert.That(phases, Is.EqualTo(new[]
            {
                CardTurnPhase.PlayerCardPhase,
                CardTurnPhase.EnemyActionPhase,
                CardTurnPhase.PlayerCardPhase
            }));
        }

        [Test]
        public void CompleteEnemyTurn_ResolvesEnemyActionBeforeBurnTick()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            var resolutionOrder = new List<string>();
            fixture.Context.PlayerState.OnHealthChanged += _ =>
                resolutionOrder.Add("enemy-action");
            fixture.Enemy.OnHealthChanged += _ => resolutionOrder.Add("burn");
            StatusEffects.ApplyBurn(
                fixture.Enemy,
                strength: 4,
                units: 3,
                sourceId: "card.flamethrower");
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult result = fixture.Controller.CompleteEnemyTurn();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(
                resolutionOrder,
                Is.EqualTo(new[] { "enemy-action", "burn" }));
            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(96));
            Assert.That(fixture.Enemy.StatusEffects[0].RemainingUnits, Is.EqualTo(2));
        }

        [Test]
        public void CompleteEnemyTurn_RaisesCompletionBeforeNextTurnPreparation()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();
            CardRuntime discardedCard = fixture.Deck.Hand[0];
            CardBattleController cardController = new CardBattleController(
                fixture.Context,
                fixture.Deck,
                new CardEffectResolver(new DamageResolver()));
            fixture.Deck.TrySpendEnergy(2);
            fixture.Controller.RequestEndTurn();
            int energyAtCompletion = -1;
            int handAtCompletion = -1;
            CardTurnPhase phaseAtCompletion = CardTurnPhase.NotStarted;
            CardPlayFailureReason playAtCompletion = CardPlayFailureReason.None;
            fixture.Controller.OnTurnCompleted += _ =>
            {
                energyAtCompletion = fixture.Deck.CurrentEnergy;
                handAtCompletion = fixture.Deck.Hand.Count;
                phaseAtCompletion = fixture.Controller.Phase;
                Assert.That(fixture.Context.IsCardTurnResolving, Is.True);
                playAtCompletion = cardController.TryPlayAttackCard(
                    discardedCard, fixture.Enemy).FailureReason;
            };

            fixture.Controller.CompleteEnemyTurn();

            Assert.That(energyAtCompletion, Is.EqualTo(1));
            Assert.That(handAtCompletion, Is.Zero);
            Assert.That(phaseAtCompletion, Is.EqualTo(CardTurnPhase.EnemyActionPhase));
            Assert.That(playAtCompletion, Is.EqualTo(CardPlayFailureReason.CardTurnLocked));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(fixture.Deck.Hand, Has.Count.EqualTo(5));
        }

        [Test]
        public void ResolveEnemyAction_KeepsTurnLockedUntilExplicitCompletion()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult resolution = fixture.Controller.ResolveEnemyAction();

            Assert.That(resolution.Succeeded, Is.True);
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.True);
            Assert.That(fixture.Controller.HasResolvedEnemyAction, Is.True);
            Assert.That(
                fixture.Controller.Phase,
                Is.EqualTo(CardTurnPhase.EnemyActionPhase));
            Assert.That(fixture.Deck.Hand, Is.Empty);

            CardTurnResult completion =
                fixture.Controller.CompleteResolvedEnemyTurn();

            Assert.That(completion, Is.SameAs(resolution));
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(fixture.Controller.HasResolvedEnemyAction, Is.False);
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(
                fixture.Controller.Phase,
                Is.EqualTo(CardTurnPhase.PlayerCardPhase));
            Assert.That(fixture.Deck.Hand, Has.Count.EqualTo(5));
        }

        [Test]
        public void ResolveEnemyAction_DuplicateRequest_DoesNotApplyDamageAgain()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult first = fixture.Controller.ResolveEnemyAction();
            CardTurnResult duplicate = fixture.Controller.ResolveEnemyAction();

            Assert.That(first.Succeeded, Is.True);
            Assert.That(
                duplicate.FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidPhase));
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
        }

        [Test]
        public void TurnPreparation_KeepsCardPlayLockedUntilPlayerPhaseEvent()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            CardBattleController cardController = new CardBattleController(
                fixture.Context,
                fixture.Deck,
                new CardEffectResolver(new DamageResolver()));
            fixture.Deck.TrySpendEnergy(1);
            CardRuntime cardBeforeDraw = fixture.Deck.DrawPile[0];
            List<CardPlayFailureReason> preparationAttempts =
                new List<CardPlayFailureReason>();
            fixture.Deck.OnEnergyChanged += _ =>
            {
                if (fixture.Context.IsCardTurnResolving)
                {
                    preparationAttempts.Add(
                        cardController.TryPlayAttackCard(
                            cardBeforeDraw, fixture.Enemy).FailureReason);
                }
            };
            bool observedPreparation = false;
            fixture.Deck.OnCardsChanged += () =>
            {
                if (fixture.Context.IsCardTurnResolving
                    && !observedPreparation
                    && fixture.Deck.Hand.Count > 0)
                {
                    observedPreparation = true;
                    preparationAttempts.Add(
                        cardController.TryPlayAttackCard(
                            fixture.Deck.Hand[0], fixture.Enemy).FailureReason);
                }
            };
            fixture.Controller.OnEnemyIntentChanged += _ =>
            {
                if (fixture.Context.IsCardTurnResolving)
                {
                    preparationAttempts.Add(
                        cardController.TryPlayAttackCard(
                            fixture.Deck.Hand[0], fixture.Enemy).FailureReason);
                }
            };
            CardPlayFailureReason phaseAttempt = CardPlayFailureReason.CardTurnLocked;
            fixture.Controller.OnPhaseChanged += phase =>
            {
                if (phase == CardTurnPhase.PlayerCardPhase
                    && fixture.Deck.Hand.Count > 0)
                {
                    phaseAttempt = cardController.TryPlayAttackCard(
                        fixture.Deck.Hand[0], fixture.Enemy).FailureReason;
                }
            };

            fixture.Controller.StartTurn();

            Assert.That(preparationAttempts,
                Is.EqualTo(new[]
                {
                    CardPlayFailureReason.CardTurnLocked,
                    CardPlayFailureReason.CardTurnLocked,
                    CardPlayFailureReason.CardTurnLocked
                }));
            Assert.That(phaseAttempt, Is.EqualTo(CardPlayFailureReason.None));
        }

        [Test]
        public void ThreeCompletedTurns_CountExactlyOncePerCompletion()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();

            for (int expected = 1; expected <= 3; expected++)
            {
                fixture.Controller.RequestEndTurn();
                Assert.That(
                    fixture.Context.CardModeCompletedTurns,
                    Is.EqualTo(expected - 1));
                fixture.Controller.CompleteEnemyTurn();
                Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(expected));
            }
        }

        [Test]
        public void NextTurn_WithSmallDeck_DrawsOnlyAvailableCards()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 2);
            Assert.That(fixture.Controller.StartTurn().CardsDrawn, Is.EqualTo(2));
            fixture.Controller.RequestEndTurn();

            fixture.Controller.CompleteEnemyTurn();

            Assert.That(fixture.Deck.Hand, Has.Count.EqualTo(2));
            Assert.That(fixture.Deck.DrawPile, Is.Empty);
            Assert.That(fixture.Deck.DiscardPile, Is.Empty);
        }

        [Test]
        public void PlayerBlock_DefaultDuration_ExpiresBeforeNextPlayerPhase()
        {
            Fixture fixture = CreateFixture(
                CreateAttackAction(3, 1),
                cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Context.PlayerState.GainBlock(5);
            int blockAtCompletion = -1;
            int blockAtNextPlayerPhase = -1;
            fixture.Controller.OnTurnCompleted += _ =>
                blockAtCompletion = fixture.Context.PlayerState.Block;
            fixture.Controller.OnPhaseChanged += phase =>
            {
                if (phase == CardTurnPhase.PlayerCardPhase
                    && fixture.Context.CardModeCompletedTurns == 1)
                {
                    blockAtNextPlayerPhase = fixture.Context.PlayerState.Block;
                }
            };

            fixture.Controller.RequestEndTurn();
            fixture.Controller.CompleteEnemyTurn();

            Assert.That(blockAtCompletion, Is.EqualTo(2));
            Assert.That(blockAtNextPlayerPhase, Is.Zero);
            Assert.That(fixture.Context.PlayerState.Block, Is.Zero);
            Assert.That(
                fixture.Controller.PlayerBlockRuntime.RemainingUnits,
                Is.Zero);
        }

        [Test]
        public void PlayerBlock_CustomDuration_PersistsForConfiguredTurns()
        {
            Fixture fixture = CreateFixture(
                CreateAttackAction(3, 1),
                cardCount: 5,
                blockDurationTurns: 2);
            fixture.Controller.StartTurn();
            fixture.Context.PlayerState.GainBlock(5);

            fixture.Controller.RequestEndTurn();
            fixture.Controller.CompleteEnemyTurn();

            Assert.That(fixture.Context.PlayerState.Block, Is.EqualTo(2));
            Assert.That(
                fixture.Controller.PlayerBlockRuntime.RemainingUnits,
                Is.EqualTo(1));

            fixture.Controller.RequestEndTurn();
            fixture.Controller.CompleteEnemyTurn();

            Assert.That(fixture.Context.PlayerState.Block, Is.Zero);
            Assert.That(
                fixture.Controller.PlayerBlockRuntime.RemainingUnits,
                Is.Zero);
        }

        [Test]
        public void PlayerBlock_AdditionalGain_RefreshesWholePoolDuration()
        {
            Fixture fixture = CreateFixture(
                CreateAttackAction(3, 1),
                cardCount: 5,
                blockDurationTurns: 2);
            fixture.Controller.StartTurn();
            fixture.Context.PlayerState.GainBlock(5);
            fixture.Controller.RequestEndTurn();
            fixture.Controller.CompleteEnemyTurn();

            fixture.Context.PlayerState.GainBlock(2);
            Assert.That(fixture.Context.PlayerState.Block, Is.EqualTo(4));
            Assert.That(
                fixture.Controller.PlayerBlockRuntime.RemainingUnits,
                Is.EqualTo(2));

            fixture.Controller.RequestEndTurn();
            fixture.Controller.CompleteEnemyTurn();

            Assert.That(fixture.Context.PlayerState.Block, Is.EqualTo(1));
            Assert.That(
                fixture.Controller.PlayerBlockRuntime.RemainingUnits,
                Is.EqualTo(1));
        }

        [Test]
        public void PlayerBlock_ConsumedByEnemyDamage_DoesNotRaiseExpiryEvent()
        {
            Fixture fixture = CreateFixture(
                CreateAttackAction(3, 1),
                cardCount: 5);
            fixture.Controller.StartTurn();
            List<(int Previous, int Current)> changes =
                new List<(int Previous, int Current)>();
            fixture.Context.PlayerState.OnBlockChanged += args =>
                changes.Add((args.Previous, args.Current));
            fixture.Context.PlayerState.GainBlock(2);

            fixture.Controller.RequestEndTurn();
            fixture.Controller.CompleteEnemyTurn();

            Assert.That(
                changes,
                Is.EqualTo(new[] { (0, 2), (2, 0) }));
            Assert.That(fixture.Context.PlayerState.Block, Is.Zero);
            Assert.That(
                fixture.Controller.PlayerBlockRuntime.RemainingUnits,
                Is.Zero);
        }

        [Test]
        public void Constructor_InvalidBlockDuration_RejectsConfiguration()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(
                () => CreateFixture(
                    CreateAttackAction(3, 1),
                    cardCount: 5,
                    blockDurationTurns: 0));
        }

        [Test]
        public void LethalEnemyAction_CompletesTurnWithoutStartingAnother()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(100, 2), cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            CardTurnResult result = fixture.Controller.CompleteEnemyTurn();

            Assert.That(result.BattleResult, Is.EqualTo(BattleResult.Defeat));
            Assert.That(result.EnemyActionResult.DamageResults, Has.Count.EqualTo(1));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.BattleEnded));
            Assert.That(fixture.Deck.Hand, Is.Empty);
        }

        [Test]
        public void AutomaticNextTurn_ShuffleFails_TerminatesWithoutDuplicateAction()
        {
            Fixture fixture = CreateFixture(
                CreateAttackAction(3, 1),
                cardCount: 5,
                randomProvider: new InvalidRandom());
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();

            Assert.Throws<System.InvalidOperationException>(
                () => fixture.Controller.CompleteEnemyTurn());

            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.BattleEnded));
            Assert.That(fixture.Controller.CurrentIntent, Is.Null);
            Assert.That(fixture.Enemy.CurrentActionId, Is.Null);

            Assert.That(fixture.Controller.CompleteEnemyTurn().FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidPhase));
            Assert.That(fixture.Controller.RequestEndTurn().FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidPhase));
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
        }

        [Test]
        public void EnemyActionPhase_LocksCardPlayAndDuplicateRequests()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();
            CardRuntime card = fixture.Deck.Hand[0];
            CardBattleController cardController = new CardBattleController(
                fixture.Context,
                fixture.Deck,
                new CardEffectResolver(new DamageResolver()));
            fixture.Controller.RequestEndTurn();

            CardTurnResult duplicate = fixture.Controller.RequestEndTurn();
            CardPlayResult play =
                cardController.TryPlayAttackCard(card, fixture.Enemy);

            Assert.That(duplicate.FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidPhase));
            Assert.That(play.FailureReason,
                Is.EqualTo(CardPlayFailureReason.CardTurnLocked));
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
        }

        [Test]
        public void InvalidAction_IsRejectedBeforeHandOrLockChanges()
        {
            EnemyActionData action = CreateAttackAction(0, 1);
            Fixture fixture = CreateFixture(action, cardCount: 5);

            CardTurnResult result = fixture.Controller.StartTurn();

            Assert.That(result.FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidEnemyAction));
            Assert.That(fixture.Deck.DrawPile, Has.Count.EqualTo(5));
            Assert.That(fixture.Deck.Hand, Is.Empty);
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.NotStarted));
        }

        [Test]
        public void CompleteEnemyTurn_ActionBecomesInvalid_RemainsLockedForRetry()
        {
            EnemyActionData action = CreateAttackAction(3, 1);
            Fixture fixture = CreateFixture(action, cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();
            action.DamagePerHit = 0;

            CardTurnResult result = fixture.Controller.CompleteEnemyTurn();

            Assert.That(result.FailureReason,
                Is.EqualTo(CardTurnFailureReason.InvalidEnemyAction));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.True);
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
            Assert.That(fixture.Context.PlayerState.CurrentHealth, Is.EqualTo(100));
            Assert.That(fixture.Controller.Phase,
                Is.EqualTo(CardTurnPhase.EnemyActionPhase));

            action.DamagePerHit = 3;
            CardTurnResult retry = fixture.Controller.CompleteEnemyTurn();
            Assert.That(retry.Succeeded, Is.True);
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
        }

        [Test]
        public void CompleteEnemyTurn_PlayerDiesExternally_AbortsToBattleEnded()
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            fixture.Controller.StartTurn();
            fixture.Controller.RequestEndTurn();
            fixture.Context.PlayerState.ApplyDamage(100);

            CardTurnResult result = fixture.Controller.CompleteEnemyTurn();

            Assert.That(result.FailureReason, Is.EqualTo(CardTurnFailureReason.PlayerDead));
            Assert.That(result.BattleResult, Is.EqualTo(BattleResult.Defeat));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.BattleEnded));
            Assert.That(fixture.Controller.CurrentIntent, Is.Null);
            Assert.That(fixture.Enemy.CurrentActionId, Is.Null);
        }

        [TestCase(CardTurnFailureReason.NotInCardMode)]
        [TestCase(CardTurnFailureReason.CardDuelInactive)]
        [TestCase(CardTurnFailureReason.TargetMissing)]
        [TestCase(CardTurnFailureReason.TargetDead)]
        [TestCase(CardTurnFailureReason.PlayerDead)]
        [TestCase(CardTurnFailureReason.BattleEnded)]
        [TestCase(CardTurnFailureReason.TargetNotSelected)]
        public void StartTurn_InvalidBattleState_DoesNotMutate(
            CardTurnFailureReason expected)
        {
            Fixture fixture = CreateFixture(CreateAttackAction(3, 1), cardCount: 5);
            switch (expected)
            {
                case CardTurnFailureReason.NotInCardMode:
                    fixture.Context.CurrentBattleMode = BattleMode.ActionMode;
                    break;
                case CardTurnFailureReason.CardDuelInactive:
                    fixture.Context.IsCardDuelActive = false;
                    break;
                case CardTurnFailureReason.TargetMissing:
                    fixture.Context.SelectedCardTarget = null;
                    break;
                case CardTurnFailureReason.TargetDead:
                    fixture.Enemy.ApplyDamage(100);
                    break;
                case CardTurnFailureReason.PlayerDead:
                    fixture.Context.PlayerState.ApplyDamage(100);
                    break;
                case CardTurnFailureReason.BattleEnded:
                    fixture.Context.PlayerState.ApplyDamage(100);
                    fixture.Context.EvaluateBattleResult();
                    break;
                case CardTurnFailureReason.TargetNotSelected:
                    fixture.Context.SelectedCardTarget =
                        new EnemyState("outside", 100);
                    break;
            }

            CardTurnResult result = fixture.Controller.StartTurn();

            Assert.That(result.FailureReason, Is.EqualTo(expected));
            Assert.That(fixture.Deck.Hand, Is.Empty);
            Assert.That(fixture.Deck.DrawPile, Has.Count.EqualTo(5));
            Assert.That(fixture.Controller.Phase, Is.EqualTo(CardTurnPhase.NotStarted));
        }

        private Fixture CreateFixture(
            EnemyActionData action,
            int cardCount,
            IRandomProvider randomProvider = null,
            int blockDurationTurns =
                CardTurnController.DefaultPlayerBlockDurationTurns)
        {
            List<CardData> cards = new List<CardData>();
            for (int i = 0; i < cardCount; i++)
            {
                cards.Add(CreateAttackCard($"card-{i}"));
            }

            DeckRuntime deck = new DeckRuntime(
                cards, randomProvider ?? new FixedRandom());
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            BattleContext context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = enemy
            };
            var damageResolver = new DamageResolver();
            CardTurnController controller = new CardTurnController(
                context,
                deck,
                action,
                new EnemyCardActionResolver(damageResolver),
                blockDurationTurns,
                damageResolver);
            return new Fixture(deck, context, enemy, controller);
        }

        private EnemyActionData CreateAttackAction(int damage, int hits)
        {
            EnemyActionData action = ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = "enemy-attack";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = damage;
            action.HitCount = hits;
            _assets.Add(action);
            return action;
        }

        private CardData CreateAttackCard(string id)
        {
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = CardEffectType.Damage;
            effect.TargetRule = CardTargetRule.SelectedTarget;
            effect.BaseValue = 5;
            _assets.Add(effect);
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = id;
            card.DisplayName = id;
            card.CardType = CardType.Attack;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = new[] { effect };
            _assets.Add(card);
            return card;
        }

        private sealed class FixedRandom : IRandomProvider
        {
            public int Range(int minInclusive, int maxExclusive) => minInclusive;
            public float Value => 0f;
        }

        private sealed class InvalidRandom : IRandomProvider
        {
            public int Range(int minInclusive, int maxExclusive) => maxExclusive;
            public float Value => 0f;
        }

        private sealed class Fixture
        {
            public Fixture(
                DeckRuntime deck, BattleContext context,
                EnemyState enemy, CardTurnController controller)
            {
                Deck = deck;
                Context = context;
                Enemy = enemy;
                Controller = controller;
            }

            public DeckRuntime Deck { get; }
            public BattleContext Context { get; }
            public EnemyState Enemy { get; }
            public CardTurnController Controller { get; }
        }
    }
}
