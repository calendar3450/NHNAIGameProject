using System;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 대상에 적용된 상태 이상 인스턴스 (TECH_ARCHITECTURE 15.1).
    /// M1에서는 목록 보관용 자리만 제공하며, 적용·틱·제거 로직은 M8(상태 이상)에서 구현한다.
    /// StatusEffectData(ScriptableObject)는 도메인에서 직접 참조하지 않고 ID로 연결한다.
    /// </summary>
    public sealed class StatusEffectRuntime
    {
        public StatusEffectRuntime(string statusEffectId, int stackCount, string sourceId)
        {
            if (string.IsNullOrWhiteSpace(statusEffectId))
            {
                throw new ArgumentException("상태 이상 ID는 비어 있을 수 없습니다.", nameof(statusEffectId));
            }

            StatusEffectId = statusEffectId;
            StackCount = stackCount;
            SourceId = sourceId;
        }

        public string StatusEffectId { get; }

        public int StackCount { get; set; }

        /// <summary>액션 모드 단위 시간 진행률 (초). StatusTimingConfig 기준은 M8에서 연결.</summary>
        public float UnitProgressSeconds { get; set; }

        public string SourceId { get; }
    }
}
