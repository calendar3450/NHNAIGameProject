using System;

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
            return !isTransitioning
                && elapsedSeconds >= ActionSecondsBeforeCardMode
                && candidateCount > 0;
        }

        /// <summary>카드→액션 복귀 판정: 완료 턴·에너지 조건 + 적 행동 처리 중 잠금 (COMBAT_RULES 8.4).</summary>
        public bool CanReturnToActionMode(int completedTurns, int currentEnergy, bool isTransitioning)
        {
            return !isTransitioning
                && completedTurns >= CardTurnsBeforeActionMode
                && currentEnergy >= ActionModeEnergyCost;
        }
    }
}
