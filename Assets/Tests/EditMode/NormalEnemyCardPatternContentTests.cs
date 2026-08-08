#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using NUnit.Framework;
using UnityEditor;

namespace Game.Tests.EditMode
{
    public sealed class NormalEnemyCardPatternContentTests
    {
        private const string EnemyFolder = "Assets/ScriptableObjects/Enemies/";
        private const string PatternFolder =
            "Assets/ScriptableObjects/EnemyCardPatterns/";

        private static readonly Expectation[] Expectations =
        {
            Expected(
                "Enemy_Normal1.asset", "EnemyCardPattern_Normal1.asset",
                "card-pattern.enemy-normal-1", 30, 15, 11,
                Attack(4, 1), Attack(7, 1)),
            Expected(
                "Enemy_Chaser1.asset", "EnemyCardPattern_Chaser1.asset",
                "card-pattern.enemy-chaser-1", 30, 15, 14,
                Attack(2, 2), Attack(4, 1), Attack(2, 3)),
            Expected(
                "Enemy_Territory1.asset", "EnemyCardPattern_Territory1.asset",
                "card-pattern.enemy-territory-1", 25, 15, 10,
                Prepare(), Attack(2, 2), Attack(3, 2)),
            Expected(
                "Enemy_Sentinel1.asset", "EnemyCardPattern_Sentinel1.asset",
                "card-pattern.enemy-sentinel-1", 40, 20, 8,
                Block(5, 1), Attack(4, 2)),
            Expected(
                "Enemy_Wisp1.asset", "EnemyCardPattern_Wisp1.asset",
                "card-pattern.enemy-wisp-1", 35, 20, 10,
                Status(StatusEffects.BurnId, 2),
                Attack(3, 2),
                AttackThenStatus(4, 1, StatusEffects.BurnId, 1)),
            Expected(
                "Enemy_BronzeColossus.asset",
                "EnemyCardPattern_BronzeColossus.asset",
                "card-pattern.enemy-colossus", 120, 30, 29,
                Prepare(), Attack(4, 2), Attack(3, 3), Attack(3, 4)),
            Expected(
                "Enemy_StoneTortoise.asset",
                "EnemyCardPattern_StoneTortoise.asset",
                "card-pattern.enemy-tortoise", 120, 30, 20,
                Block(7, 1), Attack(4, 2), Block(7, 1), Attack(4, 3)),
            Expected(
                "Enemy_CursedAcolyte.asset",
                "EnemyCardPattern_CursedAcolyte.asset",
                "card-pattern.enemy-acolyte", 25, 15, 12,
                Attack(3, 1), Attack(3, 1), Attack(2, 3)),
            Expected(
                "Enemy_BarrierMonk.asset",
                "EnemyCardPattern_BarrierMonk.asset",
                "card-pattern.enemy-monk", 60, 30, 0,
                Block(5, 2, 12), Block(7, 2, 12)),
            Expected(
                "Enemy_ChillCenser.asset",
                "EnemyCardPattern_ChillCenser.asset",
                "card-pattern.enemy-censer", 40, 20, 8,
                Status(StatusEffects.SlowId, 1),
                Attack(4, 1),
                AttackThenStatus(4, 1, StatusEffects.SlowId, 1)),
            Expected(
                "Enemy_BallistaStatue.asset",
                "EnemyCardPattern_BallistaStatue.asset",
                "card-pattern.enemy-ballista", 45, 20, 14,
                Prepare(), Attack(14, 1))
        };

        [Test, Order(0)]
        public void Content_HasElevenValidLinkedFixedPatternsWithApprovedValues()
        {
            var patternIds = new HashSet<string>(StringComparer.Ordinal);
            Assert.That(Expectations, Has.Length.EqualTo(11));

            foreach (Expectation expectation in Expectations)
            {
                EnemyData enemy = LoadEnemy(expectation);
                EnemyCardPatternData pattern = LoadPattern(expectation);

                Assert.That(enemy.CardPattern, Is.SameAs(pattern), expectation.PatternId);
                Assert.That(enemy.MaxHealth, Is.EqualTo(expectation.Health), enemy.Id);
                Assert.That(pattern.Id, Is.EqualTo(expectation.PatternId));
                Assert.That(patternIds.Add(pattern.Id), Is.True, pattern.Id);
                Assert.That(pattern.Steps, Has.Length.InRange(2, 4), pattern.Id);
                Assert.That(
                    pattern.ResetCursorOnSuccessfulManualExit,
                    Is.False,
                    pattern.Id);

                EnemyCardPatternValidationResult validation =
                    EnemyCardPatternValidator.Validate(pattern);
                Assert.That(validation.IsValid, Is.True, validation.Error);
                AssertSteps(pattern.Steps, expectation.Steps, pattern.Id);
            }

            Assert.That(patternIds, Has.Count.EqualTo(11));
        }

        [Test]
        public void NormalPatterns_RemainTwoToFourSteps()
        {
            foreach (Expectation expectation in Expectations)
            {
                EnemyCardPatternData pattern = LoadPattern(expectation);
                Assert.That(pattern.Steps, Has.Length.InRange(2, 4), pattern.Id);
                Assert.That(
                    pattern.ResetCursorOnSuccessfulManualExit,
                    Is.False,
                    pattern.Id);
            }
        }

        [Test, Order(0)]
        public void DirectDamage_RespectsApprovedCycleAndRegionCaps()
        {
            foreach (Expectation expectation in Expectations)
            {
                EnemyCardPatternData pattern = LoadPattern(expectation);
                int cycleDamage = 0;
                int actionDamageCap = ActionDamageCap(expectation.RegionDamageCap);
                foreach (EnemyCardPatternStepData step in pattern.Steps)
                {
                    int actionDamage = checked(step.DamagePerHit * step.HitCount);
                    cycleDamage = checked(cycleDamage + actionDamage);
                    Assert.That(
                        actionDamage,
                        Is.LessThanOrEqualTo(actionDamageCap),
                        pattern.Id + "/" + step.Id);
                }

                Assert.That(
                    cycleDamage,
                    Is.EqualTo(expectation.CycleDamage),
                    pattern.Id);
                Assert.That(
                    cycleDamage,
                    Is.LessThanOrEqualTo(expectation.RegionDamageCap),
                    pattern.Id);
            }
        }

        private static int ActionDamageCap(int cycleDamageCap)
        {
            switch (cycleDamageCap)
            {
                case 15:
                    return 12;
                case 20:
                    return 14;
                case 30:
                    return 16;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(cycleDamageCap),
                        cycleDamageCap,
                        "Unknown normal-enemy region damage cap.");
            }
        }

        [Test, Order(0)]
        public void IdentityPatterns_ContainApprovedStatusAndLongLivedBlockBehavior()
        {
            EnemyCardPatternData monk = LoadPattern(Expectations[8]);
            Assert.That(monk.Steps, Has.All.Matches<EnemyCardPatternStepData>(
                step => step.ActionType == EnemyCardActionType.Block
                    && step.BlockLifetimeUnits == 2
                    && step.BlockCap == 12
                    && step.DamagePerHit == 0));
            Assert.That(
                Array.ConvertAll(monk.Steps, step => step.BlockAmount),
                Is.EqualTo(new[] { 5, 7 }));

            EnemyCardPatternData wisp = LoadPattern(Expectations[4]);
            EnemyCardPatternData censer = LoadPattern(Expectations[9]);
            Assert.That(
                HasStatus(wisp, StatusEffects.BurnId),
                Is.True,
                "성화 혼불은 Burn 정체성을 가져야 한다.");
            Assert.That(
                HasStatus(censer, StatusEffects.SlowId),
                Is.True,
                "냉기 향로는 Slow 정체성을 가져야 한다.");
        }

        private static void AssertSteps(
            IReadOnlyList<EnemyCardPatternStepData> actual,
            IReadOnlyList<StepExpectation> expected,
            string patternId)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count), patternId);
            for (int index = 0; index < expected.Count; index++)
            {
                EnemyCardPatternStepData step = actual[index];
                StepExpectation contract = expected[index];
                Assert.That(step, Is.Not.Null, patternId + "/" + index);
                Assert.That(step.Id, Is.Not.Empty, patternId + "/" + index);
                Assert.That(step.ActionType, Is.EqualTo(contract.ActionType), step.Id);
                Assert.That(step.DamagePerHit, Is.EqualTo(contract.DamagePerHit), step.Id);
                Assert.That(step.HitCount, Is.EqualTo(contract.HitCount), step.Id);
                Assert.That(step.BlockAmount, Is.EqualTo(contract.BlockAmount), step.Id);
                Assert.That(
                    step.BlockLifetimeUnits,
                    Is.EqualTo(contract.BlockLifetimeUnits),
                    step.Id);
                Assert.That(step.BlockCap, Is.EqualTo(contract.BlockCap), step.Id);
                Assert.That(
                    step.StatusEffectId ?? string.Empty,
                    Is.EqualTo(contract.StatusEffectId ?? string.Empty),
                    step.Id);
                Assert.That(step.StatusAmount, Is.EqualTo(contract.StatusAmount), step.Id);
                Assert.That(step.ModeSealCardTurns, Is.Zero, step.Id);
                Assert.That(
                    step.ActionType,
                    Is.Not.EqualTo(EnemyCardActionType.ModeSeal),
                    step.Id);
            }
        }

        private static bool HasStatus(
            EnemyCardPatternData pattern,
            string statusEffectId)
        {
            foreach (EnemyCardPatternStepData step in pattern.Steps)
            {
                if (step.StatusEffectId == statusEffectId && step.StatusAmount > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static EnemyData LoadEnemy(Expectation expectation)
        {
            string path = EnemyFolder + expectation.EnemyFileName;
            EnemyData enemy = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
            Assert.That(enemy, Is.Not.Null, path);
            return enemy;
        }

        private static EnemyCardPatternData LoadPattern(Expectation expectation)
        {
            string path = PatternFolder + expectation.PatternFileName;
            EnemyCardPatternData pattern =
                AssetDatabase.LoadAssetAtPath<EnemyCardPatternData>(path);
            Assert.That(pattern, Is.Not.Null, path);
            return pattern;
        }

        private static Expectation Expected(
            string enemyFileName,
            string patternFileName,
            string patternId,
            int health,
            int regionDamageCap,
            int cycleDamage,
            params StepExpectation[] steps)
        {
            return new Expectation(
                enemyFileName,
                patternFileName,
                patternId,
                health,
                regionDamageCap,
                cycleDamage,
                steps);
        }

        private static StepExpectation Attack(int damagePerHit, int hitCount)
        {
            return new StepExpectation(
                EnemyCardActionType.Attack,
                damagePerHit,
                hitCount,
                0,
                0,
                0,
                null,
                0);
        }

        private static StepExpectation Block(int amount, int lifetime, int cap = 0)
        {
            return new StepExpectation(
                EnemyCardActionType.Block,
                0,
                0,
                amount,
                lifetime,
                cap,
                null,
                0);
        }

        private static StepExpectation Prepare()
        {
            return new StepExpectation(
                EnemyCardActionType.Prepare,
                0,
                0,
                0,
                0,
                0,
                null,
                0);
        }

        private static StepExpectation Status(string statusId, int amount)
        {
            return new StepExpectation(
                EnemyCardActionType.ApplyStatus,
                0,
                0,
                0,
                0,
                0,
                statusId,
                amount);
        }

        private static StepExpectation AttackThenStatus(
            int damagePerHit,
            int hitCount,
            string statusId,
            int amount)
        {
            return new StepExpectation(
                EnemyCardActionType.AttackThenStatus,
                damagePerHit,
                hitCount,
                0,
                0,
                0,
                statusId,
                amount);
        }

        private readonly struct Expectation
        {
            public Expectation(
                string enemyFileName,
                string patternFileName,
                string patternId,
                int health,
                int regionDamageCap,
                int cycleDamage,
                StepExpectation[] steps)
            {
                EnemyFileName = enemyFileName;
                PatternFileName = patternFileName;
                PatternId = patternId;
                Health = health;
                RegionDamageCap = regionDamageCap;
                CycleDamage = cycleDamage;
                Steps = steps;
            }

            public string EnemyFileName { get; }
            public string PatternFileName { get; }
            public string PatternId { get; }
            public int Health { get; }
            public int RegionDamageCap { get; }
            public int CycleDamage { get; }
            public StepExpectation[] Steps { get; }
        }

        private readonly struct StepExpectation
        {
            public StepExpectation(
                EnemyCardActionType actionType,
                int damagePerHit,
                int hitCount,
                int blockAmount,
                int blockLifetimeUnits,
                int blockCap,
                string statusEffectId,
                int statusAmount)
            {
                ActionType = actionType;
                DamagePerHit = damagePerHit;
                HitCount = hitCount;
                BlockAmount = blockAmount;
                BlockLifetimeUnits = blockLifetimeUnits;
                BlockCap = blockCap;
                StatusEffectId = statusEffectId;
                StatusAmount = statusAmount;
            }

            public EnemyCardActionType ActionType { get; }
            public int DamagePerHit { get; }
            public int HitCount { get; }
            public int BlockAmount { get; }
            public int BlockLifetimeUnits { get; }
            public int BlockCap { get; }
            public string StatusEffectId { get; }
            public int StatusAmount { get; }
        }
    }
}
#endif
