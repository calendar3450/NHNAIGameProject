using System;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.UI.Cards;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 카드 1:1 대결 세션 조립자 (MODE-005 배선 + CARD-009 세션 재초기화).
    /// 카드 모드 진입마다 덱을 새로 구성·셔플하고(TECH 34.3 순서), 카드 런타임과 HUD를 연결한다.
    /// 판정·턴 진행은 CardTurnController/CardBattleController(개발자 A 구현)가 소유하며
    /// 이 클래스는 수명주기(시작·종료)만 관리한다.
    /// </summary>
    public sealed class CardDuelRunner : MonoBehaviour
    {
        [SerializeField] private CardBattleHudPresenter _hud;

        [Tooltip("시작 덱 구성 — 런 시작 시 PlayerDeck의 시드가 되며, 이후 보상 카드가 누적된다 (중복 참조 = 같은 카드 여러 장)")]
        [SerializeField] private CardData[] _deckComposition;

        private readonly DamageResolver _damageResolver = new DamageResolver();
        private PlayerDeck _playerDeck;
        private DeckRuntime _deck;
        private CardBattleController _cardBattle;
        private CardTurnController _turn;

        public bool IsRunning { get; private set; }

        /// <summary>현재 세션의 덱. 세션 밖에서는 null — 에너지 조회(복귀 조건)에 사용된다.</summary>
        public DeckRuntime Deck => _deck;

        /// <summary>런 전체에서 유지되는 보유 카드 목록. 보상 카드는 여기에 추가된다 (M7).</summary>
        public PlayerDeck PlayerDeck => _playerDeck;

        private void Awake()
        {
            _playerDeck = new PlayerDeck(_deckComposition ?? Array.Empty<CardData>());
        }

        /// <summary>
        /// 카드 대결을 시작한다. 호출 전에 context.CurrentBattleMode == CardMode,
        /// SelectedCardTarget이 설정돼 있어야 한다 (CardTurnController 검증 조건).
        /// </summary>
        public bool StartDuel(BattleContext context, EnemyActionData enemyAction)
        {
            if (context == null || enemyAction == null)
            {
                Debug.LogError("[CardDuelRunner] context 또는 적 행동(EnemyActionData)이 없습니다", this);
                return false;
            }

            if (_hud == null || _playerDeck == null || _playerDeck.Cards.Count == 0)
            {
                Debug.LogError("[CardDuelRunner] HUD 또는 덱 구성 미설정 — 씬 셋업 메뉴를 다시 실행하세요", this);
                return false;
            }

            // CARD-009: 재구성 → 셔플 → 완료 턴 0 (첫 손패 드로우·에너지는 StartTurn이 수행)
            _deck = new DeckRuntime(_playerDeck.Cards);
            _deck.ShuffleDrawPile();
            context.CardModeCompletedTurns = 0;

            _cardBattle = new CardBattleController(context, _deck, new CardEffectResolver(_damageResolver));
            _turn = new CardTurnController(context, _deck, enemyAction, new EnemyCardActionResolver(_damageResolver));

            if (!_hud.Bind(context, _deck, _cardBattle, _turn))
            {
                Debug.LogError("[CardDuelRunner] 카드 HUD 바인딩 실패", this);
                Cleanup();
                return false;
            }

            CardTurnResult firstTurn = _turn.StartTurn();
            if (!firstTurn.Succeeded)
            {
                Debug.LogError($"[CardDuelRunner] 첫 카드 턴 시작 실패: {firstTurn.FailureReason}", this);
                _hud.Unbind();
                Cleanup();
                return false;
            }

            IsRunning = true;
            return true;
        }

        /// <summary>액션 복귀 비용(에너지)을 차감한다 (MODE-007).</summary>
        public bool TrySpendReturnCost(int energyCost)
        {
            return _deck != null && _deck.TrySpendEnergy(energyCost);
        }

        public void EndDuel()
        {
            if (_hud != null)
            {
                _hud.Unbind();
            }

            Cleanup();
        }

        private void Cleanup()
        {
            _deck = null;
            _cardBattle = null;
            _turn = null;
            IsRunning = false;
        }
    }
}
