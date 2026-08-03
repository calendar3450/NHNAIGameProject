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
            : this(enemyId, enemyId, maxHealth)
        {
        }

        /// <summary>
        /// 방 안의 런타임 인스턴스 ID와 EnemyData 정의 ID를 분리해 보존한다.
        /// 두 값은 읽기 전용이며 카드·액션 모드에서 동일한 상태 인스턴스를 공유한다.
        /// </summary>
        public EnemyState(string enemyId, string definitionId, int maxHealth)
            : base(maxHealth)
        {
            if (string.IsNullOrWhiteSpace(enemyId))
            {
                throw new ArgumentException("적 ID는 비어 있을 수 없습니다.", nameof(enemyId));
            }

            if (string.IsNullOrWhiteSpace(definitionId))
            {
                throw new ArgumentException(
                    "적 정의 ID는 비어 있을 수 없습니다.",
                    nameof(definitionId));
            }

            EnemyId = enemyId;
            DefinitionId = definitionId;
            RuntimeModifiers = new List<RuntimeModifier>();
        }

        /// <summary>방·인스턴스별로 유일한 런타임 전투 식별자.</summary>
        public string EnemyId { get; }

        /// <summary>
        /// 이 인스턴스를 생성한 EnemyData의 콘텐츠 식별자.
        /// View catalog 등 정적 콘텐츠 매핑은 런타임 ID 대신 이 값을 사용한다.
        /// </summary>
        public string DefinitionId { get; }

        /// <summary>
        /// 다음에 실행할 행동(의도)의 EnemyActionData ID.
        /// ScriptableObject를 도메인에서 직접 참조하지 않기 위해 ID로 연결하며, M3(적 행동)에서 사용한다.
        /// </summary>
        public string CurrentActionId { get; set; }

        /// <summary>
        /// 카드 전용 고정 순환의 0-based 진행 위치. 액션 행동 진행과 독립적이며
        /// 같은 적 인스턴스의 카드 모드 재진입과 모드 전환을 지나 보존된다.
        /// </summary>
        public int CardPatternCursor { get; internal set; }

        /// <summary>현재 카드 패턴 단계 ID. 액션 CurrentActionId와 공유하지 않는다.</summary>
        public string CurrentCardActionId { get; internal set; }

        /// <summary>일시 능력치 보정 목록. M1에서는 보관만 한다.</summary>
        public List<RuntimeModifier> RuntimeModifiers { get; }
    }
}
