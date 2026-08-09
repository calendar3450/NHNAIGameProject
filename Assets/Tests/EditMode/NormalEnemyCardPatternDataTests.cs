using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class NormalEnemyCardPatternDataTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _assets.Count; i++)
            {
                Object.DestroyImmediate(_assets[i]);
            }

            _assets.Clear();
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void Validate_AcceptsTwoToFiveUniqueSteps(int stepCount)
        {
            EnemyCardPatternData pattern = CreatePattern(stepCount);

            EnemyCardPatternValidationResult result =
                EnemyCardPatternValidator.Validate(pattern);

            Assert.That(result.IsValid, Is.True, result.Error);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(6)]
        public void Validate_RejectsOutOfRangeStepCount(int stepCount)
        {
            EnemyCardPatternData pattern = CreatePattern(stepCount);

            EnemyCardPatternValidationResult result =
                EnemyCardPatternValidator.Validate(pattern);

            Assert.That(result.IsValid, Is.False);
        }

        [Test]
        public void Validate_NonModeSealRejectsSealDuration()
        {
            EnemyCardPatternData pattern = CreatePattern(2);
            pattern.Steps[0].ModeSealCardTurns = 2;

            EnemyCardPatternValidationResult result =
                EnemyCardPatternValidator.Validate(pattern);

            Assert.That(result.IsValid, Is.False);
        }

        [TestCase(0, 0, 0, 0, null, 0)]
        [TestCase(2, 1, 0, 0, null, 0)]
        [TestCase(2, 0, 1, 1, null, 0)]
        [TestCase(2, 0, 0, 0, StatusEffects.SlowId, 1)]
        public void Validate_ModeSealRejectsInvalidDurationOrOtherEffects(
            int duration,
            int damage,
            int block,
            int blockLifetime,
            string statusId,
            int statusAmount)
        {
            EnemyCardPatternData pattern = CreatePattern(2);
            pattern.Steps[0] = new EnemyCardPatternStepData
            {
                Id = "mode-seal",
                ActionType = EnemyCardActionType.ModeSeal,
                DamagePerHit = damage,
                HitCount = damage > 0 ? 1 : 0,
                BlockAmount = block,
                BlockLifetimeUnits = blockLifetime,
                StatusEffectId = statusId,
                StatusAmount = statusAmount,
                ModeSealCardTurns = duration
            };

            EnemyCardPatternValidationResult result =
                EnemyCardPatternValidator.Validate(pattern);

            Assert.That(result.IsValid, Is.False);
        }

        [Test]
        public void Validate_RejectsBlankAndDuplicateStepIds()
        {
            EnemyCardPatternData blank = CreatePattern(2);
            blank.Steps[1].Id = " ";
            EnemyCardPatternData duplicate = CreatePattern(2);
            duplicate.Steps[1].Id = duplicate.Steps[0].Id;

            Assert.That(
                EnemyCardPatternValidator.Validate(blank).IsValid,
                Is.False);
            Assert.That(
                EnemyCardPatternValidator.Validate(duplicate).IsValid,
                Is.False);
        }

        [Test]
        public void Validate_RejectsPrepareWithEffects()
        {
            EnemyCardPatternData pattern = CreatePattern(2);
            pattern.Steps[0] = new EnemyCardPatternStepData
            {
                Id = "prepare",
                ActionType = EnemyCardActionType.Prepare,
                DamagePerHit = 1
            };

            Assert.That(
                EnemyCardPatternValidator.Validate(pattern).IsValid,
                Is.False);
        }

        [Test]
        public void Validate_RejectsInvalidBlockLifetimeAndCap()
        {
            EnemyCardPatternData pattern = CreatePattern(2);
            pattern.Steps[0] = new EnemyCardPatternStepData
            {
                Id = "block",
                ActionType = EnemyCardActionType.Block,
                BlockAmount = 5,
                BlockLifetimeUnits = 0,
                BlockCap = 4
            };

            Assert.That(
                EnemyCardPatternValidator.Validate(pattern).IsValid,
                Is.False);
        }

        [TestCase("status.weak")]
        [TestCase("")]
        public void Validate_RejectsUnsupportedOrMissingStatus(string statusId)
        {
            EnemyCardPatternData pattern = CreatePattern(2);
            pattern.Steps[0] = new EnemyCardPatternStepData
            {
                Id = "status",
                ActionType = EnemyCardActionType.ApplyStatus,
                StatusEffectId = statusId,
                StatusAmount = 1
            };

            Assert.That(
                EnemyCardPatternValidator.Validate(pattern).IsValid,
                Is.False);
        }

        [Test]
        public void Validate_AttackThenStatusRequiresAttackBeforeAllowedStatus()
        {
            EnemyCardPatternData valid = CreatePattern(2);
            valid.Steps[0] = new EnemyCardPatternStepData
            {
                Id = "attack-burn",
                ActionType = EnemyCardActionType.AttackThenStatus,
                DamagePerHit = 4,
                HitCount = 1,
                StatusEffectId = StatusEffects.BurnId,
                StatusAmount = 1
            };
            EnemyCardPatternData invalid = CreatePattern(2);
            invalid.Steps[0] = new EnemyCardPatternStepData
            {
                Id = "status-only",
                ActionType = EnemyCardActionType.AttackThenStatus,
                StatusEffectId = StatusEffects.SlowId,
                StatusAmount = 1
            };

            Assert.That(
                EnemyCardPatternValidator.Validate(valid).IsValid,
                Is.True);
            Assert.That(
                EnemyCardPatternValidator.Validate(invalid).IsValid,
                Is.False);
        }

        private EnemyCardPatternData CreatePattern(int stepCount)
        {
            EnemyCardPatternData pattern =
                ScriptableObject.CreateInstance<EnemyCardPatternData>();
            pattern.Id = "pattern.test." + _assets.Count;
            pattern.Steps = new EnemyCardPatternStepData[stepCount];
            for (int i = 0; i < stepCount; i++)
            {
                pattern.Steps[i] = new EnemyCardPatternStepData
                {
                    Id = "step." + i,
                    ActionType = EnemyCardActionType.Attack,
                    DamagePerHit = 4,
                    HitCount = 1
                };
            }

            _assets.Add(pattern);
            return pattern;
        }
    }
}
