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
        public void Resolve_DamageOne_RemainsOne()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 100);

            DamageResult result = resolver.Resolve(Request(1), enemy);

            Assert.That(result.FinalDamage, Is.EqualTo(1));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(99));
        }

        [Test]
        public void Resolve_AttackerMultiplier_FloorsResultToZero()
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
            Assert.That(result.FinalDamage, Is.Zero);
            Assert.That(result.HealthDamage, Is.Zero);
            Assert.That(enemy.CurrentHealth, Is.EqualTo(100));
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

        [Test]
        public void Resolve_DamageOne_BlockAbsorbsOne()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 100);
            enemy.GainBlock(5);

            DamageResult result = resolver.Resolve(Request(1), enemy);

            Assert.That(result.FinalDamage, Is.EqualTo(1));
            Assert.That(result.BlockedDamage, Is.EqualTo(1));
            Assert.That(result.HealthDamage, Is.Zero);
            Assert.That(enemy.CurrentHealth, Is.EqualTo(100));
            Assert.That(enemy.Block, Is.EqualTo(4));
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
            var source = new PlayerState();
            enemy.GainBlock(50);
            int healthEvents = 0;
            AttackResolvedEventArgs attackEvent = null;
            enemy.OnHealthChanged += _ => healthEvents++;
            resolver.AttackResolved += args => attackEvent = args;

            DamageResult result = resolver.Resolve(Request(40), enemy, source);

            Assert.That(result.BlockedDamage, Is.EqualTo(40));
            Assert.That(result.HealthDamage, Is.Zero);
            Assert.That(enemy.Block, Is.EqualTo(10));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(100));
            Assert.That(healthEvents, Is.Zero);
            Assert.That(attackEvent, Is.Not.Null);
            Assert.That(attackEvent.Source, Is.SameAs(source));
            Assert.That(attackEvent.Target, Is.SameAs(enemy));
            Assert.That(attackEvent.Result.HealthDamage, Is.Zero);
        }

        [Test]
        public void Resolve_IgnoreBlock_PreservesBlockAndDamagesHealth()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 100);
            enemy.GainBlock(50);
            var request = new DamageRequest(
                "source",
                "e1",
                40,
                blockPolicy: DamageBlockPolicy.IgnoreBlock);

            DamageResult result = resolver.Resolve(request, enemy);

            Assert.That(result.FinalDamage, Is.EqualTo(40));
            Assert.That(result.BlockedDamage, Is.Zero);
            Assert.That(result.HealthDamage, Is.EqualTo(40));
            Assert.That(enemy.Block, Is.EqualTo(50));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(60));
        }

        [Test]
        public void DamageRequest_OmittedCauseAndPolicy_UsesCompatibleDefaults()
        {
            DamageRequest request = Request(3);

            Assert.That(request.Cause, Is.EqualTo(DamageCause.Attack));
            Assert.That(request.BlockPolicy, Is.EqualTo(DamageBlockPolicy.RespectBlock));
        }

        [Test]
        public void Resolve_FiveZeroDamageHits_PublishesFiveOrderedAttackEvents()
        {
            var resolver = new DamageResolver();
            var source = new EnemyState("attacker", 100);
            var target = new PlayerState();
            var events = new List<AttackResolvedEventArgs>();
            resolver.AttackResolved += events.Add;

            for (int hitIndex = 0; hitIndex < 5; hitIndex++)
            {
                var request = new DamageRequest(
                    "attacker",
                    "player",
                    1,
                    hitIndex: hitIndex,
                    attackerDamageMultiplier: 0.75f);

                DamageResult result = resolver.Resolve(request, target, source);
                Assert.That(result.FinalDamage, Is.Zero);
            }

            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth));
            Assert.That(events, Has.Count.EqualTo(5));
            for (int hitIndex = 0; hitIndex < events.Count; hitIndex++)
            {
                Assert.That(events[hitIndex].Source, Is.SameAs(source));
                Assert.That(events[hitIndex].Target, Is.SameAs(target));
                Assert.That(events[hitIndex].HitIndex, Is.EqualTo(hitIndex));
                Assert.That(events[hitIndex].Request.HitIndex, Is.EqualTo(hitIndex));
                Assert.That(events[hitIndex].Result.FinalDamage, Is.Zero);
            }
        }

        [TestCase(DamageCause.Status)]
        [TestCase(DamageCause.Environment)]
        public void Resolve_NonAttackCause_DoesNotPublishAttackEvent(DamageCause cause)
        {
            var resolver = new DamageResolver();
            var target = new EnemyState("e1", 100);
            int attackEvents = 0;
            resolver.AttackResolved += _ => attackEvents++;
            var request = new DamageRequest("source", "e1", 5, cause: cause);

            DamageResult result = resolver.Resolve(request, target);

            Assert.That(result.HealthDamage, Is.EqualTo(5));
            Assert.That(attackEvents, Is.Zero);
        }

        [Test]
        public void Resolve_LethalStatusDamage_FinalizesDeathWithoutAttackEvent()
        {
            var resolver = new DamageResolver();
            var target = new EnemyState("e1", 5);
            int attackEvents = 0;
            int deathEvents = 0;
            resolver.AttackResolved += _ => attackEvents++;
            target.OnDied += () => deathEvents++;
            var request = new DamageRequest(
                "burn",
                "e1",
                5,
                cause: DamageCause.Status);

            DamageResult result = resolver.Resolve(request, target);

            Assert.That(result.HealthDamage, Is.EqualTo(5));
            Assert.That(result.IsKilled, Is.True);
            Assert.That(target.IsDead, Is.True);
            Assert.That(attackEvents, Is.Zero);
            Assert.That(deathEvents, Is.EqualTo(1));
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
            Assert.That(result.HealthDamage, Is.EqualTo(30));
            Assert.That(result.RemainingHealth, Is.Zero);
            Assert.That(result.IsKilled, Is.True);
        }

        [Test]
        public void Resolve_IgnoreBlockOverkill_ReportsActualHealthDelta()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 30);
            enemy.GainBlock(50);
            var request = new DamageRequest(
                "source",
                "e1",
                100,
                blockPolicy: DamageBlockPolicy.IgnoreBlock);

            DamageResult result = resolver.Resolve(request, enemy);

            Assert.That(result.FinalDamage, Is.EqualTo(100));
            Assert.That(result.BlockedDamage, Is.Zero);
            Assert.That(result.HealthDamage, Is.EqualTo(30));
            Assert.That(result.RemainingHealth, Is.Zero);
            Assert.That(result.IsKilled, Is.True);
            Assert.That(enemy.Block, Is.EqualTo(50));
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
            int attackEvents = 0;
            enemy.OnHealthChanged += _ => healthEvents++;
            enemy.OnBlockChanged += _ => blockEvents++;
            resolver.AttackResolved += _ => attackEvents++;

            DamageResult result = resolver.Resolve(Request(50), enemy);

            Assert.That(result.FinalDamage, Is.Zero);
            Assert.That(result.BlockedDamage, Is.Zero);
            Assert.That(result.RemainingHealth, Is.Zero);
            Assert.That(result.IsKilled, Is.True);
            Assert.That(healthEvents, Is.Zero);
            Assert.That(blockEvents, Is.Zero);
            Assert.That(attackEvents, Is.Zero);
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
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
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
            int attackEvents = 0;
            resolver.AttackResolved += _ => attackEvents++;

            Assert.Throws<ArgumentNullException>(() => resolver.Resolve(Request(10), null));
            Assert.That(attackEvents, Is.Zero);
        }

        [TestCase((DamageCause)(-1))]
        [TestCase((DamageCause)99)]
        public void DamageRequest_InvalidCause_Throws(DamageCause cause)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new DamageRequest("s", "t", 3, cause: cause));
        }

        [TestCase((DamageBlockPolicy)(-1))]
        [TestCase((DamageBlockPolicy)99)]
        public void DamageRequest_InvalidBlockPolicy_Throws(DamageBlockPolicy policy)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new DamageRequest("s", "t", 3, blockPolicy: policy));
        }

        [Test]
        public void CalculateDamageAfterAttackerMultiplier_Overflow_Throws()
        {
            Assert.Throws<InvalidOperationException>(
                () => DamageResolver.CalculateDamageAfterAttackerMultiplier(
                    int.MaxValue,
                    2f));
        }

        // 치명 Attack 순서 계약: 상태 변경 → 공격 반응 → 사망 최종화.
        [Test]
        public void Resolve_LethalAttack_PublishesReactionBeforeDeathFinalization()
        {
            var resolver = new DamageResolver();
            var enemy = new EnemyState("e1", 20);
            enemy.GainBlock(5);
            var order = new List<string>();
            enemy.OnBlockChanged += _ => order.Add("block");
            enemy.OnHealthChanged += _ => order.Add("health");
            enemy.OnDied += () => order.Add("died");
            resolver.AttackResolved += args =>
            {
                Assert.That(args.Target, Is.SameAs(enemy));
                Assert.That(args.Result.IsKilled, Is.True);
                Assert.That(enemy.IsDead, Is.False);
                order.Add("attack");
            };

            DamageResult result = resolver.Resolve(Request(30), enemy);

            Assert.That(result.IsKilled, Is.True);
            Assert.That(enemy.IsDead, Is.True);
            Assert.That(order, Is.EqualTo(new[] { "block", "health", "attack", "died" }));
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
