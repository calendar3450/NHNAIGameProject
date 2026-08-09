using System;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests.EditMode
{
    public sealed class BossWarlordCardPatternRuntimeTests
    {
        [Test]
        public void SerializedEnums_PreserveExistingOrdinalsAndAppendModeSeal()
        {
            Assert.That((int)EnemyCardActionType.Attack, Is.EqualTo(0));
            Assert.That((int)EnemyCardActionType.Block, Is.EqualTo(1));
            Assert.That((int)EnemyCardActionType.Prepare, Is.EqualTo(2));
            Assert.That((int)EnemyCardActionType.ApplyStatus, Is.EqualTo(3));
            Assert.That((int)EnemyCardActionType.AttackThenStatus, Is.EqualTo(4));
            Assert.That((int)EnemyCardActionType.ModeSeal, Is.EqualTo(5));

            Assert.That((int)IntentPresentationKey.Attack, Is.EqualTo(0));
            Assert.That((int)IntentPresentationKey.Defense, Is.EqualTo(1));
            Assert.That((int)IntentPresentationKey.Prepare, Is.EqualTo(2));
            Assert.That((int)IntentPresentationKey.Slow, Is.EqualTo(3));
            Assert.That((int)IntentPresentationKey.Burn, Is.EqualTo(4));
            Assert.That((int)IntentPresentationKey.ModeSeal, Is.EqualTo(5));

            Assert.That((int)IntentPresentationCategory.Unknown, Is.EqualTo(0));
            Assert.That((int)IntentPresentationCategory.Attack, Is.EqualTo(1));
            Assert.That((int)IntentPresentationCategory.Defense, Is.EqualTo(2));
            Assert.That((int)IntentPresentationCategory.Prepare, Is.EqualTo(3));
            Assert.That((int)IntentPresentationCategory.Slow, Is.EqualTo(4));
            Assert.That((int)IntentPresentationCategory.Burn, Is.EqualTo(5));
            Assert.That((int)IntentPresentationCategory.ModeSeal, Is.EqualTo(6));
        }

        [Test]
        public void InMemoryBossPattern_HasExactFiveStepContractAndValidates()
        {
            EnemyCardPatternData pattern = CreateBossPattern();

            try
            {
                Assert.That(pattern.Id, Is.EqualTo("card-pattern.boss-warlord"));
                Assert.That(pattern.ResetCursorOnSuccessfulManualExit, Is.True);
                Assert.That(pattern.Steps, Has.Length.EqualTo(5));
                AssertStep(
                    pattern.Steps[0],
                    "boss.warlord.machine-gun",
                    "기관총 연사",
                    EnemyCardActionType.Attack,
                    1,
                    9,
                    0);
                AssertStep(
                    pattern.Steps[1],
                    "boss.warlord.homing-volley",
                    "유도탄 집중사격",
                    EnemyCardActionType.Attack,
                    5,
                    2,
                    0);
                AssertStep(
                    pattern.Steps[2],
                    "boss.warlord.precision-strike",
                    "유도탄 정밀 타격",
                    EnemyCardActionType.Attack,
                    14,
                    1,
                    0);
                AssertStep(
                    pattern.Steps[3],
                    "boss.warlord.mode-seal",
                    "모드 전환 봉인",
                    EnemyCardActionType.ModeSeal,
                    0,
                    0,
                    2);
                AssertStep(
                    pattern.Steps[4],
                    "boss.warlord.strong-barrage",
                    "강한 탄막",
                    EnemyCardActionType.Attack,
                    4,
                    5,
                    0);

                int cycleDamage = 0;
                foreach (EnemyCardPatternStepData step in pattern.Steps)
                {
                    cycleDamage += step.DamagePerHit * step.HitCount;
                }

                Assert.That(cycleDamage, Is.EqualTo(53));
                EnemyCardPatternValidationResult validation =
                    EnemyCardPatternValidator.Validate(pattern);
                Assert.That(validation.IsValid, Is.True, validation.Error);
            }
            finally
            {
                Object.DestroyImmediate(pattern);
            }
        }

        [Test]
        public void Runtime_CyclesZeroThroughFourAndReadDoesNotAdvance()
        {
            EnemyCardPatternData pattern = CreateBossPattern();
            var enemy = new EnemyState("boss-runtime", "boss.warlord", 300);

            try
            {
                var runtime = new EnemyCardPatternRuntime(pattern, enemy);
                string[] expectedIds = Array.ConvertAll(
                    pattern.Steps,
                    step => step.Id);

                for (int cursor = 0; cursor < expectedIds.Length; cursor++)
                {
                    Assert.That(enemy.CardPatternCursor, Is.EqualTo(cursor));
                    Assert.That(runtime.CurrentStep.Id, Is.EqualTo(expectedIds[cursor]));
                    Assert.That(enemy.CardPatternCursor, Is.EqualTo(cursor));
                    Assert.That(enemy.CurrentCardActionId, Is.EqualTo(expectedIds[cursor]));
                    runtime.CommitAndAdvance();
                }

                Assert.That(enemy.CardPatternCursor, Is.Zero);
                Assert.That(runtime.CurrentStep.Id, Is.EqualTo(expectedIds[0]));
                Assert.That(enemy.CurrentCardActionId, Is.EqualTo(expectedIds[0]));
            }
            finally
            {
                Object.DestroyImmediate(pattern);
            }
        }

        [Test]
        public void PatternResetPolicy_DefaultsFalse()
        {
            EnemyCardPatternData pattern =
                ScriptableObject.CreateInstance<EnemyCardPatternData>();

            try
            {
                Assert.That(pattern.ResetCursorOnSuccessfulManualExit, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(pattern);
            }
        }

        [Test]
        public void SuccessfulManualExitReset_ResetsOnlyOptedInPattern()
        {
            EnemyCardPatternData bossPattern = CreateBossPattern();
            EnemyCardPatternData normalPattern = CreateBossPattern();
            normalPattern.ResetCursorOnSuccessfulManualExit = false;
            var boss = new EnemyState("boss-runtime", "boss.warlord", 300);
            var normal = new EnemyState("normal-runtime", "enemy-normal", 30);

            try
            {
                var bossRuntime = new EnemyCardPatternRuntime(bossPattern, boss);
                var normalRuntime = new EnemyCardPatternRuntime(normalPattern, normal);
                bossRuntime.CommitAndAdvance();
                normalRuntime.CommitAndAdvance();

                Assert.That(bossRuntime.ResetForSuccessfulManualExit(), Is.True);
                Assert.That(boss.CardPatternCursor, Is.Zero);
                Assert.That(
                    boss.CurrentCardActionId,
                    Is.EqualTo("boss.warlord.machine-gun"));

                Assert.That(normalRuntime.ResetForSuccessfulManualExit(), Is.False);
                Assert.That(normal.CardPatternCursor, Is.EqualTo(1));
                Assert.That(
                    normal.CurrentCardActionId,
                    Is.EqualTo("boss.warlord.homing-volley"));
            }
            finally
            {
                Object.DestroyImmediate(bossPattern);
                Object.DestroyImmediate(normalPattern);
            }
        }

        private static EnemyCardPatternData CreateBossPattern()
        {
            EnemyCardPatternData pattern =
                ScriptableObject.CreateInstance<EnemyCardPatternData>();
            pattern.Id = "card-pattern.boss-warlord";
            pattern.ResetCursorOnSuccessfulManualExit = true;
            pattern.Steps = new[]
            {
                Attack("boss.warlord.machine-gun", "기관총 연사", 1, 9),
                Attack("boss.warlord.homing-volley", "유도탄 집중사격", 5, 2),
                Attack("boss.warlord.precision-strike", "유도탄 정밀 타격", 14, 1),
                new EnemyCardPatternStepData
                {
                    Id = "boss.warlord.mode-seal",
                    DisplayName = "모드 전환 봉인",
                    ActionType = EnemyCardActionType.ModeSeal,
                    ModeSealCardTurns = 2
                },
                Attack("boss.warlord.strong-barrage", "강한 탄막", 4, 5)
            };
            return pattern;
        }

        private static EnemyCardPatternStepData Attack(
            string id,
            string displayName,
            int damagePerHit,
            int hitCount)
        {
            return new EnemyCardPatternStepData
            {
                Id = id,
                DisplayName = displayName,
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = damagePerHit,
                HitCount = hitCount
            };
        }

        private static void AssertStep(
            EnemyCardPatternStepData step,
            string id,
            string displayName,
            EnemyCardActionType actionType,
            int damagePerHit,
            int hitCount,
            int modeSealCardTurns)
        {
            Assert.That(step.Id, Is.EqualTo(id));
            Assert.That(step.DisplayName, Is.EqualTo(displayName));
            Assert.That(step.ActionType, Is.EqualTo(actionType));
            Assert.That(step.DamagePerHit, Is.EqualTo(damagePerHit));
            Assert.That(step.HitCount, Is.EqualTo(hitCount));
            Assert.That(step.BlockAmount, Is.Zero);
            Assert.That(step.BlockLifetimeUnits, Is.Zero);
            Assert.That(step.BlockCap, Is.Zero);
            Assert.That(step.StatusEffectId, Is.Null.Or.Empty);
            Assert.That(step.StatusAmount, Is.Zero);
            Assert.That(step.ModeSealCardTurns, Is.EqualTo(modeSealCardTurns));
        }
    }
}
