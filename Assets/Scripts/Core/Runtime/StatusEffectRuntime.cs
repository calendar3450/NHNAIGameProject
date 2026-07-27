using System;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 대상에 적용된 단위 시간 기반 상태 이상 인스턴스 (TECH_ARCHITECTURE 15.1).
    /// 중첩 수와 현재 단위의 액션 경과 시간을 함께 보존한다.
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

        /// <summary>현재 지속 단위에서 누적한 액션 모드 진행 시간(초).</summary>
        public float UnitProgressSeconds { get; set; }

        public string SourceId { get; }
    }
}
