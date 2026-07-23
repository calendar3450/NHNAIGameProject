using System;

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
        public bool CanReturnToActionMode(bool isTransitioning)
        {
            return !isTransitioning;
        }
    }
}
