using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardDrawFlowTests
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
        public void TryPlayDrawCard_SpendsDrawsDiscardsAndRaisesOrderedEvents()
        {
            CardData fillerA = CreateCard("a", CardType.Attack, CardTargetType.SingleEnemy,
                CardEffectType.Damage, CardTargetRule.SelectedTarget, 5);
            CardData fillerB = CreateCard("b", CardType.Attack, CardTargetType.SingleEnemy,
                CardEffectType.Damage, CardTargetRule.SelectedTarget, 5);
            CardData draw = CreateCard("draw", CardType.Utility, CardTargetType.Self,
                CardEffectType.Draw, CardTargetRule.Self, 2);
            DeckRuntime deck = new DeckRuntime(
                new[] { fillerA, fillerB, draw }, new FixedRandom());
            deck.Draw(1);
            CardRuntime card = deck.Hand[0];
            BattleContext context = CreateContext();
            CardBattleController controller = new CardBattleController(
                context, deck, new CardEffectResolver(new DamageResolver()));
            List<string> events = new List<string>();
            deck.OnEnergyChanged += _ => events.Add("energy");
            deck.OnCardsChanged += () => events.Add("cards");
            controller.OnCardPlayed += _ => events.Add("played");

            CardPlayResult result = controller.TryPlayDrawCard(card);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.CardsDrawn, Is.EqualTo(2));
            Assert.That(result.BlockGained, Is.Zero);
            Assert.That(result.DamageResults, Is.Empty);
            Assert.That(deck.CurrentEnergy, Is.EqualTo(2));
            Assert.That(deck.Hand, Has.Count.EqualTo(2));
            Assert.That(deck.DiscardPile[0], Is.SameAs(card));
            Assert.That(events, Is.EqualTo(new[] { "energy", "cards", "cards", "played" }));
        }

        [Test]
        public void TryPlayDrawCard_MultipleEffects_UsesActualAvailableCount()
        {
            CardData filler = CreateCard("filler", CardType.Attack,
                CardTargetType.SingleEnemy, CardEffectType.Damage,
                CardTargetRule.SelectedTarget, 5);
            CardData draw = CreateDrawCard("draw", 0, 2, 3);
            DeckRuntime deck = new DeckRuntime(new[] { filler, draw }, new FixedRandom());
            deck.Draw(1);
            BattleContext context = CreateContext();
            CardBattleController controller = new CardBattleController(
                context, deck, new CardEffectResolver(new DamageResolver()));

            CardPlayResult result = controller.TryPlayDrawCard(deck.Hand[0]);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.CardsDrawn, Is.EqualTo(1));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(3));
        }

        [Test]
        public void TryPlayDrawCard_CostThree_SpendsAllEnergy()
        {
            CardData filler = CreateCard("filler", CardType.Attack,
                CardTargetType.SingleEnemy, CardEffectType.Damage,
                CardTargetRule.SelectedTarget, 5);
            CardData draw = CreateDrawCard("draw", 3, 1);
            DeckRuntime deck = new DeckRuntime(new[] { filler, draw }, new FixedRandom());
            deck.Draw(1);
            CardBattleController controller = new CardBattleController(
                CreateContext(), deck, new CardEffectResolver(new DamageResolver()));

            CardPlayResult result = controller.TryPlayDrawCard(deck.Hand[0]);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(deck.CurrentEnergy, Is.Zero);
            Assert.That(result.CardsDrawn, Is.EqualTo(1));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void TryPlayDrawCard_InvalidDefinition_IsRejectedWithoutMutation(int variant)
        {
            CardData draw = variant == 4
                ? CreateDrawCard("draw", 1, int.MaxValue, 1)
                : CreateDrawCard("draw", 1, 2);
            if (variant == 0) draw.TargetType = CardTargetType.SingleEnemy;
            if (variant == 1) draw.Effects[0].EffectType = CardEffectType.GainBlock;
            if (variant == 2) draw.Effects[0].TargetRule = CardTargetRule.SelectedTarget;
            if (variant == 3) draw.Effects[0].BaseValue = 0;
            DeckRuntime deck = new DeckRuntime(new[] { draw }, new FixedRandom());
            deck.Draw(1);
            CardBattleController controller = new CardBattleController(
                CreateContext(), deck, new CardEffectResolver(new DamageResolver()));

            CardPlayResult result = controller.TryPlayDrawCard(deck.Hand[0]);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(deck.Hand, Has.Count.EqualTo(1));
            Assert.That(deck.DiscardPile, Is.Empty);
        }

        [Test]
        public void TryPlayDrawCard_NullAndOutsideCard_AreRejected()
        {
            CardData draw = CreateDrawCard("draw", 1, 1);
            DeckRuntime deck = new DeckRuntime(new[] { draw }, new FixedRandom());
            CardRuntime outside = new CardRuntime(draw);
            CardBattleController controller = new CardBattleController(
                CreateContext(), deck, new CardEffectResolver(new DamageResolver()));

            Assert.That(controller.TryPlayDrawCard(null).FailureReason,
                Is.EqualTo(CardPlayFailureReason.CardMissing));
            Assert.That(controller.TryPlayDrawCard(outside).FailureReason,
                Is.EqualTo(CardPlayFailureReason.CardNotInHand));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(deck.DrawPile, Has.Count.EqualTo(1));
        }

        [TestCase(CardPlayFailureReason.InsufficientEnergy)]
        [TestCase(CardPlayFailureReason.UnsupportedCard)]
        public void TryPlayDrawCard_Failure_DoesNotMutateState(
            CardPlayFailureReason reason)
        {
            CardData definition = reason == CardPlayFailureReason.UnsupportedCard
                ? CreateCard("attack", CardType.Attack, CardTargetType.SingleEnemy,
                    CardEffectType.Damage, CardTargetRule.SelectedTarget, 5)
                : CreateDrawCard("draw", 3, 2);
            DeckRuntime deck = new DeckRuntime(new[] { definition }, new FixedRandom());
            deck.Draw(1);
            BattleContext context = CreateContext();
            if (reason == CardPlayFailureReason.InsufficientEnergy)
            {
                deck.TrySpendEnergy(1);
            }
            CardBattleController controller = new CardBattleController(
                context, deck, new CardEffectResolver(new DamageResolver()));
            int energy = deck.CurrentEnergy;
            int events = 0;
            deck.OnEnergyChanged += _ => events++;
            deck.OnCardsChanged += () => events++;
            controller.OnCardPlayed += _ => events++;

            CardPlayResult result = controller.TryPlayDrawCard(deck.Hand[0]);

            Assert.That(result.FailureReason, Is.EqualTo(reason));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(energy));
            Assert.That(deck.Hand, Has.Count.EqualTo(1));
            Assert.That(deck.DiscardPile, Is.Empty);
            Assert.That(events, Is.Zero);
        }

        [Test]
        public void TryPlayDrawCard_DuringEnemyPhase_ReturnsLockBeforeHandFailure()
        {
            CardData draw = CreateDrawCard("draw", 1, 2);
            DeckRuntime deck = new DeckRuntime(new[] { draw }, new FixedRandom());
            BattleContext context = CreateContext();
            EnemyActionData action = ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = "attack";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = 3;
            action.HitCount = 1;
            _assets.Add(action);
            CardTurnController turns = new CardTurnController(
                context,
                deck,
                action,
                new EnemyCardActionResolver(new DamageResolver()));
            turns.StartTurn();
            CardRuntime card = deck.Hand[0];
            turns.RequestEndTurn();
            CardBattleController controller = new CardBattleController(
                context, deck, new CardEffectResolver(new DamageResolver()));
            int energy = deck.CurrentEnergy;
            int discard = deck.DiscardPile.Count;

            CardPlayResult result = controller.TryPlayDrawCard(card);

            Assert.That(result.FailureReason,
                Is.EqualTo(CardPlayFailureReason.CardTurnLocked));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(energy));
            Assert.That(deck.Hand, Is.Empty);
            Assert.That(deck.DiscardPile, Has.Count.EqualTo(discard));
        }

        [Test]
        public void TryPlayDrawCard_ShufflePreparationFails_DoesNotSpendOrMoveCards()
        {
            CardData fillerA = CreateCard("a", CardType.Attack,
                CardTargetType.SingleEnemy, CardEffectType.Damage,
                CardTargetRule.SelectedTarget, 5);
            CardData fillerB = CreateCard("b", CardType.Attack,
                CardTargetType.SingleEnemy, CardEffectType.Damage,
                CardTargetRule.SelectedTarget, 5);
            CardData draw = CreateDrawCard("draw", 1, 2);
            DeckRuntime deck = new DeckRuntime(
                new[] { fillerA, fillerB, draw }, new InvalidRandom());
            deck.Draw(3);
            CardRuntime card = deck.Hand[0];
            deck.TryDiscardFromHand(deck.Hand[1]);
            deck.TryDiscardFromHand(deck.Hand[1]);
            BattleContext context = CreateContext();
            CardBattleController controller = new CardBattleController(
                context, deck, new CardEffectResolver(new DamageResolver()));
            int events = 0;
            deck.OnEnergyChanged += _ => events++;
            deck.OnCardsChanged += () => events++;
            controller.OnCardPlayed += _ => events++;

            Assert.Throws<System.InvalidOperationException>(
                () => controller.TryPlayDrawCard(card));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(deck.Hand, Has.Count.EqualTo(1));
            Assert.That(deck.Hand[0], Is.SameAs(card));
            Assert.That(deck.DiscardPile, Has.Count.EqualTo(2));
            Assert.That(events, Is.Zero);
        }

        private BattleContext CreateContext()
        {
            EnemyState enemy = new EnemyState("enemy", 100);
            return new BattleContext(new PlayerState(), new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = enemy
            };
        }

        private CardData CreateDrawCard(string id, int cost, params int[] values)
        {
            CardEffectData[] effects = new CardEffectData[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                effects[i] = CreateEffect(
                    CardEffectType.Draw, CardTargetRule.Self, values[i]);
            }
            return CreateCard(id, cost, CardType.Utility, CardTargetType.Self, effects);
        }

        private CardData CreateCard(
            string id, CardType type, CardTargetType targetType,
            CardEffectType effectType, CardTargetRule targetRule, int value)
        {
            return CreateCard(
                id, 1, type, targetType,
                new[] { CreateEffect(effectType, targetRule, value) });
        }

        private CardData CreateCard(
            string id, int cost, CardType type,
            CardTargetType targetType, CardEffectData[] effects)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = id;
            card.DisplayName = id;
            card.Cost = cost;
            card.CardType = type;
            card.TargetType = targetType;
            card.Effects = effects;
            _assets.Add(card);
            return card;
        }

        private CardEffectData CreateEffect(
            CardEffectType type, CardTargetRule target, int value)
        {
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = type;
            effect.TargetRule = target;
            effect.BaseValue = value;
            _assets.Add(effect);
            return effect;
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
    }
}
