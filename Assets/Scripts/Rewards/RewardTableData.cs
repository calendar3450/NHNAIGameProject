using Game.Cards;
using System;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// 일반 전투 보상 테이블 (CONTENT_DATA 9.1): 후보 슬롯 수와 슬롯별 카드 확률,
    /// 등장 가능한 카드 풀을 정의한다. 보스 보상 테이블(9.2)과 RewardTier는 후속 마일스톤.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Reward Table Data", fileName = "RewardTable_")]
    public sealed class RewardTableData : ScriptableObject
    {
        public string Id;

        [Tooltip("보상 후보로 등장할 수 있는 카드 풀 (세트 내 중복 불가)")]
        public CardData[] CardPool;

        [Tooltip("슬롯별 카드 등장 확률 — 나머지는 총기 (CONTENT_DATA 9.1: 0.75)")]
        [Range(0f, 1f)]
        public float CardProbability = 0.75f;

        [Tooltip("보상 후보 슬롯 수 (CONTENT_DATA 9.1: 3)")]
        [Min(1)]
        public int SlotCount = 3;

        /// <summary>콘텐츠 제작 오류를 확인하되 ScriptableObject의 값을 변경하지 않는다.</summary>
        public bool TryValidate(out string error)
        {
            if (string.IsNullOrWhiteSpace(Id))
            {
                error = "Id는 비어 있을 수 없습니다.";
                return false;
            }

            if (CardPool == null || CardPool.Length == 0)
            {
                error = "CardPool에는 하나 이상의 카드가 필요합니다.";
                return false;
            }

            for (int i = 0; i < CardPool.Length; i++)
            {
                if (CardPool[i] == null)
                {
                    error = $"CardPool[{i}]가 비어 있습니다.";
                    return false;
                }

                if (IsForbiddenRewardCard(CardPool[i], out string reason))
                {
                    error = $"CardPool[{i}]는 보상으로 사용할 수 없습니다: {reason}.";
                    return false;
                }
            }

            if (CardProbability < 0f || CardProbability > 1f)
            {
                error = $"CardProbability는 0 이상 1 이하여야 합니다: {CardProbability}.";
                return false;
            }

            if (SlotCount < 1)
            {
                error = $"SlotCount는 1 이상이어야 합니다: {SlotCount}.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        /// <summary>
        /// 영구 기본 공격 슬롯, 레거시 기본 공격, 세션 전용 무기 카드는
        /// 보상으로 덱 수량을 늘릴 수 없다.
        /// </summary>
        public static bool IsForbiddenRewardCard(CardData card, out string reason)
        {
            if (card == null)
            {
                reason = "카드가 비어 있음";
                return true;
            }

            string id = card.Id;
            bool isForbiddenId =
                string.Equals(id, BasicAttackCardCatalog.SlotCardId, StringComparison.Ordinal)
                || BasicAttackCardCatalog
                    .IsConcreteOrLegacyBasicAttackCardId(id);
            if (card.CardType == CardType.Slot || isForbiddenId)
            {
                reason = string.IsNullOrWhiteSpace(id) ? "Slot 카드" : id;
                return true;
            }

            reason = string.Empty;
            return false;
        }
    }
}
