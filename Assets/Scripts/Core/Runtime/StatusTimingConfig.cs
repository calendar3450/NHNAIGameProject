using System;

namespace Game.Core.Runtime
{
    /// <summary>
    /// 카드 턴 단위와 액션 시간 단위 사이의 변환 및 진행 정지 정책을 정의한다.
    /// 순수 전투 규칙이므로 Unity 시간 API에 의존하지 않는다.
    /// </summary>
    public sealed class StatusTimingConfig
    {
        public const float DefaultActionSecondsPerUnit = 3f;

        public StatusTimingConfig()
            : this(
                DefaultActionSecondsPerUnit,
                pauseDuringTransition: true,
                pauseDuringGamePause: true)
        {
        }

        public StatusTimingConfig(
            float actionSecondsPerUnit,
            bool pauseDuringTransition,
            bool pauseDuringGamePause)
        {
            // 0 이하와 비유한 값은 단위 경계 계산을 불가능하게 하므로 생성 시 거부한다.
            if (float.IsNaN(actionSecondsPerUnit) ||
                float.IsInfinity(actionSecondsPerUnit) ||
                actionSecondsPerUnit <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(actionSecondsPerUnit),
                    actionSecondsPerUnit,
                    "액션 상태 단위 시간은 유한한 양수여야 합니다.");
            }

            ActionSecondsPerUnit = actionSecondsPerUnit;
            PauseDuringTransition = pauseDuringTransition;
            PauseDuringGamePause = pauseDuringGamePause;
        }

        public float ActionSecondsPerUnit { get; }

        public bool PauseDuringTransition { get; }

        public bool PauseDuringGamePause { get; }
    }
}
