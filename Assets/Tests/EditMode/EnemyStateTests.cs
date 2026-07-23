using System;
using Game.Core.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class EnemyStateTests
    {
        [Test]
        public void Constructor_SetsIdAndHealth()
        {
            var enemy = new EnemyState("enemy-basic-1", 80);

            Assert.That(enemy.EnemyId, Is.EqualTo("enemy-basic-1"));
            Assert.That(enemy.MaxHealth, Is.EqualTo(80));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(80));
            Assert.That(enemy.Block, Is.EqualTo(0));
            Assert.That(enemy.IsDead, Is.False);
            Assert.That(enemy.CurrentActionId, Is.Null);
            Assert.That(enemy.RuntimeModifiers, Is.Empty);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Constructor_NullOrEmptyId_Throws(string enemyId)
        {
            Assert.Throws<ArgumentException>(() => new EnemyState(enemyId, 100));
        }

        [Test]
        public void ApplyDamage_ReducesSharedHealth()
        {
            var enemy = new EnemyState("e1", 100);
            enemy.GainBlock(10);

            (int blocked, int healthDamage) = enemy.ApplyDamage(30);

            Assert.That(blocked, Is.EqualTo(10));
            Assert.That(healthDamage, Is.EqualTo(20));
            Assert.That(enemy.Block, Is.EqualTo(0));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(80));
        }

        [Test]
        public void ApplyDamage_Zero_NoChangeNoEvent()
        {
            var enemy = new EnemyState("e1", 100);
            int healthEvents = 0;
            int blockEvents = 0;
            enemy.OnHealthChanged += _ => healthEvents++;
            enemy.OnBlockChanged += _ => blockEvents++;

            (int blocked, int healthDamage) = enemy.ApplyDamage(0);

            Assert.That(blocked, Is.Zero);
            Assert.That(healthDamage, Is.Zero);
            Assert.That(enemy.CurrentHealth, Is.EqualTo(100));
            Assert.That(healthEvents, Is.Zero);
            Assert.That(blockEvents, Is.Zero);
        }
    }
}
