using Game.Core.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class DamageResolverInvincibilityTests
    {
        private static DamageRequest Request(int baseDamage) =>
            new DamageRequest("test-source", "test-target", baseDamage);

        [Test]
        public void Resolve_InvincibleTarget_TakesZeroDamage_NoStateMutationEvents()
        {
            var resolver = new DamageResolver();
            var source = new EnemyState("attacker", 100);
            var player = new PlayerState();
            player.GainBlock(10);
            player.IsInvincible = true;
            int healthEvents = 0;
            int blockEvents = 0;
            AttackResolvedEventArgs attackEvent = null;
            player.OnHealthChanged += _ => healthEvents++;
            player.OnBlockChanged += _ => blockEvents++;
            resolver.AttackResolved += args => attackEvent = args;

            DamageResult result = resolver.Resolve(Request(40), player, source);

            Assert.That(result.FinalDamage, Is.Zero);
            Assert.That(result.BlockedDamage, Is.Zero);
            Assert.That(result.IsKilled, Is.False);
            Assert.That(result.RemainingHealth, Is.EqualTo(100));
            Assert.That(player.CurrentHealth, Is.EqualTo(100));
            Assert.That(player.Block, Is.EqualTo(10), "무적 피격은 방어도를 소모하지 않아야 한다");
            Assert.That(healthEvents, Is.Zero);
            Assert.That(blockEvents, Is.Zero);
            Assert.That(attackEvent, Is.Not.Null);
            Assert.That(attackEvent.Source, Is.SameAs(source));
            Assert.That(attackEvent.Target, Is.SameAs(player));
            Assert.That(attackEvent.Result.FinalDamage, Is.Zero);
        }

        [Test]
        public void Resolve_AfterInvincibilityEnds_TakesNormalDamage()
        {
            var resolver = new DamageResolver();
            var player = new PlayerState();
            player.IsInvincible = true;
            resolver.Resolve(Request(40), player);

            player.IsInvincible = false;
            DamageResult result = resolver.Resolve(Request(40), player);

            Assert.That(result.FinalDamage, Is.EqualTo(40));
            Assert.That(player.CurrentHealth, Is.EqualTo(60));
        }

        [Test]
        public void Resolve_DeadTarget_TakesPriorityOverInvincibility()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 30);
            resolver.Resolve(Request(100), enemy);
            enemy.IsInvincible = true;

            DamageResult result = resolver.Resolve(Request(10), enemy);

            Assert.That(result.IsKilled, Is.True, "사망 처리가 무적보다 우선한다");
            Assert.That(result.FinalDamage, Is.Zero);
        }

        [Test]
        public void Resolve_Invincible_DamageOneStillResolvesToZero()
        {
            var resolver = new DamageResolver();
            var player = new PlayerState();
            player.IsInvincible = true;

            DamageResult result = resolver.Resolve(Request(1), player);

            Assert.That(result.FinalDamage, Is.Zero);
        }
    }
}
