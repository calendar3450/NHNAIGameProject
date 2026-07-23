using System;
using Game.Core.Events;

namespace Game.Core.Runtime
{
    /// <summary>
    /// UI와 View에 노출하는 읽기 전용 체력 상태 계약.
    /// 상태 변경은 Controller와 전투 규칙 계층에서만 수행한다.
    /// </summary>
    public interface IHealthState
    {
        int MaxHealth { get; }

        int CurrentHealth { get; }

        bool IsDead { get; }

        event Action<HealthChangedEventArgs> OnHealthChanged;
    }
}
