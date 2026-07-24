using System;
using Game.Cards;
using Game.Core.Runtime;

namespace Game.Battle
{
    /// <summary>
    /// 모드 전환 가능 판정 (TECH 25.3): 컨트롤러가 계산한 값을 받아 순수하게 판정만 한다.
    /// 액션→카드: 액션 20초 경과 + 주변 적 존재 (COMBAT_RULES 8.1).
    /// 카드→액션: 3턴 + 에너지 3 조건은 카드 전투(M3/M5)에서 교체한다 — 현재는 전환 잠금만 검사.
    /// </summary>
    public sealed class BattleModePolicy
    {
        public BattleModePolicy(float actionSecondsBeforeCardMode = 20f)
        {
            if (actionSecondsBeforeCardMode < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(actionSecondsBeforeCardMode), actionSecondsBeforeCardMode, "전환 대기 시간은 음수일 수 없습니다.");
            }

            ActionSecondsBeforeCardMode = actionSecondsBeforeCardMode;
        }

        public float ActionSecondsBeforeCardMode { get; }

        public bool CanEnterCardMode(float elapsedSeconds, int candidateCount, bool isTransitioning)
        {
            return !isTransitioning
                && elapsedSeconds >= ActionSecondsBeforeCardMode
                && candidateCount > 0;
        }

        /// <summary>M5에서 (완료 턴 ≥ 3, 에너지 ≥ 3) 조건으로 교체될 자리.</summary>
        public bool CanReturnToActionMode(
            int completedTurns,
            int currentEnergy,
            CardTurnPhase phase,
            bool isCardTurnResolving,
            bool isTransitioning)
        {
            return completedTurns >= 3
                && currentEnergy >= DeckRuntime.DefaultMaxEnergy
                && phase == CardTurnPhase.PlayerCardPhase
                && !isCardTurnResolving
                && !isTransitioning;
        }
    }

    /// <summary>
    /// Commits one exit decision for a card-mode session. The commit is
    /// idempotent and spends manual-return energy only after policy validation.
    /// </summary>
    public sealed class CardModeTransitionCommit
    {
        private readonly BattleContext _context;
        private readonly DeckRuntime _deckRuntime;
        private readonly CardTurnController _turnController;
        private readonly BattleModePolicy _policy;

        public CardModeTransitionCommit(
            BattleContext context,
            DeckRuntime deckRuntime,
            CardTurnController turnController,
            BattleModePolicy policy)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _deckRuntime = deckRuntime ?? throw new ArgumentNullException(nameof(deckRuntime));
            _turnController = turnController ?? throw new ArgumentNullException(nameof(turnController));
            _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        }

        public bool IsCommitted { get; private set; }

        public bool TryCommitManual(bool isTransitioning)
        {
            if (IsCommitted
                || !_policy.CanReturnToActionMode(
                    _context.CardModeCompletedTurns,
                    _deckRuntime.CurrentEnergy,
                    _turnController.Phase,
                    _context.IsCardTurnResolving,
                    isTransitioning))
            {
                return false;
            }

            if (!_deckRuntime.TrySpendEnergy(DeckRuntime.DefaultMaxEnergy))
            {
                return false;
            }

            IsCommitted = true;
            return true;
        }

        public bool TryCommitAutomatic()
        {
            if (IsCommitted)
            {
                return false;
            }

            IsCommitted = true;
            return true;
        }
    }
}
