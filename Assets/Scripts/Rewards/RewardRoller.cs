using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Infrastructure.Randomness;

namespace Game.Rewards
{
    /// <summary>
    /// 보상 후보 생성 (CONTENT_DATA 9.1): 슬롯마다 독립적으로 카드 75% / 총기 25%를 굴리고,
    /// 카드는 같은 세트 안에서 중복되지 않게 균등 선택한다. 총기 슬롯은 획득 가능한 총기가
    /// 아직 없어 빈 슬롯으로 생성한다. 순수 로직 — <see cref="IRandomProvider"/> 주입으로
    /// EditMode 테스트에서 결정적으로 검증한다.
    /// </summary>
    public sealed class RewardRoller
    {
        private readonly IRandomProvider _random;
        private readonly IReadOnlyList<CardData> _cardPool;
        private readonly float _cardProbability;
        private readonly int _slotCount;

        public RewardRoller(
            IRandomProvider random,
            IReadOnlyList<CardData> cardPool,
            float cardProbability,
            int slotCount)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _cardPool = cardPool ?? throw new ArgumentNullException(nameof(cardPool));

            if (cardPool.Count == 0)
            {
                throw new ArgumentException("카드 풀에는 하나 이상의 카드가 필요합니다.", nameof(cardPool));
            }

            for (int i = 0; i < cardPool.Count; i++)
            {
                if (cardPool[i] == null)
                {
                    throw new ArgumentException($"카드 풀 [{i}]가 비어 있습니다.", nameof(cardPool));
                }

                if (RewardTableData.IsForbiddenRewardCard(
                        cardPool[i],
                        out string reason))
                {
                    throw new ArgumentException(
                        $"카드 풀 [{i}]는 보상으로 사용할 수 없습니다: {reason}.",
                        nameof(cardPool));
                }
            }

            if (cardProbability < 0f || cardProbability > 1f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(cardProbability), cardProbability, "카드 확률은 0과 1 사이여야 합니다.");
            }

            if (slotCount < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(slotCount), slotCount, "슬롯 수는 1 이상이어야 합니다.");
            }

            _cardProbability = cardProbability;
            _slotCount = slotCount;
        }

        /// <summary>
        /// 보상 후보를 슬롯 수만큼 생성한다. 카드 풀이 세트 도중 소진되면
        /// 남은 카드 슬롯은 빈 총기 슬롯으로 강등된다 (보상 내 중복 불가 규칙 유지).
        /// </summary>
        public IReadOnlyList<RewardCandidate> Roll()
        {
            var candidates = new RewardCandidate[_slotCount];
            var remainingCards = new List<CardData>(_cardPool);

            for (int slot = 0; slot < _slotCount; slot++)
            {
                bool rolledCard = _random.Value < _cardProbability;
                if (rolledCard && remainingCards.Count > 0)
                {
                    int index = _random.Range(0, remainingCards.Count);
                    if (index < 0 || index >= remainingCards.Count)
                    {
                        throw new InvalidOperationException(
                            $"IRandomProvider가 [0, {remainingCards.Count}) 밖의 값을 반환했습니다: {index}");
                    }

                    candidates[slot] = RewardCandidate.ForCard(remainingCards[index]);
                    remainingCards.RemoveAt(index);
                }
                else
                {
                    candidates[slot] = RewardCandidate.BlankGun();
                }
            }

            return candidates;
        }
    }
}
