using System;
using System.Collections.Generic;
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
            bool isContentComplete)
        {
            Category = category;
            Icon = icon;
            Value = value ?? string.Empty;
            Tooltip = tooltip ?? string.Empty;
            IsContentComplete = isContentComplete;
        }

        public IntentPresentationCategory Category { get; }
        public Sprite Icon { get; }
        public string Value { get; }
        public string Tooltip { get; }
        public bool IsContentComplete { get; }
    }

    /// <summary>Pure conversion from enemy action data to player-facing intent UI.</summary>
    public static class IntentPresentationMapper
    {
        private const string AttackTooltip = "적이 공격을 가하려 하고 있습니다.";
        private const string DefenseTooltip = "적이 방어 태세를 취하려 하고 있습니다.";
        private const string HarmfulTooltip = "적이 해로운 효과를 가하려 하고 있습니다.";
        private const string BeneficialTooltip = "적이 이로운 효과를 사용하려 하고 있습니다.";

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
                TooltipFor(category),
                isComplete);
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
                    // EnemyActionData currently has no status duration/stack fields.
                    return string.Empty;
                default:
                    return string.Empty;
            }
        }

        private static string TooltipFor(IntentPresentationCategory category)
        {
            switch (category)
            {
                case IntentPresentationCategory.Attack:
                    return AttackTooltip;
                case IntentPresentationCategory.Defense:
                    return DefenseTooltip;
                case IntentPresentationCategory.HarmfulStatus:
                    return HarmfulTooltip;
                case IntentPresentationCategory.BeneficialStatus:
                    return BeneficialTooltip;
                default:
                    return string.Empty;
            }
        }
    }
}
