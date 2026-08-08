using System;
using System.Globalization;
using System.Text;
using Game.UI.Cards.Demo;

namespace Game.Cards.Presentation
{
    /// <summary>
    /// 직렬화된 legacy Description 대신 CardEffectData 순서로 한글 설명을 만든다.
    /// </summary>
    public sealed class CardEffectDescriptionGenerator
    {
        private readonly IStatusEffectPresentationLookup _statusLookup;

        public CardEffectDescriptionGenerator(
            IStatusEffectPresentationLookup statusLookup)
        {
            _statusLookup = statusLookup
                ?? throw new ArgumentNullException(nameof(statusLookup));
        }

        public bool TryGenerate(
            CardData card,
            out string description,
            out string error)
        {
            description = string.Empty;
            if (card == null)
            {
                error = "Card data is missing.";
                return false;
            }

            if (card.Effects == null || card.Effects.Length == 0)
            {
                error = "Card requires at least one effect description.";
                return false;
            }

            if (string.Equals(card.Id, "card.snipe", StringComparison.Ordinal))
            {
                return TryGenerateDecisiveShot(card, out description, out error);
            }

            StringBuilder builder = new StringBuilder();
            bool hasPriorTargetDamage = false;
            for (int index = 0; index < card.Effects.Length; index++)
            {
                CardEffectData effect = card.Effects[index];
                if (!TryGenerateEffect(
                        effect,
                        out string sentence,
                        out string effectError))
                {
                    error = $"Effects[{index}] description failed: {effectError}";
                    description = string.Empty;
                    return false;
                }

                if (hasPriorTargetDamage
                    && effect.TargetRule == CardTargetRule.SelectedTarget)
                {
                    sentence = "앞선 피해 후 대상이 살아남으면, " + sentence;
                }

                if (builder.Length > 0)
                {
                    // Keep serialized/UI output deterministic across editor platforms.
                    builder.Append('\n');
                }

                builder.Append(sentence);
                hasPriorTargetDamage |= IsDirectDamageEffect(effect);
            }

            description = ApplyApprovedCompactDescription(card, builder.ToString());
            error = string.Empty;
            return true;
        }

        private static string ApplyApprovedCompactDescription(
            CardData card,
            string generated)
        {
            switch (card.Id)
            {
                case "card.slow":
                case "card.incendiary_round":
                case "card.basic_attack.flamethrower":
                    return generated.Replace(
                        " 피해를 줍니다.\n앞선 피해 후 대상이 살아남으면, 적에게 ",
                        " 피해를 주고 ");

                case "card.ignite":
                    return "적에게 3 피해를 주고 화상을 즉시 한 번 발동합니다.";

                case "card.fuel_injection":
                    return generated.Replace(
                        "대상이 사용 전 화상 상태였다면",
                        "적이 화상 상태였다면");

                case "card.shield_throw":
                    return "방어도를 모두 소모하여, 적에게 현재 방어도 x2 만큼의 피해를 줍니다.";

                case "card.flame_shield":
                    return "방어도를 4 얻고, 적이 공격 시 화상 2를 부여합니다.";

                case "card.ballistic_plate_upgrade":
                    return "방어도를 5 얻고 다음 턴에도 방어도를 유지합니다.";

                case "card.incinerate":
                    return "대상의 화상을 모두 소모하고, 소모한 수치의 7배만큼 피해를 줍니다.";

                default:
                    return generated;
            }
        }

        private bool TryGenerateEffect(
            CardEffectData effect,
            out string sentence,
            out string error)
        {
            sentence = string.Empty;
            if (effect == null)
            {
                error = "Effect is missing.";
                return false;
            }

            switch (effect.EffectType)
            {
                case CardEffectType.Damage:
                    if (effect.BaseValue <= 0
                        || !TryGetTargetPrefix(
                            effect.TargetRule,
                            allowSelf: false,
                            out string damageTarget))
                    {
                        error = "Damage requires a positive value and an enemy target.";
                        return false;
                    }

                    if (!CardEffectResolver.TryCalculateFinalDirectDamage(
                            effect.BaseValue,
                            effect.FinalDamageMultiplier,
                            out int finalDamage)
                        || finalDamage <= 0)
                    {
                        error = "Damage final multiplier is invalid or exceeds the supported range.";
                        return false;
                    }

                    sentence = $"{damageTarget} {finalDamage} 피해를 줍니다.";
                    error = string.Empty;
                    return true;

                case CardEffectType.GainBlock:
                    if (effect.TargetRule != CardTargetRule.Self
                        || effect.BaseValue <= 0
                        || effect.BlockLifetimeUnits < 1
                        || effect.BlockCap < 0)
                    {
                        error = "GainBlock requires a positive value and Self target.";
                        return false;
                    }

                    if (effect.BlockCap > 0 && effect.BlockLifetimeUnits > 1)
                    {
                        sentence =
                            $"방어도를 최대 {effect.BlockCap}까지 {effect.BaseValue} 얻고, "
                            + $"방어도 수명을 최소 {effect.BlockLifetimeUnits}단위로 갱신합니다.";
                    }
                    else if (effect.BlockCap > 0)
                    {
                        sentence =
                            $"방어도를 최대 {effect.BlockCap}까지 {effect.BaseValue} 얻습니다.";
                    }
                    else if (effect.BlockLifetimeUnits > 1)
                    {
                        sentence =
                            $"방어도를 {effect.BaseValue} 얻고, "
                            + $"방어도 수명을 최소 {effect.BlockLifetimeUnits}단위로 갱신합니다.";
                    }
                    else
                    {
                        sentence = $"방어도를 {effect.BaseValue} 얻습니다.";
                    }
                    error = string.Empty;
                    return true;

                case CardEffectType.Draw:
                    if (effect.TargetRule != CardTargetRule.Self
                        || effect.BaseValue <= 0)
                    {
                        error = "Draw requires a positive value and Self target.";
                        return false;
                    }

                    sentence = $"카드를 {effect.BaseValue}장 뽑습니다.";
                    error = string.Empty;
                    return true;

                case CardEffectType.ApplyStatus:
                    return TryGenerateStatus(effect, out sentence, out error);

                case CardEffectType.DamageFromBlock:
                    if (effect.TargetRule != CardTargetRule.SelectedTarget
                        || effect.Multiplier <= 0f)
                    {
                        error = "DamageFromBlock requires an enemy target and positive multiplier.";
                        return false;
                    }

                    string blockContribution = FormatBlockContribution(
                        effect.Multiplier);
                    sentence = effect.BaseValue > 0
                        ? $"적에게 {effect.BaseValue} + {blockContribution}만큼 피해를 줍니다."
                        : $"적에게 {blockContribution}만큼 피해를 줍니다.";
                    if (!TryAppendFinalMultiplierRule(
                            effect.FinalDamageMultiplier,
                            ref sentence,
                            out error))
                    {
                        return false;
                    }
                    error = string.Empty;
                    return true;

                case CardEffectType.ConsumeBlock:
                    if (effect.TargetRule != CardTargetRule.Self)
                    {
                        error = "ConsumeBlock requires Self target.";
                        return false;
                    }

                    sentence = "현재 방어도를 모두 소모합니다.";
                    error = string.Empty;
                    return true;

                case CardEffectType.ExtendBlockLifetime:
                    if (effect.TargetRule != CardTargetRule.Self
                        || effect.BaseValue <= 0
                        || effect.Limit <= 0)
                    {
                        error = "ExtendBlockLifetime requires positive units and cap.";
                        return false;
                    }

                    sentence =
                        $"방어도 수명을 {effect.BaseValue} 늘립니다. 최대 {effect.Limit}입니다.";
                    error = string.Empty;
                    return true;

                case CardEffectType.ArmAttackReaction:
                    if (effect.TargetRule != CardTargetRule.Self
                        || effect.StatusEffectId != Game.Core.Runtime.StatusEffects.BurnId)
                    {
                        error = "ArmAttackReaction supports only a self Burn reaction.";
                        return false;
                    }

                    sentence =
                        $"다음 적 행동의 첫 공격 후 공격자에게 화상을 {effect.StackCount} 부여합니다.";
                    error = string.Empty;
                    return true;

                case CardEffectType.DrawIfStatusPresentAtStart:
                    if (effect.TargetRule != CardTargetRule.SelectedTarget
                        || effect.BaseValue <= 0)
                    {
                        error = "Conditional draw requires an enemy target and positive count.";
                        return false;
                    }

                    sentence =
                        $"대상이 사용 전 화상 상태였다면 카드를 {effect.BaseValue}장 뽑습니다.";
                    error = string.Empty;
                    return true;

                case CardEffectType.TriggerStatus:
                    if (effect.TargetRule != CardTargetRule.SelectedTarget)
                    {
                        error = "TriggerStatus requires an enemy target.";
                        return false;
                    }

                    sentence = "대상의 화상을 즉시 한 번 발동시킵니다.";
                    error = string.Empty;
                    return true;

                case CardEffectType.ConsumeStatusForDamage:
                    if (effect.TargetRule != CardTargetRule.SelectedTarget
                        || effect.Multiplier <= 0f)
                    {
                        error = "ConsumeStatusForDamage requires an enemy target and positive multiplier.";
                        return false;
                    }

                    sentence =
                        $"대상의 화상을 모두 소모하고 소모한 수치의 {effect.Multiplier:0.##}배만큼 피해를 줍니다.";
                    if (!TryAppendFinalMultiplierRule(
                            effect.FinalDamageMultiplier,
                            ref sentence,
                            out error))
                    {
                        return false;
                    }
                    error = string.Empty;
                    return true;

                case CardEffectType.ModifyActionMode:
                    error = "ModifyActionMode is not supported by the demo.";
                    return false;

                default:
                    error = $"Unsupported effect type: {effect.EffectType}.";
                    return false;
            }
        }

        private bool TryGenerateStatus(
            CardEffectData effect,
            out string sentence,
            out string error)
        {
            sentence = string.Empty;
            if (!TryGetTargetPrefix(
                    effect.TargetRule,
                    allowSelf: true,
                    out string target))
            {
                error = "ApplyStatus has an unsupported target.";
                return false;
            }

            if (!CardStatusEffectRules.TryNormalize(
                    effect,
                    out CardStatusEffectValues values,
                    out error))
            {
                return false;
            }

            if (!_statusLookup.TryGetPresentation(
                    values.StatusEffectId,
                    out StatusEffectPresentationData presentation))
            {
                error =
                    $"Status presentation is missing: {values.StatusEffectId}.";
                return false;
            }

            bool usesInlineSprite =
                values.StatusEffectId == Game.Core.Runtime.StatusEffects.BurnId;
            if (string.IsNullOrWhiteSpace(presentation.DisplayName)
                || (usesInlineSprite
                    && string.IsNullOrWhiteSpace(presentation.InlineSpriteName)))
            {
                error =
                    $"Status presentation is incomplete: {values.StatusEffectId}.";
                return false;
            }

            string display = usesInlineSprite
                ? $"{presentation.DisplayName}{presentation.InlineSpriteTag}"
                : presentation.DisplayName;
            if (values.StatusEffectId == Game.Core.Runtime.StatusEffects.BurnId)
            {
                sentence =
                    $"{target} {display}을 {values.StackCount} 부여합니다.";
            }
            else
            {
                sentence =
                    $"{target} {display}를 {values.DurationUnits}턴 동안 적용합니다.";
            }

            error = string.Empty;
            return true;
        }

        private static string FormatPercent(float multiplier)
        {
            return $"{multiplier * 100f:0.##}%";
        }

        private static string FormatBlockContribution(float multiplier)
        {
            if (multiplier == 1f)
            {
                return "현재 방어도";
            }

            if (multiplier == 2f)
            {
                return "현재 방어도 × 2";
            }

            return $"현재 방어도의 {FormatPercent(multiplier)}";
        }

        private static bool TryAppendFinalMultiplierRule(
            float serializedMultiplier,
            ref string sentence,
            out string error)
        {
            if (float.IsNaN(serializedMultiplier)
                || float.IsInfinity(serializedMultiplier)
                || serializedMultiplier < 0f)
            {
                error = "Final damage multiplier must be finite and non-negative.";
                return false;
            }

            float effectiveMultiplier = serializedMultiplier == 0f
                ? 1f
                : serializedMultiplier;
            if (effectiveMultiplier != 1f)
            {
                string formatted = effectiveMultiplier.ToString(
                    "0.##",
                    CultureInfo.InvariantCulture);
                sentence +=
                    $" 카드 고유 산식 계산 후 {formatted}배하고 소수점은 버립니다.";
            }

            error = string.Empty;
            return true;
        }

        private static bool IsDirectDamageEffect(CardEffectData effect)
        {
            return effect != null
                   && effect.TargetRule == CardTargetRule.SelectedTarget
                   && (effect.EffectType == CardEffectType.Damage
                       || effect.EffectType == CardEffectType.DamageFromBlock
                       || effect.EffectType == CardEffectType.ConsumeStatusForDamage);
        }

        private static bool TryGenerateDecisiveShot(
            CardData card,
            out string description,
            out string error)
        {
            description = string.Empty;
            error = string.Empty;
            if (card.Effects.Length != 1
                || card.Effects[0] == null
                || card.Effects[0].EffectType != CardEffectType.Damage
                || card.Effects[0].TargetRule != CardTargetRule.SelectedTarget
                || !CardEffectResolver.TryCalculateFinalDirectDamage(
                    card.Effects[0].BaseValue,
                    card.Effects[0].FinalDamageMultiplier,
                    out int finalDamage)
                || finalDamage <= 0)
            {
                error =
                    "card.snipe requires one valid selected-target damage effect.";
                return false;
            }

            description = $"신중하게 노린 한 발로 피해를 {finalDamage} 줍니다.";
            return true;
        }

        private static bool TryGetTargetPrefix(
            CardTargetRule targetRule,
            bool allowSelf,
            out string target)
        {
            switch (targetRule)
            {
                case CardTargetRule.SelectedTarget:
                    target = "적에게";
                    return true;
                case CardTargetRule.AllEnemies:
                    target = "모든 적에게";
                    return true;
                case CardTargetRule.Self when allowSelf:
                    target = "자신에게";
                    return true;
                default:
                    target = string.Empty;
                    return false;
            }
        }
    }
}
