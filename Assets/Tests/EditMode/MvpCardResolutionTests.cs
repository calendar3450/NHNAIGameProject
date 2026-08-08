using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class MvpCardResolutionTests
    {
        private readonly List<UnityEngine.Object> createdAssets =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object asset in createdAssets)
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }

            createdAssets.Clear();
        }

        [TestCase(0, 3)]
        [TestCase(2, 5)]
        [TestCase(5, 8)]
        [TestCase(12, 15)]
        public void ShieldBash_UsesBlockSnapshotWithoutConsumingBlock(
            int block,
            int expectedDamage)
        {
            CardData card = CreateCard(
                "card.shield_bash",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                Effect(CardEffectType.DamageFromBlock, 3, CardTargetRule.SelectedTarget,
                    multiplier: 1f, finalDamageMultiplier: 1f));
            using Fixture fixture = CreateFixture(card);
            if (block > 0)
            {
                fixture.Player.GainBlock(block);
            }

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(
                result.DamageResults[0].HealthDamage,
                Is.EqualTo(expectedDamage));
            Assert.That(fixture.Player.Block, Is.EqualTo(block));
        }

        [TestCase(0f, 5)]
        [TestCase(1.5f, 7)]
        public void ResolveDamageEffects_AppliesLegacyAndExplicitFinalMultiplier(
            float finalDamageMultiplier,
            int expectedDamage)
        {
            CardEffectData damage = Effect(
                CardEffectType.Damage,
                5,
                CardTargetRule.SelectedTarget,
                finalDamageMultiplier: finalDamageMultiplier);
            CardData card = CreateCard(
                "card.direct-path",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                damage);
            var target = new EnemyState("enemy", 100);
            var resolver = new CardEffectResolver(new DamageResolver());

            IReadOnlyList<DamageResult> results = resolver.ResolveDamageEffects(
                new CardRuntime(card),
                target);

            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results[0].HealthDamage, Is.EqualTo(expectedDamage));
        }

        [Test]
        public void ResolveAttackEffects_AppliesFinalMultiplier()
        {
            CardEffectData damage = Effect(
                CardEffectType.Damage,
                5,
                CardTargetRule.SelectedTarget,
                finalDamageMultiplier: 1.5f);
            CardData card = CreateCard(
                "card.attack-path",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                damage);
            var target = new EnemyState("enemy", 100);
            var resolver = new CardEffectResolver(new DamageResolver());

            IReadOnlyList<DamageResult> results = resolver.ResolveAttackEffects(
                new CardRuntime(card),
                target);

            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results[0].HealthDamage, Is.EqualTo(7));
        }

        [Test]
        public void PreparedAttack_AppliesFinalMultiplierBeforeSlow()
        {
            CardData card = CreateCard(
                "card.slow-order",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                Effect(
                    CardEffectType.Damage,
                    3,
                    CardTargetRule.SelectedTarget,
                    finalDamageMultiplier: 1.5f));
            using Fixture fixture = CreateFixture(card);
            StatusEffects.ApplySlow(fixture.Player, 1, "test.slow");

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.DamageResults[0].HealthDamage, Is.EqualTo(3));
        }

        [TestCase(1, 2)]
        [TestCase(2, 4)]
        [TestCase(5, 10)]
        [TestCase(12, 24)]
        public void ShieldThrow_UsesBlockSnapshotThenConsumesAllBlock(
            int block,
            int expectedDamage)
        {
            CardData card = CreateCard(
                "card.shield_throw",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                Effect(CardEffectType.DamageFromBlock, 0, CardTargetRule.SelectedTarget,
                    multiplier: 2f, finalDamageMultiplier: 1f),
                Effect(CardEffectType.ConsumeBlock, 0, CardTargetRule.Self));
            using Fixture fixture = CreateFixture(card);
            fixture.Player.GainBlock(block);

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(
                result.DamageResults[0].HealthDamage,
                Is.EqualTo(expectedDamage));
            Assert.That(fixture.Player.Block, Is.Zero);
        }

        [Test]
        public void ShieldThrow_WithNoBlock_IsRejectedWithoutSettlement()
        {
            CardData card = CreateCard(
                "card.shield_throw",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                Effect(CardEffectType.DamageFromBlock, 0, CardTargetRule.SelectedTarget,
                    multiplier: 2f, finalDamageMultiplier: 1f),
                Effect(CardEffectType.ConsumeBlock, 0, CardTargetRule.Self));
            using Fixture fixture = CreateFixture(card);

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(fixture.Deck.Hand, Does.Contain(fixture.Card));
            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(100));
        }

        [Test]
        public void ShieldThrow_InvincibleTargetStillConsumesBlock()
        {
            CardData card = CreateCard(
                "card.shield_throw",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                Effect(CardEffectType.DamageFromBlock, 0, CardTargetRule.SelectedTarget,
                    multiplier: 2f, finalDamageMultiplier: 1f),
                Effect(CardEffectType.ConsumeBlock, 0, CardTargetRule.Self));
            using Fixture fixture = CreateFixture(card);
            fixture.Player.GainBlock(5);
            fixture.Enemy.IsInvincible = true;

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.DamageResults[0].HealthDamage, Is.Zero);
            Assert.That(fixture.Player.Block, Is.Zero);
        }

        [Test]
        public void BallisticPlateUpgrade_GainsBlockWithoutCapAndExtendsLifetime()
        {
            CardData card = CreateCard(
                "card.ballistic_plate_upgrade",
                CardType.Defense,
                CardTargetType.Self,
                Effect(CardEffectType.GainBlock, 5, CardTargetRule.Self),
                Effect(CardEffectType.ExtendBlockLifetime, 1, CardTargetRule.Self, limit: 2));
            using Fixture fixture = CreateFixture(card);
            fixture.Player.GainBlock(10);

            CardPlayResult result = fixture.Controller.TryPlayCard(fixture.Card);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(fixture.Player.Block, Is.EqualTo(15));
            Assert.That(fixture.BlockRuntime.RemainingUnits, Is.EqualTo(2));
        }

        [Test]
        public void BasicDefense_PreservesLongerExistingBlockLifetime()
        {
            CardData card = CreateCard(
                "card.basic_defense",
                CardType.Defense,
                CardTargetType.Self,
                Effect(CardEffectType.GainBlock, 5, CardTargetRule.Self));
            using Fixture fixture = CreateFixture(card);
            fixture.Player.GainBlock(1);
            fixture.BlockRuntime.ExtendLifetime(1, 2);

            CardPlayResult result = fixture.Controller.TryPlayCard(fixture.Card);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(fixture.Player.Block, Is.EqualTo(6));
            Assert.That(fixture.BlockRuntime.RemainingUnits, Is.EqualTo(2));
        }

        [TestCase(false, 0)]
        [TestCase(true, 1)]
        public void FuelInjection_DrawsOnlyWhenTargetStartedWithBurn(
            bool targetBurning,
            int expectedDraws)
        {
            CardData fuel = CreateCard(
                "card.fuel_injection",
                CardType.Debuff,
                CardTargetType.SingleEnemy,
                Effect(
                    CardEffectType.DrawIfStatusPresentAtStart,
                    1,
                    CardTargetRule.SelectedTarget,
                    statusId: StatusEffects.BurnId));
            CardData filler = CreateCard(
                "card.filler",
                CardType.Utility,
                CardTargetType.Self,
                Effect(CardEffectType.Draw, 1, CardTargetRule.Self));
            using Fixture fixture = CreateFixture(fuel, filler);
            if (targetBurning)
            {
                StatusEffects.ApplyBurn(fixture.Enemy, 1, "test");
            }

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.CardsDrawn, Is.EqualTo(expectedDraws));
            Assert.That(fixture.Deck.Hand.Count, Is.EqualTo(expectedDraws));
        }

        [Test]
        public void Ignite_DealsDirectDamageAndTriggersBurnWithoutConsumingStack()
        {
            CardData card = CreateCard(
                "card.ignite",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                Effect(CardEffectType.Damage, 2, CardTargetRule.SelectedTarget,
                    finalDamageMultiplier: 1.5f),
                Effect(
                    CardEffectType.TriggerStatus,
                    0,
                    CardTargetRule.SelectedTarget,
                    statusId: StatusEffects.BurnId));
            using Fixture fixture = CreateFixture(card);
            StatusEffects.ApplyBurn(fixture.Enemy, 3, "test");

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(88));
            Assert.That(StatusEffects.GetBurnStacks(fixture.Enemy), Is.EqualTo(3));
        }

        [Test]
        public void Incinerate_ConsumesBurnBeforeDamageEvenWhenTargetIsInvincible()
        {
            CardData card = CreateCard(
                "card.incinerate",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                Effect(
                    CardEffectType.ConsumeStatusForDamage,
                    0,
                    CardTargetRule.SelectedTarget,
                    multiplier: 7f,
                    finalDamageMultiplier: 1f,
                    statusId: StatusEffects.BurnId));
            using Fixture fixture = CreateFixture(card);
            StatusEffects.ApplyBurn(fixture.Enemy, 3, "test");
            fixture.Enemy.IsInvincible = true;

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.DamageResults[0].HealthDamage, Is.Zero);
            Assert.That(StatusEffects.HasBurn(fixture.Enemy), Is.False);
        }

        [TestCase(1, 7)]
        [TestCase(2, 14)]
        [TestCase(3, 21)]
        [TestCase(4, 28)]
        [TestCase(5, 35)]
        public void Incinerate_DealsApprovedDamageAndConsumesBurn(
            int burnStacks,
            int expectedDamage)
        {
            CardData card = CreateCard(
                "card.incinerate",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                Effect(
                    CardEffectType.ConsumeStatusForDamage,
                    0,
                    CardTargetRule.SelectedTarget,
                    multiplier: 7f,
                    finalDamageMultiplier: 1f,
                    statusId: StatusEffects.BurnId));
            using Fixture fixture = CreateFixture(card);
            StatusEffects.ApplyBurn(fixture.Enemy, burnStacks, "test");

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(
                result.DamageResults[0].HealthDamage,
                Is.EqualTo(expectedDamage));
            Assert.That(StatusEffects.HasBurn(fixture.Enemy), Is.False);
        }

        [Test]
        public void Incinerate_AppliesFinalMultiplierBeforeSlow()
        {
            CardData card = CreateCard(
                "card.incinerate",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                Effect(
                    CardEffectType.ConsumeStatusForDamage,
                    0,
                    CardTargetRule.SelectedTarget,
                    multiplier: 7f,
                    finalDamageMultiplier: 1f,
                    statusId: StatusEffects.BurnId));
            using Fixture fixture = CreateFixture(card);
            StatusEffects.ApplyBurn(fixture.Enemy, 5, "test");
            StatusEffects.ApplySlow(fixture.Player, 1, "test.slow");

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.DamageResults[0].HealthDamage, Is.EqualTo(26));
            Assert.That(StatusEffects.HasBurn(fixture.Enemy), Is.False);
        }

        [Test]
        public void FinalDamageOverflowInLateEffectRejectsWithoutMutation()
        {
            CardData card = CreateCard(
                "card.invalid-overflow",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                Effect(CardEffectType.GainBlock, 5, CardTargetRule.Self),
                Effect(
                    CardEffectType.Damage,
                    int.MaxValue,
                    CardTargetRule.SelectedTarget,
                    finalDamageMultiplier: 2f));
            using Fixture fixture = CreateFixture(card);

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(fixture.Player.Block, Is.Zero);
            Assert.That(fixture.Enemy.CurrentHealth, Is.EqualTo(100));
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(fixture.Deck.Hand, Does.Contain(fixture.Card));
        }

        [Test]
        public void Incinerate_WithoutBurn_IsRejectedWithoutSettlement()
        {
            CardData card = CreateCard(
                "card.incinerate",
                CardType.Attack,
                CardTargetType.SingleEnemy,
                Effect(
                    CardEffectType.ConsumeStatusForDamage,
                    0,
                    CardTargetRule.SelectedTarget,
                    multiplier: 7f,
                    finalDamageMultiplier: 1f,
                    statusId: StatusEffects.BurnId));
            using Fixture fixture = CreateFixture(card);

            CardPlayResult result =
                fixture.Controller.TryPlayCard(fixture.Card, fixture.Enemy);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(fixture.Deck.CurrentEnergy, Is.EqualTo(3));
            Assert.That(fixture.Deck.Hand, Does.Contain(fixture.Card));
        }

        private Fixture CreateFixture(CardData card, CardData filler = null)
        {
            CardData[] cards = filler == null
                ? new[] { card }
                : new[] { filler, card };
            DeckRuntime deck = new DeckRuntime(cards);
            deck.Draw(1);
            PlayerState player = new PlayerState(100);
            EnemyState enemy = new EnemyState("enemy", 100);
            BattleContext context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                SelectedCardTarget = enemy,
                IsCardDuelActive = true
            };
            BlockRuntime blockRuntime = new BlockRuntime(player, 1);
            DamageResolver damageResolver = new DamageResolver();
            CardEffectResolver effectResolver =
                new CardEffectResolver(damageResolver, blockRuntime);
            CardBattleController controller =
                new CardBattleController(context, deck, effectResolver);
            return new Fixture(
                player,
                enemy,
                deck,
                deck.Hand[0],
                blockRuntime,
                controller);
        }

        private CardData CreateCard(
            string id,
            CardType type,
            CardTargetType targetType,
            params CardEffectData[] effects)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            createdAssets.Add(card);
            card.Id = id;
            card.DisplayName = id;
            card.Cost = 1;
            card.CardType = type;
            card.TargetType = targetType;
            card.Effects = effects;
            card.Rarity = CardRarity.Common;
            card.Tags = Array.Empty<string>();
            return card;
        }

        private CardEffectData Effect(
            CardEffectType type,
            int baseValue,
            CardTargetRule targetRule,
            float multiplier = 0f,
            int limit = 0,
            string statusId = null,
            float finalDamageMultiplier = 1f)
        {
            CardEffectData effect =
                ScriptableObject.CreateInstance<CardEffectData>();
            createdAssets.Add(effect);
            effect.EffectType = type;
            effect.BaseValue = baseValue;
            effect.StackCount = 1;
            effect.Multiplier = multiplier;
            effect.FinalDamageMultiplier = finalDamageMultiplier;
            effect.Limit = limit;
            effect.StatusEffectId = statusId;
            effect.TargetRule = targetRule;
            return effect;
        }

        private sealed class Fixture : IDisposable
        {
            public Fixture(
                PlayerState player,
                EnemyState enemy,
                DeckRuntime deck,
                CardRuntime card,
                BlockRuntime blockRuntime,
                CardBattleController controller)
            {
                Player = player;
                Enemy = enemy;
                Deck = deck;
                Card = card;
                BlockRuntime = blockRuntime;
                Controller = controller;
            }

            public PlayerState Player { get; }
            public EnemyState Enemy { get; }
            public DeckRuntime Deck { get; }
            public CardRuntime Card { get; }
            public BlockRuntime BlockRuntime { get; }
            public CardBattleController Controller { get; }

            public void Dispose()
            {
                BlockRuntime.Dispose();
            }
        }
    }
}
