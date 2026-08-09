using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Infrastructure.Randomness;
using Game.Items;
using Game.Weapons;

namespace Game.Rewards
{
    /// <summary>
    /// 보상 후보 생성 (CONTENT_DATA 9.1/9.2): 확정 총기 슬롯을 먼저 무작위 위치에 배정한 뒤,
    /// 남은 슬롯마다 독립적으로 카드 확률을 굴린다. 카드·총기 모두 같은 세트 안에서
    /// 중복되지 않게 균등 선택한다. 총기 풀이 없으면(일반 테이블 기존 동작) 총기 슬롯은
    /// 빈칸으로 생성된다. 순수 로직 — <see cref="IRandomProvider"/> 주입으로
    /// EditMode 테스트에서 결정적으로 검증한다.
    /// </summary>
    public sealed class RewardRoller
    {
        public const int MaxRemovalSlots = 1;

        private readonly IRandomProvider _random;
        private readonly IReadOnlyList<CardData> _cardPool;
        private readonly IReadOnlyList<WeaponData> _gunPool;
        private readonly float _cardProbability;
        private readonly int _slotCount;
        private readonly int _guaranteedGunSlots;

        public RewardRoller(
            IRandomProvider random,
            IReadOnlyList<CardData> cardPool,
            float cardProbability,
            int slotCount)
            : this(random, cardPool, cardProbability, slotCount, gunPool: null, guaranteedGunSlots: 0)
        {
        }

        public RewardRoller(
            IRandomProvider random,
            IReadOnlyList<CardData> cardPool,
            float cardProbability,
            int slotCount,
            IReadOnlyList<WeaponData> gunPool,
            int guaranteedGunSlots)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _cardPool = cardPool ?? throw new ArgumentNullException(nameof(cardPool));

            if (cardPool.Count == 0)
            {
                throw new ArgumentException("카드 풀에는 하나 이상의 카드가 필요합니다.", nameof(cardPool));
            }

            var seenCardIds = new HashSet<string>(StringComparer.Ordinal);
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

                if (!seenCardIds.Add(cardPool[i].Id))
                {
                    throw new ArgumentException(
                        $"카드 풀 [{i}]의 카드 ID가 중복되었습니다: {cardPool[i].Id}.",
                        nameof(cardPool));
                }
            }

            if (gunPool != null)
            {
                for (int i = 0; i < gunPool.Count; i++)
                {
                    if (gunPool[i] == null)
                    {
                        throw new ArgumentException($"총기 풀 [{i}]가 비어 있습니다.", nameof(gunPool));
                    }
                }
            }

            if (float.IsNaN(cardProbability)
                || cardProbability < 0f
                || cardProbability > 1f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(cardProbability), cardProbability, "카드 확률은 0과 1 사이여야 합니다.");
            }

            if (slotCount < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(slotCount), slotCount, "슬롯 수는 1 이상이어야 합니다.");
            }

            if (guaranteedGunSlots < 0 || guaranteedGunSlots > slotCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(guaranteedGunSlots), guaranteedGunSlots,
                    $"확정 총기 슬롯 수는 0 이상 슬롯 수({slotCount}) 이하여야 합니다.");
            }

            if (guaranteedGunSlots > 0 && (gunPool == null || gunPool.Count == 0))
            {
                throw new ArgumentException(
                    "확정 총기 슬롯을 쓰려면 총기 풀에 무기가 하나 이상 필요합니다.", nameof(gunPool));
            }

            _gunPool = gunPool;
            _cardProbability = cardProbability;
            _slotCount = slotCount;
            _guaranteedGunSlots = guaranteedGunSlots;
        }

        /// <summary>
        /// 보상 후보를 슬롯 수만큼 생성한다. 확정 총기 슬롯이 먼저 무작위 위치에 배정되고,
        /// 나머지 슬롯은 카드 확률을 굴린다. 풀이 세트 도중 소진되면 카드 슬롯은 남은 총기로,
        /// 총기 슬롯은 남은 카드로 강등된다 (보상 내 중복 불가 규칙 유지). 두 풀이 모두
        /// 소진된 극단적인 경우에만 빈칸("???")이 남는다.
        /// </summary>
        public IReadOnlyList<RewardCandidate> Roll()
        {
            return Roll(includeRemoval: false);
        }

        public IReadOnlyList<RewardCandidate> Roll(bool includeRemoval)
        {
            int reservedSlotCount = _guaranteedGunSlots
                + (includeRemoval ? MaxRemovalSlots : 0);
            if (reservedSlotCount > _slotCount)
            {
                throw new InvalidOperationException(
                    $"Reserved reward slots ({reservedSlotCount}) exceed slot count ({_slotCount}).");
            }

            var candidates = new RewardCandidate[_slotCount];
            var remainingCards = new List<CardData>(_cardPool);
            var remainingGuns = _gunPool != null
                ? new List<WeaponData>(_gunPool)
                : new List<WeaponData>();

            // 확정 총기 슬롯 위치 — 미배정 슬롯 중 균등 선택 (CONTENT_DATA 9.2: 보스는 1개 보장)
            var isGuaranteedGunSlot = new bool[_slotCount];
            var openSlots = new List<int>(_slotCount);
            for (int slot = 0; slot < _slotCount; slot++)
            {
                openSlots.Add(slot);
            }

            if (includeRemoval)
            {
                int pick = NextIndex(openSlots.Count);
                int removalSlot = openSlots[pick];
                candidates[removalSlot] = RewardCandidate.ForCardRemoval();
                openSlots.RemoveAt(pick);
            }

            for (int i = 0; i < _guaranteedGunSlots; i++)
            {
                int pick = NextIndex(openSlots.Count);
                isGuaranteedGunSlot[openSlots[pick]] = true;
                openSlots.RemoveAt(pick);
            }

            for (int slot = 0; slot < _slotCount; slot++)
            {
                if (candidates[slot].Kind == RewardSlotKind.CardRemoval)
                {
                    continue;
                }

                if (isGuaranteedGunSlot[slot])
                {
                    candidates[slot] = TakeGunCardOrBlank(remainingGuns, remainingCards);
                    continue;
                }

                bool rolledCard = _random.Value < _cardProbability;
                if (rolledCard && remainingCards.Count > 0)
                {
                    candidates[slot] = TakeCard(remainingCards);
                }
                else
                {
                    // 총 굴림 또는 카드 풀 소진 — 남은 총기가 있으면 총기, 없으면 카드로 강등
                    candidates[slot] = TakeGunCardOrBlank(remainingGuns, remainingCards);
                }
            }

            return candidates;
        }

        private RewardCandidate TakeGunCardOrBlank(
            List<WeaponData> remainingGuns,
            List<CardData> remainingCards)
        {
            if (remainingGuns.Count > 0)
            {
                int index = NextIndex(remainingGuns.Count);
                var candidate = RewardCandidate.ForGun(new GunItem(remainingGuns[index]));
                remainingGuns.RemoveAt(index);
                return candidate;
            }

            // 총기 풀 소진 — 선택 불가한 빈칸("???") 대신 남은 카드를 내놓는다
            if (remainingCards.Count > 0)
            {
                return TakeCard(remainingCards);
            }

            return RewardCandidate.BlankGun();
        }

        private RewardCandidate TakeCard(List<CardData> remainingCards)
        {
            int index = NextIndex(remainingCards.Count);
            var candidate = RewardCandidate.ForCard(remainingCards[index]);
            remainingCards.RemoveAt(index);
            return candidate;
        }

        private int NextIndex(int countExclusive)
        {
            int index = _random.Range(0, countExclusive);
            if (index < 0 || index >= countExclusive)
            {
                throw new InvalidOperationException(
                    $"IRandomProvider가 [0, {countExclusive}) 밖의 값을 반환했습니다: {index}");
            }

            return index;
        }
    }
}
