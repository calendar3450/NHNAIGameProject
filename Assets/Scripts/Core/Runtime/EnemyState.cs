using System;
using System.Collections.Generic;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 적의 공통 전투 상태 (TECH_ARCHITECTURE 8.4).
    /// 카드 모드와 액션 모드가 동일한 인스턴스를 공유하며, View·AI는 이 상태를 참조만 한다.
    /// </summary>
    public sealed class EnemyState : CombatantState
    {
        public EnemyState(string enemyId, int maxHealth)
            : base(maxHealth)
        {
            if (string.IsNullOrWhiteSpace(enemyId))
            {
                throw new ArgumentException("적 ID는 비어 있을 수 없습니다.", nameof(enemyId));
            }

            EnemyId = enemyId;
            RuntimeModifiers = new List<RuntimeModifier>();
        }

        public string EnemyId { get; }

        /// <summary>
        /// 다음에 실행할 행동(의도)의 EnemyActionData ID.
        /// ScriptableObject를 도메인에서 직접 참조하지 않기 위해 ID로 연결하며, M3(적 행동)에서 사용한다.
        /// </summary>
        public string CurrentActionId { get; set; }

        /// <summary>일시 능력치 보정 목록. M1에서는 보관만 한다.</summary>
        public List<RuntimeModifier> RuntimeModifiers { get; }
    }
}
