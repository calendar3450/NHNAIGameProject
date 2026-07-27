using System;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 유효한 공격 타격 하나가 해결된 뒤 발행되는 읽기 전용 전투 피드백.
    /// 수치 피해가 0이어도 공격 반응형 규칙은 이 이벤트로 공격 시도를 구분한다.
    /// </summary>
    public sealed class AttackResolvedEventArgs : EventArgs
    {
        public AttackResolvedEventArgs(
            CombatantState source,
            CombatantState target,
            int hitIndex,
            DamageRequest request,
            DamageResult result)
        {
            Target = target ?? throw new ArgumentNullException(nameof(target));
            Source = source;
            HitIndex = hitIndex;
            Request = request;
            Result = result;
        }

        /// <summary>
        /// 공격자 공유 상태. 레거시 호출처럼 상태 참조를 제공하지 않은 경우에는 null이다.
        /// 새 전투 호출부는 가능한 경우 명시적으로 전달해야 한다.
        /// </summary>
        public CombatantState Source { get; }

        public CombatantState Target { get; }

        public int HitIndex { get; }

        public DamageRequest Request { get; }

        public DamageResult Result { get; }
    }
}
