using System;
using System.Collections.Generic;
using Game.Core.Runtime;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class DamageResolverTests
    {
        private static DamageRequest Request(int baseDamage, int hitIndex = 0)
        {
            return new DamageRequest("test-source", "test-target", baseDamage, hitIndex: hitIndex);
        }

        // M1 완료 조건: 적 체력 100 → 테스트 피해 40 → 적 체력 60 (DEVELOPMENT_PLAN M1)
        [Test]
        public void Resolve_Enemy100_Damage40_LeavesHealth60()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 100);

            DamageResult result = resolver.Resolve(Request(40), enemy);

            Assert.That(enemy.CurrentHealth, Is.EqualTo(60));
            Assert.That(result.RequestedDamage, Is.EqualTo(40));
            Assert.That(result.FinalDamage, Is.EqualTo(40));
            Assert.That(result.BlockedDamage, Is.Zero);
            Assert.That(result.HealthDamage, Is.EqualTo(40));
            Assert.That(result.RemainingHealth, Is.EqualTo(60));
            Assert.That(result.IsKilled, Is.False);
        }

        // 카드·액션·플레이어·적 모두 동일 경로 사용 (TECH 14.2)
        [Test]
        public void Resolve_PlayerTarget_UsesSamePath()
        {
            var resolver = new DamageResolver();
            var player = new PlayerState();

            DamageResult result = resolver.Resolve(Request(40), player);

            Assert.That(player.CurrentHealth, Is.EqualTo(60));
            Assert.That(result.FinalDamage, Is.EqualTo(40));
            Assert.That(result.IsKilled, Is.False);
        }

        [Test]
        public void Resolve_DamageBelowMinimum_RaisedToThree()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 100);

            DamageResult result = resolver.Resolve(Request(1), enemy);

            Assert.That(result.FinalDamage, Is.EqualTo(DamageResolver.MinimumDamage));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(97));
        }

        [Test]
        public void Resolve_AttackerMultiplier_AppliesAfterMinimumBaseDamage()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 100);
            var request = new DamageRequest(
                "test-source",
                "test-target",
                1,
                attackerDamageMultiplier: 0.75f);

            DamageResult result = resolver.Resolve(request, enemy);

            Assert.That(result.RequestedDamage, Is.EqualTo(1));
            Assert.That(result.FinalDamage, Is.EqualTo(2));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(98));
        }

        [TestCase(int.MaxValue, 1f, int.MaxValue)]
        [TestCase(int.MaxValue, 0.75f, 1610612735)]
        public void CalculateDamageAfterAttackerMultiplier_LargeValuesUseDoublePrecision(
            int baseDamage,
            float multiplier,
            int expected)
        {
            int result = DamageResolver.CalculateDamageAfterAttackerMultiplier(
                baseDamage,
                multiplier);

            Assert.That(result, Is.EqualTo(expected));
        }

        // 확정 규칙: 최소 피해 3은 방어도 차감 전에 적용 → 방어도가 전부 흡수하면 체력 무피해
        [Test]
        public void Resolve_MinimumDamage_AppliedBeforeBlock()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 100);
            enemy.GainBlock(5);

            DamageResult result = resolver.Resolve(Request(1), enemy);

            Assert.That(result.FinalDamage, Is.EqualTo(3));
            Assert.That(result.BlockedDamage, Is.EqualTo(3));
            Assert.That(result.HealthDamage, Is.Zero);
            Assert.That(enemy.CurrentHealth, Is.EqualTo(100));
            Assert.That(enemy.Block, Is.EqualTo(2));
        }

        [Test]
        public void Resolve_BlockPartiallyAbsorbs()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 100);
            enemy.GainBlock(10);

            DamageResult result = resolver.Resolve(Request(40), enemy);

            Assert.That(result.BlockedDamage, Is.EqualTo(10));
            Assert.That(result.HealthDamage, Is.EqualTo(30));
            Assert.That(enemy.Block, Is.Zero);
            Assert.That(enemy.CurrentHealth, Is.EqualTo(70));
        }

        [Test]
        public void Resolve_BlockFullyAbsorbs_NoHealthLoss()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 100);
            enemy.GainBlock(50);
            int healthEvents = 0;
            enemy.OnHealthChanged += _ => healthEvents++;

            DamageResult result = resolver.Resolve(Request(40), enemy);

            Assert.That(result.BlockedDamage, Is.EqualTo(40));
            Assert.That(result.HealthDamage, Is.Zero);
            Assert.That(enemy.Block, Is.EqualTo(10));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(100));
            Assert.That(healthEvents, Is.Zero);
        }

        // 방어도 0 미만 금지 (COMBAT_RULES 12.2)
        [Test]
        public void Resolve_BlockNeverNegative()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 100);
            enemy.GainBlock(5);

            resolver.Resolve(Request(40), enemy);

            Assert.That(enemy.Block, Is.Zero);
        }

        // M1 완료 조건: 체력 0 미만 방지
        [Test]
        public void Resolve_OverkillDamage_HealthClampedToZero()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 30);

            DamageResult result = resolver.Resolve(Request(100), enemy);

            Assert.That(enemy.CurrentHealth, Is.Zero);
            Assert.That(result.RemainingHealth, Is.Zero);
            Assert.That(result.IsKilled, Is.True);
        }

        [Test]
        public void Resolve_ExactLethal_Kills()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 40);

            DamageResult result = resolver.Resolve(Request(40), enemy);

            Assert.That(enemy.IsDead, Is.True);
            Assert.That(result.IsKilled, Is.True);
        }

        // 사망 판정 단일 경로: OnDied는 정확히 1회 (TECH 14.2)
        [Test]
        public void Resolve_OnDied_RaisedExactlyOnce()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 30);
            int diedCount = 0;
            enemy.OnDied += () => diedCount++;

            resolver.Resolve(Request(100), enemy);
            resolver.Resolve(Request(100), enemy);

            Assert.That(diedCount, Is.EqualTo(1));
        }

        // 처치된 적 중복 처리 금지 (COMBAT_RULES 3)
        [Test]
        public void Resolve_DeadTarget_ReturnsZeroDamage_NoEvents()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 30);
            resolver.Resolve(Request(100), enemy);
            int healthEvents = 0;
            int blockEvents = 0;
            enemy.OnHealthChanged += _ => healthEvents++;
            enemy.OnBlockChanged += _ => blockEvents++;

            DamageResult result = resolver.Resolve(Request(50), enemy);

            Assert.That(result.FinalDamage, Is.Zero);
            Assert.That(result.BlockedDamage, Is.Zero);
            Assert.That(result.RemainingHealth, Is.Zero);
            Assert.That(result.IsKilled, Is.True);
            Assert.That(healthEvents, Is.Zero);
            Assert.That(blockEvents, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void DamageRequest_NonPositiveBaseDamage_Throws(int baseDamage)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new DamageRequest("s", "t", baseDamage));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.PositiveInfinity)]
        public void DamageRequest_InvalidAttackerMultiplier_Throws(float multiplier)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new DamageRequest(
                    "s",
                    "t",
                    3,
                    attackerDamageMultiplier: multiplier));
        }

        [Test]
        public void Resolve_NullTarget_Throws()
        {
            var resolver = new DamageResolver();

            Assert.Throws<ArgumentNullException>(() => resolver.Resolve(Request(10), null));
        }

        // 이벤트 발행 순서 계약: OnBlockChanged → OnHealthChanged → OnDied
        [Test]
        public void Resolve_EventOrder_BlockThenHealthThenDied()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 20);
            enemy.GainBlock(5);
            var order = new List<string>();
            enemy.OnBlockChanged += _ => order.Add("block");
            enemy.OnHealthChanged += _ => order.Add("health");
            enemy.OnDied += () => order.Add("died");

            resolver.Resolve(Request(30), enemy);

            Assert.That(order, Is.EqualTo(new[] { "block", "health", "died" }));
        }

        [Test]
        public void Resolve_Result_FieldsConsistent()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 100);
            enemy.GainBlock(15);

            DamageResult result = resolver.Resolve(Request(40), enemy);

            Assert.That(result.RequestedDamage, Is.EqualTo(40));
            Assert.That(result.FinalDamage, Is.EqualTo(40));
            Assert.That(result.BlockedDamage, Is.EqualTo(15));
            Assert.That(result.HealthDamage, Is.EqualTo(25));
            Assert.That(result.RemainingHealth, Is.EqualTo(enemy.CurrentHealth));
            Assert.That(result.RemainingHealth, Is.EqualTo(75));
            Assert.That(result.IsKilled, Is.EqualTo(enemy.IsDead));
        }
    }
}
