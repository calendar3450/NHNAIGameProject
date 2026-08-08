using System;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using UnityEngine;

namespace Game.UI.Cards.Demo
{
    public enum IntentPresentationCategory
    {
        Unknown = 0,
        Attack = 1,
        Defense = 2,
        Prepare = 3,
        Slow = 4,
        Burn = 5,

        // Kept as aliases while regenerated catalog assets migrate to the
        // explicit Slow/Burn semantic keys.
        HarmfulStatus = Slow,
        BeneficialStatus = Burn,
        ModeSeal = 6
    }

    /// <summary>Semantic keys shared by legacy actions and card-pattern steps.</summary>
    public enum IntentPresentationKey
    {
        Attack = 0,
        Defense = 1,
        Prepare = 2,
        Slow = 3,
        Burn = 4,
        ModeSeal = 5
    }

    /// <summary>One icon/value item displayed for an enemy intent.</summary>
    public readonly struct IntentPresentationItem
    {
        public IntentPresentationItem(
            IntentPresentationCategory category,
            Sprite icon,
            string value,
            string tooltip,
            bool isContentComplete,
            Sprite secondaryIcon = null,
            string secondaryValue = null,
            string displayName = null)
        {
            Category = category;
            Icon = icon;
            Value = value ?? string.Empty;
            Tooltip = tooltip ?? string.Empty;
            IsContentComplete = isContentComplete;
            SecondaryIcon = secondaryIcon;
            SecondaryValue = secondaryValue ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
        }

        public IntentPresentationCategory Category { get; }
        public Sprite Icon { get; }
        public string Value { get; }
        public string Tooltip { get; }
        public bool IsContentComplete { get; }
        public Sprite SecondaryIcon { get; }
        public string SecondaryValue { get; }
        public string DisplayName { get; }
    }

    /// <summary>Pure conversion from enemy action data to player-facing intent UI.</summary>
    public static class IntentPresentationMapper
    {
        private const string MissingIntentTooltip =
            "적의 다음 행동을 확인할 수 없습니다.";

        public static IntentPresentationItem Map(
            EnemyActionData action,
            IntentPresentationCatalog catalog)
        {
            if (action == null)
            {
                return default;
            }

            IntentPresentationKey key = LegacyKey(action);
            if (catalog == null)
            {
                return new IntentPresentationItem(
                    CategoryFor(key),
                    null,
                    FormatValue(action),
                    FormatTooltip(action, CategoryFor(key)),
                    isContentComplete: false);
            }

            if (!TryResolve(
                    catalog,
                    key,
                    out IntentPresentationCategory category,
                    out Sprite icon))
            {
                return CreateFallback(catalog);
            }

            return new IntentPresentationItem(
                category,
                icon,
                FormatValue(action),
                FormatTooltip(action, category),
                isContentComplete: true);
        }

        public static IntentPresentationItem Map(
            EnemyCardPatternStepData action,
            EnemyIntentForecast forecast,
            IntentPresentationCatalog catalog)
        {
            if (action == null)
            {
                return default;
            }

            if (!TryCardActionKey(action, out IntentPresentationKey key))
            {
                return CreateFallback(catalog);
            }

            if (catalog == null)
            {
                return new IntentPresentationItem(
                    CategoryFor(key),
                    null,
                    FormatValue(action, forecast),
                    FormatTooltip(action, forecast),
                    isContentComplete: false,
                    displayName: action.DisplayName);
            }

            if (!TryResolve(
                    catalog,
                    key,
                    out IntentPresentationCategory category,
                    out Sprite icon))
            {
                return CreateFallback(catalog);
            }

            Sprite secondaryIcon = null;
            string secondaryValue = string.Empty;
            if (action.ActionType == EnemyCardActionType.AttackThenStatus)
            {
                if (!TryStatusKey(action.StatusEffectId, out IntentPresentationKey statusKey)
                    || !TryResolve(
                        catalog,
                        statusKey,
                        out _,
                        out secondaryIcon))
                {
                    return CreateFallback(catalog);
                }

                secondaryValue = $"{StatusName(action.StatusEffectId)} · {action.StatusAmount}";
            }

            return new IntentPresentationItem(
                category,
                icon,
                FormatValue(action, forecast),
                FormatTooltip(action, forecast),
                isContentComplete: true,
                secondaryIcon,
                secondaryValue,
                action.DisplayName);
        }

        private static bool TryResolve(
            IntentPresentationCatalog catalog,
            IntentPresentationKey key,
            out IntentPresentationCategory category,
            out Sprite icon)
        {
            if (catalog != null && catalog.TryResolve(key, out category, out icon))
            {
                return true;
            }

            category = IntentPresentationCategory.Unknown;
            icon = catalog == null ? null : catalog.FallbackIcon;
            return false;
        }

        private static IntentPresentationItem CreateFallback(
            IntentPresentationCatalog catalog)
        {
            return new IntentPresentationItem(
                IntentPresentationCategory.Unknown,
                catalog == null ? null : catalog.FallbackIcon,
                string.Empty,
                MissingIntentTooltip,
                isContentComplete: false);
        }

        private static IntentPresentationCategory CategoryFor(
            IntentPresentationKey key)
        {
            switch (key)
            {
                case IntentPresentationKey.Attack:
                    return IntentPresentationCategory.Attack;
                case IntentPresentationKey.Defense:
                    return IntentPresentationCategory.Defense;
                case IntentPresentationKey.Prepare:
                    return IntentPresentationCategory.Prepare;
                case IntentPresentationKey.Slow:
                    return IntentPresentationCategory.Slow;
                case IntentPresentationKey.Burn:
                    return IntentPresentationCategory.Burn;
                case IntentPresentationKey.ModeSeal:
                    return IntentPresentationCategory.ModeSeal;
                default:
                    return IntentPresentationCategory.Unknown;
            }
        }

        private static IntentPresentationKey LegacyKey(EnemyActionData action)
        {
            switch (action.IntentType)
            {
                case IntentType.Attack:
                    return IntentPresentationKey.Attack;
                case IntentType.Defend:
                    return IntentPresentationKey.Defense;
                case IntentType.ApplyStatus:
                    // Legacy actions only expose SlowTurnsOnHit, so their status
                    // intent remains the Slow family until that data is retired.
                    return IntentPresentationKey.Slow;
                default:
                    return IntentPresentationKey.Attack;
            }
        }

        private static bool TryCardActionKey(
            EnemyCardPatternStepData action,
            out IntentPresentationKey key)
        {
            switch (action.ActionType)
            {
                case EnemyCardActionType.Attack:
                case EnemyCardActionType.AttackThenStatus:
                    key = IntentPresentationKey.Attack;
                    return true;
                case EnemyCardActionType.Block:
                    key = IntentPresentationKey.Defense;
                    return true;
                case EnemyCardActionType.Prepare:
                    key = IntentPresentationKey.Prepare;
                    return true;
                case EnemyCardActionType.ApplyStatus:
                    return TryStatusKey(action.StatusEffectId, out key);
                case EnemyCardActionType.ModeSeal:
                    key = IntentPresentationKey.ModeSeal;
                    return true;
                default:
                    key = IntentPresentationKey.Attack;
                    return false;
            }
        }

        private static bool TryStatusKey(
            string statusEffectId,
            out IntentPresentationKey key)
        {
            if (statusEffectId == StatusEffects.SlowId)
            {
                key = IntentPresentationKey.Slow;
                return true;
            }

            if (statusEffectId == StatusEffects.BurnId)
            {
                key = IntentPresentationKey.Burn;
                return true;
            }

            key = IntentPresentationKey.Attack;
            return false;
        }

        private static string FormatValue(
            EnemyCardPatternStepData action,
            EnemyIntentForecast forecast)
        {
            switch (action.ActionType)
            {
                case EnemyCardActionType.Attack:
                case EnemyCardActionType.AttackThenStatus:
                    return forecast.HitCount > 1
                        ? $"{forecast.DamagePerHit} × {forecast.HitCount}"
                        : forecast.DamagePerHit.ToString();
                case EnemyCardActionType.Block:
                    return $"+{forecast.BlockGained}";
                case EnemyCardActionType.Prepare:
                    return "준비 중";
                case EnemyCardActionType.ApplyStatus:
                    return $"{StatusName(action.StatusEffectId)} · {action.StatusAmount}";
                case EnemyCardActionType.ModeSeal:
                    return $"{action.ModeSealCardTurns}턴";
                default:
                    return string.Empty;
            }
        }

        private static string FormatTooltip(
            EnemyCardPatternStepData action,
            EnemyIntentForecast forecast)
        {
            switch (action.ActionType)
            {
                case EnemyCardActionType.Attack:
                    return $"적이 피해 수치 {forecast.TotalDamage}으로 공격하려 합니다.";
                case EnemyCardActionType.AttackThenStatus:
                    return $"적이 피해 수치 {forecast.TotalDamage}으로 공격하고 "
                        + $"{StatusNameWithObjectParticle(action.StatusEffectId)} 적용하려 합니다.";
                case EnemyCardActionType.Block:
                    return "적이 방어를 준비 중입니다.";
                case EnemyCardActionType.Prepare:
                    return "적이 다음 행동을 준비 중입니다.";
                case EnemyCardActionType.ApplyStatus:
                    return $"적이 {StatusNameWithObjectParticle(action.StatusEffectId)} 적용하려 합니다.";
                case EnemyCardActionType.ModeSeal:
                    return $"{action.ModeSealCardTurns}회의 적 행동 동안 액션 모드 전환을 봉인합니다.";
                default:
                    return string.Empty;
            }
        }

        private static string StatusName(string statusEffectId)
        {
            if (statusEffectId == StatusEffects.SlowId)
            {
                return "둔화";
            }

            if (statusEffectId == StatusEffects.BurnId)
            {
                return "화상";
            }

            return statusEffectId ?? string.Empty;
        }

        private static string StatusNameWithObjectParticle(string statusEffectId)
        {
            string name = StatusName(statusEffectId);
            return statusEffectId == StatusEffects.BurnId
                ? name + "을"
                : name + "를";
        }

        private static string FormatValue(EnemyActionData action)
        {
            switch (action.IntentType)
            {
                case IntentType.Attack:
                    return action.HitCount > 1
                        ? $"{action.DamagePerHit} × {action.HitCount}"
                        : action.DamagePerHit.ToString();
                case IntentType.Defend:
                    return $"+{action.BlockAmount}";
                default:
                    return string.Empty;
            }
        }

        private static string FormatTooltip(
            EnemyActionData action,
            IntentPresentationCategory category)
        {
            switch (category)
            {
                case IntentPresentationCategory.Attack:
                    int total = Math.Max(0, action.DamagePerHit)
                        * Math.Max(0, action.HitCount);
                    return $"적이 피해 수치 {total}으로 공격하려 합니다.";
                case IntentPresentationCategory.Defense:
                    return "적이 방어를 준비 중입니다.";
                case IntentPresentationCategory.Slow:
                    return "적이 둔화를 적용하려 합니다.";
                case IntentPresentationCategory.Burn:
                    return "적이 화상을 적용하려 합니다.";
                default:
                    return string.Empty;
            }
        }
    }
}
