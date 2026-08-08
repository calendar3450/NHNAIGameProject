using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Cards.Presentation;
using Game.Core.Runtime;

namespace Game.Cards
{
    /// <summary>
    /// Converts supported card effects into the shared core damage request path.
    /// </summary>
    public sealed class CardEffectResolver
    {
        private readonly DamageResolver _damageResolver;
        private readonly BlockRuntime _blockRuntime;
        private readonly CardAttackReactionRuntime _reactionRuntime;

        public CardEffectResolver(
            DamageResolver damageResolver,
            BlockRuntime blockRuntime = null,
            CardAttackReactionRuntime reactionRuntime = null)
        {
            _damageResolver = damageResolver
                ?? throw new ArgumentNullException(nameof(damageResolver));
            _blockRuntime = blockRuntime;
            _reactionRuntime = reactionRuntime;
        }

        internal bool TryCreateExecutionPlan(
            CardRuntime card,
            EnemyState requestedTarget,
            PlayerState player,
            out CardEffectExecutionPlan plan,
            out string error)
        {
            plan = null;
            if (card == null)
            {
                error = "Card is missing.";
                return false;
            }

            if (player == null)
            {
                error = "Player is missing.";
                return false;
            }

            CardData data = card.Data;
            if (!data.TryValidate(out error))
            {
                return false;
            }

            EnemyState target = null;
            if (data.TargetType == CardTargetType.SingleEnemy)
            {
                if (requestedTarget == null)
                {
                    error = "Selected target is missing.";
                    return false;
                }

                if (requestedTarget.IsDead)
                {
                    error = "Selected target is dead.";
                    return false;
                }

                target = requestedTarget;
            }
            else if (data.TargetType != CardTargetType.Self)
            {
                error = "All-enemy card resolution is not implemented.";
                return false;
            }

            int startingBlock = player.Block;
            int startingBurnStacks =
                target != null ? StatusEffects.GetBurnStacks(target) : 0;
            long projectedBlock = startingBlock;
            long projectedSlowUnits =
                target != null
                    ? GetRemainingStatusUnits(target, StatusEffects.SlowId)
                    : 0;
            long requestedDraws = 0;

            for (int index = 0; index < data.Effects.Length; index++)
            {
                CardEffectData effect = data.Effects[index];
                if (!TryValidateExecutionEffect(
                        effect,
                        target,
                        player,
                        startingBlock,
                        startingBurnStacks,
                        ref projectedBlock,
                        ref projectedSlowUnits,
                        ref requestedDraws,
                        out string effectError))
                {
                    error = $"Card effect at index {index} is invalid: {effectError}";
                    return false;
                }
            }

            plan = new CardEffectExecutionPlan(
                card,
                target,
                player,
                startingBlock,
                (int)requestedDraws);
            error = string.Empty;
            return true;
        }

        internal CardEffectExecutionResult ResolveExecutionPlan(
            CardEffectExecutionPlan plan)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            CardData data = plan.Card.Data;
            List<DamageResult> damageResults =
                new List<DamageResult>(data.Effects.Length);
            int blockGained = 0;
            int hitIndex = 0;
            for (int index = 0; index < data.Effects.Length; index++)
            {
                CardEffectData effect = data.Effects[index];
                bool targetBound =
                    effect.TargetRule == CardTargetRule.SelectedTarget;
                if (targetBound && plan.Target.IsDead)
                {
                    continue;
                }

                switch (effect.EffectType)
                {
                    case CardEffectType.Damage:
                        damageResults.Add(ResolveAttackDamage(
                            data,
                            plan.Target,
                            plan.Player,
                            CalculateFinalDirectDamage(effect.BaseValue, effect.FinalDamageMultiplier),
                            hitIndex++));
                        break;
                    case CardEffectType.GainBlock:
                    {
                        BlockGrantResult grant = _blockRuntime.Grant(
                            effect.BaseValue,
                            effect.BlockLifetimeUnits,
                            GetOptionalBlockCap(effect));
                        blockGained += grant.AppliedAmount;
                        break;
                    }
                    case CardEffectType.Draw:
                    case CardEffectType.DrawIfStatusPresentAtStart:
                        // Draw state was prepared before combat mutation and is committed
                        // atomically by CardBattleController.
                        break;
                    case CardEffectType.ApplyStatus:
                        ApplyStatusEffect(effect, plan.Target, data.Id);
                        break;
                    case CardEffectType.DamageFromBlock:
                    {
                        int damage = CalculateFormulaDamage(
                            effect.BaseValue,
                            plan.StartingBlock,
                            effect.Multiplier);
                        damage = CalculateFinalDirectDamage(
                            damage,
                            effect.FinalDamageMultiplier);
                        damageResults.Add(ResolveAttackDamage(
                            data,
                            plan.Target,
                            plan.Player,
                            damage,
                            hitIndex++));
                        break;
                    }
                    case CardEffectType.ConsumeBlock:
                        _blockRuntime.ConsumeAll();
                        break;
                    case CardEffectType.ExtendBlockLifetime:
                        _blockRuntime.ExtendLifetime(
                            effect.BaseValue,
                            effect.Limit);
                        break;
                    case CardEffectType.ArmAttackReaction:
                        _reactionRuntime.ArmBurn(effect.StackCount);
                        break;
                    case CardEffectType.TriggerStatus:
                        if (StatusEffects.TryTriggerBurn(
                                plan.Target,
                                _damageResolver,
                                out DamageResult burnDamage))
                        {
                            damageResults.Add(burnDamage);
                        }

                        break;
                    case CardEffectType.ConsumeStatusForDamage:
                    {
                        int consumed = StatusEffects.ConsumeBurn(plan.Target);
                        int damage = CalculateFormulaDamage(
                            baseValue: 0,
                            consumed,
                            effect.Multiplier);
                        damage = CalculateFinalDirectDamage(
                            damage,
                            effect.FinalDamageMultiplier);
                        damageResults.Add(ResolveAttackDamage(
                            data,
                            plan.Target,
                            plan.Player,
                            damage,
                            hitIndex++));
                        break;
                    }
                    default:
                        throw new InvalidOperationException(
                            $"Unsupported card effect type: {effect.EffectType}.");
                }
            }

            return new CardEffectExecutionResult(
                new ReadOnlyCollection<DamageResult>(damageResults),
                blockGained);
        }

        /// <summary>
        /// Resolves prevalidated damage effects in their definition order.
        /// </summary>
        public IReadOnlyList<DamageResult> ResolveDamageEffects(
            CardRuntime card,
            EnemyState target,
            CombatantState source = null)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }

            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            CardData data = card.Data;

            // Validate the complete effect list before applying damage so direct callers
            // cannot observe a partially resolved card when a later effect is unsupported.
            for (int i = 0; i < data.Effects.Length; i++)
            {
                CardEffectData effect = data.Effects[i];
                if (effect.EffectType != CardEffectType.Damage
                    || effect.TargetRule != CardTargetRule.SelectedTarget
                    || effect.BaseValue <= 0
                    || !TryCalculateFinalDirectDamage(
                        effect.BaseValue,
                        effect.FinalDamageMultiplier,
                        out int finalDamage)
                    || finalDamage <= 0)
                {
                    throw new InvalidOperationException(
                        $"Card effect at index {i} is not a supported selected-target damage effect.");
                }
            }

            List<DamageResult> results = new List<DamageResult>(data.Effects.Length);
            for (int i = 0; i < data.Effects.Length; i++)
            {
                CardEffectData effect = data.Effects[i];
                results.Add(ResolveAttackDamage(
                    data,
                    target,
                    source,
                    CalculateFinalDirectDamage(effect.BaseValue, effect.FinalDamageMultiplier),
                    i));
            }

            return new ReadOnlyCollection<DamageResult>(results);
        }

        /// <summary>
        /// Resolves a prevalidated attack card's damage and status effects in definition
        /// order. A lethal damage effect ends target-bound execution, but every effect is
        /// validated before the first mutation.
        /// </summary>
        public IReadOnlyList<DamageResult> ResolveAttackEffects(
            CardRuntime card,
            EnemyState target,
            CombatantState source = null)
        {
            if (!TryValidateAttackEffects(card, target, out string validationError))
            {
                throw new InvalidOperationException(validationError);
            }

            CardData data = card.Data;
            List<DamageResult> damageResults =
                new List<DamageResult>(data.Effects.Length);
            int hitIndex = 0;
            for (int effectIndex = 0;
                 effectIndex < data.Effects.Length && !target.IsDead;
                 effectIndex++)
            {
                CardEffectData effect = data.Effects[effectIndex];
                switch (effect.EffectType)
                {
                    case CardEffectType.Damage:
                    {
                        damageResults.Add(ResolveAttackDamage(
                            data,
                            target,
                            source,
                            CalculateFinalDirectDamage(effect.BaseValue, effect.FinalDamageMultiplier),
                            hitIndex));
                        hitIndex++;
                        break;
                    }
                    case CardEffectType.ApplyStatus:
                        ApplyStatusEffect(effect, target, data.Id);
                        break;
                    default:
                        // Complete validation above makes this branch unreachable.
                        throw new InvalidOperationException(
                            $"Card effect at index {effectIndex} became unsupported after validation.");
                }
            }

            return new ReadOnlyCollection<DamageResult>(damageResults);
        }

        /// <summary>
        /// Checks all target-bound attack effects, including cumulative status overflow,
        /// without changing card, deck, target, or status state.
        /// </summary>
        internal bool TryValidateAttackEffects(
            CardRuntime card,
            EnemyState target,
            out string error)
        {
            if (card == null)
            {
                error = "Attack card is missing.";
                return false;
            }

            if (target == null)
            {
                error = "Attack target is missing.";
                return false;
            }

            if (target.IsDead)
            {
                error = "Attack target is already dead.";
                return false;
            }

            CardEffectData[] effects = card.Data.Effects;
            if (effects == null || effects.Length == 0)
            {
                error = "Attack card requires at least one effect.";
                return false;
            }

            long projectedSlowUnits = GetRemainingStatusUnits(
                target,
                StatusEffects.SlowId);
            for (int index = 0; index < effects.Length; index++)
            {
                CardEffectData effect = effects[index];
                if (effect == null
                    || effect.TargetRule != CardTargetRule.SelectedTarget)
                {
                    error =
                        $"Card effect at index {index} is not a supported selected-target effect.";
                    return false;
                }

                switch (effect.EffectType)
                {
                    case CardEffectType.Damage:
                        if (effect.BaseValue <= 0)
                        {
                            error =
                                $"Card effect at index {index} requires positive damage.";
                            return false;
                        }

                        if (!TryCalculateFinalDirectDamage(
                                effect.BaseValue,
                                effect.FinalDamageMultiplier,
                                out int attackDamage)
                            || attackDamage <= 0)
                        {
                            error =
                                $"Card effect at index {index} has an invalid final damage multiplier or exceeds the supported range.";
                            return false;
                        }

                        break;
                    case CardEffectType.ApplyStatus:
                        if (!TryValidateStatusEffect(
                                effect,
                                ref projectedSlowUnits,
                                out string statusError))
                        {
                            error = $"Card effect at index {index} is invalid: {statusError}";
                            return false;
                        }

                        break;
                    default:
                        error =
                            $"Card effect at index {index} is unsupported by attack cards.";
                        return false;
                }
            }

            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Resolves prevalidated block effects in their definition order.
        /// </summary>
        public int ResolveBlockEffects(CardRuntime card, PlayerState target)
        {
            ValidateBlockEffects(card, target);

            CardData data = card.Data;
            int blockGained = 0;
            for (int i = 0; i < data.Effects.Length; i++)
            {
                CardEffectData effect = data.Effects[i];
                BlockGrantResult grant = _blockRuntime.Grant(
                    effect.BaseValue,
                    effect.BlockLifetimeUnits,
                    GetOptionalBlockCap(effect));
                blockGained += grant.AppliedAmount;
            }

            return blockGained;
        }

        public void ResolveStatusEffects(CardRuntime card, EnemyState target)
        {
            if (!TryValidateStatusEffects(card, target, out string validationError))
            {
                throw new InvalidOperationException(validationError);
            }

            foreach (CardEffectData effect in card.Data.Effects)
                ApplyStatusEffect(effect, target, card.Data.Id);
        }

        /// <summary>
        /// Prevalidates a status-only card, including cumulative slow-duration overflow.
        /// </summary>
        internal bool TryValidateStatusEffects(
            CardRuntime card,
            EnemyState target,
            out string error)
        {
            if (card == null)
            {
                error = "Status card is missing.";
                return false;
            }

            if (target == null)
            {
                error = "Status target is missing.";
                return false;
            }

            CardEffectData[] effects = card.Data.Effects;
            if (effects == null || effects.Length == 0)
            {
                error = "Status card requires at least one effect.";
                return false;
            }

            long projectedSlowUnits = GetRemainingStatusUnits(
                target,
                StatusEffects.SlowId);
            for (int index = 0; index < effects.Length; index++)
            {
                CardEffectData effect = effects[index];
                if (effect == null)
                {
                    error = $"Status effect at index {index} is missing.";
                    return false;
                }

                if (effect.EffectType != CardEffectType.ApplyStatus
                    || effect.TargetRule != CardTargetRule.SelectedTarget)
                {
                    error =
                        $"Status effect at index {index} is not a supported selected-target status effect.";
                    return false;
                }

                if (!TryValidateStatusEffect(
                        effect,
                        ref projectedSlowUnits,
                        out string statusError))
                {
                    error = $"Status effect at index {index} is invalid: {statusError}";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        internal void ValidateBlockEffects(CardRuntime card, PlayerState target)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }

            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            CardData data = card.Data;

            if (_blockRuntime == null
                || !ReferenceEquals(_blockRuntime.Owner, target))
            {
                throw new InvalidOperationException(
                    "Block effects require a runtime owned by the target.");
            }

            // Validate the complete effect list before applying block so direct callers
            // cannot observe a partially resolved card when a later effect is unsupported.
            long resultingBlock = target.Block;
            for (int i = 0; i < data.Effects.Length; i++)
            {
                CardEffectData effect = data.Effects[i];
                if (effect.EffectType != CardEffectType.GainBlock
                    || effect.TargetRule != CardTargetRule.Self
                    || effect.BaseValue <= 0
                    || effect.BlockLifetimeUnits < 1
                    || effect.BlockCap < 0)
                {
                    throw new InvalidOperationException(
                        $"Card effect at index {i} is not a supported self-target block effect.");
                }

                if (effect.BlockCap > 0)
                {
                    long available = Math.Max(
                        0L,
                        (long)effect.BlockCap - resultingBlock);
                    resultingBlock += Math.Min(effect.BaseValue, available);
                }
                else
                {
                    resultingBlock += effect.BaseValue;
                }
                if (resultingBlock > int.MaxValue)
                {
                    throw new InvalidOperationException(
                        $"Card effect at index {i} would exceed the supported block range.");
                }
            }
        }

        private static bool TryValidateStatusEffect(
            CardEffectData effect,
            ref long projectedSlowUnits,
            out string error)
        {
            if (!CardStatusEffectRules.TryNormalize(
                    effect,
                    out CardStatusEffectValues values,
                    out error))
            {
                return false;
            }

            if (values.StatusEffectId == StatusEffects.SlowId)
            {
                projectedSlowUnits += values.DurationUnits;
                if (projectedSlowUnits > int.MaxValue)
                {
                    error = "Slow duration would exceed the supported range.";
                    return false;
                }

                error = string.Empty;
                return true;
            }

            error = string.Empty;
            return true;
        }

        private static void ApplyStatusEffect(
            CardEffectData effect,
            EnemyState target,
            string sourceId)
        {
            if (!CardStatusEffectRules.TryNormalize(
                    effect,
                    out CardStatusEffectValues values,
                    out string error))
            {
                throw new InvalidOperationException(error);
            }

            if (values.StatusEffectId == StatusEffects.SlowId)
            {
                StatusEffects.ApplySlow(
                    target,
                    values.DurationUnits,
                    sourceId);
                return;
            }

            if (values.StatusEffectId == StatusEffects.BurnId)
            {
                StatusEffects.ApplyBurn(
                    target,
                    values.StackCount,
                    sourceId);
                return;
            }

            throw new InvalidOperationException(
                $"Unsupported status ID: {effect.StatusEffectId}.");
        }

        private static int GetRemainingStatusUnits(
            CombatantState target,
            string statusId)
        {
            for (int index = 0; index < target.StatusEffects.Count; index++)
            {
                StatusEffectRuntime effect = target.StatusEffects[index];
                if (effect.StatusEffectId == statusId
                    && effect.RemainingUnits > 0)
                {
                    return effect.RemainingUnits;
                }
            }

            return 0;
        }

        private bool TryValidateExecutionEffect(
            CardEffectData effect,
            EnemyState target,
            PlayerState player,
            int startingBlock,
            int startingBurnStacks,
            ref long projectedBlock,
            ref long projectedSlowUnits,
            ref long requestedDraws,
            out string error)
        {
            if (effect == null)
            {
                error = "Effect is missing.";
                return false;
            }

            switch (effect.EffectType)
            {
                case CardEffectType.Damage:
                    if (!RequiresSelectedTarget(effect, target, out error)
                        || effect.BaseValue <= 0)
                    {
                        error = string.IsNullOrEmpty(error)
                            ? "Damage must be positive."
                            : error;
                        return false;
                    }

                    if (!TryCalculateFinalDirectDamage(
                            effect.BaseValue,
                            effect.FinalDamageMultiplier,
                            out int directDamage)
                        || directDamage <= 0)
                    {
                        error = "Damage final multiplier is invalid or exceeds the supported range.";
                        return false;
                    }

                    break;
                case CardEffectType.GainBlock:
                    if (!RequiresSelf(effect, out error)
                        || effect.BaseValue <= 0
                        || effect.BlockLifetimeUnits < 1
                        || effect.BlockCap < 0
                        || _blockRuntime == null
                        || !ReferenceEquals(_blockRuntime.Owner, player))
                    {
                        error = string.IsNullOrEmpty(error)
                            ? "Block gain requires positive amount, valid lifetime/cap, and the player's Block runtime."
                            : error;
                        return false;
                    }

                    if (effect.BlockCap > 0)
                    {
                        long available = Math.Max(
                            0L,
                            (long)effect.BlockCap - projectedBlock);
                        projectedBlock += Math.Min(
                            effect.BaseValue,
                            available);
                    }
                    else
                    {
                        projectedBlock += effect.BaseValue;
                    }
                    if (projectedBlock > int.MaxValue)
                    {
                        error = "Block gain would overflow.";
                        return false;
                    }

                    break;
                case CardEffectType.Draw:
                    if (!RequiresSelf(effect, out error)
                        || effect.BaseValue <= 0)
                    {
                        error = string.IsNullOrEmpty(error)
                            ? "Draw count must be positive."
                            : error;
                        return false;
                    }

                    requestedDraws += effect.BaseValue;
                    break;
                case CardEffectType.ApplyStatus:
                    if (!RequiresSelectedTarget(effect, target, out error))
                    {
                        return false;
                    }

                    if (!TryValidateStatusEffect(
                            effect,
                            ref projectedSlowUnits,
                            out error))
                    {
                        return false;
                    }

                    break;
                case CardEffectType.DamageFromBlock:
                    if (!RequiresSelectedTarget(effect, target, out error)
                        || effect.Multiplier <= 0f)
                    {
                        error = string.IsNullOrEmpty(error)
                            ? "Block damage multiplier must be positive."
                            : error;
                        return false;
                    }

                    if (!TryCalculateFormulaDamage(
                            effect.BaseValue,
                            startingBlock,
                            effect.Multiplier,
                            out int blockFormulaDamage)
                        || !TryCalculateFinalDirectDamage(
                            blockFormulaDamage,
                            effect.FinalDamageMultiplier,
                            out int finalBlockDamage)
                        || finalBlockDamage <= 0)
                    {
                        error = "Block damage formula exceeds the supported range.";
                        return false;
                    }

                    break;
                case CardEffectType.ConsumeBlock:
                    if (!RequiresSelf(effect, out error))
                    {
                        return false;
                    }

                    if (_blockRuntime == null || startingBlock <= 0)
                    {
                        error = "Block consumption requires positive Block and a Block runtime.";
                        return false;
                    }

                    break;
                case CardEffectType.ExtendBlockLifetime:
                    if (!RequiresSelf(effect, out error))
                    {
                        return false;
                    }

                    if (_blockRuntime == null
                        || effect.BaseValue <= 0
                        || effect.Limit < 1)
                    {
                        error = "Block lifetime extension requires a runtime, positive units, and a positive cap.";
                        return false;
                    }

                    break;
                case CardEffectType.ArmAttackReaction:
                    if (!RequiresSelf(effect, out error))
                    {
                        return false;
                    }

                    if (_reactionRuntime == null
                        || effect.StatusEffectId != StatusEffects.BurnId
                        || effect.StackCount <= 0)
                    {
                        error = "Attack reaction requires a Burn reaction runtime and positive stacks.";
                        return false;
                    }

                    break;
                case CardEffectType.DrawIfStatusPresentAtStart:
                    if (!RequiresSelectedTarget(effect, target, out error)
                        || effect.StatusEffectId != StatusEffects.BurnId
                        || effect.BaseValue <= 0)
                    {
                        error = string.IsNullOrEmpty(error)
                            ? "Conditional draw requires a selected Burn target and positive draw count."
                            : error;
                        return false;
                    }

                    if (startingBurnStacks > 0)
                    {
                        requestedDraws += effect.BaseValue;
                    }

                    break;
                case CardEffectType.TriggerStatus:
                    if (!RequiresSelectedTarget(effect, target, out error)
                        || effect.StatusEffectId != StatusEffects.BurnId)
                    {
                        error = string.IsNullOrEmpty(error)
                            ? "Only immediate Burn trigger is supported."
                            : error;
                        return false;
                    }

                    break;
                case CardEffectType.ConsumeStatusForDamage:
                    if (!RequiresSelectedTarget(effect, target, out error)
                        || effect.StatusEffectId != StatusEffects.BurnId
                        || effect.Multiplier <= 0f
                        || startingBurnStacks <= 0)
                    {
                        error = string.IsNullOrEmpty(error)
                            ? "Burn consume damage requires existing Burn and a positive multiplier."
                            : error;
                        return false;
                    }

                    if (!TryCalculateFormulaDamage(
                            0,
                            startingBurnStacks,
                            effect.Multiplier,
                            out int burnFormulaDamage)
                        || !TryCalculateFinalDirectDamage(
                            burnFormulaDamage,
                            effect.FinalDamageMultiplier,
                            out int finalBurnDamage)
                        || finalBurnDamage <= 0)
                    {
                        error = "Burn consume formula exceeds the supported range.";
                        return false;
                    }

                    break;
                default:
                    error = $"Effect type {effect.EffectType} is unsupported.";
                    return false;
            }

            if (requestedDraws > int.MaxValue)
            {
                error = "Draw count would overflow.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private DamageResult ResolveAttackDamage(
            CardData card,
            EnemyState target,
            CombatantState player,
            int damage,
            int hitIndex)
        {
            float attackerDamageMultiplier = StatusEffects.HasSlow(player)
                ? StatusEffects.SlowMultiplier
                : 1f;
            DamageRequest request = new DamageRequest(
                card.Id,
                target.EnemyId,
                damage,
                hitIndex: hitIndex,
                attackerDamageMultiplier: attackerDamageMultiplier,
                tags: card.Tags);
            return _damageResolver.Resolve(in request, target, player);
        }

        internal static int CalculateFormulaDamage(
            int baseValue,
            int sourceValue,
            float multiplier)
        {
            if (!TryCalculateFormulaDamage(
                    baseValue,
                    sourceValue,
                    multiplier,
                    out int damage))
            {
                throw new InvalidOperationException(
                    "Card damage formula exceeds the supported range.");
            }

            return damage;
        }

        private static int CalculateFinalDirectDamage(
            int cardSpecificDamage,
            float finalDamageMultiplier)
        {
            if (!TryCalculateFinalDirectDamage(
                    cardSpecificDamage,
                    finalDamageMultiplier,
                    out int damage))
            {
                throw new InvalidOperationException(
                    "Card final damage multiplier is invalid or exceeds the supported range.");
            }

            return damage;
        }

        public static bool TryCalculateFinalDirectDamage(
            int cardSpecificDamage,
            float finalDamageMultiplier,
            out int finalDamage)
        {
            finalDamage = 0;
            if (cardSpecificDamage < 0
                || float.IsNaN(finalDamageMultiplier)
                || float.IsInfinity(finalDamageMultiplier)
                || finalDamageMultiplier < 0f)
            {
                return false;
            }

            double effectiveMultiplier = finalDamageMultiplier == 0f
                ? 1d
                : finalDamageMultiplier;
            double value = cardSpecificDamage * effectiveMultiplier;
            if (value > int.MaxValue)
            {
                return false;
            }

            finalDamage = (int)Math.Floor(value);
            return true;
        }

        internal static bool TryCalculateFormulaDamage(
            int baseValue,
            int sourceValue,
            float multiplier,
            out int damage)
        {
            damage = 0;
            if (baseValue < 0
                || sourceValue < 0
                || float.IsNaN(multiplier)
                || float.IsInfinity(multiplier)
                || multiplier < 0f)
            {
                return false;
            }

            double value = baseValue + (sourceValue * (double)multiplier);
            if (value > int.MaxValue)
            {
                return false;
            }

            damage = (int)Math.Floor(value);
            return damage > 0;
        }

        private static bool RequiresSelectedTarget(
            CardEffectData effect,
            EnemyState target,
            out string error)
        {
            if (effect.TargetRule != CardTargetRule.SelectedTarget
                || target == null)
            {
                error = "Effect requires a selected enemy target.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool RequiresSelf(
            CardEffectData effect,
            out string error)
        {
            if (effect.TargetRule != CardTargetRule.Self)
            {
                error = "Effect requires the player as target.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static int? GetOptionalBlockCap(CardEffectData effect)
        {
            return effect.BlockCap > 0 ? effect.BlockCap : (int?)null;
        }
    }
}
