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
