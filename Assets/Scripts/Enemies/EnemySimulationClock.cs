using System;

namespace Game.Enemies
{
    /// <summary>
    /// Owns an enemy fire schedule and pauses it through reference-counted leases.
    /// A suppressed tick does not reach the schedule, preserving exact progress.
    /// </summary>
    public sealed class EnemySimulationClock
    {
        private BurstFireSchedule _schedule;
        private int _suppressionCount;

        public EnemySimulationClock(BurstFireSchedule schedule)
        {
            _schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
        }

        /// <summary>
        /// 발사 스케줄을 교체한다 (다중 액션 순환용) — 억제 리스 카운트는 그대로 유지된다.
        /// 새 스케줄의 진행 상태 초기화는 호출자 책임이다 (BurstFireSchedule.Reset).
        /// </summary>
        public void ReplaceSchedule(BurstFireSchedule schedule)
        {
            _schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
        }

        public bool IsSuppressed => _suppressionCount > 0;

        public int SuppressionCount => _suppressionCount;

        /// <summary>
        /// 다음 발사까지 남은 시간 초. 억제 중에는 시간이 흐르지 않으므로 무한대를 반환한다.
        /// </summary>
        public float TimeUntilNextShot =>
            IsSuppressed ? float.PositiveInfinity : _schedule.TimeUntilNextShot;

        /// <summary>연발 진행 중 여부 — 억제 중에는 false.</summary>
        public bool IsMidBurst => !IsSuppressed && _schedule.IsMidBurst;

        public int Tick(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "deltaTime cannot be negative.");
            }

            return IsSuppressed ? 0 : _schedule.Tick(deltaTime);
        }

        public IDisposable AcquireSuppression()
        {
            checked
            {
                _suppressionCount++;
            }

            return new SuppressionLease(this);
        }

        private void ReleaseSuppression()
        {
            if (_suppressionCount > 0)
            {
                _suppressionCount--;
            }
        }

        private sealed class SuppressionLease : IDisposable
        {
            private EnemySimulationClock _owner;

            public SuppressionLease(EnemySimulationClock owner)
            {
                _owner = owner;
            }

            public void Dispose()
            {
                EnemySimulationClock owner = _owner;
                if (owner == null)
                {
                    return;
                }

                _owner = null;
                owner.ReleaseSuppression();
            }
        }
    }
}
