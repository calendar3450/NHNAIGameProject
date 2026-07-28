using System;
using System.Collections.Generic;
using Game.Core.Events;
using Game.Core.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class PlayerStateTests
    {
        [Test]
        public void Constructor_Default_Initializes100Health()
        {
            var player = new PlayerState();

            Assert.That(player.MaxHealth, Is.EqualTo(100));
            Assert.That(player.CurrentHealth, Is.EqualTo(100));
            Assert.That(player.Block, Is.EqualTo(0));
            Assert.That(player.IsDead, Is.False);
            Assert.That(player.StatusEffects, Is.Empty);
            Assert.That(player.TemporaryModifiers, Is.Empty);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void Constructor_NonPositiveMaxHealth_Throws(int maxHealth)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerState(maxHealth));
        }

        [Test]
        public void Constructor_CarriedHealth_StartsBelowMax()
        {
            var player = new PlayerState(currentHealth: 42);

            Assert.That(player.MaxHealth, Is.EqualTo(100));
            Assert.That(player.CurrentHealth, Is.EqualTo(42));
            Assert.That(player.IsDead, Is.False);
        }

        [TestCase(0, 1)]      // 0 이하로 시작할 수 없다 — 최소 1로 잘라낸다
        [TestCase(-5, 1)]
        [TestCase(150, 100)]  // 최대 체력을 넘길 수 없다
        public void Constructor_CarriedHealth_IsClamped(int carried, int expected)
        {
            var player = new PlayerState(currentHealth: carried);

            Assert.That(player.CurrentHealth, Is.EqualTo(expected));
        }

        [Test]
        public void Heal_AfterDamage_RestoresHealth()
        {
            var player = new PlayerState();
            player.ApplyDamage(30);

            player.Heal(20);

            Assert.That(player.CurrentHealth, Is.EqualTo(90));
        }

        [Test]
        public void Heal_OverMax_ClampsToMaxHealth()
        {
            var player = new PlayerState();
            player.ApplyDamage(30);

            player.Heal(50);

            Assert.That(player.CurrentHealth, Is.EqualTo(100));
        }

        [Test]
        public void Heal_AtFullHealth_DoesNotRaiseEvent()
        {
            var player = new PlayerState();
            int eventCount = 0;
            player.OnHealthChanged += _ => eventCount++;

            player.Heal(10);

            Assert.That(player.CurrentHealth, Is.EqualTo(100));
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void Heal_Negative_Throws()
        {
            var player = new PlayerState();

            Assert.Throws<ArgumentOutOfRangeException>(() => player.Heal(-5));
        }

        [Test]
        public void Heal_WhenDead_IsIgnored()
        {
            var player = new PlayerState();
            player.ApplyDamage(100);
            int eventCount = 0;
            player.OnHealthChanged += _ => eventCount++;

            player.Heal(50);

            Assert.That(player.CurrentHealth, Is.Zero);
            Assert.That(player.IsDead, Is.True);
            Assert.That(eventCount, Is.Zero);
        }

        [Test]
        public void GainBlock_Accumulates()
        {
            var player = new PlayerState();
            var changes = new List<BlockChangedEventArgs>();
            player.OnBlockChanged += args => changes.Add(args);

            player.GainBlock(5);
            player.GainBlock(7);

            Assert.That(player.Block, Is.EqualTo(12));
            Assert.That(changes, Has.Count.EqualTo(2));
            Assert.That(changes[0].Previous, Is.EqualTo(0));
            Assert.That(changes[0].Current, Is.EqualTo(5));
            Assert.That(changes[0].Reason, Is.EqualTo(BlockChangeReason.Gain));
            Assert.That(changes[1].Previous, Is.EqualTo(5));
            Assert.That(changes[1].Current, Is.EqualTo(12));
            Assert.That(changes[1].Reason, Is.EqualTo(BlockChangeReason.Gain));
        }

        [Test]
        public void ApplyDamage_BlockAbsorptionReportsDamageReason()
        {
            var player = new PlayerState();
            BlockChangedEventArgs? received = null;
            player.GainBlock(5);
            player.OnBlockChanged += args => received = args;

            player.ApplyDamage(3);

            Assert.That(received, Is.Not.Null);
            Assert.That(received.Value.Previous, Is.EqualTo(5));
            Assert.That(received.Value.Current, Is.EqualTo(2));
            Assert.That(
                received.Value.Reason,
                Is.EqualTo(BlockChangeReason.DamageAbsorbed));
        }

        [Test]
        public void GainBlock_Negative_Throws()
        {
            var player = new PlayerState();

            Assert.Throws<ArgumentOutOfRangeException>(() => player.GainBlock(-1));
        }

        [Test]
        public void Heal_RaisesHealthChanged_WithPreviousAndCurrent()
        {
            var player = new PlayerState();
            player.ApplyDamage(40);
            HealthChangedEventArgs? received = null;
            player.OnHealthChanged += args => received = args;

            player.Heal(15);

            Assert.That(received, Is.Not.Null);
            Assert.That(received.Value.Previous, Is.EqualTo(60));
            Assert.That(received.Value.Current, Is.EqualTo(75));
            Assert.That(received.Value.Max, Is.EqualTo(100));
            Assert.That(received.Value.Delta, Is.EqualTo(15));
        }
    }
}
