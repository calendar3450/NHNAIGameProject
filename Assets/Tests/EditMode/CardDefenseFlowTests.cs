using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardDefenseFlowTests
    {
        private readonly List<ScriptableObject> _createdAssets =
            new List<ScriptableObject>();
        private readonly List<BlockRuntime> _createdBlockRuntimes =
            new List<BlockRuntime>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdBlockRuntimes.Count; i++)
            {
                _createdBlockRuntimes[i].Dispose();
            }

            _createdBlockRuntimes.Clear();
            for (int i = 0; i < _createdAssets.Count; i++)
            {
                UnityEngine.Object.DestroyImmediate(_createdAssets[i]);
            }

            _createdAssets.Clear();
        }

        [Test]
        public void TryPlayDefenseCard_ValidCard_SpendsEnergyGainsBlockAndDiscards()
        {
            TestFixture fixture = CreateFixture(CreateDefenseCard(1, 5));

            CardPlayResult result =
                fixture.Controller.TryPlayDefenseCard(fixture.Card);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.Card, Is.SameAs(fixture.Card));
            Assert.That(result.Target, Is.Null);
            Assert.That(result.DamageResults, Is.Empty);
            Assert.That(result.BlockGained, Is.EqualTo(5));
            Assert.That(fixture.Player.Block, Is.EqualTo(5));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(2));
            Assert.That(fixture.Deck.Hand, Is.Empty);
            Assert.That(fixture.Deck.DiscardPile[0], Is.SameAs(fixture.Card));
        }

        [TestCase(0, 3, 0)]
        [TestCase(3, 0, 1)]
        public void TryPlayDefenseCard_BoundaryCost_SpendsExactAmount(
            int cost,
            int expectedEnergy,
            int expectedEnergyEvents)
        {
            TestFixture fixture = CreateFixture(CreateDefenseCard(cost, 5));
            int energyEvents = 0;
            fixture.Deck.OnEnergyChanged += _ => energyEvents++;

            CardPlayResult result =
                fixture.Controller.TryPlayDefenseCard(fixture.Card);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(expectedEnergy));
            Assert.That(energyEvents, Is.EqualTo(expectedEnergyEvents));
        }

        [Test]
        public void TryPlayDefenseCard_ExistingAndMultipleBlockEffects_AccumulateInOrder()
        {
            TestFixture fixture = CreateFixture(CreateDefenseCard(1, 2, 3));
            fixture.Player.GainBlock(4);
            List<(int Previous, int Current)> changes =
                new List<(int Previous, int Current)>();
            fixture.Player.OnBlockChanged += args =>
                changes.Add((args.Previous, args.Current));

            CardPlayResult result =
                fixture.Controller.TryPlayDefenseCard(fixture.Card);

            Assert.That(result.BlockGained, Is.EqualTo(5));
            Assert.That(fixture.Player.Block, Is.EqualTo(9));
            Assert.That(changes, Is.EqualTo(new[] { (4, 6), (6, 9) }));
        }

        [Test]
        public void TryPlayDefenseCard_LongerLifetime_ExtendsWholeExistingPool()
        {
            TestFixture fixture = CreateFixture(
                CreateDefenseCardWithEffects(
                    1,
                    CreateBlockEffect(5, lifetimeUnits: 2, cap: 12)));
            fixture.BlockRuntime.Grant(4, declaredLifetimeUnits: 1);
            fixture.BlockRuntime.AdvanceActionTime(
                1f,
                new StatusTimingConfig());

            CardPlayResult result =
                fixture.Controller.TryPlayDefenseCard(fixture.Card);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.BlockGained, Is.EqualTo(5));
            Assert.That(fixture.Player.Block, Is.EqualTo(9));
            Assert.That(fixture.BlockRuntime.RemainingUnits, Is.EqualTo(2));
            Assert.That(fixture.BlockRuntime.UnitProgressSeconds, Is.Zero);
        }

        [Test]
        public void TryPlayDefenseCard_AtCap_RefreshesWithoutGainingBlock()
        {
            TestFixture fixture = CreateFixture(
                CreateDefenseCardWithEffects(
                    1,
                    CreateBlockEffect(5, lifetimeUnits: 2, cap: 12)));
            fixture.BlockRuntime.Grant(
                12,
                declaredLifetimeUnits: 1,
                cap: 12);
            fixture.BlockRuntime.AdvanceActionTime(
                1f,
                new StatusTimingConfig());

            CardPlayResult result =
                fixture.Controller.TryPlayDefenseCard(fixture.Card);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.BlockGained, Is.Zero);
            Assert.That(fixture.Player.Block, Is.EqualTo(12));
            Assert.That(fixture.BlockRuntime.RemainingUnits, Is.EqualTo(2));
            Assert.That(fixture.BlockRuntime.UnitProgressSeconds, Is.Zero);
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(2));
            Assert.That(fixture.Deck.Hand, Is.Empty);
        }

        [Test]
        public void TryPlayDefenseCard_Success_RaisesEventsInExecutionOrder()
        {
            TestFixture fixture = CreateFixture(CreateDefenseCard(1, 2, 3));
            List<string> events = new List<string>();
            fixture.Deck.OnEnergyChanged += _ => events.Add("energy");
            fixture.Player.OnBlockChanged += _ => events.Add("block");
            fixture.Deck.OnCardsChanged += () => events.Add("cards");
            fixture.Controller.OnCardPlayed += _ => events.Add("played");

            fixture.Controller.TryPlayDefenseCard(fixture.Card);

            Assert.That(
                events,
                Is.EqualTo(new[] { "block", "block", "energy", "cards", "played" }));
        }

        [TestCase(CardPlayFailureReason.CardMissing)]
        [TestCase(CardPlayFailureReason.CardNotInHand)]
        [TestCase(CardPlayFailureReason.NotInCardMode)]
        [TestCase(CardPlayFailureReason.CardDuelInactive)]
        [TestCase(CardPlayFailureReason.PlayerDead)]
        [TestCase(CardPlayFailureReason.BattleEnded)]
        [TestCase(CardPlayFailureReason.InsufficientEnergy)]
        public void TryPlayDefenseCard_InvalidRequest_DoesNotChangeStateOrRaiseEvents(
            CardPlayFailureReason expectedReason)
        {
            TestFixture fixture = CreateFixture(CreateDefenseCard(1, 5));
            CardRuntime requestedCard = fixture.Card;
            ConfigureFailure(fixture, expectedReason, ref requestedCard);
            int energyBefore = fixture.Deck.CurrentEnergy;
            int blockBefore = fixture.Player.Block;
            int handBefore = fixture.Deck.Hand.Count;
            int discardBefore = fixture.Deck.DiscardPile.Count;
            int eventCount = 0;
            fixture.Deck.OnEnergyChanged += _ => eventCount++;
            fixture.Player.OnBlockChanged += _ => eventCount++;
            fixture.Deck.OnCardsChanged += () => eventCount++;
            fixture.Controller.OnCardPlayed += _ => eventCount++;

            CardPlayResult result =
                fixture.Controller.TryPlayDefenseCard(requestedCard);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.FailureReason, Is.EqualTo(expectedReason));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(energyBefore));
            Assert.That(fixture.Player.Block, Is.EqualTo(blockBefore));
            Assert.That(fixture.Deck.Hand.Count, Is.EqualTo(handBefore));
            Assert.That(fixture.Deck.DiscardPile.Count, Is.EqualTo(discardBefore));
            Assert.That(eventCount, Is.Zero);
        }

        [TestCase(CardType.Attack, CardTargetType.Self, CardEffectType.GainBlock,
            CardTargetRule.Self, 5, CardPlayFailureReason.UnsupportedCard)]
        [TestCase(CardType.Utility, CardTargetType.Self, CardEffectType.GainBlock,
            CardTargetRule.Self, 5, CardPlayFailureReason.UnsupportedCard)]
        [TestCase(CardType.Defense, CardTargetType.SingleEnemy, CardEffectType.GainBlock,
            CardTargetRule.Self, 5, CardPlayFailureReason.UnsupportedCard)]
        [TestCase(CardType.Defense, CardTargetType.Self, CardEffectType.Damage,
            CardTargetRule.Self, 5, CardPlayFailureReason.UnsupportedEffect)]
        [TestCase(CardType.Defense, CardTargetType.Self, CardEffectType.GainBlock,
            CardTargetRule.SelectedTarget, 5, CardPlayFailureReason.UnsupportedEffect)]
        [TestCase(CardType.Defense, CardTargetType.Self, CardEffectType.GainBlock,
            CardTargetRule.Self, 0, CardPlayFailureReason.UnsupportedEffect)]
        public void TryPlayDefenseCard_UnsupportedDefinition_FailsWithoutMutation(
            CardType cardType,
            CardTargetType targetType,
            CardEffectType effectType,
            CardTargetRule targetRule,
            int baseValue,
            CardPlayFailureReason expectedReason)
        {
            CardData data =
                CreateCard(cardType, targetType, effectType, targetRule, baseValue);
            TestFixture fixture = CreateFixture(data);

            CardPlayResult result =
                fixture.Controller.TryPlayDefenseCard(fixture.Card);

            Assert.That(result.FailureReason, Is.EqualTo(expectedReason));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(fixture.Player.Block, Is.Zero);
            Assert.That(fixture.Deck.Hand[0], Is.SameAs(fixture.Card));
            Assert.That(fixture.Deck.DiscardPile, Is.Empty);
        }

        [Test]
        public void TryPlayDefenseCard_DoesNotRequireSelectedEnemy()
        {
            TestFixture fixture = CreateFixture(CreateDefenseCard(1, 5));
            fixture.Context.SelectedCardTarget = null;

            CardPlayResult result =
                fixture.Controller.TryPlayDefenseCard(fixture.Card);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(fixture.Player.Block, Is.EqualTo(5));
        }

        [Test]
        public void ResolveBlockEffects_LaterUnsupportedEffect_DoesNotApplyPartialBlock()
        {
            CardData data = CreateDefenseCard(1, 2, 3);
            data.Effects[1].EffectType = CardEffectType.Damage;
            CardRuntime card = new CardRuntime(data);
            PlayerState player = new PlayerState();
            using var blockRuntime = new BlockRuntime(player, 1);
            CardEffectResolver resolver = new CardEffectResolver(
                new DamageResolver(),
                blockRuntime);
            int blockEvents = 0;
            player.OnBlockChanged += _ => blockEvents++;

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => resolver.ResolveBlockEffects(card, player));

            Assert.That(exception.Message, Does.Contain("index 1"));
            Assert.That(player.Block, Is.Zero);
            Assert.That(blockEvents, Is.Zero);
        }

        [Test]
        public void ResolveBlockEffects_BlockOverflow_DoesNotApplyPartialBlock()
        {
            CardData data = CreateDefenseCard(1, 1, 1);
            CardRuntime card = new CardRuntime(data);
            PlayerState player = new PlayerState();
            player.GainBlock(int.MaxValue - 1);
            using var blockRuntime = new BlockRuntime(player, 1);
            CardEffectResolver resolver = new CardEffectResolver(
                new DamageResolver(),
                blockRuntime);
            int blockEvents = 0;
            player.OnBlockChanged += _ => blockEvents++;

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => resolver.ResolveBlockEffects(card, player));

            Assert.That(exception.Message, Does.Contain("index 1"));
            Assert.That(player.Block, Is.EqualTo(int.MaxValue - 1));
            Assert.That(blockEvents, Is.Zero);
        }

        [Test]
        public void TryPlayDefenseCard_BlockOverflow_DoesNotChangeStateOrRaiseEvents()
        {
            TestFixture fixture = CreateFixture(CreateDefenseCard(1, 1, 1));
            fixture.Player.GainBlock(int.MaxValue - 1);
            int eventCount = 0;
            fixture.Deck.OnEnergyChanged += _ => eventCount++;
            fixture.Player.OnBlockChanged += _ => eventCount++;
            fixture.Deck.OnCardsChanged += () => eventCount++;
            fixture.Controller.OnCardPlayed += _ => eventCount++;

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => fixture.Controller.TryPlayDefenseCard(fixture.Card));

            Assert.That(exception.Message, Does.Contain("index 1"));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(fixture.Player.Block, Is.EqualTo(int.MaxValue - 1));
            Assert.That(fixture.Deck.Hand[0], Is.SameAs(fixture.Card));
            Assert.That(fixture.Deck.DiscardPile, Is.Empty);
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void DefenseCardAndActionDamage_UseSamePlayerState()
        {
            TestFixture fixture = CreateFixture(CreateDefenseCard(1, 5));
            fixture.Controller.TryPlayDefenseCard(fixture.Card);
            DamageRequest actionDamage = new DamageRequest("enemy", "player", 8);

            DamageResult result =
                fixture.DamageResolver.Resolve(in actionDamage, fixture.Player);

            Assert.That(result.BlockedDamage, Is.EqualTo(5));
            Assert.That(fixture.Player.Block, Is.Zero);
            Assert.That(fixture.Player.CurrentHealth, Is.EqualTo(97));
        }

        [Test]
        public void AttackCardResult_BlockGainedDefaultsToZero()
        {
            TestFixture fixture = CreateFixture(CreateAttackCard());
            fixture.Context.SelectedCardTarget = fixture.Enemy;

            CardPlayResult result =
                fixture.Controller.TryPlayAttackCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.BlockGained, Is.Zero);
        }

        private void ConfigureFailure(
            TestFixture fixture,
            CardPlayFailureReason reason,
            ref CardRuntime card)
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
                    fixture.Player.ApplyDamage(fixture.Player.CurrentHealth);
                    break;
                case CardPlayFailureReason.BattleEnded:
                    fixture.Context.CurrentBattleMode = BattleMode.BattleEnded;
                    break;
                case CardPlayFailureReason.InsufficientEnergy:
                    fixture.Deck.TrySpendEnergy(3);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(reason), reason, null);
            }
        }

        private TestFixture CreateFixture(CardData data)
        {
            DeckRuntime deck = new DeckRuntime(new[] { data });
            deck.Draw(1);
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            BattleContext context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true
            };
            DamageResolver damageResolver = new DamageResolver();
            BlockRuntime blockRuntime = new BlockRuntime(player, 1);
            _createdBlockRuntimes.Add(blockRuntime);
            CardBattleController controller = new CardBattleController(
                context,
                deck,
                new CardEffectResolver(damageResolver, blockRuntime));

            return new TestFixture(
                context,
                player,
                enemy,
                deck,
                deck.Hand[0],
                damageResolver,
                blockRuntime,
                controller);
        }

        private CardData CreateDefenseCard(int cost, params int[] blockValues)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            _createdAssets.Add(card);
            card.Id = $"defense-{_createdAssets.Count}";
            card.DisplayName = "Defense";
            card.Cost = cost;
            card.CardType = CardType.Defense;
            card.TargetType = CardTargetType.Self;
            card.Rarity = CardRarity.Common;
            card.Tags = new[] { "card", "defense" };
            card.Effects = new CardEffectData[blockValues.Length];

            for (int i = 0; i < blockValues.Length; i++)
            {
                CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
                _createdAssets.Add(effect);
                effect.EffectType = CardEffectType.GainBlock;
                effect.BaseValue = blockValues[i];
                effect.Duration = 0f;
                effect.StackCount = 1;
                effect.BlockLifetimeUnits = 1;
                effect.TargetRule = CardTargetRule.Self;
                card.Effects[i] = effect;
            }

            return card;
        }

        private CardData CreateDefenseCardWithEffects(
            int cost,
            params CardEffectData[] effects)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            _createdAssets.Add(card);
            card.Id = $"defense-{_createdAssets.Count}";
            card.DisplayName = "Defense";
            card.Cost = cost;
            card.CardType = CardType.Defense;
            card.TargetType = CardTargetType.Self;
            card.Rarity = CardRarity.Common;
            card.Tags = new[] { "card", "defense" };
            card.Effects = effects;
            return card;
        }

        private CardEffectData CreateBlockEffect(
            int amount,
            int lifetimeUnits,
            int cap = 0)
        {
            CardEffectData effect =
                ScriptableObject.CreateInstance<CardEffectData>();
            _createdAssets.Add(effect);
            effect.EffectType = CardEffectType.GainBlock;
            effect.BaseValue = amount;
            effect.BlockLifetimeUnits = lifetimeUnits;
            effect.BlockCap = cap;
            effect.StackCount = 1;
            effect.TargetRule = CardTargetRule.Self;
            return effect;
        }

        private CardData CreateAttackCard()
        {
            return CreateCard(
                CardType.Attack,
                CardTargetType.SingleEnemy,
                CardEffectType.Damage,
                CardTargetRule.SelectedTarget,
                5);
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
                PlayerState player,
                EnemyState enemy,
                DeckRuntime deck,
                CardRuntime card,
                DamageResolver damageResolver,
                BlockRuntime blockRuntime,
                CardBattleController controller)
            {
                Context = context;
                Player = player;
                Enemy = enemy;
                Deck = deck;
                Card = card;
                DamageResolver = damageResolver;
                BlockRuntime = blockRuntime;
                Controller = controller;
            }

            public BattleContext Context { get; }
            public PlayerState Player { get; }
            public EnemyState Enemy { get; }
            public DeckRuntime Deck { get; }
            public CardRuntime Card { get; }
            public DamageResolver DamageResolver { get; }
            public BlockRuntime BlockRuntime { get; }
            public CardBattleController Controller { get; }
        }
    }
}
