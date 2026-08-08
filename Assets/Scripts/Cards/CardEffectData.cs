using System;
using UnityEngine;

namespace Game.Cards
{
    /// <summary>
    /// 카드 한 장을 구성하는 단일 정적 효과 데이터다.
    /// 실제 효과 적용은 후속 Card Resolver가 담당한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Cards/Card Effect Data", fileName = "CardEffect_")]
    public sealed class CardEffectData : ScriptableObject
    {
        public CardEffectType EffectType;

        [Min(0)]
        public int BaseValue;

        [Tooltip("GainBlock 효과가 선언하는 공유 Block 수명 단위.")]
        [Min(1)]
        public int BlockLifetimeUnits = 1;

        [Tooltip("GainBlock 상한. 0이면 상한을 적용하지 않습니다.")]
        [Min(0)]
        public int BlockCap;

        [Min(0f)]
        public float Duration;

        [Min(1)]
        public int StackCount = 1;

        [Min(0f)]
        public float Multiplier;

        [Tooltip("카드 고유 피해 계산 뒤 적용하는 최종 피해 배율. 0은 기존 데이터 호환을 위해 1로 처리합니다.")]
        [Min(0f)]
        public float FinalDamageMultiplier = 1f;

        [Min(0)]
        public int Limit;

        [Tooltip("ApplyStatus 효과가 적용할 상태 이상 ID.")]
        public string StatusEffectId;

        public CardTargetRule TargetRule;

        /// <summary>
        /// Inspector 속성을 우회해 생성된 데이터도 안전하게 검사한다.
        /// 검증은 값을 보정하지 않으며 첫 번째 오류를 반환한다.
        /// </summary>
        public bool TryValidate(out string error)
        {
            if (!Enum.IsDefined(typeof(CardEffectType), EffectType))
            {
                error = $"EffectType 값이 정의되지 않았습니다: {(int)EffectType}.";
                return false;
            }

            if (BaseValue < 0)
            {
                error = $"BaseValue는 0 이상이어야 합니다: {BaseValue}.";
                return false;
            }

            if (EffectType == CardEffectType.GainBlock)
            {
                if (BlockLifetimeUnits < 1)
                {
                    error = $"BlockLifetimeUnits must be at least 1: {BlockLifetimeUnits}.";
                    return false;
                }

                if (BlockCap < 0)
                {
                    error = $"BlockCap cannot be negative: {BlockCap}.";
                    return false;
                }
            }

            if (float.IsNaN(Duration)
                || float.IsInfinity(Duration)
                || Duration < 0f)
            {
                error = $"Duration은 유한한 0 이상의 값이어야 합니다: {Duration}.";
                return false;
            }

            if (StackCount < 1)
            {
                error = $"StackCount는 1 이상이어야 합니다: {StackCount}.";
                return false;
            }

            if (!Enum.IsDefined(typeof(CardTargetRule), TargetRule))
            {
                error = $"TargetRule 값이 정의되지 않았습니다: {(int)TargetRule}.";
                return false;
            }

            if (EffectType == CardEffectType.ApplyStatus
                && string.IsNullOrWhiteSpace(StatusEffectId))
            {
                error = "ApplyStatus에는 StatusEffectId가 필요합니다.";
                return false;
            }

            if (float.IsNaN(Multiplier)
                || float.IsInfinity(Multiplier)
                || Multiplier < 0f)
            {
                error = $"Multiplier는 유한한 0 이상의 값이어야 합니다: {Multiplier}.";
                return false;
            }

            if (float.IsNaN(FinalDamageMultiplier)
                || float.IsInfinity(FinalDamageMultiplier)
                || FinalDamageMultiplier < 0f)
            {
                error = $"FinalDamageMultiplier는 유한한 0 이상의 값이어야 합니다: {FinalDamageMultiplier}.";
                return false;
            }

            if (Limit < 0)
            {
                error = $"Limit은 0 이상이어야 합니다: {Limit}.";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
