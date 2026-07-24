using System;

namespace Game.Enemies
{
    /// <summary>
    /// Owns an enemy fire schedule and pauses it through reference-counted leases.
    /// A suppressed tick does not reach the schedule, preserving exact progress.
    /// </summary>
    public sealed class EnemySimulationClock
    {
        private readonly BurstFireSchedule _schedule;
        private int _suppressionCount;

        public EnemySimulationClock(BurstFireSchedule schedule)
        {
            _schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
        }

        public bool IsSuppressed => _suppressionCount > 0;

        public int SuppressionCount => _suppressionCount;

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
