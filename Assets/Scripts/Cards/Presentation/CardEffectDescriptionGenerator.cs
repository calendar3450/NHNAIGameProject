using System;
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

            StringBuilder builder = new StringBuilder();
            for (int index = 0; index < card.Effects.Length; index++)
            {
                if (!TryGenerateEffect(
                        card.Effects[index],
                        out string sentence,
                        out string effectError))
                {
                    error = $"Effects[{index}] description failed: {effectError}";
                    description = string.Empty;
                    return false;
                }

                if (builder.Length > 0)
                {
                    // Keep serialized/UI output deterministic across editor platforms.
                    builder.Append('\n');
                }

                builder.Append(sentence);
            }

            description = builder.ToString();
            error = string.Empty;
            return true;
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

                    sentence = $"{damageTarget} {effect.BaseValue} 피해를 줍니다.";
                    error = string.Empty;
                    return true;

                case CardEffectType.GainBlock:
                    if (effect.TargetRule != CardTargetRule.Self
                        || effect.BaseValue <= 0)
                    {
                        error = "GainBlock requires a positive value and Self target.";
                        return false;
                    }

                    sentence = $"방어도를 {effect.BaseValue} 얻습니다.";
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

                    sentence = effect.BaseValue > 0
                        ? $"적에게 {effect.BaseValue} + 현재 방어도의 {FormatPercent(effect.Multiplier)}만큼 피해를 줍니다."
                        : $"적에게 현재 방어도의 {FormatPercent(effect.Multiplier)}만큼 피해를 줍니다.";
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
