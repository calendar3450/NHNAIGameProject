using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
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
        public void Resolve_FloorTwoAttack_UsesEndlessDirectDamageScalingOnce()
        {
            RunProgress.ResetRun();
            try
            {
                long generation = RunProgress.CurrentRunGeneration;
                RunProgress.TryCommitPlayableFloor(generation, 1);
                RunProgress.TryCompleteCurrentFloor(generation, 1, null);
                RunProgress.TryCommitPlayableFloor(generation, 2);
                var player = new PlayerState(100);
                var enemy = new EnemyState("enemy", 100);
                EnemyActionData action = CreateAction(IntentType.Attack, damage: 10, hits: 1);

                EnemyActionResult result = new EnemyCardActionResolver(new DamageResolver())
                    .Resolve(action, enemy, player);

                Assert.That(result.DamageResults[0].RequestedDamage, Is.EqualTo(11));
                Assert.That(result.DamageResults[0].FinalDamage, Is.EqualTo(11));
            }
            finally
            {
                RunProgress.ResetRun();
            }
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

        [Test]
        public void ResolveCardStep_AttackThenStatus_AppliesStatusOnceAfterAllHits()
        {
            PlayerState player = new PlayerState(100);
            EnemyState enemy = new EnemyState("enemy", 100);
            using var blockRuntime = new BlockRuntime(enemy, 1);
            EnemyCardPatternStepData step = CreateCardStep(
                EnemyCardActionType.AttackThenStatus,
                damage: 3,
                hits: 3,
                statusId: StatusEffects.SlowId,
                statusAmount: 1);
            var healthSnapshots = new List<int>();
            player.OnStatusEffectsChanged += _ =>
                healthSnapshots.Add(player.CurrentHealth);

            EnemyActionResult result = new EnemyCardActionResolver(
                new DamageResolver()).Resolve(
                    step,
                    enemy,
                    player,
                    blockRuntime);

            Assert.That(result.CardAction, Is.SameAs(step));
            Assert.That(result.DamageResults, Has.Count.EqualTo(3));
            Assert.That(player.CurrentHealth, Is.EqualTo(91));
            Assert.That(healthSnapshots, Is.EqualTo(new[] { 91 }));
            Assert.That(StatusEffects.HasSlow(player), Is.True);
            Assert.That(player.StatusEffects[0].RemainingUnits, Is.EqualTo(1));
        }

        [Test]
        public void ResolveCardStep_LethalAttack_DoesNotApplyTrailingStatus()
        {
            PlayerState player = new PlayerState(5);
            EnemyState enemy = new EnemyState("enemy", 100);
            using var blockRuntime = new BlockRuntime(enemy, 1);
            EnemyCardPatternStepData step = CreateCardStep(
                EnemyCardActionType.AttackThenStatus,
                damage: 5,
                hits: 1,
                statusId: StatusEffects.BurnId,
                statusAmount: 2);

            new EnemyCardActionResolver(new DamageResolver()).Resolve(
                step,
                enemy,
                player,
                blockRuntime);

            Assert.That(player.IsDead, Is.True);
            Assert.That(StatusEffects.HasBurn(player), Is.False);
        }

        [Test]
        public void ResolveCardStep_Block_UsesAtomicCapAndDeclaredLifetime()
        {
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            using var blockRuntime = new BlockRuntime(enemy, 1);
            blockRuntime.Grant(10, declaredLifetimeUnits: 1);
            EnemyCardPatternStepData step = CreateCardStep(
                EnemyCardActionType.Block,
                block: 5,
                blockLifetime: 2,
                blockCap: 12);

            EnemyActionResult result = new EnemyCardActionResolver(
                new DamageResolver()).Resolve(
                    step,
                    enemy,
                    player,
                    blockRuntime);

            Assert.That(result.BlockGained, Is.EqualTo(2));
            Assert.That(enemy.Block, Is.EqualTo(12));
            Assert.That(blockRuntime.RemainingUnits, Is.EqualTo(2));
        }

        [Test]
        public void ResolveCardStep_AtCapLifetimeOnlyRefresh_RaisesGrantedOnce()
        {
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            using var blockRuntime = new BlockRuntime(enemy, 1);
            blockRuntime.Grant(12, declaredLifetimeUnits: 1, cap: 12);
            int grants = 0;
            BlockGrantResult observed = default;
            blockRuntime.OnGranted += result =>
            {
                grants++;
                observed = result;
            };
            EnemyCardPatternStepData step = CreateCardStep(
                EnemyCardActionType.Block,
                block: 5,
                blockLifetime: 2,
                blockCap: 12);

            EnemyActionResult result = new EnemyCardActionResolver(
                new DamageResolver()).Resolve(
                    step,
                    enemy,
                    player,
                    blockRuntime);

            Assert.That(result.BlockGained, Is.Zero);
            Assert.That(enemy.Block, Is.EqualTo(12));
            Assert.That(blockRuntime.RemainingUnits, Is.EqualTo(2));
            Assert.That(grants, Is.EqualTo(1));
            Assert.That(observed.AppliedAmount, Is.Zero);
            Assert.That(observed.LifetimeRefreshed, Is.True);
        }

        [TestCase(EnemyCardActionType.Prepare)]
        [TestCase(EnemyCardActionType.ApplyStatus)]
        public void ResolveCardStep_NonAttackAction_ProducesNoDamage(
            EnemyCardActionType actionType)
        {
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            using var blockRuntime = new BlockRuntime(enemy, 1);
            EnemyCardPatternStepData step = actionType == EnemyCardActionType.Prepare
                ? CreateCardStep(actionType)
                : CreateCardStep(
                    actionType,
                    statusId: StatusEffects.BurnId,
                    statusAmount: 2);

            EnemyActionResult result = new EnemyCardActionResolver(
                new DamageResolver()).Resolve(
                    step,
                    enemy,
                    player,
                    blockRuntime);

            Assert.That(result.DamageResults, Is.Empty);
            Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
            Assert.That(
                StatusEffects.GetBurnStacks(player),
                Is.EqualTo(actionType == EnemyCardActionType.ApplyStatus ? 2 : 0));
        }

        [Test]
        public void ResolveCardStep_InvalidStatus_FailsBeforeMutation()
        {
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            using var blockRuntime = new BlockRuntime(enemy, 1);
            EnemyCardPatternStepData step = CreateCardStep(
                EnemyCardActionType.AttackThenStatus,
                damage: 3,
                hits: 1,
                statusId: "status.unsupported",
                statusAmount: 1);

            Assert.Throws<System.InvalidOperationException>(() =>
                new EnemyCardActionResolver(new DamageResolver()).Resolve(
                    step,
                    enemy,
                    player,
                    blockRuntime));

            Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
            Assert.That(player.StatusEffects, Is.Empty);
            Assert.That(enemy.Block, Is.Zero);
        }

        [Test]
        public void ResolveCardStep_ModeSeal_ReturnsEmptyResultWithoutStateMutation()
        {
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            using var blockRuntime = new BlockRuntime(enemy, 1);
            EnemyCardPatternStepData step = CreateCardStep(
                EnemyCardActionType.ModeSeal,
                modeSealCardTurns: 2);

            EnemyActionResult result = new EnemyCardActionResolver(
                new DamageResolver()).Resolve(
                    step,
                    enemy,
                    player,
                    blockRuntime);

            Assert.That(result.CardAction, Is.SameAs(step));
            Assert.That(result.DamageResults, Is.Empty);
            Assert.That(result.BlockGained, Is.Zero);
            Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
            Assert.That(player.StatusEffects, Is.Empty);
            Assert.That(enemy.Block, Is.Zero);
            Assert.That(enemy.StatusEffects, Is.Empty);
        }

        [TestCase(0, 0, 0, null, 0)]
        [TestCase(2, 1, 0, null, 0)]
        [TestCase(2, 0, 1, null, 0)]
        [TestCase(2, 0, 0, StatusEffects.BurnId, 1)]
        public void ResolveCardStep_InvalidModeSeal_FailsBeforeMutation(
            int duration,
            int damage,
            int block,
            string statusId,
            int statusAmount)
        {
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            using var blockRuntime = new BlockRuntime(enemy, 1);
            EnemyCardPatternStepData step = CreateCardStep(
                EnemyCardActionType.ModeSeal,
                damage: damage,
                hits: damage > 0 ? 1 : 0,
                block: block,
                blockLifetime: block > 0 ? 1 : 0,
                statusId: statusId,
                statusAmount: statusAmount,
                modeSealCardTurns: duration);

            Assert.Throws<System.InvalidOperationException>(() =>
                new EnemyCardActionResolver(new DamageResolver()).Resolve(
                    step,
                    enemy,
                    player,
                    blockRuntime));

            Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
            Assert.That(player.StatusEffects, Is.Empty);
            Assert.That(enemy.Block, Is.Zero);
            Assert.That(enemy.StatusEffects, Is.Empty);
        }

        [Test]
        public void ResolveCardStep_NonModeSealDuration_FailsBeforeMutation()
        {
            PlayerState player = new PlayerState();
            EnemyState enemy = new EnemyState("enemy", 100);
            using var blockRuntime = new BlockRuntime(enemy, 1);
            EnemyCardPatternStepData step = CreateCardStep(
                EnemyCardActionType.Attack,
                damage: 3,
                hits: 1,
                modeSealCardTurns: 2);

            Assert.Throws<System.InvalidOperationException>(() =>
                new EnemyCardActionResolver(new DamageResolver()).Resolve(
                    step,
                    enemy,
                    player,
                    blockRuntime));

            Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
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

        private static EnemyCardPatternStepData CreateCardStep(
            EnemyCardActionType actionType,
            int damage = 0,
            int hits = 0,
            int block = 0,
            int blockLifetime = 0,
            int blockCap = 0,
            string statusId = null,
            int statusAmount = 0,
            int modeSealCardTurns = 0)
        {
            return new EnemyCardPatternStepData
            {
                Id = "card.step",
                ActionType = actionType,
                DamagePerHit = damage,
                HitCount = hits,
                BlockAmount = block,
                BlockLifetimeUnits = blockLifetime,
                BlockCap = blockCap,
                StatusEffectId = statusId,
                StatusAmount = statusAmount,
                ModeSealCardTurns = modeSealCardTurns
            };
        }
    }
}
