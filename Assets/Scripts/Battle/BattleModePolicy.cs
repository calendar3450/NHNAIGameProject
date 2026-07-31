using System;
using Game.Cards;
using Game.Core.Runtime;

namespace Game.Battle
{
    /// <summary>
    /// 모드 전환 가능 판정 (TECH 25.3): 컨트롤러가 계산한 값을 받아 순수하게 판정만 한다.
    /// 액션→카드: 액션 20초 경과 + 주변 적 존재 (COMBAT_RULES 8.1).
    /// 카드→액션: 완료 3턴 + 에너지 3 (COMBAT_RULES 8.1, MODE-006/007).
    /// </summary>
    public sealed class BattleModePolicy
    {
        public BattleModePolicy(
            float actionSecondsBeforeCardMode = 20f,
            int cardTurnsBeforeActionMode = 3,
            int actionModeEnergyCost = 3)
        {
            if (actionSecondsBeforeCardMode < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(actionSecondsBeforeCardMode), actionSecondsBeforeCardMode, "전환 대기 시간은 음수일 수 없습니다.");
            }

            if (cardTurnsBeforeActionMode < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(cardTurnsBeforeActionMode), cardTurnsBeforeActionMode, "전환 대기 턴은 음수일 수 없습니다.");
            }

            if (actionModeEnergyCost < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(actionModeEnergyCost), actionModeEnergyCost, "전환 비용은 음수일 수 없습니다.");
            }

            ActionSecondsBeforeCardMode = actionSecondsBeforeCardMode;
            CardTurnsBeforeActionMode = cardTurnsBeforeActionMode;
            ActionModeEnergyCost = actionModeEnergyCost;
        }

        public float ActionSecondsBeforeCardMode { get; }

        public int CardTurnsBeforeActionMode { get; }

        public int ActionModeEnergyCost { get; }

        public bool CanEnterCardMode(float elapsedSeconds, int candidateCount, bool isTransitioning)
        {
            return CanEnterCardMode(
                elapsedSeconds,
                candidateCount,
                isTransitioning,
                hasCooldownBypass: false);
        }

        /// <summary>
        /// A one-shot room-entry or card-kill grant replaces only the cooldown
        /// requirement. Candidate and transition gates still apply.
        /// </summary>
        public bool CanEnterCardMode(
            float elapsedSeconds,
            int candidateCount,
            bool isTransitioning,
            bool hasCooldownBypass)
        {
            return CanEnterCardMode(
                elapsedSeconds,
                candidateCount,
                isTransitioning,
                hasCooldownBypass,
                isModeSwitchSealed: false);
        }

        /// <summary>
        /// 보스 모드 전환 봉인(BattleContext.IsModeSwitchSealed)까지 검사하는 판정.
        /// 봉인 중에는 쿨타임 우회 여부와 무관하게 카드 모드 진입이 막힌다.
        /// </summary>
        public bool CanEnterCardMode(
            float elapsedSeconds,
            int candidateCount,
            bool isTransitioning,
            bool hasCooldownBypass,
            bool isModeSwitchSealed)
        {
            return !isTransitioning
                && !isModeSwitchSealed
                && (elapsedSeconds >= ActionSecondsBeforeCardMode
                    || hasCooldownBypass)
                && candidateCount > 0;
        }

        /// <summary>카드→액션 복귀 판정: 완료 턴·에너지·턴 단계·처리 상태를 모두 검사한다.</summary>
        public bool CanReturnToActionMode(
            int completedTurns,
            int currentEnergy,
            CardTurnPhase phase,
            bool isCardTurnResolving,
            bool isTransitioning)
        {
            return CanReturnToActionMode(
                completedTurns,
                currentEnergy,
                phase,
                isCardTurnResolving,
                isTransitioning,
                isModeSwitchSealed: false);
        }

        /// <summary>
        /// 보스 모드 전환 봉인까지 검사하는 카드→액션 수동 복귀 판정.
        /// 봉인 중에는 수동 복귀가 막힌다 (대상 사망 등 자동 복귀는 이 판정을 거치지 않는다).
        /// </summary>
        public bool CanReturnToActionMode(
            int completedTurns,
            int currentEnergy,
            CardTurnPhase phase,
            bool isCardTurnResolving,
            bool isTransitioning,
            bool isModeSwitchSealed)
        {
            return completedTurns >= CardTurnsBeforeActionMode
                && currentEnergy >= ActionModeEnergyCost
                && phase == CardTurnPhase.PlayerCardPhase
                && !isCardTurnResolving
                && !isTransitioning
                && !isModeSwitchSealed;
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
                    isTransitioning,
                    _context.IsModeSwitchSealed))
            {
                return false;
            }

            if (!_deckRuntime.TrySpendEnergy(_policy.ActionModeEnergyCost))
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
