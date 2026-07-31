using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class FlameShieldReactionTests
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

        [TestCase(10, false, 4, 0, 96, 1)]
        [TestCase(100, true, 3, 0, 96, 1)]
        [TestCase(10, false, 4, 3, 90, 4)]
        public void ArmedReaction_AppliesBurnOnFirstHitThenTicksAtSameActionEnd(
            int damagePerHit,
            bool expectedPlayerDeath,
            int expectedStepCount,
            int initialBurnStacks,
            int expectedEnemyHealth,
            int expectedBurnStacks)
        {
            CardData flameShield = CreateFlameShield();
            var cards = new List<CardData> { flameShield };
            for (int index = 0; index < 4; index++)
            {
                cards.Add(CreateFiller(index));
            }

            var deck = new DeckRuntime(cards, new FixedRandom());
            var player = new PlayerState(100);
            var enemy = new EnemyState("enemy", 100);
            var context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = enemy
            };
            var damageResolver = new DamageResolver();
            if (initialBurnStacks > 0)
            {
                StatusEffects.ApplyBurn(enemy, initialBurnStacks, "test");
            }

            using var blockRuntime = new BlockRuntime(player, 1);
            using var reactionRuntime =
                new CardAttackReactionRuntime(damageResolver);
            var battleController = new CardBattleController(
                context,
                deck,
                new CardEffectResolver(
                    damageResolver,
                    blockRuntime,
                    reactionRuntime));
            EnemyActionData action = CreateAttackAction(damagePerHit, 2);
            using var turnController = new CardTurnController(
                context,
                deck,
                action,
                new EnemyCardActionResolver(damageResolver),
                blockRuntime,
                damageResolver,
                reactionRuntime);
            turnController.StartTurn();
            CardRuntime runtimeCard = FindCard(deck, flameShield.Id);

            CardPlayResult playResult =
                battleController.TryPlayCard(runtimeCard);
            turnController.RequestEndTurn();
            CardTurnResult turnResult = turnController.ResolveEnemyAction();

            Assert.That(playResult.Succeeded, Is.True);
            Assert.That(turnResult.Succeeded, Is.True);
            Assert.That(player.IsDead, Is.EqualTo(expectedPlayerDeath));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(expectedEnemyHealth));
            Assert.That(
                StatusEffects.GetBurnStacks(enemy),
                Is.EqualTo(expectedBurnStacks));
            Assert.That(reactionRuntime.IsArmed, Is.False);
            Assert.That(
                turnResult.EnemyActionResult.ResolutionSteps,
                Has.Count.EqualTo(expectedStepCount));
            Assert.That(
                turnResult.EnemyActionResult.ResolutionSteps[0].StepType,
                Is.EqualTo(CardResolutionStepType.EnemyHit));
            Assert.That(
                turnResult.EnemyActionResult.ResolutionSteps[1].StepType,
                Is.EqualTo(CardResolutionStepType.AttackReaction));
            Assert.That(
                turnResult.EnemyActionResult.ResolutionSteps[expectedStepCount - 1].StepType,
                Is.EqualTo(CardResolutionStepType.ActionEndStatus));
            if (!expectedPlayerDeath)
            {
                Assert.That(
                    turnResult.EnemyActionResult.ResolutionSteps[2].StepType,
                    Is.EqualTo(CardResolutionStepType.EnemyHit));
            }
        }

        [TestCase("invincible")]
        [TestCase("block")]
        [TestCase("floored-zero")]
        public void ArmedReaction_TriggersOnValidPreventedAttack(string prevention)
        {
            var player = new PlayerState(100);
            var enemy = new EnemyState("enemy", 100);
            var damageResolver = new DamageResolver();
            using var reactionRuntime =
                new CardAttackReactionRuntime(damageResolver);
            reactionRuntime.ArmBurn(2);
            reactionRuntime.BeginEnemyAction(player, enemy);
            if (prevention == "invincible")
            {
                player.IsInvincible = true;
            }
            else if (prevention == "block")
            {
                player.GainBlock(100);
            }

            float multiplier = prevention == "floored-zero" ? 0.1f : 1f;
            var request = new DamageRequest(
                "enemy-attack",
                "player",
                1,
                attackerDamageMultiplier: multiplier);

            damageResolver.Resolve(in request, player, enemy);
            reactionRuntime.EndEnemyAction();

            Assert.That(StatusEffects.GetBurnStacks(enemy), Is.EqualTo(2));
            Assert.That(reactionRuntime.TriggeredInCurrentAction, Is.True);
        }

        private CardData CreateFlameShield()
        {
            CardEffectData effect =
                ScriptableObject.CreateInstance<CardEffectData>();
            createdAssets.Add(effect);
            effect.EffectType = CardEffectType.ArmAttackReaction;
            effect.StatusEffectId = StatusEffects.BurnId;
            effect.StackCount = 2;
            effect.TargetRule = CardTargetRule.Self;

            CardData card = CreateCard("card.flame_shield", effect);
            card.CardType = CardType.Defense;
            card.TargetType = CardTargetType.Self;
            return card;
        }

        private CardData CreateFiller(int index)
        {
            CardEffectData effect =
                ScriptableObject.CreateInstance<CardEffectData>();
            createdAssets.Add(effect);
            effect.EffectType = CardEffectType.Damage;
            effect.BaseValue = 1;
            effect.TargetRule = CardTargetRule.SelectedTarget;

            CardData card = CreateCard($"filler-{index}", effect);
            card.CardType = CardType.Attack;
            card.TargetType = CardTargetType.SingleEnemy;
            return card;
        }

        private CardData CreateCard(string id, CardEffectData effect)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            createdAssets.Add(card);
            card.Id = id;
            card.DisplayName = id;
            card.Cost = 1;
            card.Effects = new[] { effect };
            card.Rarity = CardRarity.Common;
            card.Tags = new[] { "card" };
            return card;
        }

        private EnemyActionData CreateAttackAction(int damage, int hits)
        {
            EnemyActionData action =
                ScriptableObject.CreateInstance<EnemyActionData>();
            createdAssets.Add(action);
            action.Id = "enemy-attack";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = damage;
            action.HitCount = hits;
            return action;
        }

        private static CardRuntime FindCard(DeckRuntime deck, string id)
        {
            foreach (CardRuntime card in deck.Hand)
            {
                if (card.Data.Id == id)
                {
                    return card;
                }
            }

            Assert.Fail($"Card {id} was not found in the opening hand.");
            return null;
        }

        private sealed class FixedRandom : IRandomProvider
        {
            public int Range(int minInclusive, int maxExclusive) => minInclusive;
            public float Value => 0f;
        }
    }
}
