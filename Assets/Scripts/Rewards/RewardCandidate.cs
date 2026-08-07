using System;
using Game.Cards;
using Game.Items;

namespace Game.Rewards
{
    /// <summary>
    /// 보상 후보 한 슬롯 (CONTENT_DATA 9.1). 카드 슬롯은 <see cref="Card"/>를,
    /// 총기 슬롯은 <see cref="Item"/>을 갖는다. 획득 가능한 총기 풀이 아직 없어
    /// 현재 총기 슬롯은 항상 <see cref="Item"/> == null인 빈 슬롯("???")으로 생성된다.
    /// </summary>
    public readonly struct RewardCandidate
    {
        private RewardCandidate(RewardSlotKind kind, CardData card, IItem item)
        {
            Kind = kind;
            Card = card;
            Item = item;
        }

        public RewardSlotKind Kind { get; }

        /// <summary>Kind == Card일 때만 non-null.</summary>
        public CardData Card { get; }

        /// <summary>Kind == Gun이고 획득 가능한 총기가 생기면 non-null. 현재는 항상 null.</summary>
        public IItem Item { get; }

        /// <summary>빈 총기 슬롯은 선택할 수 없다 (요구사항: 빈칸 표시).</summary>
        public bool IsSelectable =>
            (Kind == RewardSlotKind.Card && Card != null)
            || (Kind == RewardSlotKind.Gun && Item != null)
            || Kind == RewardSlotKind.CardRemoval;

        public static RewardCandidate ForCard(CardData card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }

            return new RewardCandidate(RewardSlotKind.Card, card, null);
        }

        /// <summary>현재 총기 슬롯 표현 — 획득 가능한 총기가 없어 빈칸으로 만든다.</summary>
        public static RewardCandidate BlankGun()
        {
            return new RewardCandidate(RewardSlotKind.Gun, null, null);
        }

        /// <summary>미래 확장용 — 총기 풀이 생기면 롤러가 이 팩토리를 사용한다.</summary>
        public static RewardCandidate ForGun(IItem item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            return new RewardCandidate(RewardSlotKind.Gun, null, item);
        }

        public static RewardCandidate ForCardRemoval()
        {
            return new RewardCandidate(RewardSlotKind.CardRemoval, null, null);
        }
    }
}
