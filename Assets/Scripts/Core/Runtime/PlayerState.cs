using System.Collections.Generic;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 플레이어의 공통 전투 상태 (TECH_ARCHITECTURE 8.3).
    /// Transform, 입력, UI를 소유하지 않는 순수 상태이며 카드·액션 모드가 공유한다.
    /// 에너지는 DeckRuntime, 탄약은 WeaponRuntime 소유다 (COMBAT_RULES 4.1).
    /// </summary>
    public sealed class PlayerState : CombatantState
    {
        /// <param name="maxHealth">기본 100 (COMBAT_RULES 16 초기 밸런스).</param>
        /// <param name="currentHealth">시작 체력 — null이면 최대 체력 (층 이월용).</param>
        public PlayerState(int maxHealth = 100, int? currentHealth = null)
            : base(maxHealth, currentHealth)
        {
            TemporaryModifiers = new List<RuntimeModifier>();
        }

        /// <summary>일시 능력치 보정 목록. M1에서는 보관만 한다.</summary>
        public List<RuntimeModifier> TemporaryModifiers { get; }
    }
}
