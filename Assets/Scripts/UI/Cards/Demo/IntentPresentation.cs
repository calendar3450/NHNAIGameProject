using System;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using UnityEngine;

namespace Game.UI.Cards.Demo
{
    public enum IntentPresentationCategory
    {
        Unknown,
        Attack,
        Defense,
        HarmfulStatus,
        BeneficialStatus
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
            string secondaryValue = null)
        {
            Category = category;
            Icon = icon;
            Value = value ?? string.Empty;
            Tooltip = tooltip ?? string.Empty;
            IsContentComplete = isContentComplete;
            SecondaryIcon = secondaryIcon;
            SecondaryValue = secondaryValue ?? string.Empty;
        }

        public IntentPresentationCategory Category { get; }
        public Sprite Icon { get; }
        public string Value { get; }
        public string Tooltip { get; }
        public bool IsContentComplete { get; }
        public Sprite SecondaryIcon { get; }
        public string SecondaryValue { get; }
    }

    /// <summary>Pure conversion from enemy action data to player-facing intent UI.</summary>
    public static class IntentPresentationMapper
    {
        public static IntentPresentationItem Map(
            EnemyActionData action,
            IntentPresentationCatalog catalog)
        {
            if (action == null)
            {
                return default;
            }

            IntentPresentationCategory category =
                IntentPresentationCategory.Unknown;
            Sprite icon = null;
            bool isComplete = catalog != null
                && catalog.TryResolve(action.IntentType, out category, out icon);
            if (!isComplete && catalog == null)
            {
                category = IntentPresentationCategory.Unknown;
                icon = null;
            }

            return new IntentPresentationItem(
                category,
                icon,
                FormatValue(action),
                FormatTooltip(action, category),
                isComplete);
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

            IntentType catalogIntent = CatalogIntent(action.ActionType);
            IntentPresentationCategory category =
                IntentPresentationCategory.Unknown;
            Sprite icon = null;
            bool isComplete = action.ActionType == EnemyCardActionType.Prepare
                || (catalog != null
                    && catalog.TryResolve(catalogIntent, out category, out icon));
            Sprite secondaryIcon = null;
            string secondaryValue = string.Empty;
            if (action.ActionType == EnemyCardActionType.AttackThenStatus)
            {
                bool hasStatusIcon = catalog != null
                    && catalog.TryResolve(
                        IntentType.ApplyStatus,
                        out _,
                        out secondaryIcon);
                isComplete &= hasStatusIcon;
                secondaryValue = $"{StatusName(action.StatusEffectId)} · {action.StatusAmount}";
            }

            return new IntentPresentationItem(
                category,
                icon,
                FormatValue(action, forecast),
                FormatTooltip(action, forecast),
                isComplete,
                secondaryIcon,
                secondaryValue);
        }

        private static IntentType CatalogIntent(EnemyCardActionType actionType)
        {
            switch (actionType)
            {
                case EnemyCardActionType.Attack:
                case EnemyCardActionType.AttackThenStatus:
                    return IntentType.Attack;
                case EnemyCardActionType.Block:
                    return IntentType.Defend;
                case EnemyCardActionType.ApplyStatus:
                    return IntentType.ApplyStatus;
                default:
                    return IntentType.Attack;
            }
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
                case IntentType.ApplyStatus:
                    return string.Empty;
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
                case IntentPresentationCategory.HarmfulStatus:
                    return "적이 해로운 효과를 적용하려 합니다.";
                case IntentPresentationCategory.BeneficialStatus:
                    return "적이 이로운 효과를 적용하려 합니다.";
                default:
                    return string.Empty;
            }
        }
    }
}
