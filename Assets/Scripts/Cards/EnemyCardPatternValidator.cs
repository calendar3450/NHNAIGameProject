using System;
using System.Collections.Generic;
using Game.Core.Runtime;
using Game.Enemies;

namespace Game.Cards
{
    public readonly struct EnemyCardPatternValidationResult
    {
        private EnemyCardPatternValidationResult(bool isValid, string error)
        {
            IsValid = isValid;
            Error = error;
        }

        public bool IsValid { get; }
        public string Error { get; }

        public static EnemyCardPatternValidationResult Success()
        {
            return new EnemyCardPatternValidationResult(true, null);
        }

        public static EnemyCardPatternValidationResult Failure(string error)
        {
            return new EnemyCardPatternValidationResult(false, error);
        }
    }

    /// <summary>카드 모드 상태를 만들기 전에 적 패턴 전체를 검증한다.</summary>
    public static class EnemyCardPatternValidator
    {
        public const int MinimumStepCount = 2;
        public const int MaximumStepCount = 5;

        public static EnemyCardPatternValidationResult Validate(
            EnemyCardPatternData pattern)
        {
            if (pattern == null)
            {
                return Fail("Card pattern is missing.");
            }

            if (string.IsNullOrWhiteSpace(pattern.Id))
            {
                return Fail("Card pattern Id is blank.");
            }

            EnemyCardPatternStepData[] steps = pattern.Steps;
            if (steps == null
                || steps.Length < MinimumStepCount
                || steps.Length > MaximumStepCount)
            {
                return Fail("Card pattern must contain two to five steps.");
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < steps.Length; index++)
            {
                EnemyCardPatternStepData step = steps[index];
                if (step == null)
                {
                    return Fail($"Card pattern step {index} is missing.");
                }

                if (string.IsNullOrWhiteSpace(step.Id))
                {
                    return Fail($"Card pattern step {index} has a blank Id.");
                }

                if (!ids.Add(step.Id))
                {
                    return Fail($"Card pattern step Id '{step.Id}' is duplicated.");
                }

                EnemyCardPatternValidationResult stepResult = ValidateStep(step);
                if (!stepResult.IsValid)
                {
                    return Fail($"Card pattern step '{step.Id}' is invalid: {stepResult.Error}");
                }
            }

            return EnemyCardPatternValidationResult.Success();
        }

        public static void EnsureValid(EnemyCardPatternData pattern)
        {
            EnemyCardPatternValidationResult result = Validate(pattern);
            if (!result.IsValid)
            {
                throw new InvalidOperationException(result.Error);
            }
        }

        private static EnemyCardPatternValidationResult ValidateStep(
            EnemyCardPatternStepData step)
        {
            if (step.ActionType != EnemyCardActionType.ModeSeal
                && step.ModeSealCardTurns != 0)
            {
                return Fail("Only ModeSeal can contain a seal duration.");
            }

            switch (step.ActionType)
            {
                case EnemyCardActionType.Attack:
                    return HasValidAttack(step) && HasNoBlockOrStatus(step)
                        ? Success()
                        : Fail("Attack must contain only positive damage and hit count.");

                case EnemyCardActionType.Block:
                    if (step.DamagePerHit != 0
                        || step.HitCount != 0
                        || HasStatus(step)
                        || step.BlockAmount <= 0
                        || step.BlockLifetimeUnits <= 0
                        || (step.BlockCap > 0 && step.BlockCap < step.BlockAmount)
                        || (step.BlockLifetimeUnits > 1 && step.BlockCap <= 0))
                    {
                        return Fail("Block fields, lifetime, or cap are invalid.");
                    }

                    return Success();

                case EnemyCardActionType.Prepare:
                    return HasNoEffects(step)
                        ? Success()
                        : Fail("Prepare cannot deal damage, grant Block, or apply status.");

                case EnemyCardActionType.ApplyStatus:
                    return HasNoAttackOrBlock(step) && HasValidStatus(step)
                        ? Success()
                        : Fail("Status action must contain only Slow or Burn.");

                case EnemyCardActionType.AttackThenStatus:
                    return HasValidAttack(step)
                        && step.BlockAmount == 0
                        && step.BlockLifetimeUnits == 0
                        && step.BlockCap == 0
                        && HasValidStatus(step)
                            ? Success()
                            : Fail("Composite action must attack before one allowed status.");

                case EnemyCardActionType.ModeSeal:
                    return step.ModeSealCardTurns > 0 && HasNoEffects(step)
                        ? Success()
                        : Fail("ModeSeal requires only a positive card-turn duration.");

                default:
                    return Fail("Card action type is unsupported.");
            }
        }

        private static bool HasValidAttack(EnemyCardPatternStepData step)
        {
            return step.DamagePerHit > 0 && step.HitCount > 0;
        }

        private static bool HasValidStatus(EnemyCardPatternStepData step)
        {
            return step.StatusAmount > 0
                && (step.StatusEffectId == StatusEffects.SlowId
                    || step.StatusEffectId == StatusEffects.BurnId);
        }

        private static bool HasStatus(EnemyCardPatternStepData step)
        {
            return !string.IsNullOrWhiteSpace(step.StatusEffectId)
                || step.StatusAmount != 0;
        }

        private static bool HasNoAttackOrBlock(EnemyCardPatternStepData step)
        {
            return step.DamagePerHit == 0
                && step.HitCount == 0
                && step.BlockAmount == 0
                && step.BlockLifetimeUnits == 0
                && step.BlockCap == 0;
        }

        private static bool HasNoBlockOrStatus(EnemyCardPatternStepData step)
        {
            return step.BlockAmount == 0
                && step.BlockLifetimeUnits == 0
                && step.BlockCap == 0
                && !HasStatus(step);
        }

        private static bool HasNoEffects(EnemyCardPatternStepData step)
        {
            return step.DamagePerHit == 0
                && step.HitCount == 0
                && HasNoBlockOrStatus(step);
        }

        private static EnemyCardPatternValidationResult Success()
        {
            return EnemyCardPatternValidationResult.Success();
        }

        private static EnemyCardPatternValidationResult Fail(string error)
        {
            return EnemyCardPatternValidationResult.Failure(error);
        }
    }
}
