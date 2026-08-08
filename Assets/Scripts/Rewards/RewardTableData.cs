using Game.Cards;
using Game.Weapons;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// 보상 테이블 (CONTENT_DATA 9.1/9.2): 후보 슬롯 수, 슬롯별 카드 확률, 카드·총기 풀,
    /// 확정 총기 슬롯 수를 정의한다. 일반(3칸, 확정 0)과 보스(5칸, 확정 1)가 에셋으로 나뉜다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Reward Table Data", fileName = "RewardTable_")]
    public sealed class RewardTableData : ScriptableObject
    {
        public const string BasicDefenseCardId = "card.basic_defense";

        public string Id;

        [Tooltip("보상 후보로 등장할 수 있는 카드 풀 (세트 내 중복 불가)")]
        public CardData[] CardPool;

        [Tooltip("슬롯별 카드 등장 확률 — 나머지는 총기 (CONTENT_DATA 9.1의 0.95에서 0.75로 상향)")]
        [Range(0f, 1f)]
        public float CardProbability = 0.75f;

        [Tooltip("보상 후보 슬롯 수 (CONTENT_DATA 9.1: 3 / 9.2 보스: 5)")]
        [Min(1)]
        public int SlotCount = 3;

        [Tooltip("총기 슬롯에 등장할 무기 풀 (세트 내 중복 불가). 비우면 총기 슬롯은 빈칸(???)")]
        public WeaponData[] GunPool;

        [Tooltip("확률과 무관하게 총기가 확정 배정되는 슬롯 수 (CONTENT_DATA 9.2 보스: 1)")]
        [Min(0)]
        public int GuaranteedGunSlots = 0;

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

            var seenCardIds = new HashSet<string>(StringComparer.Ordinal);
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

                if (!seenCardIds.Add(CardPool[i].Id))
                {
                    error = $"CardPool[{i}]의 카드 ID가 중복되었습니다: {CardPool[i].Id}.";
                    return false;
                }
            }

            if (float.IsNaN(CardProbability)
                || CardProbability < 0f
                || CardProbability > 1f)
            {
                error = $"CardProbability는 0 이상 1 이하여야 합니다: {CardProbability}.";
                return false;
            }

            if (SlotCount < 1)
            {
                error = $"SlotCount는 1 이상이어야 합니다: {SlotCount}.";
                return false;
            }

            if (GunPool != null)
            {
                for (int i = 0; i < GunPool.Length; i++)
                {
                    if (GunPool[i] == null)
                    {
                        error = $"GunPool[{i}]가 비어 있습니다.";
                        return false;
                    }
                }
            }

            if (GuaranteedGunSlots < 0)
            {
                error = $"GuaranteedGunSlots는 0 이상이어야 합니다: {GuaranteedGunSlots}.";
                return false;
            }

            if (GuaranteedGunSlots + RewardRoller.MaxRemovalSlots > SlotCount)
            {
                error = $"GuaranteedGunSlots({GuaranteedGunSlots})와 제거 예약 슬롯({RewardRoller.MaxRemovalSlots})의 합이 SlotCount({SlotCount})를 초과합니다.";
                return false;
            }

            if (GuaranteedGunSlots > 0 && (GunPool == null || GunPool.Length == 0))
            {
                error = "확정 총기 슬롯을 쓰려면 GunPool에 무기가 하나 이상 필요합니다.";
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
                string.Equals(id, BasicDefenseCardId, StringComparison.Ordinal)
                || string.Equals(id, BasicAttackCardCatalog.SlotCardId, StringComparison.Ordinal)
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
