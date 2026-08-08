using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;

namespace Game.Cards
{
    /// <summary>Resolves the selected enemy's supported card-mode action.</summary>
    public sealed class EnemyCardActionResolver
    {
        private readonly DamageResolver _damageResolver;

        public EnemyCardActionResolver(DamageResolver damageResolver)
        {
            _damageResolver = damageResolver
                ?? throw new ArgumentNullException(nameof(damageResolver));
        }

        public void Validate(EnemyActionData action, EnemyState actor)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            if (actor == null)
            {
                throw new ArgumentNullException(nameof(actor));
            }

            if (string.IsNullOrWhiteSpace(action.Id)
                || !Enum.IsDefined(typeof(IntentType), action.IntentType))
            {
                throw new InvalidOperationException("Enemy action definition is invalid.");
            }

            switch (action.IntentType)
            {
                case IntentType.Attack:
                    if (action.DamagePerHit <= 0 || action.HitCount <= 0)
                    {
                        throw new InvalidOperationException(
                            "Enemy attack requires positive damage and hit count.");
                    }
                    break;
                case IntentType.Defend:
                    if (action.BlockAmount <= 0
                        || (long)actor.Block + action.BlockAmount > int.MaxValue)
                    {
                        throw new InvalidOperationException(
                            "Enemy defense requires applicable positive block.");
                    }
                    break;
                case IntentType.ApplyStatus:
                    throw new NotSupportedException(
                        "ApplyStatus enemy actions are not supported by CARD-007.");
                default:
                    throw new InvalidOperationException("Enemy action intent is invalid.");
            }
        }

        public EnemyActionResult Resolve(
            EnemyActionData action,
            EnemyState actor,
            PlayerState player)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            Validate(action, actor);
            if (action.IntentType == IntentType.Defend)
            {
                int previous = actor.Block;
                actor.GainBlock(action.BlockAmount);
                return new EnemyActionResult(action, blockGained: actor.Block - previous);
            }

            List<DamageResult> results = new List<DamageResult>(action.HitCount);
            for (int hitIndex = 0;
                 hitIndex < action.HitCount && !player.IsDead;
                 hitIndex++)
            {
                float damageMultiplier = StatusEffects.HasSlow(actor)
                    ? StatusEffects.SlowMultiplier
                    : 1f;
                DamageRequest request = new DamageRequest(
                    action.Id,
                    "player",
                    RunProgress.ScaleEnemyDirectDamage(action.DamagePerHit),
                    hitIndex: hitIndex,
                    attackerDamageMultiplier: damageMultiplier);
                results.Add(_damageResolver.Resolve(in request, player, actor));

                // 액션 모드의 탄환 명중당 둔화 적용과 동일하게, 카드 모드도 타격마다 적용한다.
                if (action.SlowTurnsOnHit > 0 && !player.IsDead)
                {
                    StatusEffects.ApplySlow(
                        player,
                        action.SlowTurnsOnHit,
                        action.Id);
                }
            }

            return new EnemyActionResult(
                action,
                new ReadOnlyCollection<DamageResult>(results));
        }

        public void Validate(
            EnemyCardPatternStepData step,
            EnemyState actor,
            PlayerState player,
            BlockRuntime actorBlockRuntime)
        {
            if (step == null)
            {
                throw new ArgumentNullException(nameof(step));
            }

            if (actor == null)
            {
                throw new ArgumentNullException(nameof(actor));
            }

            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            if (actorBlockRuntime == null)
            {
                throw new ArgumentNullException(nameof(actorBlockRuntime));
            }

            if (!ReferenceEquals(actorBlockRuntime.Owner, actor))
            {
                throw new ArgumentException(
                    "The Block runtime must belong to the acting enemy.",
                    nameof(actorBlockRuntime));
            }

            if (string.IsNullOrWhiteSpace(step.Id)
                || !Enum.IsDefined(typeof(EnemyCardActionType), step.ActionType))
            {
                throw new InvalidOperationException(
                    "Enemy card action definition is invalid.");
            }

            if (step.ActionType != EnemyCardActionType.ModeSeal
                && step.ModeSealCardTurns != 0)
            {
                throw new InvalidOperationException(
                    "Only a ModeSeal enemy card action can contain a seal duration.");
            }

            switch (step.ActionType)
            {
                case EnemyCardActionType.Attack:
                    ValidateAttack(step);
                    ValidateNoBlock(step);
                    ValidateNoStatus(step);
                    break;
                case EnemyCardActionType.Block:
                    ValidateNoAttack(step);
                    ValidateNoStatus(step);
                    if (step.BlockAmount <= 0
                        || step.BlockLifetimeUnits <= 0
                        || step.BlockCap < 0
                        || (step.BlockCap > 0
                            && step.BlockCap < step.BlockAmount)
                        || (step.BlockLifetimeUnits > 1
                            && step.BlockCap <= 0))
                    {
                        throw new InvalidOperationException(
                            "Enemy Block requires positive amount and lifetime with a non-negative cap.");
                    }

                    if (step.BlockCap == 0
                        && (long)actor.Block + step.BlockAmount > int.MaxValue)
                    {
                        throw new InvalidOperationException(
                            "Enemy Block would overflow.");
                    }

                    break;
                case EnemyCardActionType.Prepare:
                    ValidateNoAttack(step);
                    ValidateNoBlock(step);
                    ValidateNoStatus(step);
                    break;
                case EnemyCardActionType.ApplyStatus:
                    ValidateNoAttack(step);
                    ValidateNoBlock(step);
                    ValidateStatus(step, player);
                    break;
                case EnemyCardActionType.AttackThenStatus:
                    ValidateAttack(step);
                    ValidateNoBlock(step);
                    ValidateStatus(step, player);
                    break;
                case EnemyCardActionType.ModeSeal:
                    ValidateNoAttack(step);
                    ValidateNoBlock(step);
                    ValidateNoStatus(step);
                    if (step.ModeSealCardTurns <= 0)
                    {
                        throw new InvalidOperationException(
                            "Enemy card ModeSeal requires a positive card-turn duration.");
                    }
                    break;
                default:
                    throw new InvalidOperationException(
                        "Enemy card action type is invalid.");
            }
        }

        public EnemyActionResult Resolve(
            EnemyCardPatternStepData step,
            EnemyState actor,
            PlayerState player,
            BlockRuntime actorBlockRuntime)
        {
            Validate(step, actor, player, actorBlockRuntime);

            if (step.ActionType == EnemyCardActionType.Block)
            {
                BlockGrantResult grant = actorBlockRuntime.Grant(
                    step.BlockAmount,
                    step.BlockLifetimeUnits,
                    step.BlockCap > 0 ? step.BlockCap : (int?)null);
                return new EnemyActionResult(
                    action: null,
                    blockGained: grant.AppliedAmount,
                    cardAction: step);
            }

            var damageResults = new List<DamageResult>(step.HitCount);
            if (step.ActionType == EnemyCardActionType.Attack
                || step.ActionType == EnemyCardActionType.AttackThenStatus)
            {
                float damageMultiplier = StatusEffects.HasSlow(actor)
                    ? StatusEffects.SlowMultiplier
                    : 1f;
                for (int hitIndex = 0;
                     hitIndex < step.HitCount && !player.IsDead;
                     hitIndex++)
                {
                    DamageRequest request = new DamageRequest(
                        step.Id,
                        "player",
                        RunProgress.ScaleEnemyDirectDamage(step.DamagePerHit),
                        hitIndex: hitIndex,
                        attackerDamageMultiplier: damageMultiplier);
                    damageResults.Add(
                        _damageResolver.Resolve(in request, player, actor));
                }
            }

            if (!player.IsDead
                && (step.ActionType == EnemyCardActionType.ApplyStatus
                    || step.ActionType == EnemyCardActionType.AttackThenStatus))
            {
                ApplyStatus(step, player);
            }

            return new EnemyActionResult(
                action: null,
                damageResults: new ReadOnlyCollection<DamageResult>(
                    damageResults),
                cardAction: step);
        }

        private static void ApplyStatus(
            EnemyCardPatternStepData step,
            PlayerState player)
        {
            if (step.StatusEffectId == StatusEffects.SlowId)
            {
                StatusEffects.ApplySlow(player, step.StatusAmount, step.Id);
            }
            else
            {
                StatusEffects.ApplyBurn(player, step.StatusAmount, step.Id);
            }
        }

        private static void ValidateAttack(EnemyCardPatternStepData step)
        {
            if (step.DamagePerHit <= 0 || step.HitCount <= 0)
            {
                throw new InvalidOperationException(
                    "Enemy card attack requires positive damage and hit count.");
            }
        }

        private static void ValidateNoAttack(EnemyCardPatternStepData step)
        {
            if (step.DamagePerHit != 0 || step.HitCount != 0)
            {
                throw new InvalidOperationException(
                    "This enemy card action cannot contain attack values.");
            }
        }

        private static void ValidateNoBlock(EnemyCardPatternStepData step)
        {
            if (step.BlockAmount != 0
                || step.BlockLifetimeUnits != 0
                || step.BlockCap != 0)
            {
                throw new InvalidOperationException(
                    "This enemy card action cannot contain Block values.");
            }
        }

        private static void ValidateNoStatus(EnemyCardPatternStepData step)
        {
            if (!string.IsNullOrWhiteSpace(step.StatusEffectId)
                || step.StatusAmount != 0)
            {
                throw new InvalidOperationException(
                    "This enemy card action cannot contain status values.");
            }
        }

        private static void ValidateStatus(
            EnemyCardPatternStepData step,
            PlayerState player)
        {
            if ((step.StatusEffectId != StatusEffects.SlowId
                    && step.StatusEffectId != StatusEffects.BurnId)
                || step.StatusAmount <= 0)
            {
                throw new InvalidOperationException(
                    "Enemy card status must be positive Slow or Burn.");
            }

            if (step.StatusEffectId != StatusEffects.SlowId)
            {
                return;
            }

            for (int index = 0; index < player.StatusEffects.Count; index++)
            {
                StatusEffectRuntime status = player.StatusEffects[index];
                if (status.StatusEffectId == StatusEffects.SlowId
                    && (long)status.RemainingUnits + step.StatusAmount > int.MaxValue)
                {
                    throw new InvalidOperationException(
                        "Enemy Slow duration would overflow.");
                }
            }
        }
    }
}
