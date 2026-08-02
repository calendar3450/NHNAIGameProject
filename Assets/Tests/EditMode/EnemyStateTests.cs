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
            Assert.That(
                enemy.DefinitionId,
                Is.EqualTo("enemy-basic-1"),
                "기존 생성자는 정의 ID를 런타임 ID와 동일하게 유지해야 한다.");
            Assert.That(enemy.MaxHealth, Is.EqualTo(80));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(80));
            Assert.That(enemy.Block, Is.EqualTo(0));
            Assert.That(enemy.IsDead, Is.False);
            Assert.That(enemy.CurrentActionId, Is.Null);
            Assert.That(enemy.CardPatternCursor, Is.Zero);
            Assert.That(enemy.CurrentCardActionId, Is.Null);
            Assert.That(enemy.RuntimeModifiers, Is.Empty);
        }

        [Test]
        public void Constructor_WithDefinitionId_PreservesRuntimeAndContentIdentity()
        {
            var enemy = new EnemyState(
                "Room2:enemy-normal-1#0",
                "enemy-normal-1",
                80);

            Assert.That(enemy.EnemyId, Is.EqualTo("Room2:enemy-normal-1#0"));
            Assert.That(enemy.DefinitionId, Is.EqualTo("enemy-normal-1"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Constructor_NullOrEmptyId_Throws(string enemyId)
        {
            Assert.Throws<ArgumentException>(() => new EnemyState(enemyId, 100));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Constructor_NullOrEmptyDefinitionId_Throws(string definitionId)
        {
            Assert.Throws<ArgumentException>(
                () => new EnemyState("Room2:enemy-normal-1#0", definitionId, 100));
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
