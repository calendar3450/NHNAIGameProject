using System;
using UnityEngine;

namespace Game.Cards
{
    /// <summary>
    /// 카드 한 장의 표시 정보와 효과 구성을 보관하는 정적 데이터다.
    /// 전투 중 변하는 값은 이 객체에 저장하지 않는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Cards/Card Data", fileName = "Card_")]
    public sealed class CardData : ScriptableObject
    {
        public string Id;
        public string DisplayName;

        [TextArea]
        public string Description;

        [Range(0, 3)]
        public int Cost = 1;

        public CardType CardType;
        public CardTargetType TargetType;
        public CardEffectData[] Effects = Array.Empty<CardEffectData>();
        public CardRarity Rarity;
        public string[] Tags = Array.Empty<string>();
        public Sprite Artwork;

        /// <summary>
        /// Slot definitions are valid permanent-deck data, but cannot become runtime
        /// cards until a session resolver replaces them.
        /// </summary>
        public bool IsPlayable => CardType != global::Game.Cards.CardType.Slot;

        /// <summary>
        /// 콘텐츠 제작 오류를 확인하되 ScriptableObject의 값을 변경하지 않는다.
        /// 중첩 효과가 잘못된 경우 해당 배열 인덱스를 오류에 포함한다.
        /// </summary>
        public bool TryValidate(out string error)
        {
            if (string.IsNullOrWhiteSpace(Id))
            {
                error = "Id는 비어 있을 수 없습니다.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(DisplayName))
            {
                error = "DisplayName은 비어 있을 수 없습니다.";
                return false;
            }

            if (Cost < 0 || Cost > 3)
            {
                error = $"Cost는 0 이상 3 이하여야 합니다: {Cost}.";
                return false;
            }

            if (!Enum.IsDefined(typeof(CardType), CardType))
            {
                error = $"CardType 값이 정의되지 않았습니다: {(int)CardType}.";
                return false;
            }

            if (!Enum.IsDefined(typeof(CardTargetType), TargetType))
            {
                error = $"TargetType 값이 정의되지 않았습니다: {(int)TargetType}.";
                return false;
            }

            if (CardType == global::Game.Cards.CardType.Slot)
            {
                if (Cost != 0)
                {
                    error = $"Slot cards must have a cost of 0: {Cost}.";
                    return false;
                }

                if (Effects == null)
                {
                    error = "Slot card Effects cannot be null.";
                    return false;
                }

                if (Effects.Length != 0)
                {
                    error = "Slot cards cannot contain effects.";
                    return false;
                }
            }
            else if (Effects == null || Effects.Length == 0)
            {
                error = "Effects에는 하나 이상의 효과가 필요합니다.";
                return false;
            }

            for (int i = 0; Effects != null && i < Effects.Length; i++)
            {
                CardEffectData effect = Effects[i];
                if (effect == null)
                {
                    error = $"Effects[{i}]가 비어 있습니다.";
                    return false;
                }

                if (!effect.TryValidate(out string effectError))
                {
                    error = $"Effects[{i}] 검증 실패: {effectError}";
                    return false;
                }
            }

            if (!Enum.IsDefined(typeof(CardRarity), Rarity))
            {
                error = $"Rarity 값이 정의되지 않았습니다: {(int)Rarity}.";
                return false;
            }

            if (Tags == null)
            {
                error = "Tags 배열은 null일 수 없습니다.";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
