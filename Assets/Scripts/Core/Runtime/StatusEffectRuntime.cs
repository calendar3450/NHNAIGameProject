using System;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 대상에 적용된 단위 시간 기반 상태 이상 인스턴스 (TECH_ARCHITECTURE 15.1).
    /// 강도, 남은 지속 단위와 현재 단위의 액션 경과 시간을 함께 보존한다.
    /// StatusEffectData(ScriptableObject)는 도메인에서 직접 참조하지 않고 ID로 연결한다.
    /// </summary>
    public sealed class StatusEffectRuntime
    {
        public StatusEffectRuntime(string statusEffectId, int stackCount, string sourceId)
            : this(
                statusEffectId,
                strength: 0,
                remainingUnits: stackCount,
                stackCount: 0,
                sourceId: sourceId)
        {
        }

        public StatusEffectRuntime(
            string statusEffectId,
            int strength,
            int remainingUnits,
            string sourceId)
            : this(
                statusEffectId,
                strength,
                remainingUnits,
                stackCount: 0,
                sourceId: sourceId)
        {
        }

        public StatusEffectRuntime(
            string statusEffectId,
            int strength,
            int remainingUnits,
            int stackCount,
            string sourceId)
        {
            if (string.IsNullOrWhiteSpace(statusEffectId))
            {
                throw new ArgumentException("상태 이상 ID는 비어 있을 수 없습니다.", nameof(statusEffectId));
            }

            StatusEffectId = statusEffectId;
            Strength = strength;
            RemainingUnits = remainingUnits;
            StackCount = stackCount;
            SourceId = sourceId;
        }

        public string StatusEffectId { get; }

        /// <summary>
        /// 효과 강도. 강도 개념이 없는 기존 상태 효과는 0을 사용한다.
        /// </summary>
        public int Strength { get; set; }

        /// <summary>카드 턴 또는 액션 시간으로 소비되는 남은 지속 단위.</summary>
        public int RemainingUnits { get; set; }

        /// <summary>효과 세기 중첩. Burn은 이 값을 사용하고 Slow는 0으로 유지한다.</summary>
        public int StackCount { get; set; }

        /// <summary>현재 지속 단위에서 누적한 액션 모드 진행 시간(초).</summary>
        public float UnitProgressSeconds { get; set; }

        public string SourceId { get; private set; }

        /// <summary>
        /// 재적용 정책이 효과 소유권을 최신 적용 원본으로 이전할 때 사용한다.
        /// Source ID는 기존 상태효과 API와 동일하게 null 또는 빈 값을 허용한다.
        /// </summary>
        internal void TransferSource(string sourceId)
        {
            SourceId = sourceId;
        }
    }
}
