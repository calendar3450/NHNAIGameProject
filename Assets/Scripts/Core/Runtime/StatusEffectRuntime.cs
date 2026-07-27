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
                sourceId: sourceId)
        {
        }

        public StatusEffectRuntime(
            string statusEffectId,
            int strength,
            int remainingUnits,
            string sourceId)
        {
            if (string.IsNullOrWhiteSpace(statusEffectId))
            {
                throw new ArgumentException("상태 이상 ID는 비어 있을 수 없습니다.", nameof(statusEffectId));
            }

            StatusEffectId = statusEffectId;
            Strength = strength;
            RemainingUnits = remainingUnits;
            SourceId = sourceId;
        }

        public string StatusEffectId { get; }

        /// <summary>
        /// 효과 강도. 강도 개념이 없는 기존 상태 효과는 0을 사용한다.
        /// </summary>
        public int Strength { get; set; }

        /// <summary>카드 턴 또는 액션 시간으로 소비되는 남은 지속 단위.</summary>
        public int RemainingUnits { get; set; }

        /// <summary>
        /// 기존 호출부 호환용 별칭. 신규 상태 로직은 <see cref="RemainingUnits"/>를 사용한다.
        /// </summary>
        public int StackCount
        {
            get => RemainingUnits;
            set => RemainingUnits = value;
        }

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
