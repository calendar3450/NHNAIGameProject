using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardBattleControllerTests
    {
        private readonly List<ScriptableObject> _createdAssets = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdAssets.Count; i++)
            {
                UnityEngine.Object.DestroyImmediate(_createdAssets[i]);
            }

            _createdAssets.Clear();
        }

        [Test]
        public void TryPlayAttackCard_ValidCard_SpendsEnergyDamagesAndDiscards()
        {
            TestFixture fixture = CreateFixture(CreateAttackCard(cost: 1, damageValues: new[] { 5 }));
            int playedEventCount = 0;
            CardPlayResult playedEventResult = null;
            fixture.Controller.OnCardPlayed += eventResult =>
            {
                playedEventCount++;
                playedEventResult = eventResult;
            };

            CardPlayResult result =
                fixture.Controller.TryPlayAttackCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.FailureReason, Is.EqualTo(CardPlayFailureReason.None));
            Assert.That(result.Card, Is.SameAs(fixture.Card));
            Assert.That(result.Target, Is.SameAs(fixture.Enemy));
            Assert.That(result.DamageResults, Has.Count.EqualTo(1));
            Assert.That(result.DamageResults[0].RemainingHealth, Is.EqualTo(95));
            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(95));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(2));
            Assert.That(fixture.Deck.Hand, Is.Empty);
            Assert.That(fixture.Deck.DiscardPile[0], Is.SameAs(fixture.Card));
            Assert.That(playedEventCount, Is.EqualTo(1));
            Assert.That(playedEventResult, Is.SameAs(result));
        }

        [TestCase(3, 0)]
        [TestCase(0, 3)]
        public void TryPlayAttackCard_SupportedBoundaryCost_SpendsExactAmount(
            int cost,
            int expectedEnergy)
        {
            TestFixture fixture = CreateFixture(CreateAttackCard(cost, new[] { 5 }));
            int energyEvents = 0;
            fixture.Deck.OnEnergyChanged += _ => energyEvents++;

            CardPlayResult result =
                fixture.Controller.TryPlayAttackCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(expectedEnergy));
            Assert.That(energyEvents, Is.EqualTo(cost == 0 ? 0 : 1));
        }

        [Test]
        public void TryPlayAttackCard_MultipleEffects_ResolvesInDefinitionOrder()
        {
            TestFixture fixture =
                CreateFixture(CreateAttackCard(cost: 1, damageValues: new[] { 5, 7 }));

            CardPlayResult result =
                fixture.Controller.TryPlayAttackCard(fixture.Card, fixture.Enemy);

            Assert.That(result.DamageResults, Has.Count.EqualTo(2));
            Assert.That(result.DamageResults[0].RequestedDamage, Is.EqualTo(5));
            Assert.That(result.DamageResults[0].RemainingHealth, Is.EqualTo(95));
            Assert.That(result.DamageResults[1].RequestedDamage, Is.EqualTo(7));
            Assert.That(result.DamageResults[1].RemainingHealth, Is.EqualTo(88));
        }

        [Test]
        public void TryPlayAttackCard_Success_RaisesEventsInExecutionOrder()
        {
            TestFixture fixture = CreateFixture(CreateAttackCard(cost: 1, damageValues: new[] { 5 }));
            List<string> events = new List<string>();
            fixture.Deck.OnEnergyChanged += _ => events.Add("energy");
            fixture.Enemy.OnHealthChanged += _ => events.Add("health");
            fixture.Deck.OnCardsChanged += () => events.Add("cards");
            fixture.Controller.OnCardPlayed += _ => events.Add("played");

            fixture.Controller.TryPlayAttackCard(fixture.Card, fixture.Enemy);

            Assert.That(events, Is.EqualTo(new[] { "energy", "health", "cards", "played" }));
        }

        [TestCase(CardPlayFailureReason.CardMissing)]
        [TestCase(CardPlayFailureReason.CardNotInHand)]
        [TestCase(CardPlayFailureReason.NotInCardMode)]
        [TestCase(CardPlayFailureReason.CardDuelInactive)]
        [TestCase(CardPlayFailureReason.PlayerDead)]
        [TestCase(CardPlayFailureReason.BattleEnded)]
        [TestCase(CardPlayFailureReason.TargetMissing)]
        [TestCase(CardPlayFailureReason.TargetNotSelected)]
        [TestCase(CardPlayFailureReason.TargetDead)]
        [TestCase(CardPlayFailureReason.InsufficientEnergy)]
        public void TryPlayAttackCard_InvalidRequest_DoesNotChangeStateOrRaiseEvents(
            CardPlayFailureReason expectedReason)
        {
            TestFixture fixture = CreateFixture(CreateAttackCard(cost: 1, damageValues: new[] { 5 }));
            CardRuntime requestedCard = fixture.Card;
            EnemyState requestedTarget = fixture.Enemy;
            ConfigureFailure(fixture, expectedReason, ref requestedCard, ref requestedTarget);
            int energyBefore = fixture.Deck.CurrentEnergy;
            int healthBefore = fixture.Enemy.CurrentHealth;
            int handBefore = fixture.Deck.Hand.Count;
            int discardBefore = fixture.Deck.DiscardPile.Count;
            int eventCount = 0;
            fixture.Deck.OnEnergyChanged += _ => eventCount++;
            fixture.Deck.OnCardsChanged += () => eventCount++;
            fixture.Enemy.OnHealthChanged += _ => eventCount++;
            fixture.Controller.OnCardPlayed += _ => eventCount++;

            CardPlayResult result =
                fixture.Controller.TryPlayAttackCard(requestedCard, requestedTarget);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.FailureReason, Is.EqualTo(expectedReason));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(energyBefore));
            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(healthBefore));
            Assert.That(fixture.Deck.Hand.Count, Is.EqualTo(handBefore));
            Assert.That(fixture.Deck.DiscardPile.Count, Is.EqualTo(discardBefore));
            Assert.That(eventCount, Is.Zero);
        }

        [TestCase(CardType.Defense, CardTargetType.SingleEnemy, CardEffectType.Damage,
            CardTargetRule.SelectedTarget, 5, CardPlayFailureReason.UnsupportedCard)]
        [TestCase(CardType.Attack, CardTargetType.AllEnemies, CardEffectType.Damage,
            CardTargetRule.SelectedTarget, 5, CardPlayFailureReason.UnsupportedCard)]
        [TestCase(CardType.Attack, CardTargetType.SingleEnemy, CardEffectType.GainBlock,
            CardTargetRule.SelectedTarget, 5, CardPlayFailureReason.UnsupportedEffect)]
        [TestCase(CardType.Attack, CardTargetType.SingleEnemy, CardEffectType.Damage,
            CardTargetRule.Self, 5, CardPlayFailureReason.UnsupportedEffect)]
        [TestCase(CardType.Attack, CardTargetType.SingleEnemy, CardEffectType.Damage,
            CardTargetRule.SelectedTarget, 0, CardPlayFailureReason.UnsupportedEffect)]
        public void TryPlayAttackCard_UnsupportedDefinition_FailsWithoutMutation(
            CardType cardType,
            CardTargetType targetType,
            CardEffectType effectType,
            CardTargetRule targetRule,
            int baseValue,
            CardPlayFailureReason expectedReason)
        {
            CardData data = CreateCard(cardType, targetType, effectType, targetRule, baseValue);
            TestFixture fixture = CreateFixture(data);

            CardPlayResult result =
                fixture.Controller.TryPlayAttackCard(fixture.Card, fixture.Enemy);

            Assert.That(result.FailureReason, Is.EqualTo(expectedReason));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(100));
            Assert.That(fixture.Deck.Hand[0], Is.SameAs(fixture.Card));
            Assert.That(fixture.Deck.DiscardPile, Is.Empty);
        }

        [Test]
        public void CardAndProjectileDamage_UseSameEnemyState()
        {
            TestFixture fixture = CreateFixture(CreateAttackCard(cost: 1, damageValues: new[] { 40 }));
            fixture.Controller.TryPlayAttackCard(fixture.Card, fixture.Enemy);
            DamageRequest projectile = new DamageRequest(
                "projectile",
                fixture.Enemy.EnemyId,
                10);

            DamageResult projectileResult =
                fixture.DamageResolver.Resolve(in projectile, fixture.Enemy);

            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(50));
            Assert.That(projectileResult.RemainingHealth, Is.EqualTo(50));
        }

        [TestCase(CardEffectType.GainBlock, 5)]
        [TestCase(CardEffectType.Damage, 0)]
        public void ResolveDamageEffects_LaterUnsupportedEffect_DoesNotApplyPartialDamage(
            CardEffectType unsupportedType,
            int unsupportedBaseValue)
        {
            CardData data = CreateAttackCard(cost: 1, damageValues: new[] { 5, 1 });
            data.Effects[1].EffectType = unsupportedType;
            data.Effects[1].BaseValue = unsupportedBaseValue;
            CardRuntime card = new CardRuntime(data);
            EnemyState enemy = new EnemyState("enemy", 100);
            CardEffectResolver resolver = new CardEffectResolver(new DamageResolver());
            int healthEvents = 0;
            enemy.OnHealthChanged += _ => healthEvents++;

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => resolver.ResolveDamageEffects(card, enemy));

            Assert.That(exception.Message, Does.Contain("index 1"));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(100));
            Assert.That(healthEvents, Is.Zero);
        }

        [Test]
        public void TryPlayAttackCard_BattleMemberThatIsNotSelected_FailsWithoutMutation()
        {
            CardData data = CreateAttackCard(cost: 1, damageValues: new[] { 5 });
            DeckRuntime deck = new DeckRuntime(new[] { data });
            deck.Draw(1);
            CardRuntime card = deck.Hand[0];
            PlayerState player = new PlayerState(100);
            EnemyState selectedEnemy = new EnemyState("selected", 100);
            EnemyState otherEnemy = new EnemyState("other", 100);
            BattleContext context = new BattleContext(
                player,
                new[] { selectedEnemy, otherEnemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                SelectedCardTarget = selectedEnemy,
                IsCardDuelActive = true
            };
            CardBattleController controller = new CardBattleController(
                context,
                deck,
                new CardEffectResolver(new DamageResolver()));
            int eventCount = 0;
            deck.OnEnergyChanged += _ => eventCount++;
            deck.OnCardsChanged += () => eventCount++;
            otherEnemy.OnHealthChanged += _ => eventCount++;
            controller.OnCardPlayed += _ => eventCount++;

            CardPlayResult result = controller.TryPlayAttackCard(card, otherEnemy);

            Assert.That(result.FailureReason, Is.EqualTo(CardPlayFailureReason.TargetNotSelected));
            Assert.That(deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(deck.Hand[0], Is.SameAs(card));
            Assert.That(deck.DiscardPile, Is.Empty);
            Assert.That(selectedEnemy.CurrentHealth, Is.EqualTo(100));
            Assert.That(otherEnemy.CurrentHealth, Is.EqualTo(100));
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void TryPlayStatusCard_ValidSlow_SpendsEnergyAppliesStatusAndDiscards()
        {
            TestFixture fixture = CreateFixture(CreateSlowCard(cost: 1, duration: 2f));
            int playedEventCount = 0;
            CardPlayResult playedEventResult = null;
            fixture.Controller.OnCardPlayed += result =>
            {
                playedEventCount++;
                playedEventResult = result;
            };

            CardPlayResult result =
                fixture.Controller.TryPlayStatusCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.Target, Is.SameAs(fixture.Enemy));
            Assert.That(StatusEffects.HasSlow(fixture.Enemy), Is.True);
            Assert.That(fixture.Enemy.StatusEffects, Has.Count.EqualTo(1));
            Assert.That(fixture.Enemy.StatusEffects[0].StackCount, Is.EqualTo(2));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(2));
            Assert.That(fixture.Deck.Hand, Is.Empty);
            Assert.That(fixture.Deck.DiscardPile[0], Is.SameAs(fixture.Card));
            Assert.That(playedEventCount, Is.EqualTo(1));
            Assert.That(playedEventResult, Is.SameAs(result));
        }

        [TestCase("status.unsupported", 2f)]
        [TestCase(StatusEffects.SlowId, 0f)]
        public void TryPlayStatusCard_InvalidEffect_DoesNotMutate(
            string statusEffectId,
            float duration)
        {
            TestFixture fixture = CreateFixture(CreateSlowCard(cost: 1, duration: 2f));
            fixture.Card.Data.Effects[0].StatusEffectId = statusEffectId;
            fixture.Card.Data.Effects[0].Duration = duration;
            int eventCount = 0;
            fixture.Controller.OnCardPlayed += _ => eventCount++;

            CardPlayResult result =
                fixture.Controller.TryPlayStatusCard(fixture.Card, fixture.Enemy);

            Assert.That(result.FailureReason, Is.EqualTo(CardPlayFailureReason.UnsupportedEffect));
            Assert.That(StatusEffects.HasSlow(fixture.Enemy), Is.False);
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(fixture.Deck.Hand[0], Is.SameAs(fixture.Card));
            Assert.That(fixture.Deck.DiscardPile, Is.Empty);
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void TryPlayStatusCard_InsufficientEnergy_DoesNotApplyOrMoveCard()
        {
            TestFixture fixture = CreateFixture(CreateSlowCard(cost: 1, duration: 2f));
            Assert.That(fixture.Deck.TrySpendEnergy(3), Is.True);
            int eventCount = 0;
            fixture.Controller.OnCardPlayed += _ => eventCount++;

            CardPlayResult result =
                fixture.Controller.TryPlayStatusCard(fixture.Card, fixture.Enemy);

            Assert.That(result.FailureReason, Is.EqualTo(CardPlayFailureReason.InsufficientEnergy));
            Assert.That(StatusEffects.HasSlow(fixture.Enemy), Is.False);
            Assert.That(fixture.Deck.CurrentEnergy, Is.Zero);
            Assert.That(fixture.Deck.Hand[0], Is.SameAs(fixture.Card));
            Assert.That(fixture.Deck.DiscardPile, Is.Empty);
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void TryPlayAttackCard_BattleResolving_ReturnsBattleEndedWithoutMutation()
        {
            TestFixture fixture = CreateFixture(CreateAttackCard(cost: 1, damageValues: new[] { 5 }));
            fixture.Context.CurrentBattleMode = BattleMode.BattleResolving;

            AssertBattleEndedRequestDoesNotMutate(fixture);
        }

        [Test]
        public void TryPlayAttackCard_DecidedBattleResult_ReturnsBattleEndedWithoutMutation()
        {
            TestFixture fixture = CreateFixture(CreateAttackCard(cost: 1, damageValues: new[] { 5 }));
            fixture.Enemy.ApplyDamage(fixture.Enemy.CurrentHealth);
            Assert.That(fixture.Context.EvaluateBattleResult(), Is.EqualTo(BattleResult.Victory));

            // Subscribe after arranging victory so only the card request is observed.
            AssertBattleEndedRequestDoesNotMutate(fixture);
        }

        [Test]
        public void Constructors_NullDependencies_Throw()
        {
            CardData data = CreateAttackCard(cost: 1, damageValues: new[] { 5 });
            DeckRuntime deck = new DeckRuntime(new[] { data });
            PlayerState player = new PlayerState(100);
            EnemyState enemy = new EnemyState("enemy", 100);
            BattleContext context = new BattleContext(player, new[] { enemy });
            CardEffectResolver resolver = new CardEffectResolver(new DamageResolver());

            Assert.Throws<ArgumentNullException>(() => new CardEffectResolver(null));
            Assert.Throws<ArgumentNullException>(() => new CardBattleController(null, deck, resolver));
            Assert.Throws<ArgumentNullException>(() => new CardBattleController(context, null, resolver));
            Assert.Throws<ArgumentNullException>(() => new CardBattleController(context, deck, null));
        }

        private static void AssertBattleEndedRequestDoesNotMutate(TestFixture fixture)
        {
            int energyBefore = fixture.Deck.CurrentEnergy;
            int healthBefore = fixture.Enemy.CurrentHealth;
            int handBefore = fixture.Deck.Hand.Count;
            int discardBefore = fixture.Deck.DiscardPile.Count;
            int eventCount = 0;
            fixture.Deck.OnEnergyChanged += _ => eventCount++;
            fixture.Deck.OnCardsChanged += () => eventCount++;
            fixture.Enemy.OnHealthChanged += _ => eventCount++;
            fixture.Controller.OnCardPlayed += _ => eventCount++;

            CardPlayResult result =
                fixture.Controller.TryPlayAttackCard(fixture.Card, fixture.Enemy);

            Assert.That(result.FailureReason, Is.EqualTo(CardPlayFailureReason.BattleEnded));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(energyBefore));
            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(healthBefore));
            Assert.That(fixture.Deck.Hand.Count, Is.EqualTo(handBefore));
            Assert.That(fixture.Deck.DiscardPile.Count, Is.EqualTo(discardBefore));
            Assert.That(eventCount, Is.Zero);
        }

        private void ConfigureFailure(
            TestFixture fixture,
            CardPlayFailureReason reason,
            ref CardRuntime card,
            ref EnemyState target)
        {
            switch (reason)
            {
                case CardPlayFailureReason.CardMissing:
                    card = null;
                    break;
                case CardPlayFailureReason.CardNotInHand:
                    card = new CardRuntime(card.Data);
                    break;
                case CardPlayFailureReason.NotInCardMode:
                    fixture.Context.CurrentBattleMode = BattleMode.ActionMode;
                    break;
                case CardPlayFailureReason.CardDuelInactive:
                    fixture.Context.IsCardDuelActive = false;
                    break;
                case CardPlayFailureReason.PlayerDead:
                    fixture.Context.PlayerState.ApplyDamage(100);
                    break;
                case CardPlayFailureReason.BattleEnded:
                    fixture.Context.CurrentBattleMode = BattleMode.BattleEnded;
                    break;
                case CardPlayFailureReason.TargetMissing:
                    target = null;
                    break;
                case CardPlayFailureReason.TargetNotSelected:
                    target = new EnemyState("outsider", 100);
                    fixture.Context.SelectedCardTarget = target;
                    break;
                case CardPlayFailureReason.TargetDead:
                    fixture.Enemy.ApplyDamage(100);
                    break;
                case CardPlayFailureReason.InsufficientEnergy:
                    fixture.Deck.TrySpendEnergy(3);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(reason), reason, null);
            }
        }

        private TestFixture CreateFixture(CardData cardData)
        {
            DeckRuntime deck = new DeckRuntime(new[] { cardData });
            deck.Draw(1);
            PlayerState player = new PlayerState(100);
            EnemyState enemy = new EnemyState("enemy", 100);
            BattleContext context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                SelectedCardTarget = enemy,
                IsCardDuelActive = true
            };
            DamageResolver damageResolver = new DamageResolver();
            CardEffectResolver effectResolver = new CardEffectResolver(damageResolver);
            CardBattleController controller =
                new CardBattleController(context, deck, effectResolver);

            return new TestFixture(
                context,
                deck,
                deck.Hand[0],
                enemy,
                damageResolver,
                controller);
        }

        private CardData CreateAttackCard(int cost, int[] damageValues)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            _createdAssets.Add(card);
            card.Id = $"attack-{_createdAssets.Count}";
            card.DisplayName = "Attack";
            card.Cost = cost;
            card.CardType = CardType.Attack;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Rarity = CardRarity.Common;
            card.Tags = new[] { "card", "attack" };
            card.Effects = new CardEffectData[damageValues.Length];

            for (int i = 0; i < damageValues.Length; i++)
            {
                CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
                _createdAssets.Add(effect);
                effect.EffectType = CardEffectType.Damage;
                effect.BaseValue = damageValues[i];
                effect.Duration = 0f;
                effect.StackCount = 1;
                effect.TargetRule = CardTargetRule.SelectedTarget;
                card.Effects[i] = effect;
            }

            return card;
        }

        private CardData CreateSlowCard(int cost, float duration)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            _createdAssets.Add(card);
            _createdAssets.Add(effect);
            card.Id = $"slow-{_createdAssets.Count}";
            card.DisplayName = "Slow";
            card.Cost = cost;
            card.CardType = CardType.Debuff;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Rarity = CardRarity.Common;
            card.Tags = new[] { "card", "debuff", "slow" };
            card.Effects = new[] { effect };
            effect.EffectType = CardEffectType.ApplyStatus;
            effect.BaseValue = 0;
            effect.Duration = duration;
            effect.StackCount = 1;
            effect.StatusEffectId = StatusEffects.SlowId;
            effect.TargetRule = CardTargetRule.SelectedTarget;
            return card;
        }

        private CardData CreateCard(
            CardType cardType,
            CardTargetType targetType,
            CardEffectType effectType,
            CardTargetRule targetRule,
            int baseValue)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            _createdAssets.Add(card);
            _createdAssets.Add(effect);
            card.Id = $"card-{_createdAssets.Count}";
            card.DisplayName = "Test Card";
            card.Cost = 1;
            card.CardType = cardType;
            card.TargetType = targetType;
            card.Effects = new[] { effect };
            card.Rarity = CardRarity.Common;
            card.Tags = Array.Empty<string>();
            effect.EffectType = effectType;
            effect.BaseValue = baseValue;
            effect.Duration = 0f;
            effect.StackCount = 1;
            effect.TargetRule = targetRule;
            return card;
        }

        private sealed class TestFixture
        {
            public TestFixture(
                BattleContext context,
                DeckRuntime deck,
                CardRuntime card,
                EnemyState enemy,
                DamageResolver damageResolver,
                CardBattleController controller)
            {
                Context = context;
                Deck = deck;
                Card = card;
                Enemy = enemy;
                DamageResolver = damageResolver;
                Controller = controller;
            }

            public BattleContext Context { get; }
            public DeckRuntime Deck { get; }
            public CardRuntime Card { get; }
            public EnemyState Enemy { get; }
            public DamageResolver DamageResolver { get; }
            public CardBattleController Controller { get; }
        }
    }
}
