using System.Collections.Generic;
using Game.Cards;
using UnityEngine;

namespace Game.GameFlow
{
    /// <summary>
    /// 런(1회 플레이) 진행 상태 — 씬 재로드로 층을 전환해도 유지되어야 하는 값만 담는다
    /// (GAME_STATE_FLOW 22: FloorCompleted → NextFloor → RoomEntering).
    /// 층 이동은 씬을 다시 로드하므로 보유 덱을 여기 실어 다음 층의 CardDuelRunner가 이어받는다.
    /// 플레이 세션이 새로 시작되면 초기화된다 (도메인 리로드 비활성 설정도 지원).
    /// </summary>
    public static class RunProgress
    {
        private static List<CardData> _carriedDeck;

        /// <summary>현재 층 (1부터 시작).</summary>
        public static int CurrentFloor { get; private set; } = 1;

        /// <summary>다음 층으로 진행하며 보유 덱을 실어 보낸다. 덱이 null이면 다음 층은 시작 덱으로 시작한다.</summary>
        public static void AdvanceFloor(IEnumerable<CardData> deckCards)
        {
            CurrentFloor++;
            _carriedDeck = deckCards != null ? new List<CardData>(deckCards) : null;
        }

        /// <summary>실려 온 덱을 꺼내고 비운다 (1회 소비). 없으면 null.</summary>
        public static IReadOnlyList<CardData> ConsumeCarriedDeck()
        {
            List<CardData> carried = _carriedDeck;
            _carriedDeck = null;
            return carried;
        }

        public static void ResetRun()
        {
            CurrentFloor = 1;
            _carriedDeck = null;
        }

        // Enter Play Mode Options에서 도메인 리로드를 꺼도 매 플레이가 새 런으로 시작하게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlayModeStart()
        {
            ResetRun();
        }
    }
}
