using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Game.Cards
{
    /// <summary>
    /// 런 전체에서 유지되는 플레이어 보유 카드 목록 (M7 보상).
    /// 카드 듀얼마다 새로 만들어지는 <see cref="DeckRuntime"/>과 달리 방 사이에서 살아남으며,
    /// 방 클리어 보상으로 선택한 카드가 여기에 누적된다.
    /// 추후 런 관리 객체가 생기면 소유권을 그쪽으로 이관한다.
    /// </summary>
    public sealed class PlayerDeck
    {
        private readonly List<CardData> _cards;

        public PlayerDeck(IEnumerable<CardData> initialCards)
        {
            if (initialCards == null)
            {
                throw new ArgumentNullException(nameof(initialCards));
            }

            _cards = new List<CardData>(initialCards);
            Cards = new ReadOnlyCollection<CardData>(_cards);
        }

        public IReadOnlyList<CardData> Cards { get; }

        public void Add(CardData card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }

            _cards.Add(card);
        }
    }
}
