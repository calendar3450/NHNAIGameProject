using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class EnemyCardActionResolverTests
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
        public void Resolve_MultiHitAttack_UsesSharedDamageAndStopsOnDeath()
        {
            PlayerState player = new PlayerState(8);
            player.GainBlock(3);
            EnemyState enemy = new EnemyState("enemy", 100);
            EnemyActionData action = CreateAction(IntentType.Attack, damage: 5, hits: 4);
            EnemyCardActionResolver resolver =
                new EnemyCardActionResolver(new DamageResolver());

            EnemyActionResult result = resolver.Resolve(action, enemy, player);

            Assert.That(result.DamageResults, Has.Count.EqualTo(3));
            Assert.That(result.DamageResults[0].BlockedDamage, Is.EqualTo(3));
            Assert.That(result.DamageResults[0].RemainingHealth, Is.EqualTo(6));
            Assert.That(result.DamageResults[2].IsKilled, Is.True);
            Assert.That(player.CurrentHealth, Is.Zero);
        }

        [Test]
        public void Resolve_Defend_AccumulatesOnSameEnemy()
        {
            EnemyState enemy = new EnemyState("enemy", 100);
            enemy.GainBlock(2);
            EnemyActionData action = CreateAction(IntentType.Defend, block: 5);
            EnemyCardActionResolver resolver =
                new EnemyCardActionResolver(new DamageResolver());

            EnemyActionResult result =
                resolver.Resolve(action, enemy, new PlayerState());

            Assert.That(result.BlockGained, Is.EqualTo(5));
            Assert.That(enemy.Block, Is.EqualTo(7));
            Assert.That(result.DamageResults, Is.Empty);
        }

        [Test]
        public void Resolve_SlowedAttacker_ReducesEachHitDamageByTwentyFivePercent()
        {
            PlayerState player = new PlayerState(100);
            EnemyState enemy = new EnemyState("enemy", 100);
            StatusEffects.ApplySlow(enemy, 2, "card.slow");
            EnemyActionData action = CreateAction(IntentType.Attack, damage: 8, hits: 2);
            EnemyCardActionResolver resolver =
                new EnemyCardActionResolver(new DamageResolver());

            EnemyActionResult result = resolver.Resolve(action, enemy, player);

            Assert.That(result.DamageResults, Has.Count.EqualTo(2));
            Assert.That(result.DamageResults[0].RequestedDamage, Is.EqualTo(8));
            Assert.That(result.DamageResults[0].FinalDamage, Is.EqualTo(6));
            Assert.That(result.DamageResults[1].RequestedDamage, Is.EqualTo(8));
            Assert.That(result.DamageResults[1].FinalDamage, Is.EqualTo(6));
            Assert.That(player.CurrentHealth, Is.EqualTo(88));
        }

        [Test]
        public void Resolve_SlowedOneDamageMultiHit_ProducesFiveOrderedZeroDamageAttempts()
        {
            PlayerState player = new PlayerState(100);
            EnemyState enemy = new EnemyState("enemy", 100);
            StatusEffects.ApplySlow(enemy, 1, "card.slow");
            EnemyActionData action = CreateAction(IntentType.Attack, damage: 1, hits: 5);
            var damageResolver = new DamageResolver();
            var attempts = new List<AttackResolvedEventArgs>();
            damageResolver.AttackResolved += attempts.Add;
            EnemyCardActionResolver resolver =
                new EnemyCardActionResolver(damageResolver);

            EnemyActionResult result = resolver.Resolve(action, enemy, player);

            Assert.That(result.DamageResults, Has.Count.EqualTo(5));
            Assert.That(attempts, Has.Count.EqualTo(5));
            for (int hitIndex = 0; hitIndex < 5; hitIndex++)
            {
                Assert.That(result.DamageResults[hitIndex].RequestedDamage, Is.EqualTo(1));
                Assert.That(result.DamageResults[hitIndex].FinalDamage, Is.Zero);
                Assert.That(attempts[hitIndex].Source, Is.SameAs(enemy));
                Assert.That(attempts[hitIndex].Target, Is.SameAs(player));
                Assert.That(attempts[hitIndex].HitIndex, Is.EqualTo(hitIndex));
            }

            Assert.That(player.CurrentHealth, Is.EqualTo(100));
        }

        [Test]
        public void Resolve_AttackWithSlowOnHit_AppliesSlowPerHit()
        {
            PlayerState player = new PlayerState(100);
            EnemyState enemy = new EnemyState("enemy", 100);
            EnemyActionData action = CreateAction(IntentType.Attack, damage: 2, hits: 3);
            action.SlowTurnsOnHit = 1;
            EnemyCardActionResolver resolver =
                new EnemyCardActionResolver(new DamageResolver());

            resolver.Resolve(action, enemy, player);

            // 액션 모드의 탄환 명중당 적용과 동일하게 타격마다 1턴씩 누적된다.
            Assert.That(StatusEffects.HasSlow(player), Is.True);
            Assert.That(player.StatusEffects, Has.Count.EqualTo(1));
            Assert.That(player.StatusEffects[0].StatusEffectId, Is.EqualTo(StatusEffects.SlowId));
            Assert.That(player.StatusEffects[0].RemainingUnits, Is.EqualTo(3));
        }

        [Test]
        public void Resolve_AttackWithoutSlowOnHit_DoesNotApplySlow()
        {
            PlayerState player = new PlayerState(100);
            EnemyState enemy = new EnemyState("enemy", 100);
            EnemyActionData action = CreateAction(IntentType.Attack, damage: 2, hits: 2);
            EnemyCardActionResolver resolver =
                new EnemyCardActionResolver(new DamageResolver());

            resolver.Resolve(action, enemy, player);

            Assert.That(StatusEffects.HasSlow(player), Is.False);
        }

        [TestCase(IntentType.ApplyStatus)]
        [TestCase((IntentType)999)]
        public void Validate_UnsupportedIntent_DoesNotMutate(IntentType intent)
        {
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            EnemyActionData action = CreateAction(intent);
            EnemyCardActionResolver resolver =
                new EnemyCardActionResolver(new DamageResolver());

            Assert.Catch<System.Exception>(() => resolver.Resolve(action, enemy, player));
            Assert.That(player.CurrentHealth, Is.EqualTo(100));
            Assert.That(enemy.Block, Is.Zero);
        }

        [Test]
        public void Resolve_InvalidInputs_AreRejectedBeforeMutation()
        {
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            EnemyActionData invalidDefense = CreateAction(IntentType.Defend, block: 0);
            EnemyCardActionResolver resolver =
                new EnemyCardActionResolver(new DamageResolver());

            Assert.Throws<System.InvalidOperationException>(
                () => resolver.Resolve(invalidDefense, enemy, player));
            Assert.Throws<System.ArgumentNullException>(
                () => resolver.Resolve(invalidDefense, null, player));
            Assert.Throws<System.ArgumentNullException>(
                () => resolver.Resolve(invalidDefense, enemy, null));
            Assert.That(player.CurrentHealth, Is.EqualTo(100));
            Assert.That(enemy.Block, Is.Zero);
        }

        private EnemyActionData CreateAction(
            IntentType intent, int damage = 0, int hits = 1, int block = 0)
        {
            EnemyActionData action = ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = "action";
            action.IntentType = intent;
            action.DamagePerHit = damage;
            action.HitCount = hits;
            action.BlockAmount = block;
            _assets.Add(action);
            return action;
        }
    }
}
